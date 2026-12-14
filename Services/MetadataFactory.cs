using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Metadata;

public static class MetadataFactory
{
    public static AttributeMetadata Create(
        ColumnDefinition column,
        string prefix,
        int languageCode)
    {
        AttributeMetadata metadata = column.Type.ToLowerInvariant() switch
        {
            "choice" => new PicklistAttributeMetadata { OptionSet = Global() },
            "multiselectchoice" => new MultiSelectPicklistAttributeMetadata { OptionSet = Global() },
            "string" => new StringAttributeMetadata
            {
                MaxLength = column.MaxLength
            },
            "memo" => new MemoAttributeMetadata
            {
                MaxLength = column.MaxLength
            },
            "integer" => new IntegerAttributeMetadata
            {
                MinValue = (int)column.MinValue,
                MaxValue = (int)column.MaxValue
            },
            "decimal" => new DecimalAttributeMetadata
            {
                MinValue = (decimal)column.MinValue,
                MaxValue = (decimal)column.MaxValue,
                Precision = column.Precision
            },
            "money" => new MoneyAttributeMetadata
            {
                MinValue = column.MinValue,
                MaxValue = column.MaxValue,
                Precision = column.Precision
            },
            "datetime" => new DateTimeAttributeMetadata
            {
                Format = DateTimeFormat.DateOnly,
                DateTimeBehavior = DateTimeBehavior.DateOnly
            },
            "boolean" => new BooleanAttributeMetadata
            {
                DefaultValue = false,
                OptionSet = new BooleanOptionSetMetadata(
                    new OptionMetadata(new Label("Yes", languageCode), 1),
                    new OptionMetadata(new Label("No", languageCode), 0)
                )
            },
            "file" => new FileAttributeMetadata
            {
                MaxSizeInKB = column.MaxSizeInKB
            },
            _ => throw new NotSupportedException(
                $"Unsupported column type: {column.Type}")
        };

        metadata.SchemaName = $"{prefix}_{column.Name}";
        metadata.DisplayName = new Label(
            string.IsNullOrWhiteSpace(column.DisplayName)
                ? column.Name
                : column.DisplayName,
            languageCode
        );

        if (column.Required is bool required)
            metadata.RequiredLevel = new AttributeRequiredLevelManagedProperty(
                required ? AttributeRequiredLevel.ApplicationRequired : AttributeRequiredLevel.None);

        OptionSetMetadata Global() => new()
        {
            IsGlobal = true, Name = $"{prefix}_{column.GlobalChoice}".ToLowerInvariant()
        };

        return metadata;
    }
}
