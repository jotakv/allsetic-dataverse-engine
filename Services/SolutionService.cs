using Microsoft.Crm.Sdk.Messages;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Metadata;
using Microsoft.Xrm.Sdk.Query;
using System.Xml.Linq;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;
using static SchemaValidator;

public sealed class SolutionService(IOrganizationService service)
{
    public Entity? Find(string entity, string[] fields, params (string Name, object? Value)[] filters)
    {
        var query = new QueryExpression(entity) { ColumnSet = new ColumnSet(fields), TopCount = 2 };
        foreach (var (name, value) in filters)
            if (value == null) query.Criteria.AddCondition(name, ConditionOperator.Null);
            else query.Criteria.AddCondition(name, ConditionOperator.Equal, value);
        var rows = service.RetrieveMultiple(query).Entities;
        Check(rows.Count < 2, $"Ambiguous {entity} match");
        return rows.SingleOrDefault();
    }

    public Guid Create(Entity entity, string solution)
    {
        var request = new CreateRequest { Target = entity };
        request["SolutionUniqueName"] = solution;
        return ((CreateResponse)service.Execute(request)).id;
    }

    Entity? Solution(string name) => Find("solution", ["publisherid", "ismanaged"], ("uniquename", name));
    Entity Publisher(Entity sol) => service.Retrieve("publisher", sol.GetAttributeValue<EntityReference>("publisherid").Id,
        new ColumnSet("customizationprefix", "uniquename"));

    public void Prepare(SolutionDefinition s, ChangePlan plan)
    {
        var sol = Solution(s.Name);
        if (sol != null)
        {
            var pub = Publisher(sol);
            Check(!sol.GetAttributeValue<bool>("ismanaged") && (string)pub["customizationprefix"] == s.Prefix &&
                (s.Publisher == "" || (string)pub["uniquename"] == s.Publisher), "Managed solution or publisher mismatch");
            plan.Add("EXISTS", s.Name);
            return;
        }
        Check(s.Publisher != "", "Solution missing. Declare solution.publisher to create it.");
        var publisher = Find("publisher", ["customizationprefix"], ("uniquename", s.Publisher));
        var id = publisher?.Id ?? Guid.Empty;
        if (publisher == null)
            plan.Add("CREATE", s.Publisher, () => id = service.Create(new Entity("publisher")
            { ["uniquename"] = s.Publisher, ["friendlyname"] = s.Publisher, ["customizationprefix"] = s.Prefix }));
        else Check((string)publisher["customizationprefix"] == s.Prefix, "Publisher prefix mismatch");
        plan.Add("CREATE", s.Name, () => service.Create(new Entity("solution")
        { ["uniquename"] = s.Name, ["friendlyname"] = s.Name, ["version"] = "1.0.0.0", ["publisherid"] = new EntityReference("publisher", id) }));
    }

    public void Publish(IEnumerable<string> tables, IEnumerable<string> choices)
    {
        var xml = new XElement("importexportxml",
            new XElement("entities", tables.Select(n => new XElement("entity", n))),
            new XElement("optionsets", choices.Select(n => new XElement("optionset", n))));
        if (xml.Descendants("entity").Any() || xml.Descendants("optionset").Any())
            service.Execute(new PublishXmlRequest { ParameterXml = xml.ToString() });
    }

