using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Metadata;
using System.Xml.Linq;
using static ComponentXml;
using static SchemaValidator;

public sealed partial class ProvisioningService
{
    static readonly HashSet<string> VolatileFetchAttributes = new(StringComparer.OrdinalIgnoreCase)
    {
        "savedqueryid",
        "version",
        "output-format"
    };

    static bool Equivalent(string? prior, XElement desired)
    {
        if (string.IsNullOrEmpty(prior)) return false;
        XElement Normalize(XElement x)
        {
            var attrs = x.Attributes()
                .Where(a => !(x.Name.LocalName == "fetch" && VolatileFetchAttributes.Contains(a.Name.LocalName)))
                .OrderBy(a => a.Name.LocalName);
            return new XElement(x.Name, attrs, x.Elements().Select(Normalize));
        }
        return XNode.DeepEquals(Normalize(XElement.Parse(prior)), Normalize(desired));
    }

    static bool FormSemanticallyEquivalent(string? prior, XElement desired)
    {
        if (string.IsNullOrEmpty(prior)) return false;
        return XNode.DeepEquals(
            NormalizeFormSemantics(XElement.Parse(prior)),
            NormalizeFormSemantics(desired));
    }

    int ResolveLiveChoiceValue(
        Dictionary<string, OptionSetMetadata> liveOptionSets,
        string table,
        string column,
        string optionLabel)
    {
        var tableDef = schema.Tables.Single(t => t.Name == table);
        var colDef = tableDef.Columns.Single(c => c.Name == column);
        OptionSetMetadata? meta = null;

        if (!string.IsNullOrWhiteSpace(colDef.GlobalChoice))
        {
            var globalName = Logical(colDef.GlobalChoice);
            liveOptionSets.TryGetValue(globalName, out meta);
        }
        else if (existing.TryGetValue(table, out var entityMeta))
        {
            var attr = entityMeta.Attributes?.SingleOrDefault(a => a.LogicalName == Logical(column)) as EnumAttributeMetadata;
            meta = attr?.OptionSet;
        }

        Check(meta != null, $"Cannot resolve live Choice metadata for {table}.{column} ('{optionLabel}'). Ensure the Choice exists in Dataverse.");

        var match = meta!.Options.FirstOrDefault(o =>
            o.Label?.LocalizedLabels.Any(l =>
                l.LanguageCode == Lcid &&
                string.Equals(l.Label, optionLabel, StringComparison.OrdinalIgnoreCase)) == true ||
            string.Equals(o.Label?.UserLocalizedLabel?.Label, optionLabel, StringComparison.OrdinalIgnoreCase));

        Check(match?.Value != null, $"Choice option '{optionLabel}' not found in live Dataverse metadata for {table}.{column}");
        return match!.Value!.Value;
    }

    void UserInterface()
    {
        if (schema.Views.Count == 0 && schema.Forms.Count == 0) return;

        var db = new SolutionService(service);

        // Load real Dataverse global option sets only when symbolic Choice filters are used in views
        var needsChoiceResolution = schema.Views.Any(v =>
            v.Filter.Any(c => !string.IsNullOrWhiteSpace(c.ChoiceOption) || c.ChoiceOptions.Count > 0) ||
            v.FilterGroups.Any(g => g.Conditions.Any(c => !string.IsNullOrWhiteSpace(c.ChoiceOption) || c.ChoiceOptions.Count > 0)) ||
            v.Links.Any(l => l.Filter.Any(c => !string.IsNullOrWhiteSpace(c.ChoiceOption) || c.ChoiceOptions.Count > 0)));

        var liveGlobalOptionSets = new Dictionary<string, OptionSetMetadata>(StringComparer.OrdinalIgnoreCase);
        if (needsChoiceResolution)
        {
            var sets = ((RetrieveAllOptionSetsResponse)service.Execute(new RetrieveAllOptionSetsRequest
            {
                RetrieveAsIfPublished = true
            })).OptionSetMetadata;

            foreach (var os in sets.OfType<OptionSetMetadata>())
            {
                if (!string.IsNullOrWhiteSpace(os.Name))
                    liveGlobalOptionSets[os.Name] = os;
            }
        }

        // Track view IDs (pre-existing + created during apply) so subgrids can bind to real ViewId GUIDs
        var resolvedViewIds = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);

        Func<string, string, string, int>? choiceResolver = needsChoiceResolution
            ? (t, c, opt) => ResolveLiveChoiceValue(liveGlobalOptionSets, t, c, opt)
            : null;

