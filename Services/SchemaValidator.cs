using System.Text.RegularExpressions;

public class SchemaException(string message) : Exception(message);

public sealed class SchemaValidator(SchemaDefinition schema)
{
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
        if (schema.Relationships.Any(r => r.Type == "OneToMany" && r.Child == table && r.Lookup == field))
            return "lookup";
        return t.Columns.SingleOrDefault(c => c.Name == field)?.Type.ToLowerInvariant()
            ?? throw new SchemaException($"Unknown field {table}.{field}");
    }

    public void Validate()
    {
        var sol = schema.Solution;
        Check(schema.Version == 1 && schema.LanguageCode > 0 && Regex.IsMatch(sol.Prefix, "^[a-z][a-z0-9]{1,7}$"), "Version, language or prefix");
        Unique([sol.Name], "solution");
        if (sol.Publisher != "") Unique([sol.Publisher], "publisher");
        Unique(schema.Tables.Select(t => t.Name), "table");
        Unique(schema.Choices.Select(c => c.Name), "choice");
        foreach (var c in schema.Choices)
        {
            Check(c.Global && c.Options.Count > 0 && c.Options.Select(o => o.Value).Distinct().Count() == c.Options.Count,
                $"Invalid global choice or duplicate value {c.Name}");
            foreach (var o in c.Options)
                Check(o.Value >= 0 && o.Label.Trim().Length > 0 && o.Labels.All(l => l.Key > 0 && l.Key != schema.LanguageCode && l.Value.Trim().Length > 0), $"Option {c.Name}");
        }
        foreach (var t in schema.Tables)
        {
            Unique(t.Columns.Select(c => c.Name).Append(t.PrimaryName).Concat(schema.Relationships
                .Where(r => r.Type == "OneToMany" && r.Child == t.Name).Select(r => r.Lookup)), t.Name);
            Check(t.DisplayName != "" && t.PluralName != "", $"Missing labels {t.Name}");
            foreach (var c in t.Columns)
            {
                var kind = Kind(t.Name, c.Name);
                Check(kind is "string" or "memo" or "integer" or "decimal" or "money" or "boolean" or "datetime" or "file" or "choice" or "multiselectchoice",
                    $"Unsupported type {t.Name}.{c.Name}");
                Check(c.MinValue <= c.MaxValue && c.MaxLength > 0 && c.MaxSizeInKB > 0 &&
                    c.Precision >= 0 && c.Precision <= (kind == "money" ? 4 : 10) &&
                    (kind != "string" || c.MaxLength <= 4000) &&
                    (kind != "integer" || (c.MinValue >= int.MinValue && c.MaxValue <= int.MaxValue && c.MinValue % 1 == 0 && c.MaxValue % 1 == 0)),
                    $"Invalid bounds {t.Name}.{c.Name}");
                if (kind is "choice" or "multiselectchoice")
                    Check(schema.Choices.Any(x => x.Name == c.GlobalChoice), $"Missing choice {c.GlobalChoice}");
                MetadataFactory.Create(c, sol.Prefix, schema.LanguageCode);
            }
        }
        Unique(schema.Relationships.Select(r => r.Name), "relationship");
        Unique(schema.Relationships.Where(r => r.Type == "ManyToMany").Select(r => r.IntersectEntity)
            .Concat(schema.Tables.Select(t => t.Name)), "intersect/table");
        foreach (var r in schema.Relationships)
        {
            if (r.Type == "OneToMany") { Table(r.Parent); Table(r.Child); }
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
                is "string" or "integer" or "decimal" or "datetime" or "lookup" or "choice"), $"Invalid key {k.Name}");
        }
        var xml = new ComponentXml(schema);
        Unique(schema.Forms.Select(f => $"{f.Table}/{f.Type}/{ComponentXml.Title(f.DisplayName, f.Name)}"), "form", false);
        foreach (var f in schema.Forms)
        {
            var t = Table(f.Table);
            Check(f.Name != "" && f.Tabs.Count > 0 && f.Type is "Main" or "QuickView" or "QuickCreate" &&
                (f.Type != "QuickCreate" || (t.QuickCreate && f.Tabs.Count == 1)), $"Invalid form {f.Name}");
            Unique(f.Tabs.Select(x => x.Name), "tab");
            Unique(f.Tabs.SelectMany(x => x.Sections).Select(x => x.Name), "section");
            Unique(f.Tabs.SelectMany(x => x.Sections).SelectMany(x => x.Fields), "control");
            foreach (var tab in f.Tabs)
            {
                Check(tab.Sections.Count > 0, tab.Name);
                foreach (var s in tab.Sections)
                    Check(s.Columns is >= 1 and <= 4 && s.Fields.Count > 0 && s.Hidden.Concat(s.Labels.Keys).Concat(s.Required).All(s.Fields.Contains) && !s.Hidden.Intersect(s.Required).Any() && (f.Type != "QuickView" || s.Required.Count == 0), s.Name);
            }
            xml.Form(f);
        }
        Unique(schema.Views.Select(v => $"{v.Table}/{ComponentXml.Title(v.DisplayName, v.Name)}"), "view", false);
        foreach (var v in schema.Views)
        {
            Table(v.Table);
            Check(v.Name != "" && v.Type is "Public" or "System" && v.Columns.Count > 0, $"Invalid view {v.Name}");
            Unique(v.Columns, v.Name);
            Unique(v.Links.Select(l => l.Alias), "alias");
            foreach (var l in v.Links)
            {
                Unique(l.Columns, l.Alias);
                var from = Kind(l.Table, l.From);
                var to = Kind(v.Table, l.To);
                bool Direct(string parent, string child, string lookup) => schema.Relationships.Any(r =>
                    r.Type == "OneToMany" && r.Parent == parent && r.Child == child && r.Lookup == lookup);
                Check(from == "id" && Direct(l.Table, v.Table, l.To) || to == "id" && Direct(v.Table, l.Table, l.From),
                    $"Join must use a declared lookup and $id: {l.Alias}");
            }
            xml.View(v, 1);
        }
        Unique(schema.SecurityRoles.Select(r => r.Name), "role", false);
        foreach (var r in schema.SecurityRoles)
        {
            Unique(r.Privileges.Select(p => p.Table), r.Name);
            foreach (var p in r.Privileges) { Table(p.Table); _ = RoleService.Grants(p).ToList(); }
        }
    }
}
