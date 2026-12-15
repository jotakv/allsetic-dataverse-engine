using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using static SchemaValidator;

public sealed class EnvironmentVariableService(IOrganizationService service)
{
    public const int ComponentTypeDefinition = 380;
    public const int ComponentTypeValue = 381;

    public const int TypeString = 100000000;
    public const int TypeNumber = 100000001;
    public const int TypeBoolean = 100000002;
    public const int TypeJson = 100000003;
    public const int TypeDataSource = 100000004;
    public const int TypeSecret = 100000005;

    public const int SecretStoreAzureKeyVault = 0;
    public const int SecretStoreMicrosoftDataverse = 1;

    private static readonly Regex KeyVaultSecretPathRegex = new(
        @"^/subscriptions/[^/\s]+/resourceGroups/[^/\s]+/providers/Microsoft\.KeyVault/vaults/[^/\s]+/secrets/[^/\s]+(?:/[^/\s]+)?$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly NumberStyles StrictDecimalStyles =
        NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint;

    public static string SchemaName(string prefix, string name) => $"{prefix}_{name}";

    public static int ParseType(string type) => type.Trim().ToLowerInvariant() switch
    {
        "string" => TypeString,
        "number" => TypeNumber,
        "boolean" => TypeBoolean,
        "json" => TypeJson,
        "datasource" => TypeDataSource,
        "secret" => TypeSecret,
        _ => throw new SchemaException($"Unsupported environment variable type: {type}")
    };

    public static string FormatType(int? value) => value switch
    {
        TypeString => "String",
        TypeNumber => "Number",
        TypeBoolean => "Boolean",
        TypeJson => "Json",
        TypeDataSource => "DataSource",
        TypeSecret => "Secret",
        _ => value?.ToString(CultureInfo.InvariantCulture) ?? "Unknown"
    };

    public static int ParseSecretStore(string secretStore) => secretStore.Trim().ToLowerInvariant() switch
    {
        "azurekeyvault" => SecretStoreAzureKeyVault,
        "microsoftdataverse" => SecretStoreMicrosoftDataverse,
        _ => throw new SchemaException($"Unsupported secretStore: {secretStore}")
    };

    public static string FormatSecretStore(int? value) => value switch
    {
        SecretStoreAzureKeyVault => "AzureKeyVault",
        SecretStoreMicrosoftDataverse => "MicrosoftDataverse",
        _ => value?.ToString(CultureInfo.InvariantCulture) ?? "None"
    };

    public static string MaskForLog(int type, string? value)
    {
        if (value == null) return "(null)";
        return type == TypeSecret ? "***" : value;
    }

    public static string NormalizeValue(
        int type,
        string value,
        string context,
        int? secretStore = null,
        bool allowPlainDataverseSecret = false)
    {
        switch (type)
        {
            case TypeString:
                return value;

            case TypeNumber:
            {
                var trimmed = value.Trim();
                Check(decimal.TryParse(trimmed, StrictDecimalStyles, CultureInfo.InvariantCulture, out _),
                    $"Invalid Number value for environment variable {context}");
                return trimmed;
            }

            case TypeBoolean:
                return TryNormalizeBoolean(value, out var normalizedBool)
                    ? normalizedBool
                    : throw new SchemaException($"Invalid Boolean value for environment variable {context} (use yes/no or true/false)");

            case TypeJson:
                Check(IsValidJson(value), $"Invalid JSON value for environment variable {context}");
                return value;

            case TypeDataSource:
                Check(!string.IsNullOrWhiteSpace(value), $"Invalid DataSource value for environment variable {context}");
                return value.Trim();

            case TypeSecret:
                Check(secretStore.HasValue, $"Missing secretStore for Secret environment variable {context}");
                if (secretStore == SecretStoreAzureKeyVault)
                {
                    var trimmed = value.Trim();
                    Check(KeyVaultSecretPathRegex.IsMatch(trimmed),
                        $"Secret environment variable {context} with AzureKeyVault must use a valid Key Vault secret resource path (/subscriptions/.../resourceGroups/.../providers/Microsoft.KeyVault/vaults/.../secrets/...)");
                    return trimmed;
                }

                Check(allowPlainDataverseSecret,
                    $"Secret environment variable {context} with MicrosoftDataverse cannot store plaintext values in YAML. Provide it via local environment configuration overrides.");
                Check(!string.IsNullOrWhiteSpace(value),
                    $"Secret environment variable {context} override cannot be empty");
                return value;

            default:
                throw new SchemaException($"Unsupported environment variable type for {context}");
        }
    }

    public static void ValidateDefinition(EnvironmentVariableDefinition ev)
    {
        var type = ParseType(ev.Type);
        int? secretStore = null;

        if (type == TypeSecret)
        {
            Check(!string.IsNullOrWhiteSpace(ev.SecretStore),
                $"Secret environment variable '{ev.Name}' requires secretStore (AzureKeyVault or MicrosoftDataverse)");
            secretStore = ParseSecretStore(ev.SecretStore);
        }
        else
        {
            Check(string.IsNullOrWhiteSpace(ev.SecretStore),
                $"secretStore is only allowed for Secret environment variables: {ev.Name}");
        }

        if (type == TypeDataSource)
        {
            Check(!string.IsNullOrWhiteSpace(ev.ApiId),
                $"DataSource environment variable '{ev.Name}' requires apiId");
            Check(!string.IsNullOrWhiteSpace(ev.ParameterKey),
                $"DataSource environment variable '{ev.Name}' requires parameterKey");
        }
        else
        {
            Check(string.IsNullOrWhiteSpace(ev.ApiId) && string.IsNullOrWhiteSpace(ev.ParameterKey),
                $"apiId and parameterKey are only allowed for DataSource environment variables: {ev.Name}");
        }

        if (!string.IsNullOrWhiteSpace(ev.ValueSchema))
        {
            Check(IsValidJson(ev.ValueSchema),
                $"Invalid JSON in valueSchema for environment variable {ev.Name}");
        }

        if (ev.DefaultValue != null)
            NormalizeValue(type, ev.DefaultValue, $"{ev.Name}.defaultValue", secretStore, allowPlainDataverseSecret: false);

        if (ev.CurrentValue != null)
            NormalizeValue(type, ev.CurrentValue, $"{ev.Name}.currentValue", secretStore, allowPlainDataverseSecret: false);
    }

    public static bool ValuesEquivalent(int type, string? actual, string? desired)
    {
        if (actual == null && desired == null) return true;
        if (actual == null || desired == null) return false;

        return type switch
        {
            TypeBoolean => TryNormalizeBoolean(actual, out var aBool) &&
                           TryNormalizeBoolean(desired, out var dBool) &&
                           aBool == dBool,
            TypeNumber => NumbersEquivalent(actual, desired),
            TypeJson => JsonEquivalent(actual, desired),
            _ => string.Equals(actual, desired, StringComparison.Ordinal)
        };
    }

    public static bool JsonEquivalent(string? actual, string? desired)
    {
        if (string.IsNullOrWhiteSpace(actual) && string.IsNullOrWhiteSpace(desired)) return true;
        if (string.IsNullOrWhiteSpace(actual) || string.IsNullOrWhiteSpace(desired)) return false;
        try
        {
            using var docA = JsonDocument.Parse(actual);
            using var docB = JsonDocument.Parse(desired);
            return JsonElementsEqual(docA.RootElement, docB.RootElement);
        }
        catch (JsonException)
        {
            return false;
        }
    }

    public void Prepare(
        SchemaDefinition schema,
        ChangePlan plan,
        IReadOnlyDictionary<string, string>? valueOverrides = null)
    {
        if (schema.EnvironmentVariables.Count == 0) return;

        var db = new SolutionService(service);
        var solution = schema.Solution;
        var overrides = NormalizeOverrides(valueOverrides);

        foreach (var ev in schema.EnvironmentVariables)
        {
            var schemaName = SchemaName(solution.Prefix, ev.Name);
            var displayName = ComponentXml.Title(ev.DisplayName, ev.Name);
            var desiredType = ParseType(ev.Type);
            int? desiredSecretStore = desiredType == TypeSecret ? ParseSecretStore(ev.SecretStore) : null;
            var desiredDefault = ev.DefaultValue == null
                ? null
                : NormalizeValue(desiredType, ev.DefaultValue, $"{ev.Name}.defaultValue", desiredSecretStore, allowPlainDataverseSecret: false);

            var (rawCurrent, fromOverride) = ResolveEffectiveCurrentValue(ev, schemaName, overrides);
            var desiredCurrent = rawCurrent == null
                ? null
                : NormalizeValue(
                    desiredType,
                    rawCurrent,
                    $"{ev.Name}.currentValue",
                    desiredSecretStore,
                    allowPlainDataverseSecret: fromOverride && desiredSecretStore == SecretStoreMicrosoftDataverse);

            var oldDef = db.Find(
                "environmentvariabledefinition",
                ["schemaname", "displayname", "description", "type", "defaultvalue", "isrequired", "hint", "valueschema", "secretstore", "apiid", "parameterkey", "ismanaged"],
                ("schemaname", schemaName));

            var scopeNote = ev.IncludeValueInSolution ? "in-solution" : "env-only";

            if (oldDef == null)
            {
                var evDef = ev;
                Guid createdDefId = Guid.Empty;
                plan.Add("CREATE", $"envvar {schemaName} ({FormatType(desiredType)})", () =>
                {
                    var entity = new Entity("environmentvariabledefinition")
                    {
                        ["schemaname"] = schemaName,
                        ["displayname"] = displayName,
                        ["type"] = new OptionSetValue(desiredType),
                        ["isrequired"] = evDef.IsRequired
                    };
                    if (!string.IsNullOrEmpty(evDef.Description)) entity["description"] = evDef.Description;
                    if (desiredDefault != null) entity["defaultvalue"] = desiredDefault;
                    if (!string.IsNullOrEmpty(evDef.Hint)) entity["hint"] = evDef.Hint;
                    if (!string.IsNullOrEmpty(evDef.ValueSchema)) entity["valueschema"] = evDef.ValueSchema;
                    if (desiredSecretStore.HasValue) entity["secretstore"] = new OptionSetValue(desiredSecretStore.Value);
                    if (!string.IsNullOrEmpty(evDef.ApiId)) entity["apiid"] = evDef.ApiId;
                    if (!string.IsNullOrEmpty(evDef.ParameterKey)) entity["parameterkey"] = evDef.ParameterKey;

                    createdDefId = db.Create(entity, solution.Name);
                });

                if (desiredCurrent != null)
                {
                    var includeInSolution = evDef.IncludeValueInSolution;
                    var valueToCreate = desiredCurrent;
                    plan.Add("CREATE", $"envvar-value {schemaName} ({scopeNote})", () =>
                        CreateValue(createdDefId, valueToCreate, includeInSolution, solution.Name, db));
                }
                continue;
            }

            var oldType = oldDef.GetAttributeValue<OptionSetValue>("type")?.Value;
            if (oldType != desiredType)
            {
                plan.Add("CONFLICT", $"envvar {schemaName} (type mismatch: existing={FormatType(oldType)}, desired={FormatType(desiredType)})");
                continue;
            }

            if (desiredType == TypeSecret)
            {
                var oldSecretStore = oldDef.GetAttributeValue<OptionSetValue>("secretstore")?.Value;
                if (oldSecretStore != desiredSecretStore)
                {
                    plan.Add("CONFLICT", $"envvar {schemaName} (secretStore mismatch: existing={FormatSecretStore(oldSecretStore)}, desired={FormatSecretStore(desiredSecretStore)})");
                    continue;
                }
            }

            var changedFields = new List<string>();
            var patch = new Entity("environmentvariabledefinition", oldDef.Id);

            if (!string.Equals(oldDef.GetAttributeValue<string>("displayname") ?? "", displayName, StringComparison.Ordinal))
            {
                changedFields.Add("displayname");
                patch["displayname"] = displayName;
            }

            if (ev.Description != "" &&
                !string.Equals(oldDef.GetAttributeValue<string>("description") ?? "", ev.Description, StringComparison.Ordinal))
            {
                changedFields.Add("description");
                patch["description"] = ev.Description;
            }

            if (oldDef.GetAttributeValue<bool>("isrequired") != ev.IsRequired)
            {
                changedFields.Add("isrequired");
                patch["isrequired"] = ev.IsRequired;
            }

            if (desiredDefault != null &&
                !ValuesEquivalent(desiredType, oldDef.GetAttributeValue<string>("defaultvalue"), desiredDefault))
            {
                changedFields.Add("defaultvalue");
                patch["defaultvalue"] = desiredDefault;
            }

            if (ev.Hint != "" &&
                !string.Equals(oldDef.GetAttributeValue<string>("hint") ?? "", ev.Hint, StringComparison.Ordinal))
            {
                changedFields.Add("hint");
                patch["hint"] = ev.Hint;
            }

            if (ev.ValueSchema != "" &&
                !JsonEquivalent(oldDef.GetAttributeValue<string>("valueschema"), ev.ValueSchema))
            {
                changedFields.Add("valueschema");
                patch["valueschema"] = ev.ValueSchema;
            }

            if (desiredType == TypeDataSource)
            {
                if (!string.Equals(oldDef.GetAttributeValue<string>("apiid") ?? "", ev.ApiId, StringComparison.Ordinal))
                {
                    changedFields.Add("apiid");
                    patch["apiid"] = ev.ApiId;
                }

                if (!string.Equals(oldDef.GetAttributeValue<string>("parameterkey") ?? "", ev.ParameterKey, StringComparison.Ordinal))
                {
                    changedFields.Add("parameterkey");
                    patch["parameterkey"] = ev.ParameterKey;
                }
            }

            if (changedFields.Count == 0)
            {
                plan.Add("NO CHANGE", $"envvar {schemaName}");
            }
            else if (oldDef.GetAttributeValue<bool>("ismanaged"))
            {
                plan.Add("CONFLICT", $"envvar {schemaName} (managed: {string.Join(",", changedFields)})");
            }
            else
            {
                var target = patch;
                plan.Add("UPDATE", $"envvar {schemaName} ({string.Join(",", changedFields)})", () =>
                {
                    var request = new UpdateRequest { Target = target };
                    request["SolutionUniqueName"] = solution.Name;
                    service.Execute(request);
                });
            }

            if (desiredCurrent == null) continue;

            var oldVal = db.Find(
                "environmentvariablevalue",
                ["value", "schemaname", "ismanaged"],
                ("environmentvariabledefinitionid", oldDef.Id));

            if (oldVal == null)
            {
                var defId = oldDef.Id;
                var includeInSolution = ev.IncludeValueInSolution;
                var valueToCreate = desiredCurrent;
                plan.Add("CREATE", $"envvar-value {schemaName} ({scopeNote})", () =>
                    CreateValue(defId, valueToCreate, includeInSolution, solution.Name, db));
            }
            else if (ValuesEquivalent(desiredType, oldVal.GetAttributeValue<string>("value"), desiredCurrent))
            {
                plan.Add("NO CHANGE", $"envvar-value {schemaName}");
            }
            else if (oldVal.GetAttributeValue<bool>("ismanaged"))
            {
                plan.Add("CONFLICT", $"envvar-value {schemaName} (managed)");
            }
            else
            {
                var valId = oldVal.Id;
                var includeInSolution = ev.IncludeValueInSolution;
                var valueToUpdate = desiredCurrent;
                plan.Add("UPDATE", $"envvar-value {schemaName} ({scopeNote})", () =>
                    UpdateValue(valId, valueToUpdate, includeInSolution, solution.Name));
            }
        }
    }

    public void Verify(
        SchemaDefinition schema,
        HashSet<Guid> definitionIdsInSolution,
        HashSet<Guid> valueIdsInSolution,
        TextWriter output)
    {
        if (schema.EnvironmentVariables.Count == 0) return;

        var db = new SolutionService(service);
        var prefix = schema.Solution.Prefix;
        output.WriteLine($"=== ENVIRONMENT VARIABLES ({schema.EnvironmentVariables.Count}) ===");

        foreach (var ev in schema.EnvironmentVariables)
        {
            var schemaName = SchemaName(prefix, ev.Name);
            var def = db.Find(
                "environmentvariabledefinition",
                ["schemaname", "displayname", "type", "defaultvalue", "isrequired", "secretstore", "ismanaged"],
                ("schemaname", schemaName));

            if (def == null)
            {
                output.WriteLine($"ENVVAR {schemaName} | MISSING");
                continue;
            }

            var type = def.GetAttributeValue<OptionSetValue>("type")?.Value ?? 0;
            var isRequired = def.GetAttributeValue<bool>("isrequired");
            var defValue = MaskForLog(type, def.GetAttributeValue<string>("defaultvalue"));
            var inSolution = definitionIdsInSolution.Contains(def.Id);

            var val = db.Find(
                "environmentvariablevalue",
                ["value", "ismanaged"],
                ("environmentvariabledefinitionid", def.Id));

            var valSummary = val == null
                ? "CurrentValue=(none)"
                : $"ValueId={val.Id} | CurrentValue={MaskForLog(type, val.GetAttributeValue<string>("value"))} | ValueInSolution={valueIdsInSolution.Contains(val.Id)}";

            output.WriteLine(
                $"ENVVAR {schemaName} | Id={def.Id} | Type={FormatType(type)} | IsRequired={isRequired} | Default={defValue} | InSolution={inSolution} | {valSummary}");
        }
    }

    private void CreateValue(Guid definitionId, string value, bool includeInSolution, string solutionName, SolutionService db)
    {
        var entity = new Entity("environmentvariablevalue")
        {
            ["environmentvariabledefinitionid"] = new EntityReference("environmentvariabledefinition", definitionId),
            ["schemaname"] = Guid.NewGuid().ToString("D"),
            ["value"] = value
        };

        if (includeInSolution)
            db.Create(entity, solutionName);
        else
            service.Create(entity);
    }

    private void UpdateValue(Guid valueId, string value, bool includeInSolution, string solutionName)
    {
        var target = new Entity("environmentvariablevalue", valueId)
        {
            ["value"] = value
        };

        if (includeInSolution)
        {
            var request = new UpdateRequest { Target = target };
            request["SolutionUniqueName"] = solutionName;
            service.Execute(request);
        }
        else
        {
            service.Update(target);
        }
    }

    private static Dictionary<string, string> NormalizeOverrides(IReadOnlyDictionary<string, string>? valueOverrides)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (valueOverrides == null) return map;

        foreach (var pair in valueOverrides)
        {
            Check(map.TryAdd(pair.Key, pair.Value),
                $"Duplicate environment variable override key (case-insensitive): {pair.Key}");
        }

        return map;
    }

