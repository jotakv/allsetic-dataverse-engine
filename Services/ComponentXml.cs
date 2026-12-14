using System.Xml.Linq;
using static SchemaValidator;

public sealed class ComponentXml(
    SchemaDefinition schema,
    Func<string, string, string, int>? resolveChoiceValue = null,
    Func<string, string, Guid?>? resolveViewId = null)
{
    readonly SchemaValidator validator = new(schema);
    public static string Title(string title, string name) => title == "" ? name : title;
    string Logical(string name) => $"{schema.Solution.Prefix}_{name}".ToLowerInvariant();
    string Physical(string name) => $"{schema.Solution.Prefix}_{name}";

    string Field(string table, string name)
    {
        if (validator.Kind(table, name) == "id") return Logical(table) + "id";
        if (StandardAttributes.Contains(name)) return name.ToLowerInvariant();
        return Logical(name);
    }

    string DefaultFieldLabel(string table, string field)
    {
        if (string.Equals(field, "ownerid", StringComparison.OrdinalIgnoreCase)) return "Owner";
        if (string.Equals(field, "createdon", StringComparison.OrdinalIgnoreCase)) return "Created On";
        if (string.Equals(field, "modifiedon", StringComparison.OrdinalIgnoreCase)) return "Modified On";
        if (string.Equals(field, "statecode", StringComparison.OrdinalIgnoreCase)) return "Status";
        if (string.Equals(field, "statuscode", StringComparison.OrdinalIgnoreCase)) return "Status Reason";

        var t = validator.Table(table);
        if (field == t.PrimaryName)
            return string.IsNullOrWhiteSpace(t.PrimaryNameDisplayName) ? t.PrimaryName : t.PrimaryNameDisplayName;

        var col = t.Columns.SingleOrDefault(c => c.Name == field);
        if (col != null) return Title(col.DisplayName, col.Name);

        var rel = schema.Relationships.SingleOrDefault(r => r.Type == "OneToMany" && r.Child == table && r.Lookup == field);
        if (rel != null) return Title(rel.DisplayName, rel.Lookup);

        return field;
    }

    static XAttribute A(string key, object value) => new(key, value);
    static XAttribute Id() => A("id", Guid.NewGuid().ToString("B"));
    XElement Labels(string value) => new("labels", new XElement("label", A("description", value), A("languagecode", schema.LanguageCode)));

    static string ClassId(string kind) => "{" + (kind switch
    {
        "string" or "autonumber" => "4273EDBD-AC1D-40D3-9FB2-095C621B552D",
        "email" => "ADA2203E-B4CD-49be-9DDF-234642B43B52",
        "memo" => "E0DECE4B-6FC8-4A8F-A065-082708572369",
        "money" => "533B9E00-756B-4312-95A0-DC888F4EADCF",
        "datetime" => "5B773807-9FB2-42DB-97C3-7A91EFF8ADFF",
        "choice" => "3EF39988-22BB-4F0B-BBBE-64B5A3748AEE",
        "lookup" or "owner" => "270BD3DB-D9AF-4782-9025-509E298DEC0A",
        "integer" => "C6D124CA-7EDA-4A60-AEA9-7FB8D318B68F",
        "decimal" => "C3EFE0C3-0EC6-42BE-8349-CBD9079DFD8E",
        "boolean" => "67FAC785-CD58-4F9F-ABB3-4B7DDC6ED5ED",
        _ => throw new SchemaException($"Unsupported form control {kind}")
    }) + "}";

    const string SubgridClassId = "{E7A81278-8635-4d9e-8D4D-59480B391C5B}";

    public XElement Form(FormDefinition f)
    {
        XElement Section(SectionDefinition s)
        {
            XElement Cell(string field)
            {
                var name = Field(f.Table, field);
                var labelText = s.Labels.TryGetValue(field, out var customLabel)
                    ? customLabel
                    : DefaultFieldLabel(f.Table, field);
                var isDisabled = f.Type == "QuickView" || s.ReadOnly.Contains(field);

                return new("cell", Id(), A("visible", !s.Hidden.Contains(field)), A("showlabel", true),
                    Labels(labelText),
                    new XElement("control", A("id", name), A("classid", ClassId(validator.Kind(f.Table, field))),
                        A("datafieldname", name), A("disabled", isDisabled),
                        s.Required.Contains(field) ? A("isrequired", true) : null));
            }

            XElement SubgridRow(SubgridDefinition sg)
            {
                var viewGuid = resolveViewId?.Invoke(sg.TargetTable, sg.View) ?? Guid.Empty;
                var viewIdBraced = viewGuid.ToString("B").ToUpperInvariant();
                var relSchemaName = Physical(sg.Relationship);
                var targetLogical = Logical(sg.TargetTable);
                var labelText = Title(sg.DisplayName, sg.Name);

                var parameters = new XElement("parameters",
                    new XElement("ViewId", viewIdBraced),
                    new XElement("IsUserView", "false"),
                    new XElement("RelationshipName", relSchemaName),
                    new XElement("TargetEntityType", targetLogical),
                    new XElement("AutoExpand", "Fixed"),
                    new XElement("EnableQuickFind", "false"),
                    new XElement("EnableViewPicker", "false"),
                    new XElement("ViewIds", viewIdBraced),
                    new XElement("EnableJumpBar", "false"),
                    new XElement("ChartGridMode", "Grid"),
                    new XElement("VisualizationId"),
                    new XElement("IsUserChart", "false"),
                    new XElement("EnableChartPicker", "false"),
                    new XElement("RecordsPerPage", sg.Rows));

                return new XElement("row",
                    new XElement("cell", Id(),
                        A("showlabel", true),
                        A("colspan", s.Columns),
                        A("rowspan", sg.Rows + 1),
                        A("auto", "false"),
                        Labels(labelText),
                        new XElement("control",
                            A("id", sg.Name),
                            A("classid", SubgridClassId),
                            A("indicationOfSubgrid", "true"),
                            parameters)));
            }

            var rows = new XElement("rows",
                s.Fields.Chunk(s.Columns).Select(row => new XElement("row", row.Select(Cell))));

            foreach (var sg in s.Subgrids)
                rows.Add(SubgridRow(sg));

            return new("section", Id(), A("name", s.Name), A("visible", s.Visible), A("columns", new string('1', s.Columns)),
                A("showlabel", true), Labels(Title(s.DisplayName, s.Name)), rows);
        }

        return new("form", new XElement("tabs", f.Tabs.Select(t => new XElement("tab", Id(),
            A("name", t.Name), A("visible", t.Visible), A("showlabel", true), Labels(Title(t.DisplayName, t.Name)),
            new XElement("columns", new XElement("column", A("width", "100%"),
                new XElement("sections", t.Sections.Select(Section))))))));
    }

    static readonly HashSet<string> UnaryOperators = new(StringComparer.OrdinalIgnoreCase)
    {
        "null",
        "not-null",
        "eq-userid",
        "ne-userid",
        "eq-userteams",
        "eq-useroruserteams",
        "today",
        "yesterday",
        "tomorrow"
    };

    static readonly HashSet<string> ScalarOperators = new(StringComparer.OrdinalIgnoreCase)
    {
        "eq", "ne", "gt", "ge", "lt", "le", "like", "not-like", "on-or-before", "on-or-after"
    };

    static readonly HashSet<string> SetOperators = new(StringComparer.OrdinalIgnoreCase)
    {
        "in", "not-in"
    };

    string ResolveChoiceOptionString(string table, string attribute, string label)
    {
        var catalog = validator.ChoiceCatalog(table, attribute);
        Check(catalog.Any(o => string.Equals(o.Label, label, StringComparison.OrdinalIgnoreCase)),
            $"Unknown choice option '{label}' on {table}.{attribute}");

        if (resolveChoiceValue != null)
            return resolveChoiceValue(table, attribute, label).ToString();

        var explicitVal = catalog.FirstOrDefault(o =>
            string.Equals(o.Label, label, StringComparison.OrdinalIgnoreCase))?.Value;
        if (explicitVal.HasValue)
            return explicitVal.Value.ToString();

        // Offline structural validation placeholder (never deployed without real Dataverse metadata resolution)
        return $"__CHOICE:{table}.{attribute}:{label}__";
    }

    XElement BuildCondition(ViewDefinition v, string table, ConditionDefinition c, Dictionary<string, string>? linkAliasToTable = null)
    {
        var targetTable = table;
        if (!string.IsNullOrWhiteSpace(c.EntityName))
        {
            string? linkedTable = null;
            Check(linkAliasToTable != null && linkAliasToTable.TryGetValue(c.EntityName, out linkedTable),
                $"Condition entityName '{c.EntityName}' not found in links of view '{v.Name}'");
            targetTable = linkedTable!;
        }

        Check(!string.IsNullOrWhiteSpace(c.Operator), $"Missing filter operator on {v.Name}.{c.Attribute}");
        var attrLogical = Field(targetTable, c.Attribute);
        var elem = new XElement("condition");
        if (!string.IsNullOrWhiteSpace(c.EntityName))
            elem.Add(A("entityname", c.EntityName));
        elem.Add(A("attribute", attrLogical));
        elem.Add(A("operator", c.Operator));

        var hasChoiceOption = !string.IsNullOrWhiteSpace(c.ChoiceOption);
        var hasChoiceOptions = c.ChoiceOptions.Count > 0;
        var hasScalarValue = !string.IsNullOrEmpty(c.Value);
        var hasSetValues = c.Values.Count > 0;

        if (UnaryOperators.Contains(c.Operator))
        {
            Check(!hasScalarValue && !hasSetValues && !hasChoiceOption && !hasChoiceOptions,
                $"Unary operator '{c.Operator}' cannot have values in {v.Name}.{c.Attribute}");
            return elem;
        }

        if (ScalarOperators.Contains(c.Operator))
        {
            Check((hasScalarValue ^ hasChoiceOption) && !hasSetValues && !hasChoiceOptions,
                $"Invalid scalar filter {v.Name}.{c.Attribute}");
            var resolved = hasChoiceOption
                ? ResolveChoiceOptionString(targetTable, c.Attribute, c.ChoiceOption)
                : c.Value;
            elem.Add(A("value", resolved));
            return elem;
        }

        if (SetOperators.Contains(c.Operator))
        {
            Check((hasSetValues ^ hasChoiceOptions) && !hasScalarValue && !hasChoiceOption,
                $"Invalid set filter {v.Name}.{c.Attribute}");
            var resolvedValues = hasChoiceOptions
                ? c.ChoiceOptions.Select(opt => ResolveChoiceOptionString(targetTable, c.Attribute, opt))
                : c.Values;
            foreach (var val in resolvedValues)
                elem.Add(new XElement("value", val));
            return elem;
        }

        throw new SchemaException($"Invalid filter operator '{c.Operator}' on {v.Name}.{c.Attribute}");
    }

    public (XElement Fetch, XElement Layout) View(ViewDefinition v, int objectType)
    {
        var linkAliasToTable = v.Links.ToDictionary(l => l.Alias, l => l.Table, StringComparer.OrdinalIgnoreCase);

        XElement? BuildRootFilter()
        {
            if (v.Filter.Count == 0 && v.FilterGroups.Count == 0) return null;
            var root = new XElement("filter", A("type", v.FilterType));
            foreach (var c in v.Filter)
                root.Add(BuildCondition(v, v.Table, c, linkAliasToTable));
            foreach (var g in v.FilterGroups)
            {
                Check(g.Type is "and" or "or" && g.Conditions.Count > 0, $"Invalid filterGroup in {v.Name}");
                var groupEl = new XElement("filter", A("type", g.Type));
                foreach (var c in g.Conditions)
                    groupEl.Add(BuildCondition(v, v.Table, c, linkAliasToTable));
                root.Add(groupEl);
            }
            return root;
        }

        XElement? BuildLinkFilter(LinkDefinition l)
        {
            if (l.Filter.Count == 0) return null;
            return new("filter", A("type", "and"),
                l.Filter.Select(c => BuildCondition(v, l.Table, c)));
        }

        XElement Attr(string name) => new("attribute", A("name", name));
        var columns = v.Columns.Select(c => Field(v.Table, c)).ToList();
        var id = Field(v.Table, "$id");
        var entity = new XElement("entity", A("name", Logical(v.Table)), Attr(id), columns.Select(Attr), BuildRootFilter());
        foreach (var o in v.Order)
        {
            Check(o.Direction is "ascending" or "descending", $"Invalid sort {v.Name}");
            entity.Add(new XElement("order", A("attribute", Field(v.Table, o.Attribute)), A("descending", o.Direction == "descending")));
        }
        foreach (var l in v.Links)
        {
            var linked = l.Columns.Select(c => Field(l.Table, c)).ToArray();
            entity.Add(new XElement("link-entity", A("name", Logical(l.Table)), A("alias", l.Alias),
                A("from", Field(l.Table, l.From)), A("to", Field(v.Table, l.To)), A("link-type", l.LinkType),
                linked.Select(Attr), BuildLinkFilter(l)));
            columns.AddRange(linked.Select(n => $"{l.Alias}.{n}"));
        }
        var grid = new XElement("grid", A("name", "resultset"), A("object", objectType),
            A("jump", Field(v.Table, validator.Table(v.Table).PrimaryName)), A("select", 1), A("icon", 1), A("preview", 1),
            new XElement("row", A("name", "result"), A("id", id), columns.Select(n => new XElement("cell", A("name", n), A("width", 150)))));

        var fetch = new XElement("fetch", A("mapping", "logical"), v.Distinct ? A("distinct", "true") : null, entity);
        return (fetch, grid);
    }

    public static XElement NormalizeFormSemantics(XElement formXml)
    {
        static string FirstLabel(XElement? container) =>
            container?.Element("labels")?.Elements("label").FirstOrDefault()?.Attribute("description")?.Value ?? "";

        var tabs = formXml.Element("tabs")?.Elements("tab").Select(tab =>
            new XElement("tab",
                A("name", tab.Attribute("name")?.Value ?? ""),
                A("visible", (tab.Attribute("visible")?.Value ?? "true").ToLowerInvariant()),
                A("label", FirstLabel(tab)),
                tab.Descendants("section").Select(sec =>
                    new XElement("section",
                        A("name", sec.Attribute("name")?.Value ?? ""),
                        A("visible", (sec.Attribute("visible")?.Value ?? "true").ToLowerInvariant()),
                        A("columns", sec.Attribute("columns")?.Value ?? "1"),
                        A("label", FirstLabel(sec)),
                        sec.Element("rows")?.Elements("row")
                            .SelectMany(row => row.Elements("cell"))
                            .Where(cell => cell.Element("control") != null)
                            .Select(cell =>
                            {
                                var ctrl = cell.Element("control")!;
                                var isSubgrid = string.Equals(ctrl.Attribute("indicationOfSubgrid")?.Value, "true", StringComparison.OrdinalIgnoreCase);
                                if (isSubgrid)
                                {
                                    var p = ctrl.Element("parameters");
                                    return new XElement("subgrid",
                                        A("id", ctrl.Attribute("id")?.Value ?? ""),
                                        A("label", FirstLabel(cell)),
                                        A("target", p?.Element("TargetEntityType")?.Value ?? ""),
                                        A("relationship", p?.Element("RelationshipName")?.Value ?? ""),
                                        A("viewId", (p?.Element("ViewId")?.Value ?? "").ToUpperInvariant()),
                                        A("rows", p?.Element("RecordsPerPage")?.Value ?? ""));
                                }
                                return new XElement("field",
                                    A("name", ctrl.Attribute("datafieldname")?.Value ?? ""),
                                    A("classid", (ctrl.Attribute("classid")?.Value ?? "").ToUpperInvariant()),
                                    A("disabled", (ctrl.Attribute("disabled")?.Value ?? "false").ToLowerInvariant()),
                                    A("required", (ctrl.Attribute("isrequired")?.Value ?? "false").ToLowerInvariant()),
                                    A("visible", (cell.Attribute("visible")?.Value ?? "true").ToLowerInvariant()),
                                    A("label", FirstLabel(cell)));
                            }))))) ?? [];

        return new XElement("form-semantics", tabs);
    }
}
