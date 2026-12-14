using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Metadata;

public static class MetadataFactory
{
    public static AttributeMetadata Create(
        ColumnDefinition column,
        string prefix,
        int languageCode,
        IReadOnlyDictionary<string, OptionSetMetadata>? globalChoices = null)
    {
        AttributeMetadata metadata = column.Type.ToLowerInvariant() switch
        {
            "choice" => BuildPicklist(column, prefix, languageCode, globalChoices),
            "multiselectchoice" => new MultiSelectPicklistAttributeMetadata
            {
                OptionSet = BuildOptionSet(column, prefix, languageCode)
            },
            "string" => new StringAttributeMetadata
            {
                MaxLength = column.MaxLength
            },
            "email" => new StringAttributeMetadata
            {
                MaxLength = column.MaxLength,
                FormatName = StringFormatName.Email
            },
            "autonumber" => new StringAttributeMetadata
            {
                MaxLength = column.MaxLength,
                AutoNumberFormat = column.AutoNumberFormat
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
            "datetime" => BuildDateTime(column),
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

        return metadata;
    }

    private static DateTimeAttributeMetadata BuildDateTime(ColumnDefinition column)
    {
        var formatKey = string.IsNullOrWhiteSpace(column.Format)
            ? "dateonly"
            : column.Format.Trim().ToLowerInvariant();

        return formatKey switch
        {
            "dateonly" => new DateTimeAttributeMetadata
            {
                Format = DateTimeFormat.DateOnly,
                DateTimeBehavior = DateTimeBehavior.DateOnly
            },
            "dateandtime" => new DateTimeAttributeMetadata
            {
                Format = DateTimeFormat.DateAndTime,
                DateTimeBehavior = DateTimeBehavior.UserLocal
            },
            "timezoneindependent" => new DateTimeAttributeMetadata
            {
                Format = DateTimeFormat.DateAndTime,
                DateTimeBehavior = DateTimeBehavior.TimeZoneIndependent
            },
            _ => throw new NotSupportedException(
                $"Unsupported DateTime format '{column.Format}' on column '{column.Name}'.")
        };
    }

    private static PicklistAttributeMetadata BuildPicklist(
        ColumnDefinition column,
        string prefix,
        int languageCode,
        IReadOnlyDictionary<string, OptionSetMetadata>? globalChoices)
    {
        var optionSet = BuildOptionSet(column, prefix, languageCode);
        var picklist = new PicklistAttributeMetadata { OptionSet = optionSet };

        if (!string.IsNullOrWhiteSpace(column.DefaultOption) &&
            optionSet.IsGlobal == true &&
            globalChoices != null &&
            globalChoices.TryGetValue(optionSet.Name, out var existingGlobal))
        {
            var match = existingGlobal.Options.FirstOrDefault(o =>
                o.Label?.LocalizedLabels.Any(l =>
                    l.LanguageCode == languageCode &&
                    string.Equals(l.Label, column.DefaultOption, StringComparison.OrdinalIgnoreCase)) == true ||
                string.Equals(o.Label?.UserLocalizedLabel?.Label, column.DefaultOption, StringComparison.OrdinalIgnoreCase));

            if (match?.Value is int defaultValue)
                picklist.DefaultFormValue = defaultValue;
        }

        return picklist;
    }

    private static OptionSetMetadata BuildOptionSet(
        ColumnDefinition column,
        string prefix,
        int languageCode)
    {
        if (!string.IsNullOrWhiteSpace(column.GlobalChoice))
        {
            return new OptionSetMetadata
            {
                IsGlobal = true,
                Name = $"{prefix}_{column.GlobalChoice}".ToLowerInvariant()
            };
        }

        var local = new OptionSetMetadata
        {
            IsGlobal = false,
            OptionSetType = OptionSetType.Picklist
        };

        foreach (var o in column.Options)
        {
            var label = new Label(o.Label, languageCode);
            foreach (var pair in o.Labels)
                label.LocalizedLabels.Add(new LocalizedLabel(pair.Value, pair.Key));
            local.Options.Add(new OptionMetadata(label, o.Value));
        }

        return local;
    }
}
