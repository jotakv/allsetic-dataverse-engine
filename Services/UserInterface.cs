using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using System.Xml.Linq;
using static ComponentXml;

public sealed partial class ProvisioningService
{
    static bool Equivalent(string? prior, XElement desired)
    {
        if (string.IsNullOrEmpty(prior)) return false;
        XElement Normalize(XElement x) => new(x.Name, x.Attributes().OrderBy(a => a.Name.LocalName), x.Elements().Select(Normalize));
        return XNode.DeepEquals(Normalize(XElement.Parse(prior)), Normalize(desired));
    }

    void UserInterface()
    {
        var db = new SolutionService(service);
        var xml = new ComponentXml(schema);
        foreach (var f in schema.Forms)
        {
            var table = Logical(f.Table);
            var name = Title(f.DisplayName, f.Name);
            int type = f.Type switch { "Main" => 2, "QuickView" => 6, "QuickCreate" => 7, _ => throw new SchemaException(f.Type) };
            var old = existing.ContainsKey(f.Table) ? db.Find("systemform", ["formxml"], ("objecttypecode", table),
                ("type", type), ("name", name)) : null;
            var form = xml.Form(f);
            if (old == null)
                plan.Add("CREATE", $"form {table}.{name}", () => db.Create(new Entity("systemform")
                {
                    ["objecttypecode"] = table,
                    ["name"] = name,
                    ["type"] = new OptionSetValue(type),
                    ["formxml"] = form.ToString(SaveOptions.DisableFormatting)
                }, Solution.Name));
            else
            {
                var fields = XElement.Parse((string)old["formxml"]).Descendants("control").Select(c => (string?)c.Attribute("datafieldname"));
                var matches = fields.SequenceEqual(form.Descendants("control").Select(c => (string?)c.Attribute("datafieldname")));
                plan.Add(matches ? "EXISTS" : "UNSUPPORTED UPDATE", $"form {table}.{name}");
            }
        }
        foreach (var v in schema.Views)
        {
            var table = Logical(v.Table);
            var name = Title(v.DisplayName, v.Name);
            var metadata = existing.GetValueOrDefault(v.Table);
            var old = metadata == null ? null : db.Find("savedquery", ["fetchxml", "layoutxml", "description", "ismanaged", "isdefault"],
                ("returnedtypecode", table), ("name", name), ("querytype", 0));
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
                plan.Add("CREATE", $"view {table}.{name}", () =>
                {
                    var entity = Build((metadata ?? Read(table)).ObjectTypeCode!.Value);
                    entity["name"] = name;
                    entity["returnedtypecode"] = table;
                    entity["querytype"] = 0;
                    db.Create(entity, Solution.Name);
                });
                continue;
            }
            int code = metadata!.ObjectTypeCode!.Value;
            var (fetch, layout) = xml.View(v, code);
            if (Equivalent(old.GetAttributeValue<string>("fetchxml"), fetch) &&
                Equivalent(old.GetAttributeValue<string>("layoutxml"), layout) &&
                (v.Description == "" || v.Description == old.GetAttributeValue<string>("description")))
                plan.Add("NO CHANGE", name);
            else if (old.GetAttributeValue<bool>("ismanaged") || old.GetAttributeValue<bool>("isdefault"))
                plan.Add("CONFLICT", name);
            else plan.Add("UPDATE", $"view {table}.{name} FetchXML/LayoutXML", () =>
            {
                var target = Build(code);
                target.Id = old.Id;
                var request = new UpdateRequest { Target = target };
                request["SolutionUniqueName"] = Solution.Name;
                service.Execute(request);
            });
        }
    }
}