    public void Process(string name, bool export)
    {
        var sol = Solution(name) ?? throw new SchemaException($"Unknown solution {name}");
        var prefix = (string)Publisher(sol)["customizationprefix"];
        var members = new QueryExpression("solutioncomponent") { ColumnSet = new ColumnSet("objectid", "componenttype") };
        members.Criteria.AddCondition("solutionid", ConditionOperator.Equal, sol.Id);
        members.Criteria.AddCondition("componenttype", ConditionOperator.In, 1, 9);
        var result = service.RetrieveMultiple(members);
        Check(!result.MoreRecords, "Too many components. Split the solution.");
        var tables = new List<EntityMetadata>();
        var sets = new List<string>();
        foreach (var row in result.Entities)
        {
            var id = (Guid)row["objectid"];
            if (row.GetAttributeValue<OptionSetValue>("componenttype").Value == 1)
                tables.Add(((RetrieveEntityResponse)service.Execute(new RetrieveEntityRequest
                { MetadataId = id, EntityFilters = EntityFilters.Attributes | EntityFilters.Entity, RetrieveAsIfPublished = true })).EntityMetadata);
            else sets.Add(((RetrieveOptionSetResponse)service.Execute(new RetrieveOptionSetRequest
            { MetadataId = id, RetrieveAsIfPublished = true })).OptionSetMetadata.Name);
        }
        if (!export) { Publish(tables.Select(t => t.LogicalName), sets); return; }
        var schema = new SchemaDefinition { Solution = new() { Name = name, Prefix = prefix } };
        bool Owned(string? n) => n?.StartsWith(prefix + "_", StringComparison.OrdinalIgnoreCase) == true;
        string Strip(string n) => n[(prefix.Length + 1)..];
        string Text(Label? l, string fallback) => l?.LocalizedLabels.FirstOrDefault(x => x.LanguageCode == schema.LanguageCode)?.Label ?? fallback;
        foreach (var t in tables.Where(t => Owned(t.SchemaName) && Owned(t.PrimaryNameAttribute) && t.IsIntersect != true))
        {
            var table = new TableDefinition
            {
                Name = Strip(t.SchemaName),
                PrimaryName = Strip(t.PrimaryNameAttribute),
                DisplayName = Text(t.DisplayName, t.SchemaName),
                PluralName = Text(t.DisplayCollectionName, t.SchemaName)
            };
            schema.Tables.Add(table);
            foreach (var a in t.Attributes.Where(a => Owned(a.SchemaName) && a.LogicalName != t.PrimaryNameAttribute && a.AttributeOf == null))
            {
                ColumnDefinition? c = a switch
                {
                    StringAttributeMetadata x => new() { Type = "String", MaxLength = x.MaxLength ?? 200 },
                    MemoAttributeMetadata x => new() { Type = "Memo", MaxLength = x.MaxLength ?? 200 },
                    IntegerAttributeMetadata x => new() { Type = "Integer", MinValue = x.MinValue ?? 0, MaxValue = x.MaxValue ?? 1000000 },
                    DecimalAttributeMetadata x => new() { Type = "Decimal", Precision = x.Precision ?? 2, MinValue = (double)(x.MinValue ?? 0), MaxValue = (double)(x.MaxValue ?? 1000000) },
                    MoneyAttributeMetadata x => new() { Type = "Money", Precision = x.Precision ?? 2, MinValue = x.MinValue ?? 0, MaxValue = x.MaxValue ?? 1000000 },
                    FileAttributeMetadata x => new() { Type = "File", MaxSizeInKB = x.MaxSizeInKB ?? 10240 },
                    BooleanAttributeMetadata => new() { Type = "Boolean" },
                    DateTimeAttributeMetadata x when x.Format == DateTimeFormat.DateOnly => new() { Type = "DateTime" },
                    _ => null
                };
                if (c == null) continue;
                c.Name = Strip(a.SchemaName);
                c.DisplayName = Text(a.DisplayName, c.Name);
                c.Required = a.RequiredLevel?.Value == AttributeRequiredLevel.ApplicationRequired;
                table.Columns.Add(c);
            }
        }
        new SchemaValidator(schema).Validate();
        using var output = new StreamWriter(new FileStream(name + ".export.yaml", FileMode.CreateNew));
        new SerializerBuilder().WithNamingConvention(CamelCaseNamingConvention.Instance).Build().Serialize(output, schema);
        Console.WriteLine($"Partial export: {schema.Tables.Count} tables and scalar fields only. Review {name}.export.yaml");
    }
}