    private static (string? Value, bool FromOverride) ResolveEffectiveCurrentValue(
        EnvironmentVariableDefinition ev,
        string schemaName,
        Dictionary<string, string> overrides)
    {
        var hasSchema = overrides.TryGetValue(schemaName, out var schemaValue);
        var hasName = overrides.TryGetValue(ev.Name, out var nameValue);

        if (hasSchema && hasName)
        {
            Check(string.Equals(schemaValue, nameValue, StringComparison.Ordinal),
                $"Conflicting environment variable overrides for '{ev.Name}' and '{schemaName}'");
            return (schemaValue, true);
        }

        if (hasSchema) return (schemaValue, true);
        if (hasName) return (nameValue, true);
        return (ev.CurrentValue, false);
    }

    private static bool TryNormalizeBoolean(string value, out string normalized)
    {
        switch (value.Trim().ToLowerInvariant())
        {
            case "yes":
            case "true":
                normalized = "yes";
                return true;
            case "no":
            case "false":
                normalized = "no";
                return true;
            default:
                normalized = "";
                return false;
        }
    }

    private static bool NumbersEquivalent(string actual, string desired)
    {
        var aTrim = actual.Trim();
        var dTrim = desired.Trim();
        if (decimal.TryParse(aTrim, StrictDecimalStyles, CultureInfo.InvariantCulture, out var aNum) &&
            decimal.TryParse(dTrim, StrictDecimalStyles, CultureInfo.InvariantCulture, out var dNum))
        {
            return aNum == dNum;
        }

        return string.Equals(aTrim, dTrim, StringComparison.Ordinal);
    }

