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

    Entity? Solution(string name) => Find("solution", ["publisherid", "ismanaged", "uniquename", "friendlyname"], ("uniquename", name));
    Entity? SolutionById(Guid id) => Find("solution", ["publisherid", "ismanaged", "uniquename", "friendlyname"], ("solutionid", id));
    Entity Publisher(Entity sol) => service.Retrieve("publisher", sol.GetAttributeValue<EntityReference>("publisherid").Id,
        new ColumnSet("customizationprefix", "uniquename", "friendlyname", "customizationoptionvalueprefix"));

    public void Prepare(SolutionDefinition s, ChangePlan plan)
    {
        Entity? sol = null;
        if (!string.IsNullOrWhiteSpace(s.Id))
        {
            Check(Guid.TryParse(s.Id, out var solId), $"Invalid solution.id: {s.Id}");
            sol = SolutionById(solId);
            Check(sol != null, $"Target solution Id '{s.Id}' was not found. Refusing to create a new solution.");
        }
        else
        {
            sol = Solution(s.Name);
        }

        if (sol != null)
        {
            var pub = Publisher(sol);
            var actualPrefix = (string)pub["customizationprefix"];
            var pubUnique = pub.GetAttributeValue<string>("uniquename") ?? "";
            var pubFriendly = pub.GetAttributeValue<string>("friendlyname") ?? "";
            var actualUniqueName = sol.GetAttributeValue<string>("uniquename") ?? s.Name;

            Check(!sol.GetAttributeValue<bool>("ismanaged") &&
                string.Equals(actualPrefix, s.Prefix, StringComparison.OrdinalIgnoreCase) &&
                (s.Publisher == "" ||
                 string.Equals(pubUnique, s.Publisher, StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(pubFriendly, s.Publisher, StringComparison.OrdinalIgnoreCase)),
                $"Managed solution or publisher mismatch (Prefix='{actualPrefix}', Publisher='{pubFriendly}'/'{pubUnique}')");

            if (!string.IsNullOrWhiteSpace(actualUniqueName))
                s.Name = actualUniqueName;

            plan.Add("EXISTS", $"{s.Name} (Id={sol.Id}, Publisher={pubFriendly}, Prefix={actualPrefix})");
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

    public void Publish(
        IEnumerable<string> tables,
        IEnumerable<string> choices,
        IEnumerable<Guid>? appModuleIds = null,
        IEnumerable<Guid>? sitemapIds = null)
    {
        var xml = new XElement("importexportxml",
            new XElement("entities", tables.Select(n => new XElement("entity", n))),
            new XElement("optionsets", choices.Select(n => new XElement("optionset", n))));
        var sitemaps = (sitemapIds ?? []).Select(id => new XElement("sitemap", id.ToString("B"))).ToList();
        var apps = (appModuleIds ?? []).Select(id => new XElement("appmodule", id.ToString("B"))).ToList();
        if (sitemaps.Count > 0) xml.Add(new XElement("sitemaps", sitemaps));
        if (apps.Count > 0) xml.Add(new XElement("appmodules", apps));
        if (xml.Elements().Any(group => group.HasElements))
            service.Execute(new PublishXmlRequest { ParameterXml = xml.ToString() });
    }

    public (Guid SolutionId, string UniqueName, string FriendlyName, bool IsManaged, string PublisherName, string Prefix, int OptionValuePrefix, HashSet<Guid> EntityIds, HashSet<Guid> EntityIncludeAllIds, HashSet<Guid> OptionSetIds, HashSet<Guid> RoleIds, HashSet<Guid> FormIds, HashSet<Guid> ViewIds, HashSet<Guid> EnvironmentVariableDefinitionIds, HashSet<Guid> EnvironmentVariableValueIds, HashSet<Guid> AppModuleIds, HashSet<Guid> SiteMapIds) InspectSolution(SolutionDefinition s)
    {
        Entity? sol = !string.IsNullOrWhiteSpace(s.Id) && Guid.TryParse(s.Id, out var solId)
            ? SolutionById(solId)
            : Solution(s.Name);

        Check(sol != null, $"Target solution '{s.Name}' (Id='{s.Id}') not found.");
        var pub = Publisher(sol!);
        var uniqueName = sol!.GetAttributeValue<string>("uniquename") ?? "";
        var friendlyName = sol.GetAttributeValue<string>("friendlyname") ?? "";
        var isManaged = sol.GetAttributeValue<bool>("ismanaged");
        var pubName = pub.GetAttributeValue<string>("friendlyname") ?? pub.GetAttributeValue<string>("uniquename") ?? "";
        var prefix = pub.GetAttributeValue<string>("customizationprefix") ?? "";
        var optPrefix = pub.GetAttributeValue<int>("customizationoptionvalueprefix");

        var members = new QueryExpression("solutioncomponent") { ColumnSet = new ColumnSet("objectid", "componenttype", "rootcomponentbehavior") };
        members.Criteria.AddCondition("solutionid", ConditionOperator.Equal, sol.Id);
        members.Criteria.AddCondition("componenttype", ConditionOperator.In, 1, 9, 20, 26, 60, EnvironmentVariableService.ComponentTypeDefinition, EnvironmentVariableService.ComponentTypeValue,
            ModelDrivenAppService.ComponentTypeSiteMap, ModelDrivenAppService.ComponentTypeAppModule);
        var result = service.RetrieveMultiple(members);

        var entityIds = new HashSet<Guid>();
        var entityIncludeAllIds = new HashSet<Guid>();
        var optionSetIds = new HashSet<Guid>();
        var roleIds = new HashSet<Guid>();
        var formIds = new HashSet<Guid>();
        var viewIds = new HashSet<Guid>();
        var envVarDefIds = new HashSet<Guid>();
        var envVarValIds = new HashSet<Guid>();
        var appModuleIds = new HashSet<Guid>();
        var siteMapIds = new HashSet<Guid>();
        foreach (var row in result.Entities)
        {
            var objId = (Guid)row["objectid"];
            var compType = row.GetAttributeValue<OptionSetValue>("componenttype").Value;
            if (compType == 1)
            {
                entityIds.Add(objId);
                var behavior = row.GetAttributeValue<OptionSetValue>("rootcomponentbehavior")?.Value ?? 0;
                if (behavior == 0) entityIncludeAllIds.Add(objId);
            }
            else if (compType == 9) optionSetIds.Add(objId);
            else if (compType == 20) roleIds.Add(objId);
            else if (compType == 26) viewIds.Add(objId);
            else if (compType == 60) formIds.Add(objId);
            else if (compType == EnvironmentVariableService.ComponentTypeDefinition) envVarDefIds.Add(objId);
            else if (compType == EnvironmentVariableService.ComponentTypeValue) envVarValIds.Add(objId);
            else if (compType == ModelDrivenAppService.ComponentTypeAppModule) appModuleIds.Add(objId);
            else if (compType == ModelDrivenAppService.ComponentTypeSiteMap) siteMapIds.Add(objId);
        }

        return (sol.Id, uniqueName, friendlyName, isManaged, pubName, prefix, optPrefix, entityIds, entityIncludeAllIds, optionSetIds, roleIds, formIds, viewIds, envVarDefIds, envVarValIds, appModuleIds, siteMapIds);
    }

    public void Process(string name, bool export)
    {
        var sol = Solution(name) ?? throw new SchemaException($"Unknown solution {name}");
        var prefix = (string)Publisher(sol)["customizationprefix"];
        var members = new QueryExpression("solutioncomponent") { ColumnSet = new ColumnSet("objectid", "componenttype") };
        members.Criteria.AddCondition("solutionid", ConditionOperator.Equal, sol.Id);
        object[] componentTypes = export
            ? [1, 9]
            : [1, 9, ModelDrivenAppService.ComponentTypeSiteMap, ModelDrivenAppService.ComponentTypeAppModule];
        members.Criteria.AddCondition("componenttype", ConditionOperator.In, componentTypes);
        var result = service.RetrieveMultiple(members);
        Check(!result.MoreRecords, "Too many components. Split the solution.");
        var tables = new List<EntityMetadata>();
        var sets = new List<string>();
        var appModuleIds = new List<Guid>();
        var sitemapIds = new List<Guid>();
        foreach (var row in result.Entities)
        {
            var id = (Guid)row["objectid"];
            var type = row.GetAttributeValue<OptionSetValue>("componenttype").Value;
            if (type == ModelDrivenAppService.ComponentTypeAppModule) appModuleIds.Add(id);
            else if (type == ModelDrivenAppService.ComponentTypeSiteMap) sitemapIds.Add(id);
            else if (type == 1)
                tables.Add(((RetrieveEntityResponse)service.Execute(new RetrieveEntityRequest
                { MetadataId = id, EntityFilters = EntityFilters.Attributes | EntityFilters.Entity, RetrieveAsIfPublished = true })).EntityMetadata);
            else sets.Add(((RetrieveOptionSetResponse)service.Execute(new RetrieveOptionSetRequest
            { MetadataId = id, RetrieveAsIfPublished = true })).OptionSetMetadata.Name);
        }
        if (!export) { Publish(tables.Select(t => t.LogicalName), sets, appModuleIds, sitemapIds); return; }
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