        Guid? ViewIdResolver(string targetTable, string viewName)
        {
            var key = $"{targetTable}/{viewName}";
            if (resolvedViewIds.TryGetValue(key, out var id)) return id;

            var viewDef = schema.Views.FirstOrDefault(v =>
                string.Equals(v.Table, targetTable, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(v.Name, viewName, StringComparison.OrdinalIgnoreCase));
            var title = viewDef != null ? Title(viewDef.DisplayName, viewDef.Name) : viewName;
            var found = db.Find("savedquery", [], ("returnedtypecode", Logical(targetTable)), ("name", title), ("querytype", 0));
            if (found != null)
            {
                resolvedViewIds[key] = found.Id;
                return found.Id;
            }
            return null;
        }

        var xml = new ComponentXml(schema, choiceResolver, ViewIdResolver);

        // 1. VIEWS FIRST (so subgrids on Forms can resolve newly created ViewId GUIDs)
        foreach (var v in schema.Views)
        {
            var table = Logical(v.Table);
            var name = Title(v.DisplayName, v.Name);
            var metadata = existing.GetValueOrDefault(v.Table);
            var old = metadata == null ? null : db.Find("savedquery", ["fetchxml", "layoutxml", "description", "ismanaged", "isdefault"],
                ("returnedtypecode", table), ("name", name), ("querytype", 0));

            if (old != null)
                resolvedViewIds[$"{v.Table}/{v.Name}"] = old.Id;

            Entity Build(int code)
            {
                var (fetch, layout) = xml.View(v, code);
                var entity = new Entity("savedquery")
                {
                    ["fetchxml"] = fetch.ToString(SaveOptions.DisableFormatting),
                    ["layoutxml"] = layout.ToString(SaveOptions.DisableFormatting)
                };
                if (v.Description != "") entity["description"] = v.Description;
                return entity;
            }

            if (old == null)
            {
                // Validate choice resolution eagerly during plan
                _ = xml.View(v, metadata?.ObjectTypeCode ?? 1);
                var viewDef = v;
                plan.Add("CREATE", $"view {table}.{name}", () =>
                {
                    var entity = Build((metadata ?? Read(table)).ObjectTypeCode!.Value);
                    entity["name"] = name;
                    entity["returnedtypecode"] = table;
                    entity["querytype"] = 0;
                    var createdId = db.Create(entity, Solution.Name);
                    resolvedViewIds[$"{viewDef.Table}/{viewDef.Name}"] = createdId;
                });
                continue;
            }

            int code = metadata!.ObjectTypeCode!.Value;
            var (fetch, layout) = xml.View(v, code);
            if (Equivalent(old.GetAttributeValue<string>("fetchxml"), fetch) &&
                Equivalent(old.GetAttributeValue<string>("layoutxml"), layout) &&
                (v.Description == "" || v.Description == old.GetAttributeValue<string>("description")))
                plan.Add("NO CHANGE", $"view {table}.{name}");
            else if (old.GetAttributeValue<bool>("ismanaged") || old.GetAttributeValue<bool>("isdefault"))
                plan.Add("CONFLICT", $"view {table}.{name} (managed or default)");
            else
            {
                var oldId = old.Id;
                plan.Add("UPDATE", $"view {table}.{name} FetchXML/LayoutXML", () =>
                {
                    var target = Build(code);
                    target.Id = oldId;
                    var request = new UpdateRequest { Target = target };
                    request["SolutionUniqueName"] = Solution.Name;
                    service.Execute(request);
                });
            }
        }

        // 2. FORMS SECOND (with semantic diffing + real ViewId binding for subgrids)
        foreach (var f in schema.Forms)
        {
            var table = Logical(f.Table);
            var name = Title(f.DisplayName, f.Name);
            int type = f.Type switch { "Main" => 2, "QuickView" => 6, "QuickCreate" => 7, _ => throw new SchemaException(f.Type) };
            var old = existing.ContainsKey(f.Table) ? db.Find("systemform", ["formxml", "ismanaged", "isdefault"], ("objecttypecode", table),
                ("type", type), ("name", name)) : null;

            if (old == null)
            {
                var formDef = f;
                plan.Add("CREATE", $"form {table}.{name}", () =>
                {
                    var form = xml.Form(formDef);
                    db.Create(new Entity("systemform")
                    {
                        ["objecttypecode"] = table,
                        ["name"] = name,
                        ["type"] = new OptionSetValue(type),
                        ["formxml"] = form.ToString(SaveOptions.DisableFormatting)
                    }, Solution.Name);
                });
            }
            else
            {
                var desiredForm = xml.Form(f);
                if (FormSemanticallyEquivalent((string)old["formxml"], desiredForm))
                    plan.Add("NO CHANGE", $"form {table}.{name}");
                else if (old.GetAttributeValue<bool>("ismanaged") || old.GetAttributeValue<bool>("isdefault"))
                    plan.Add("CONFLICT", $"form {table}.{name} (managed or default)");
                else
                {
                    var formDef = f;
                    var oldId = old.Id;
                    plan.Add("UPDATE", $"form {table}.{name} FormXML", () =>
                    {
                        var form = xml.Form(formDef);
                        var target = new Entity("systemform", oldId)
                        {
                            ["formxml"] = form.ToString(SaveOptions.DisableFormatting)
                        };
                        var request = new UpdateRequest { Target = target };
                        request["SolutionUniqueName"] = Solution.Name;
                        service.Execute(request);
                    });
                }
            }
        }
    }
}
