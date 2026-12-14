using System.Xml.Linq;
using static SchemaValidator;

public sealed class ComponentXml(SchemaDefinition schema)
{
    readonly SchemaValidator validator = new(schema);
    public static string Title(string title, string name) => title == "" ? name : title;
    string Logical(string name) => $"{schema.Solution.Prefix}_{name}".ToLowerInvariant();
    string Field(string table, string name) => validator.Kind(table, name) == "id" ? Logical(table) + "id" : Logical(name);
    static XAttribute A(string key, object value) => new(key, value);
    static XAttribute Id() => A("id", Guid.NewGuid().ToString("B"));
    XElement Labels(string value) => new("labels", new XElement("label", A("description", value), A("languagecode", schema.LanguageCode)));

    static string ClassId(string kind) => "{" + (kind switch
    {
        "string" => "4273EDBD-AC1D-40D3-9FB2-095C621B552D",
        "memo" => "E0DECE4B-6FC8-4A8F-A065-082708572369",
        "money" => "533B9E00-756B-4312-95A0-DC888F4EADCF",
        "datetime" => "5B773807-9FB2-42DB-97C3-7A91EFF8ADFF",
        "choice" => "3EF39988-22BB-4F0B-BBBE-64B5A3748AEE",
        "lookup" => "270BD3DB-D9AF-4782-9025-509E298DEC0A",
        "integer" => "C6D124CA-7EDA-4A60-AEA9-7FB8D318B68F",
        "decimal" => "C3EFE0C3-0EC6-42BE-8349-CBD9079DFD8E",
        "boolean" => "67FAC785-CD58-4F9F-ABB3-4B7DDC6ED5ED",
        _ => throw new SchemaException($"Unsupported form control {kind}")
    }) + "}";

    public XElement Form(FormDefinition f)
    {
        XElement Section(SectionDefinition s)
        {
            XElement Cell(string field)
            {
                var name = Field(f.Table, field);
                return new("cell", Id(), A("visible", !s.Hidden.Contains(field)), A("showlabel", true),
                    Labels(s.Labels.GetValueOrDefault(field, field)),
                    new XElement("control", A("id", name), A("classid", ClassId(validator.Kind(f.Table, field))),
                        A("datafieldname", name), A("disabled", f.Type == "QuickView"),
                        s.Required.Contains(field) ? A("isrequired", true) : null));
            }
            return new("section", Id(), A("name", s.Name), A("visible", s.Visible), A("columns", s.Columns),
                A("showlabel", true), Labels(Title(s.DisplayName, s.Name)),
                new XElement("rows", s.Fields.Chunk(s.Columns).Select(row => new XElement("row", row.Select(Cell)))));
        }
        return new("form", new XElement("tabs", f.Tabs.Select(t => new XElement("tab", Id(),
            A("name", t.Name), A("visible", t.Visible), A("showlabel", true), Labels(Title(t.DisplayName, t.Name)),
            new XElement("columns", new XElement("column", A("width", "100%"),
                new XElement("sections", t.Sections.Select(Section))))))));
    }

    public (XElement Fetch, XElement Layout) View(ViewDefinition v, int objectType)
    {
        XElement? Filter(string table, List<ConditionDefinition> conditions)
        {
            if (conditions.Count == 0) return null;
            return new("filter", A("type", "and"), conditions.Select(c =>
            {
                var unary = c.Operator is "null" or "not-null";
                Check((unary || c.Operator is "eq" or "ne" or "gt" or "ge" or "lt" or "le" or "like" or "not-like")
                    && unary == (c.Value == ""), $"Invalid filter {v.Name}.{c.Attribute}");
                return new XElement("condition", A("attribute", Field(table, c.Attribute)),
                    A("operator", c.Operator), unary ? null : A("value", c.Value));
            }));
        }
        XElement Attr(string name) => new("attribute", A("name", name));
        var columns = v.Columns.Select(c => Field(v.Table, c)).ToList();
        var id = Field(v.Table, "$id");
        var entity = new XElement("entity", A("name", Logical(v.Table)), Attr(id), columns.Select(Attr), Filter(v.Table, v.Filter));
        foreach (var o in v.Order)
        {
            Check(o.Direction is "ascending" or "descending", $"Invalid sort {v.Name}");
            entity.Add(new XElement("order", A("attribute", Field(v.Table, o.Attribute)), A("descending", o.Direction == "descending")));
        }
        foreach (var l in v.Links)
        {
            var linked = l.Columns.Select(c => Field(l.Table, c)).ToArray();
            entity.Add(new XElement("link-entity", A("name", Logical(l.Table)), A("alias", l.Alias),
                A("from", Field(l.Table, l.From)), A("to", Field(v.Table, l.To)), A("link-type", "outer"),
                linked.Select(Attr), Filter(l.Table, l.Filter)));
            columns.AddRange(linked.Select(n => $"{l.Alias}.{n}"));
        }
        var grid = new XElement("grid", A("name", "resultset"), A("object", objectType),
            A("jump", Field(v.Table, validator.Table(v.Table).PrimaryName)), A("select", 1), A("icon", 1), A("preview", 1),
            new XElement("row", A("name", "result"), A("id", id), columns.Select(n => new XElement("cell", A("name", n), A("width", 150)))));
        return (new XElement("fetch", A("mapping", "logical"), entity), grid);
    }
}
