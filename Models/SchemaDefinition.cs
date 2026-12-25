public class SchemaDefinition
{
    public List<string> Imports { get; set; } = new();
    public List<ChoiceDefinition> Choices { get; set; } = new();
    public List<KeyDefinition> Keys { get; set; } = new();
    public List<FormDefinition> Forms { get; set; } = new();
    public List<ViewDefinition> Views { get; set; } = new();
    public List<RoleDefinition> SecurityRoles { get; set; } = new();
    public List<EnvironmentVariableDefinition> EnvironmentVariables { get; set; } = new();
    public List<ModelDrivenAppDefinition> ModelDrivenApps { get; set; } = new();
    public int Version { get; set; } = 1;
    public int LanguageCode { get; set; } = 1033;
    public SolutionDefinition Solution { get; set; } = new();
    public List<TableDefinition> Tables { get; set; } = new();
    public List<RelationshipDefinition> Relationships { get; set; } = new();
}

public class SolutionDefinition
{
    public string Id { get; set; } = "";
    public string Publisher { get; set; } = "";
    public string Name { get; set; } = "";
    public string Prefix { get; set; } = "";
}

public class TableDefinition
{
    public bool QuickCreate { get; set; } = false;
    public string Ownership { get; set; } = "UserOwned";
    public string Name { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string PluralName { get; set; } = "";
    public string PrimaryName { get; set; } = "Name";
    public string PrimaryNameDisplayName { get; set; } = "";
    public int PrimaryNameMaxLength { get; set; } = 200;
    public bool PrimaryNameRequired { get; set; } = true;
    public List<ColumnDefinition> Columns { get; set; } = new();
}

public class ColumnDefinition
{
    public string GlobalChoice { get; set; } = "";
    public List<OptionDefinition> Options { get; set; } = new();
    public string DefaultOption { get; set; } = "";
    public bool? Required { get; set; } = null;
    public string Format { get; set; } = "";
    public string AutoNumberFormat { get; set; } = "";
    public string Name { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string Type { get; set; } = "";
    public int MaxLength { get; set; } = 200;
    public double MinValue { get; set; } = 0;
    public double MaxValue { get; set; } = 1000000;
    public int Precision { get; set; } = 2;
    public int MaxSizeInKB { get; set; } = 10240;
}

public class RelationshipDefinition
{
    public string Table1 { get; set; } = "";
    public string Table2 { get; set; } = "";
    public string IntersectEntity { get; set; } = "";
    public string Navigation1 { get; set; } = "";
    public string Navigation2 { get; set; } = "";
    public string Name { get; set; } = "";
    public string Type { get; set; } = "";
    public string Parent { get; set; } = "";
    public bool ParentIsStandard { get; set; } = false;
    public string Child { get; set; } = "";
    public string Lookup { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public bool? Required { get; set; } = null;
    public string DeleteBehavior { get; set; } = "";
}

public class ChoiceDefinition
{
    public string Name { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string Description { get; set; } = "";
    public bool Global { get; set; } = true;
    public List<OptionDefinition> Options { get; set; } = new();
}

public class OptionDefinition
{
    public string Label { get; set; } = "";
    public int? Value { get; set; } = null;
    public Dictionary<int, string> Labels { get; set; } = new();
}

public class KeyDefinition
{
    public string Name { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string Table { get; set; } = "";
    public List<string> Columns { get; set; } = new();
}

public class FormDefinition
{
    public string Name { get; set; } = "";
    public string Table { get; set; } = "";
    public string Type { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public List<TabDefinition> Tabs { get; set; } = new();
}

public class TabDefinition
{
    public string Name { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public bool Visible { get; set; } = true;
    public List<SectionDefinition> Sections { get; set; } = new();
}

public class SectionDefinition
{
    public string Name { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public bool Visible { get; set; } = true;
    public int Columns { get; set; } = 1;
    public List<string> Fields { get; set; } = new();
    public Dictionary<string, string> Labels { get; set; } = new();
    public List<string> Hidden { get; set; } = new();
    public List<string> Required { get; set; } = new();
    public List<string> ReadOnly { get; set; } = new();
    public List<SubgridDefinition> Subgrids { get; set; } = new();
}

public class SubgridDefinition
{
    public string Name { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string TargetTable { get; set; } = "";
    public string Relationship { get; set; } = "";
    public string View { get; set; } = "";
    public int Rows { get; set; } = 4;
}

public class ViewDefinition
{
    public string Name { get; set; } = "";
    public string Table { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string Description { get; set; } = "";
    public string Type { get; set; } = "";
    public bool Distinct { get; set; } = false;
    public string FilterType { get; set; } = "and";
    public List<string> Columns { get; set; } = new();
    public List<ConditionDefinition> Filter { get; set; } = new();
    public List<FilterGroupDefinition> FilterGroups { get; set; } = new();
    public List<OrderDefinition> Order { get; set; } = new();
    public List<LinkDefinition> Links { get; set; } = new();
}

public class FilterGroupDefinition
{
    public string Type { get; set; } = "and";
    public List<ConditionDefinition> Conditions { get; set; } = new();
}

public class ConditionDefinition
{
    public string EntityName { get; set; } = "";
    public string Attribute { get; set; } = "";
    public string Operator { get; set; } = "";
    public string Value { get; set; } = "";
    public List<string> Values { get; set; } = new();
    public string ChoiceOption { get; set; } = "";
    public List<string> ChoiceOptions { get; set; } = new();
}

public class OrderDefinition
{
    public string Attribute { get; set; } = "";
    public string Direction { get; set; } = "";
}

public class LinkDefinition
{
    public string Table { get; set; } = "";
    public string From { get; set; } = "";
    public string To { get; set; } = "";
    public string Alias { get; set; } = "";
    public string LinkType { get; set; } = "outer";
    public List<string> Columns { get; set; } = new();
    public List<ConditionDefinition> Filter { get; set; } = new();
}

public class RoleDefinition
{
    public string Name { get; set; } = "";
    public Guid? BusinessUnit { get; set; } = null;
    public Guid? ExistingId { get; set; } = null;
    public List<GrantDefinition> Privileges { get; set; } = new();
}

public class GrantDefinition
{
    public string Table { get; set; } = "";
    public string Create { get; set; } = "";
    public string Read { get; set; } = "";
    public string Write { get; set; } = "";
    public string Delete { get; set; } = "";
    public string Append { get; set; } = "";
    public string AppendTo { get; set; } = "";
    public string Assign { get; set; } = "";
    public string Share { get; set; } = "";
}

public class ModelDrivenAppDefinition
{
    public string UniqueName { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string Description { get; set; } = "";
    public int ClientType { get; set; } = 4;
    public string SitemapUniqueName { get; set; } = "";
    public string SitemapDisplayName { get; set; } = "";
    public string SitemapXmlPath { get; set; } = "";
    public string SitemapXml { get; set; } = "";
    public List<ModelDrivenAppEntityDefinition> Entities { get; set; } = new();
    public List<string> SecurityRoles { get; set; } = new();
}

public class ModelDrivenAppEntityDefinition
{
    public string LogicalName { get; set; } = "";
    public bool Standard { get; set; } = false;
    public List<string> Forms { get; set; } = new();
    public List<string> Views { get; set; } = new();
}

public class EnvironmentVariableDefinition
{
    public string Name { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string Description { get; set; } = "";
    public string Type { get; set; } = "";
    public string? DefaultValue { get; set; } = null;
    public string? CurrentValue { get; set; } = null;
    public bool IsRequired { get; set; } = false;
    public string Hint { get; set; } = "";
    public string ValueSchema { get; set; } = "";
    public string SecretStore { get; set; } = "";
    public string ApiId { get; set; } = "";
    public string ParameterKey { get; set; } = "";
    public bool IncludeValueInSolution { get; set; } = false;
}
