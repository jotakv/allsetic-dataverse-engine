using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using Microsoft.Crm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Metadata;

public class SchemaException(string message) : Exception(message);

public sealed class SchemaValidator(SchemaDefinition schema)
{
    public static readonly HashSet<string> StandardAttributes = new(StringComparer.OrdinalIgnoreCase)
    {
        "ownerid",
        "createdon",
        "modifiedon",
        "statecode",
        "statuscode"
    };

    public static void Check(bool ok, string context)
    {
        if (!ok) throw new SchemaException(context);
    }

    static void Unique(IEnumerable<string> names, string context, bool identifier = true)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var n in names)
            Check(!string.IsNullOrWhiteSpace(n) && seen.Add(n) &&
                (!identifier || Regex.IsMatch(n, "^[a-zA-Z][a-zA-Z0-9_]*$")), $"Invalid or duplicate {context}: {n}");
    }

    public TableDefinition Table(string name) =>
        schema.Tables.SingleOrDefault(t => t.Name == name) ?? throw new SchemaException($"Unknown table {name}");

    public string Kind(string table, string field)
    {
        var t = Table(table);
        if (field == t.PrimaryName) return "string";
        if (field == "$id") return "id";
        if (string.Equals(field, "ownerid", StringComparison.OrdinalIgnoreCase))
        {
            Check(TableService.ParseOwnership(t.Ownership) == OwnershipTypes.UserOwned,
                $"Table '{table}' is OrganizationOwned and does not have 'ownerid'");
            return "owner";
        }
        if (string.Equals(field, "createdon", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(field, "modifiedon", StringComparison.OrdinalIgnoreCase))
            return "datetime";
        if (string.Equals(field, "statecode", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(field, "statuscode", StringComparison.OrdinalIgnoreCase))
            return "choice";
        if (schema.Relationships.Any(r => r.Type == "OneToMany" && r.Child == table && r.Lookup == field))
            return "lookup";
        return t.Columns.SingleOrDefault(c => c.Name == field)?.Type.ToLowerInvariant()
            ?? throw new SchemaException($"Unknown field {table}.{field}");
    }

    public List<OptionDefinition> ChoiceCatalog(string table, string field)
    {
        var t = Table(table);
        var col = t.Columns.SingleOrDefault(c => c.Name == field)
            ?? throw new SchemaException($"Choice filter references non-column {table}.{field}");
        var kind = col.Type.ToLowerInvariant();
        Check(kind is "choice" or "multiselectchoice", $"Choice filter on non-choice column {table}.{field}");
        if (!string.IsNullOrWhiteSpace(col.GlobalChoice))
        {
            var global = schema.Choices.SingleOrDefault(c => c.Name == col.GlobalChoice)
                ?? throw new SchemaException($"Missing global choice {col.GlobalChoice}");
            return global.Options;
        }
        return col.Options;
    }

    void ValidateOptions(List<OptionDefinition> options, string context)
    {
        Check(options.Count > 0, $"Choice has no options: {context}");
        var hasExplicitValues = options.Any(o => o.Value.HasValue);
        var hasNullValues = options.Any(o => !o.Value.HasValue);
        Check(!(hasExplicitValues && hasNullValues), $"Choice cannot mix explicit and auto-generated option values: {context}");

        if (hasExplicitValues)
        {
            Check(options.Select(o => o.Value).Distinct().Count() == options.Count,
                $"Duplicate option value in choice {context}");
        }

        var seenLabels = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var o in options)
        {
            Check(o.Label.Trim().Length > 0 && seenLabels.Add(o.Label.Trim()), $"Invalid or duplicate option label in {context}");
            Check(!o.Value.HasValue || o.Value >= 0, $"Invalid option value in {context}");
            Check(o.Labels.All(l => l.Key > 0 && l.Key != schema.LanguageCode && l.Value.Trim().Length > 0), $"Option {context}");
        }
    }

    public void Validate()
    {
        var sol = schema.Solution;
        Check(schema.Version == 1 && schema.LanguageCode > 0 && Regex.IsMatch(sol.Prefix, "^[a-z][a-z0-9]{1,7}$"), "Version, language or prefix");
        Unique([sol.Name], "solution");
        if (!string.IsNullOrWhiteSpace(sol.Id)) Check(Guid.TryParse(sol.Id, out _), $"Invalid solution.id: {sol.Id}");
        if (sol.Publisher != "") Unique([sol.Publisher], "publisher");
        Unique(schema.Tables.Select(t => t.Name), "table");
        Unique(schema.Choices.Select(c => c.Name), "choice");
        foreach (var c in schema.Choices)
        {
            Check(c.Global, $"Invalid global choice {c.Name}");
            ValidateOptions(c.Options, c.Name);
        }
        foreach (var t in schema.Tables)
        {
            TableService.ParseOwnership(t.Ownership);
            Check(t.PrimaryNameMaxLength is > 0 and <= 4000, $"Invalid primaryNameMaxLength {t.Name}");
            Unique(t.Columns.Select(c => c.Name).Append(t.PrimaryName).Concat(schema.Relationships
                .Where(r => r.Type == "OneToMany" && r.Child == t.Name).Select(r => r.Lookup)), t.Name);
            Check(t.DisplayName != "" && t.PluralName != "", $"Missing labels {t.Name}");
            foreach (var c in t.Columns)
            {
                var kind = Kind(t.Name, c.Name);
                Check(kind is "string" or "email" or "autonumber" or "memo" or "integer" or "decimal" or "money" or "boolean" or "datetime" or "file" or "choice" or "multiselectchoice",
                    $"Unsupported type {t.Name}.{c.Name}");
                Check(c.MinValue <= c.MaxValue && c.MaxLength > 0 && c.MaxSizeInKB > 0 &&
                    c.Precision >= 0 && c.Precision <= (kind == "money" ? 4 : 10) &&
                    (kind is not ("string" or "email" or "autonumber") || c.MaxLength <= 4000) &&
                    (kind != "integer" || (c.MinValue >= int.MinValue && c.MaxValue <= int.MaxValue && c.MinValue % 1 == 0 && c.MaxValue % 1 == 0)),
                    $"Invalid bounds {t.Name}.{c.Name}");
                if (kind == "autonumber")
                    Check(!string.IsNullOrWhiteSpace(c.AutoNumberFormat), $"Missing autoNumberFormat {t.Name}.{c.Name}");
                if (kind == "datetime" && !string.IsNullOrWhiteSpace(c.Format))
                    Check(c.Format.ToLowerInvariant() is "dateonly" or "dateandtime" or "timezoneindependent", $"Invalid datetime format {t.Name}.{c.Name}");
                if (kind is "choice" or "multiselectchoice")
                {
                    if (!string.IsNullOrWhiteSpace(c.GlobalChoice))
                        Check(schema.Choices.Any(x => x.Name == c.GlobalChoice), $"Missing choice {c.GlobalChoice}");
                    else
                        ValidateOptions(c.Options, $"{t.Name}.{c.Name}");
                }
                MetadataFactory.Create(c, sol.Prefix, schema.LanguageCode);
            }
        }
        var customTableNames = schema.Tables.Select(t => t.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Unique(schema.Relationships.Select(r => r.Name), "relationship");
        Unique(schema.Relationships.Where(r => r.Type == "ManyToMany").Select(r => r.IntersectEntity)
            .Concat(schema.Tables.Select(t => t.Name)), "intersect/table");
        foreach (var r in schema.Relationships)
        {
            if (r.Type == "OneToMany")
            {
                var isStandardParent = r.ParentIsStandard ||
                    (RelationshipService.StandardDataverseTables.Contains(r.Parent) && !customTableNames.Contains(r.Parent));
                if (!isStandardParent) Table(r.Parent);
                Table(r.Child);
                RelationshipService.BuildOneToManyRequest(r, sol, schema.LanguageCode, customTableNames);
            }
            else
            {
                Check(r.Type == "ManyToMany" && r.Table1 != r.Table2, $"Relationship {r.Name}");
                Table(r.Table1); Table(r.Table2);
            }
        }
        Unique(schema.Keys.Select(k => k.Name), "key");
        Unique(schema.Keys.Select(k => k.Table + "/" + string.Join(",", k.Columns.Order())), "key columns", false);
        foreach (var k in schema.Keys)
        {
            Unique(k.Columns, k.Name);
            Check(k.Columns.Count is > 0 and <= 16 && k.Columns.All(f => Kind(k.Table, f)
                is "string" or "autonumber" or "email" or "integer" or "decimal" or "datetime" or "lookup" or "choice"), $"Invalid key {k.Name}");
        }
        var xml = new ComponentXml(schema);
        Unique(schema.Views.Select(v => $"{v.Table}/{ComponentXml.Title(v.DisplayName, v.Name)}"), "view", false);
        var viewsByTableAndName = schema.Views.ToDictionary(
            v => $"{v.Table}/{v.Name}",
            StringComparer.OrdinalIgnoreCase);
        foreach (var v in schema.Views)
        {
            Table(v.Table);
            Check(v.Name != "" && v.Type is "Public" or "System" && v.Columns.Count > 0, $"Invalid view {v.Name}");
            Check(v.FilterType is "and" or "or", $"Invalid filterType {v.Name}");
            Unique(v.Columns, v.Name);
            Unique(v.Links.Select(l => l.Alias), "alias");
            foreach (var l in v.Links)
            {
                Check(l.LinkType is "outer" or "inner", $"Invalid linkType {l.Alias}");
                if (l.Columns.Count > 0) Unique(l.Columns, l.Alias);
                var from = Kind(l.Table, l.From);
                var to = Kind(v.Table, l.To);
                bool Direct(string parent, string child, string lookup) => schema.Relationships.Any(r =>
                    r.Type == "OneToMany" && r.Parent == parent && r.Child == child && r.Lookup == lookup);
                Check(from == "id" && Direct(l.Table, v.Table, l.To) || to == "id" && Direct(v.Table, l.Table, l.From),
                    $"Join must use a declared lookup and $id: {l.Alias}");
            }
            xml.View(v, 1);
        }
        Unique(schema.Forms.Select(f => $"{f.Table}/{f.Type}/{ComponentXml.Title(f.DisplayName, f.Name)}"), "form", false);
        foreach (var f in schema.Forms)
        {
            var t = Table(f.Table);
            Check(f.Name != "" && f.Tabs.Count > 0 && f.Type is "Main" or "QuickView" or "QuickCreate" &&
                (f.Type != "QuickCreate" || (t.QuickCreate && f.Tabs.Count == 1)), $"Invalid form {f.Name}");
            Unique(f.Tabs.Select(x => x.Name), "tab");
            Unique(f.Tabs.SelectMany(x => x.Sections).Select(x => x.Name), "section");
            Unique(f.Tabs.SelectMany(x => x.Sections).SelectMany(x => x.Fields), "control");
            var subgrids = f.Tabs.SelectMany(x => x.Sections).SelectMany(x => x.Subgrids).ToList();
            if (subgrids.Count > 0) Unique(subgrids.Select(sg => sg.Name), $"subgrid in {f.Name}");
            foreach (var tab in f.Tabs)
            {
                Check(tab.Sections.Count > 0, tab.Name);
                foreach (var s in tab.Sections)
                {
                    Check(s.Columns is >= 1 and <= 4 && (s.Fields.Count > 0 || s.Subgrids.Count > 0) &&
                        s.Hidden.Concat(s.Labels.Keys).Concat(s.Required).Concat(s.ReadOnly).All(s.Fields.Contains) &&
                        !s.Hidden.Intersect(s.Required).Any() &&
                        (f.Type != "QuickView" || s.Required.Count == 0), s.Name);
                    foreach (var sg in s.Subgrids)
                    {
                        Check(f.Type == "Main", $"Subgrid '{sg.Name}' is only allowed on Main forms");
                        Table(sg.TargetTable);
                        Check(sg.Rows is >= 1 and <= 25, $"Invalid subgrid rows {sg.Name}");
                        var rel = schema.Relationships.SingleOrDefault(r =>
                            r.Type == "OneToMany" &&
                            string.Equals(r.Name, sg.Relationship, StringComparison.OrdinalIgnoreCase) &&
                            string.Equals(r.Parent, f.Table, StringComparison.OrdinalIgnoreCase) &&
                            string.Equals(r.Child, sg.TargetTable, StringComparison.OrdinalIgnoreCase));
                        Check(rel != null, $"Subgrid '{sg.Name}' references invalid 1:N relationship '{sg.Relationship}' ({f.Table} -> {sg.TargetTable})");
                        Check(viewsByTableAndName.ContainsKey($"{sg.TargetTable}/{sg.View}"),
                            $"Subgrid '{sg.Name}' references undeclared view '{sg.View}' on table '{sg.TargetTable}'");
                    }
                }
            }
            xml.Form(f);
        }
        Unique(schema.SecurityRoles.Select(r => r.Name), "role", false);
        foreach (var r in schema.SecurityRoles)
        {
            Unique(r.Privileges.Select(p => p.Table), r.Name);
            foreach (var p in r.Privileges)
            {
                var table = Table(p.Table);
                var isOrgOwned = TableService.ParseOwnership(table.Ownership) == OwnershipTypes.OrganizationOwned;
                foreach (var (type, depth) in RoleService.Grants(p))
                {
                    if (isOrgOwned)
                    {
                        Check(type is not (PrivilegeType.Assign or PrivilegeType.Share),
                            $"OrganizationOwned table '{p.Table}' does not support {type} privilege (role '{r.Name}')");
                        Check(depth is null or PrivilegeDepth.Global,
                            $"OrganizationOwned table '{p.Table}' only supports Global/Organization depth for {type} (role '{r.Name}')");
                    }
                }
            }
        }
        Unique(schema.EnvironmentVariables.Select(e => e.Name), "environmentVariable");
        foreach (var ev in schema.EnvironmentVariables)
            EnvironmentVariableService.ValidateDefinition(ev);
        ValidateModelDrivenApps();
    }

    void ValidateModelDrivenApps()
    {
        Unique(schema.ModelDrivenApps.Select(a => a.UniqueName), "modelDrivenApp");
        Unique(schema.ModelDrivenApps.Select(ModelDrivenAppService.EffectiveSitemapUniqueName), "sitemap");
        foreach (var app in schema.ModelDrivenApps)
        {
            var name = app.UniqueName;
            Check(name.StartsWith(schema.Solution.Prefix + "_", StringComparison.OrdinalIgnoreCase),
                $"modelDrivenApp '{name}' must start with '{schema.Solution.Prefix}_'");
            Check(!string.IsNullOrWhiteSpace(app.DisplayName), $"Missing displayName in modelDrivenApp '{name}'");
            Check(app.ClientType == 4, $"Unsupported clientType {app.ClientType} in modelDrivenApp '{name}' (expected 4)");
            ValidateSitemapXml(app);

            Check(app.Entities.Count > 0, $"modelDrivenApp '{name}' declares no entities");
            Unique(app.Entities.Select(e => e.LogicalName), $"entity in modelDrivenApp '{name}'");
            foreach (var e in app.Entities)
            {
                Check(e.Standard || (e.Forms.Count > 0 && e.Views.Count > 0),
                    $"Custom entity '{e.LogicalName}' in modelDrivenApp '{name}' must list explicit forms and views");
                Unique(e.Forms, $"form for '{e.LogicalName}' in modelDrivenApp '{name}'", false);
                Unique(e.Views, $"view for '{e.LogicalName}' in modelDrivenApp '{name}'", false);
            }
            Unique(app.SecurityRoles, $"securityRole in modelDrivenApp '{name}'", false);
        }
    }

    static void ValidateSitemapXml(ModelDrivenAppDefinition app)
    {
        Check(!string.IsNullOrWhiteSpace(app.SitemapXml), $"Missing sitemap XML in modelDrivenApp '{app.UniqueName}'");
        XElement root;
        try { root = XElement.Parse(app.SitemapXml); }
        catch (XmlException e)
        {
            throw new SchemaException($"Malformed sitemap XML in modelDrivenApp '{app.UniqueName}': {e.Message}");
        }
        Check(root.Name.LocalName == "SiteMap" && root.Descendants().Any(x => x.Name.LocalName == "Area"),
            $"Sitemap XML in modelDrivenApp '{app.UniqueName}' must have a SiteMap root and at least one Area");
    }
}
