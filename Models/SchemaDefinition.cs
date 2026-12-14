public class SchemaDefinition
{
    public List<ChoiceDefinition> Choices { get; set; } = new();
    public List<KeyDefinition> Keys { get; set; } = new();
    public List<FormDefinition> Forms { get; set; } = new();
    public List<ViewDefinition> Views { get; set; } = new();
    public List<RoleDefinition> SecurityRoles { get; set; } = new();
    public int Version { get; set; } = 1;
    public int LanguageCode { get; set; } = 1033;
    public SolutionDefinition Solution { get; set; } = new();
    public List<TableDefinition> Tables { get; set; } = new();
    public List<RelationshipDefinition> Relationships { get; set; } = new();
}

public class SolutionDefinition
{
    public string Publisher { get; set; } = "";
    public string Name { get; set; } = "";
    public string Prefix { get; set; } = "";
}

public class TableDefinition
{
    public bool QuickCreate { get; set; } = false;
    public string Name { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string PluralName { get; set; } = "";
    public string PrimaryName { get; set; } = "Name";
    public List<ColumnDefinition> Columns { get; set; } = new();
}

public class ColumnDefinition
{
    public string GlobalChoice { get; set; } = "";
    public bool? Required { get; set; } = null;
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
    public string Child { get; set; } = "";
    public string Lookup { get; set; } = "";
    public string DisplayName { get; set; } = "";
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
}

public class ViewDefinition
{
    public string Name { get; set; } = "";
    public string Table { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string Description { get; set; } = "";
    public string Type { get; set; } = "";
    public List<string> Columns { get; set; } = new();
    public List<ConditionDefinition> Filter { get; set; } = new();
    public List<OrderDefinition> Order { get; set; } = new();
    public List<LinkDefinition> Links { get; set; } = new();
}

public class ConditionDefinition
{
    public string Attribute { get; set; } = "";
    public string Operator { get; set; } = "";
    public string Value { get; set; } = "";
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