    private static bool IsValidJson(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return false;
        try
        {
            using var _ = JsonDocument.Parse(value);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static bool JsonElementsEqual(JsonElement a, JsonElement b)
    {
        if (a.ValueKind != b.ValueKind) return false;

        switch (a.ValueKind)
        {
            case JsonValueKind.Object:
            {
                var propsA = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
                foreach (var p in a.EnumerateObject()) propsA[p.Name] = p.Value;
                var propsB = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
                foreach (var p in b.EnumerateObject()) propsB[p.Name] = p.Value;
                if (propsA.Count != propsB.Count) return false;
                foreach (var (key, valA) in propsA)
                {
                    if (!propsB.TryGetValue(key, out var valB) || !JsonElementsEqual(valA, valB))
                        return false;
                }
                return true;
            }
            case JsonValueKind.Array:
            {
                if (a.GetArrayLength() != b.GetArrayLength()) return false;
                using var enumA = a.EnumerateArray();
                using var enumB = b.EnumerateArray();
                while (enumA.MoveNext() && enumB.MoveNext())
                {
                    if (!JsonElementsEqual(enumA.Current, enumB.Current))
                        return false;
                }
                return true;
            }
            case JsonValueKind.String:
                return string.Equals(a.GetString(), b.GetString(), StringComparison.Ordinal);
            case JsonValueKind.Number:
                if (a.TryGetDecimal(out var decA) && b.TryGetDecimal(out var decB))
                    return decA == decB;
                if (a.TryGetDouble(out var dblA) && b.TryGetDouble(out var dblB))
                    return dblA.Equals(dblB);
                return string.Equals(a.GetRawText(), b.GetRawText(), StringComparison.Ordinal);
            case JsonValueKind.True:
            case JsonValueKind.False:
            case JsonValueKind.Null:
                return true;
            default:
                return string.Equals(a.GetRawText(), b.GetRawText(), StringComparison.Ordinal);
        }
    }
}
