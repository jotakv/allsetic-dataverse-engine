public class SchemaDefinition
{
    public int Version { get; set; } = 1;
    public int LanguageCode { get; set; } = 1033;
    public SolutionDefinition Solution { get; set; } = new();
    public List<TableDefinition> Tables { get; set; } = new();
    public List<RelationshipDefinition> Relationships { get; set; } = new();
}

public class SolutionDefinition
{
    public string Name { get; set; } = "";
    public string Prefix { get; set; } = "";
}

public class TableDefinition
{
    public string Name { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string PluralName { get; set; } = "";
    public string PrimaryName { get; set; } = "Name";
    public List<ColumnDefinition> Columns { get; set; } = new();
}

public class ColumnDefinition
{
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
    public string Name { get; set; } = "";
    public string Type { get; set; } = "";
    public string Parent { get; set; } = "";
    public string Child { get; set; } = "";
    public string Lookup { get; set; } = "";
    public string DisplayName { get; set; } = "";
}
