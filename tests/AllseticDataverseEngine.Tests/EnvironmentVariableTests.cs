using Microsoft.Extensions.Configuration;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Metadata;
using Microsoft.Xrm.Sdk.Query;
using System.Text;
using Xunit;

public class EnvironmentVariableTests
{
    private static string ExamplePath =>
        Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory,
            "..", "..", "..", "..", "..", "schemas", "examples", "environmentVariables.yaml"));

    private static SchemaDefinition BaseSchema(params EnvironmentVariableDefinition[] vars) => new()
    {
        Version = 1,
        LanguageCode = 1033,
        Solution = new() { Name = "AllseticLab", Prefix = "asl", Publisher = "AllseticLabPublisher" },
        EnvironmentVariables = vars.ToList()
    };

    [Fact]
    public void ExampleYaml_LoadsAndValidatesAllSixTypesOffline()
    {
        var schema = SchemaService.Load(ExamplePath);
        new SchemaValidator(schema).Validate();

        Assert.Equal("AllseticLab", schema.Solution.Name);
        Assert.Equal("asl", schema.Solution.Prefix);
        Assert.Equal(7, schema.EnvironmentVariables.Count);

        var types = schema.EnvironmentVariables.Select(e => e.Type).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Assert.Contains("String", types);
        Assert.Contains("Number", types);
        Assert.Contains("Boolean", types);
        Assert.Contains("Json", types);
        Assert.Contains("DataSource", types);
        Assert.Contains("Secret", types);

        var apiUrl = schema.EnvironmentVariables.Single(e => e.Name == "ApiBaseUrl");
        Assert.True(apiUrl.IsRequired);
        Assert.False(apiUrl.IncludeValueInSolution);
        Assert.Equal("Base HTTPS URL without trailing slash", apiUrl.Hint);

        var ds = schema.EnvironmentVariables.Single(e => e.Name == "SharePointSite");
        Assert.Equal("/providers/Microsoft.PowerApps/apis/shared_sharepointonline", ds.ApiId);
        Assert.Equal("dataset", ds.ParameterKey);
    }

    [Fact]
    public void Validator_RejectsInvalidDefinitionsDuplicatesTypesAndPlaintextSecrets()
    {
        void Reject(EnvironmentVariableDefinition single) =>
            Assert.Throws<SchemaException>(() => new SchemaValidator(BaseSchema(single)).Validate());

        void RejectMany(params EnvironmentVariableDefinition[] vars) =>
            Assert.Throws<SchemaException>(() => new SchemaValidator(BaseSchema(vars)).Validate());

        // Duplicate (case-insensitive) and invalid identifier
        RejectMany(
            new() { Name = "ApiUrl", Type = "String" },
            new() { Name = "apiurl", Type = "String" });
        Reject(new() { Name = "123Invalid", Type = "String" });
        Reject(new() { Name = "bad-name", Type = "String" });

        // Unknown type
        Reject(new() { Name = "BadType", Type = "Xml" });

        // Invalid Number / Boolean / Json / ValueSchema
        Reject(new() { Name = "Retries", Type = "Number", DefaultValue = "not-a-number" });
        Reject(new() { Name = "Retries", Type = "Number", DefaultValue = "1,000" });
        Reject(new() { Name = "Flag", Type = "Boolean", DefaultValue = "maybe" });
        Reject(new() { Name = "Flag", Type = "Boolean", CurrentValue = "1" });
        Reject(new() { Name = "Cfg", Type = "Json", DefaultValue = "{invalid" });
        Reject(new() { Name = "Cfg", Type = "Json", ValueSchema = "{bad-schema" });

        // Secret rules & secretStore constraints
        Reject(new() { Name = "Sec1", Type = "Secret" });
        Reject(new() { Name = "Sec2", Type = "Secret", SecretStore = "UnknownStore" });
        Reject(new() { Name = "Str1", Type = "String", SecretStore = "AzureKeyVault" });

        // Plaintext secret in AzureKeyVault must be rejected without leaking the secret value
        var leakedToken = "PLAIN_SECRET_DO_NOT_ECHO_12345";
        var kvEx = Assert.Throws<SchemaException>(() => new SchemaValidator(BaseSchema(new EnvironmentVariableDefinition
        {
            Name = "KvSec",
            Type = "Secret",
            SecretStore = "AzureKeyVault",
            DefaultValue = leakedToken
        })).Validate());
        Assert.DoesNotContain(leakedToken, kvEx.Message);

        // Plaintext secret in MicrosoftDataverse YAML (defaultValue or currentValue) must be rejected without leaking
        var dvDefaultEx = Assert.Throws<SchemaException>(() => new SchemaValidator(BaseSchema(new EnvironmentVariableDefinition
        {
            Name = "DvSec",
            Type = "Secret",
            SecretStore = "MicrosoftDataverse",
            DefaultValue = leakedToken
        })).Validate());
        Assert.DoesNotContain(leakedToken, dvDefaultEx.Message);

        var dvCurrentEx = Assert.Throws<SchemaException>(() => new SchemaValidator(BaseSchema(new EnvironmentVariableDefinition
        {
            Name = "DvSec",
            Type = "Secret",
            SecretStore = "MicrosoftDataverse",
            CurrentValue = leakedToken
        })).Validate());
        Assert.DoesNotContain(leakedToken, dvCurrentEx.Message);

        // DataSource rules
        Reject(new() { Name = "Ds1", Type = "DataSource", ApiId = "/providers/Microsoft.PowerApps/apis/shared_sharepointonline" });
        Reject(new() { Name = "Ds2", Type = "DataSource", ParameterKey = "dataset" });
        Reject(new() { Name = "Str2", Type = "String", ApiId = "/providers/Microsoft.PowerApps/apis/shared_sharepointonline" });
        Reject(new() { Name = "Str3", Type = "String", ParameterKey = "dataset" });
    }

    [Fact]
    public void SchemaService_MergesEnvironmentVariablesAcrossImports()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"allsetic-envvar-import-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var baseFile = Path.Combine(tempDir, "base.yaml");
            var childFile = Path.Combine(tempDir, "child.yaml");

            File.WriteAllText(baseFile, """
                version: 1
                solution:
                  name: AllseticLab
                  prefix: asl
                  publisher: AllseticLabPublisher
                environmentVariables:
                  - name: BaseEndpoint
                    type: String
                    defaultValue: "https://base.example.com"
                """);

            File.WriteAllText(childFile, """
                version: 1
                imports:
                  - base.yaml
                environmentVariables:
                  - name: FeatureEnabled
                    type: Boolean
                    defaultValue: "true"
                """);

            var merged = SchemaService.Load(childFile);
            new SchemaValidator(merged).Validate();

            Assert.Equal("AllseticLab", merged.Solution.Name);
            Assert.Equal("asl", merged.Solution.Prefix);
            Assert.Equal(2, merged.EnvironmentVariables.Count);
            Assert.Contains(merged.EnvironmentVariables, e => e.Name == "BaseEndpoint");
            Assert.Contains(merged.EnvironmentVariables, e => e.Name == "FeatureEnabled");
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void Plan_IsReadOnlyAndPerformsZeroWrites()
    {
        var fake = new EnvVarFakeOrgService();
        var schema = SchemaService.Load(ExamplePath);
        schema.EnvironmentVariables[0].CurrentValue = "https://dev.example.com";

        new ProvisioningService(fake).Execute(schema, apply: false);

        Assert.Equal(0, fake.TotalWriteCount);
        Assert.Empty(fake.Definitions);
        Assert.Empty(fake.Values);
    }

    [Fact]
    public void Apply_CreatesDefinitionsInSolutionPropagatesGuidAndRespectsAlmFlag()
    {
        var fake = new EnvVarFakeOrgService();
        var schema = BaseSchema(
            new()
            {
                Name = "ApiBaseUrl",
                DisplayName = "API Base URL",
                Description = "Base URL",
                Type = "String",
                DefaultValue = "https://default.example.com",
                CurrentValue = "https://dev.example.com",
                IsRequired = true,
                IncludeValueInSolution = false // ALM default: env-only
            },
            new()
            {
                Name = "EnableFeature",
                Type = "Boolean",
                DefaultValue = "true",
                CurrentValue = "false",
                IncludeValueInSolution = true // Explicit opt-in
            },
            new()
            {
                Name = "NoCurrentVal",
                Type = "Number",
                DefaultValue = "42"
            });

        new ProvisioningService(fake).Execute(schema, apply: true);

        // 3 definitions created with SolutionUniqueName
        Assert.Equal(3, fake.Definitions.Count);
        Assert.All(fake.Definitions.Values, d =>
            Assert.Equal("AllseticLab", fake.DefinitionSolutionNames[d.Id]));

        // Check normalized Boolean values ("yes" / "no")
        var boolDef = fake.Definitions["asl_EnableFeature"];
        Assert.Equal(EnvironmentVariableService.TypeBoolean, boolDef.GetAttributeValue<OptionSetValue>("type").Value);
        Assert.Equal("yes", boolDef.GetAttributeValue<string>("defaultvalue"));
        Assert.Equal("no", fake.Values[boolDef.Id].GetAttributeValue<string>("value"));

        // Check GUID propagation from newly created definitions to values
        var urlDef = fake.Definitions["asl_ApiBaseUrl"];
        Assert.True(fake.Values.ContainsKey(urlDef.Id));
        Assert.Equal("https://dev.example.com", fake.Values[urlDef.Id].GetAttributeValue<string>("value"));
        Assert.Equal(urlDef.Id, fake.Values[urlDef.Id].GetAttributeValue<EntityReference>("environmentvariabledefinitionid").Id);

        // ALM behavior: ApiBaseUrl value created outside solution; EnableFeature value created inside solution
        Assert.Null(fake.ValueSolutionNames[fake.Values[urlDef.Id].Id]);
        Assert.Equal("AllseticLab", fake.ValueSolutionNames[fake.Values[boolDef.Id].Id]);

        // Omitted CurrentValue must NOT create an environmentvariablevalue record
        var numDef = fake.Definitions["asl_NoCurrentVal"];
        Assert.False(fake.Values.ContainsKey(numDef.Id));
    }

    [Fact]
    public void Apply_IsIdempotentIncludingFormattedJsonBooleanAndNumericEquivalents()
    {
        var fake = new EnvVarFakeOrgService();
        var schema = BaseSchema(
            new()
            {
                Name = "RoutingConfig",
                Type = "Json",
                DefaultValue = "{\"b\":2,\"a\":1}",
                CurrentValue = "{\"mode\":\"sync\",\"timeout\":30}",
                ValueSchema = "{\"type\":\"object\"}"
            },
            new()
            {
                Name = "MaxRetries",
                Type = "Number",
                DefaultValue = "3",
                CurrentValue = "5"
            },
            new()
            {
                Name = "FeatureToggle",
                Type = "Boolean",
                DefaultValue = "yes",
                CurrentValue = "no"
            });

        var engine = new ProvisioningService(fake);
        engine.Execute(schema, apply: true);
        var writesAfterFirst = fake.TotalWriteCount;
        Assert.Equal(6, writesAfterFirst);

        // Simulate Dataverse reformatting JSON whitespace/key order and decimal representation
        fake.Definitions["asl_RoutingConfig"]["defaultvalue"] = "{\n  \"a\": 1,\n  \"b\": 2\n}";
        fake.Definitions["asl_RoutingConfig"]["valueschema"] = "{ \"type\" : \"object\" }";
        fake.Values[fake.Definitions["asl_RoutingConfig"].Id]["value"] = "{ \"timeout\": 30, \"mode\": \"sync\" }";
        fake.Definitions["asl_MaxRetries"]["defaultvalue"] = "3.0";
        fake.Values[fake.Definitions["asl_MaxRetries"].Id]["value"] = "5.00";

        // Equivalent YAML representations ("true"/"false" vs stored "yes"/"no")
        schema.EnvironmentVariables[2].DefaultValue = "true";
        schema.EnvironmentVariables[2].CurrentValue = "false";

        engine.Execute(schema, apply: true);
        Assert.Equal(writesAfterFirst, fake.TotalWriteCount);
    }

    [Fact]
    public void Update_RequiresApprovalAndUpdatesDefinitionAndValueInPlace()
    {
        var fake = new EnvVarFakeOrgService();
        var schema = BaseSchema(
            new()
            {
                Name = "ApiBaseUrl",
                DisplayName = "API Base URL",
                Description = "Initial",
                Type = "String",
                DefaultValue = "https://v1.example.com",
                CurrentValue = "https://dev-v1.example.com",
                IsRequired = false,
                IncludeValueInSolution = false
            },
            new()
            {
                Name = "PackagedVar",
                Type = "String",
                CurrentValue = "v1",
                IncludeValueInSolution = true
            });

        var engine = new ProvisioningService(fake);
        engine.Execute(schema, apply: true);
        var defId = fake.Definitions["asl_ApiBaseUrl"].Id;
        var valId = fake.Values[defId].Id;
        var writesBeforeUpdate = fake.TotalWriteCount;

        // Mutate definition + both values
        schema.EnvironmentVariables[0].DisplayName = "API Base URL v2";
        schema.EnvironmentVariables[0].Description = "Updated";
        schema.EnvironmentVariables[0].DefaultValue = "https://v2.example.com";
        schema.EnvironmentVariables[0].IsRequired = true;
        schema.EnvironmentVariables[0].CurrentValue = "https://dev-v2.example.com";
        schema.EnvironmentVariables[1].CurrentValue = "v2";

        // Blocked without --approve-updates
        Assert.Throws<SchemaException>(() => engine.Execute(schema, apply: true, approve: false));
        Assert.Equal(writesBeforeUpdate, fake.TotalWriteCount);

        // Approved update succeeds in-place (same GUIDs, no deletes)
        engine.Execute(schema, apply: true, approve: true);
        Assert.Equal(defId, fake.Definitions["asl_ApiBaseUrl"].Id);
        Assert.Equal(valId, fake.Values[defId].Id);
        Assert.Equal("API Base URL v2", fake.Definitions["asl_ApiBaseUrl"]["displayname"]);
        Assert.Equal("https://v2.example.com", fake.Definitions["asl_ApiBaseUrl"]["defaultvalue"]);
        Assert.True((bool)fake.Definitions["asl_ApiBaseUrl"]["isrequired"]);
        Assert.Equal("https://dev-v2.example.com", fake.Values[defId]["value"]);
        Assert.Equal("v2", fake.Values[fake.Definitions["asl_PackagedVar"].Id]["value"]);

        // Definition updated with SolutionUniqueName; env-only value via service.Update; in-solution value via UpdateRequest+SolutionUniqueName
        Assert.Equal("AllseticLab", fake.LastDefinitionUpdateSolution);
        Assert.Equal(1, fake.DirectValueUpdateCount);
        Assert.Equal(1, fake.SolutionValueUpdateCount);

        // Next apply is idempotent
        var writesAfterUpdate = fake.TotalWriteCount;
        engine.Execute(schema, apply: true, approve: false);
        Assert.Equal(writesAfterUpdate, fake.TotalWriteCount);
    }

    [Fact]
    public void Conflict_BlocksEntireBatchOnTypeSecretStoreOrManagedChanges()
    {
        var fake = new EnvVarFakeOrgService();
        var engine = new ProvisioningService(fake);

        // Seed existing definitions
        engine.Execute(BaseSchema(
            new() { Name = "Retries", Type = "Number", DefaultValue = "3" },
            new()
            {
                Name = "VaultSecret",
                Type = "Secret",
                SecretStore = "AzureKeyVault",
                DefaultValue = "/subscriptions/sub1/resourceGroups/rg1/providers/Microsoft.KeyVault/vaults/kv1/secrets/s1"
            }), apply: true);

        var writesAfterSeed = fake.TotalWriteCount;

        // 1. Type mismatch blocks whole batch (including new sibling variable)
        var typeConflictSchema = BaseSchema(
            new() { Name = "Retries", Type = "String", DefaultValue = "3" },
            new() { Name = "BrandNew", Type = "String", DefaultValue = "x" });
        Assert.Throws<SchemaException>(() => engine.Execute(typeConflictSchema, apply: true, approve: true));
        Assert.Equal(writesAfterSeed, fake.TotalWriteCount);
        Assert.False(fake.Definitions.ContainsKey("asl_BrandNew"));

        // 2. SecretStore mismatch blocks whole batch
        var secretStoreConflict = BaseSchema(
            new EnvironmentVariableDefinition { Name = "VaultSecret", Type = "Secret", SecretStore = "MicrosoftDataverse" });
        Assert.Throws<SchemaException>(() => engine.Execute(secretStoreConflict, apply: true, approve: true));
        Assert.Equal(writesAfterSeed, fake.TotalWriteCount);

        // 3. Managed definition change -> CONFLICT blocks whole batch
        fake.Definitions["asl_Retries"]["ismanaged"] = true;
        var managedDefChange = BaseSchema(
            new() { Name = "Retries", Type = "Number", DefaultValue = "9" },
            new() { Name = "AnotherNew", Type = "String" });
        Assert.Throws<SchemaException>(() => engine.Execute(managedDefChange, apply: true, approve: true));
        Assert.Equal(writesAfterSeed, fake.TotalWriteCount);

        // 4. Managed definition WITHOUT changes CAN receive a new local override value
        var managedDefWithLocalValue = BaseSchema(
            new EnvironmentVariableDefinition { Name = "Retries", Type = "Number", DefaultValue = "3", CurrentValue = "7" });
        engine.Execute(managedDefWithLocalValue, apply: true, approve: false);
        Assert.Equal("7", fake.Values[fake.Definitions["asl_Retries"].Id]["value"]);

        // 5. Managed value change -> CONFLICT blocks whole batch
        fake.Values[fake.Definitions["asl_Retries"].Id]["ismanaged"] = true;
        var writesBeforeManagedVal = fake.TotalWriteCount;
        var managedValChange = BaseSchema(
            new EnvironmentVariableDefinition { Name = "Retries", Type = "Number", DefaultValue = "3", CurrentValue = "10" });
        Assert.Throws<SchemaException>(() => engine.Execute(managedValChange, apply: true, approve: true));
        Assert.Equal(writesBeforeManagedVal, fake.TotalWriteCount);
    }

    [Fact]
    public void Overrides_BindFromConfigurationPrecedenceAndSupportDataverseSecrets()
    {
        var json = """
        {
          "EnvironmentVariables": {
            "ApiBaseUrl": "https://override-by-name.example.com",
            "asl_Retries": "9",
            "InternalSecret": "LOCAL_ONLY_SECRET_VALUE_999"
          }
        }
        """;

        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));
        var config = new ConfigurationBuilder().AddJsonStream(stream).Build();
        var overrides = DataverseConnection.BindEnvironmentVariableOverrides(config);

        Assert.Equal(3, overrides.Count);

        var fake = new EnvVarFakeOrgService();
        var schema = BaseSchema(
            new()
            {
                Name = "ApiBaseUrl",
                Type = "String",
                DefaultValue = "https://default.example.com",
                CurrentValue = "https://yaml-current.example.com" // overridden by JSON config
            },
            new()
            {
                Name = "Retries",
                Type = "Number",
                DefaultValue = "3" // overridden via schemaName key asl_Retries
            },
            new()
            {
                Name = "UntouchedVar",
                Type = "String",
                DefaultValue = "stay"
            },
            new()
            {
                Name = "InternalSecret",
                Type = "Secret",
                SecretStore = "MicrosoftDataverse"
            });

        // Pre-existing value on UntouchedVar must remain untouched when CurrentValue and override are omitted
        var preDefId = Guid.NewGuid();
        var preDef = new Entity("environmentvariabledefinition", preDefId)
        {
            ["schemaname"] = "asl_UntouchedVar",
            ["displayname"] = "UntouchedVar",
            ["type"] = new OptionSetValue(EnvironmentVariableService.TypeString),
            ["defaultvalue"] = "stay",
            ["isrequired"] = false,
            ["ismanaged"] = false
        };
        fake.Definitions["asl_UntouchedVar"] = preDef;
        fake.Values[preDefId] = new Entity("environmentvariablevalue", Guid.NewGuid())
        {
            ["environmentvariabledefinitionid"] = new EntityReference("environmentvariabledefinition", preDefId),
            ["value"] = "existing-env-value",
            ["ismanaged"] = false
        };

        new ProvisioningService(fake).Execute(schema, apply: true, environmentVariableOverrides: overrides);

        Assert.Equal("https://override-by-name.example.com", fake.Values[fake.Definitions["asl_ApiBaseUrl"].Id]["value"]);
        Assert.Equal("9", fake.Values[fake.Definitions["asl_Retries"].Id]["value"]);
        Assert.Equal("LOCAL_ONLY_SECRET_VALUE_999", fake.Values[fake.Definitions["asl_InternalSecret"].Id]["value"]);
        Assert.Equal("existing-env-value", fake.Values[preDefId]["value"]);

        // Conflicting overrides (Name vs SchemaName with different values) must fail
        var conflicting = new Dictionary<string, string>
        {
            ["ApiBaseUrl"] = "https://one.example.com",
            ["asl_ApiBaseUrl"] = "https://two.example.com"
        };
        Assert.Throws<SchemaException>(() =>
            new ProvisioningService(fake).Execute(BaseSchema(new EnvironmentVariableDefinition { Name = "ApiBaseUrl", Type = "String" }), apply: false, environmentVariableOverrides: conflicting));
    }

    [Fact]
    public void ConsoleOutputAndVerify_MaskSecretsAndInspectSolutionComponents380And381()
    {
        var secretToken = "SUPER_SECRET_TOKEN_98765";
        var kvPath = "/subscriptions/sub1/resourceGroups/rg1/providers/Microsoft.KeyVault/vaults/kv1/secrets/top-secret";

        var fake = new EnvVarFakeOrgService();
        var schema = BaseSchema(
            new()
            {
                Name = "KvSecret",
                Type = "Secret",
                SecretStore = "AzureKeyVault",
                DefaultValue = kvPath,
                IncludeValueInSolution = false
            },
            new()
            {
                Name = "DvSecret",
                Type = "Secret",
                SecretStore = "MicrosoftDataverse",
                IncludeValueInSolution = true
            },
            new()
            {
                Name = "MissingVar",
                Type = "String"
            });

        var overrides = new Dictionary<string, string>
        {
            ["DvSecret"] = secretToken
        };

        // Provision only the first two variables so MissingVar remains absent for Verify
        var partialSchema = BaseSchema(schema.EnvironmentVariables[0], schema.EnvironmentVariables[1]);
        var capturedPlanAndApply = new StringWriter();
        var originalOut = Console.Out;
        try
        {
            Console.SetOut(capturedPlanAndApply);
            new ProvisioningService(fake).Execute(partialSchema, apply: true, environmentVariableOverrides: overrides);
        }
        finally
        {
            Console.SetOut(originalOut);
        }

        var consoleText = capturedPlanAndApply.ToString();
        Assert.DoesNotContain(secretToken, consoleText);
        Assert.DoesNotContain(kvPath, consoleText);
        Assert.Contains("[CREATE] envvar asl_KvSecret (Secret)", consoleText);
        Assert.Contains("[CREATE] envvar-value asl_DvSecret (in-solution)", consoleText);

        // InspectSolution must detect componenttype 380 (definitions) and 381 (in-solution value only)
        var solInfo = new SolutionService(fake).InspectSolution(schema.Solution);
        var kvDefId = fake.Definitions["asl_KvSecret"].Id;
        var dvDefId = fake.Definitions["asl_DvSecret"].Id;
        var dvValId = fake.Values[dvDefId].Id;

        Assert.Contains(kvDefId, solInfo.EnvironmentVariableDefinitionIds);
        Assert.Contains(dvDefId, solInfo.EnvironmentVariableDefinitionIds);
        Assert.Contains(dvValId, solInfo.EnvironmentVariableValueIds);
        Assert.Single(solInfo.EnvironmentVariableValueIds);

        // Verify output must mask secrets and report solution membership + MISSING
        var verifyWriter = new StringWriter();
        new EnvironmentVariableService(fake).Verify(
            schema,
            solInfo.EnvironmentVariableDefinitionIds,
            solInfo.EnvironmentVariableValueIds,
            verifyWriter);

        var verifyText = verifyWriter.ToString();
        Assert.DoesNotContain(secretToken, verifyText);
        Assert.DoesNotContain(kvPath, verifyText);
        Assert.Contains("ENVVAR asl_KvSecret", verifyText);
        Assert.Contains("Default=***", verifyText);
        Assert.Contains("InSolution=True", verifyText);
        Assert.Contains("CurrentValue=***", verifyText);
        Assert.Contains("ValueInSolution=True", verifyText);
        Assert.Contains("ENVVAR asl_MissingVar | MISSING", verifyText);
    }

    sealed class EnvVarFakeOrgService : IOrganizationService
    {
        public readonly Guid SolutionId = Guid.NewGuid();
        public readonly Dictionary<string, Entity> Definitions = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<Guid, Entity> Values = new();
        public readonly Dictionary<Guid, string?> DefinitionSolutionNames = new();
        public readonly Dictionary<Guid, string?> ValueSolutionNames = new();

        public int TotalWriteCount { get; private set; }
        public int DirectValueUpdateCount { get; private set; }
        public int SolutionValueUpdateCount { get; private set; }
        public string? LastDefinitionUpdateSolution { get; private set; }

        public OrganizationResponse Execute(OrganizationRequest request)
        {
            switch (request)
            {
                case RetrieveAllEntitiesRequest:
                    return new RetrieveAllEntitiesResponse
                    {
                        Results = { ["EntityMetadata"] = Array.Empty<EntityMetadata>() }
                    };

                case CreateRequest create:
                    TotalWriteCount++;
                    var solName = create.Parameters.TryGetValue("SolutionUniqueName", out var s) ? s as string : null;
                    var target = Clone(create.Target);
                    target.Id = Guid.NewGuid();
                    target["ismanaged"] = false;
                    if (target.LogicalName == "environmentvariabledefinition")
                    {
                        var schemaName = target.GetAttributeValue<string>("schemaname")!;
                        Definitions[schemaName] = target;
                        DefinitionSolutionNames[target.Id] = solName;
                    }
                    else if (target.LogicalName == "environmentvariablevalue")
                    {
                        var defId = target.GetAttributeValue<EntityReference>("environmentvariabledefinitionid").Id;
                        Values[defId] = target;
                        ValueSolutionNames[target.Id] = solName;
                    }
                    else
                    {
                        throw new InvalidOperationException($"Unexpected CreateRequest entity: {target.LogicalName}");
                    }
                    return new CreateResponse { Results = { ["id"] = target.Id } };

                case UpdateRequest update:
                    TotalWriteCount++;
                    var updateSol = update.Parameters.TryGetValue("SolutionUniqueName", out var us) ? us as string : null;
                    if (update.Target.LogicalName == "environmentvariabledefinition")
                    {
                        LastDefinitionUpdateSolution = updateSol;
                        var existing = Definitions.Values.Single(d => d.Id == update.Target.Id);
                        foreach (var attr in update.Target.Attributes)
                            existing[attr.Key] = attr.Value;
                    }
                    else if (update.Target.LogicalName == "environmentvariablevalue")
                    {
                        SolutionValueUpdateCount++;
                        var existing = Values.Values.Single(v => v.Id == update.Target.Id);
                        foreach (var attr in update.Target.Attributes)
                            existing[attr.Key] = attr.Value;
                        if (updateSol != null) ValueSolutionNames[existing.Id] = updateSol;
                    }
                    else
                    {
                        throw new InvalidOperationException($"Unexpected UpdateRequest entity: {update.Target.LogicalName}");
                    }
                    return new UpdateResponse();

                default:
                    throw new InvalidOperationException(request.RequestName);
            }
        }

        public Guid Create(Entity entity)
        {
            TotalWriteCount++;
            var target = Clone(entity);
            target.Id = Guid.NewGuid();
            target["ismanaged"] = false;
            if (target.LogicalName == "environmentvariablevalue")
            {
                var defId = target.GetAttributeValue<EntityReference>("environmentvariabledefinitionid").Id;
                Values[defId] = target;
                ValueSolutionNames[target.Id] = null;
                return target.Id;
            }
            throw new InvalidOperationException($"Unexpected direct Create: {entity.LogicalName}");
        }

        public void Update(Entity entity)
        {
            TotalWriteCount++;
            if (entity.LogicalName == "environmentvariablevalue")
            {
                DirectValueUpdateCount++;
                var existing = Values.Values.Single(v => v.Id == entity.Id);
                foreach (var attr in entity.Attributes)
                    existing[attr.Key] = attr.Value;
                return;
            }
            throw new InvalidOperationException($"Unexpected direct Update: {entity.LogicalName}");
        }

        public EntityCollection RetrieveMultiple(QueryBase query)
        {
            var q = (QueryExpression)query;
            var rows = new EntityCollection();

            switch (q.EntityName)
            {
                case "solution":
                    rows.Entities.Add(new Entity("solution", SolutionId)
                    {
                        ["uniquename"] = "AllseticLab",
                        ["friendlyname"] = "AllseticLab",
                        ["ismanaged"] = false,
                        ["publisherid"] = new EntityReference("publisher", Guid.NewGuid())
                    });
                    break;

                case "environmentvariabledefinition":
                {
                    var schemaCond = q.Criteria.Conditions.Single(c => c.AttributeName == "schemaname");
                    var targetSchema = (string)schemaCond.Values[0];
                    if (Definitions.TryGetValue(targetSchema, out var def))
                        rows.Entities.Add(Clone(def));
                    break;
                }

                case "environmentvariablevalue":
                {
                    var defCond = q.Criteria.Conditions.Single(c => c.AttributeName == "environmentvariabledefinitionid");
                    var defId = (Guid)defCond.Values[0];
                    if (Values.TryGetValue(defId, out var val))
                        rows.Entities.Add(Clone(val));
                    break;
                }

                case "solutioncomponent":
                {
                    foreach (var (id, sol) in DefinitionSolutionNames.Where(p => p.Value == "AllseticLab"))
                    {
                        rows.Entities.Add(new Entity("solutioncomponent", Guid.NewGuid())
                        {
                            ["objectid"] = id,
                            ["componenttype"] = new OptionSetValue(EnvironmentVariableService.ComponentTypeDefinition)
                        });
                    }
                    foreach (var (id, sol) in ValueSolutionNames.Where(p => p.Value == "AllseticLab"))
                    {
                        rows.Entities.Add(new Entity("solutioncomponent", Guid.NewGuid())
                        {
                            ["objectid"] = id,
                            ["componenttype"] = new OptionSetValue(EnvironmentVariableService.ComponentTypeValue)
                        });
                    }
                    break;
                }

                default:
                    throw new InvalidOperationException($"Unexpected query entity: {q.EntityName}");
            }

            return rows;
        }

        public Entity Retrieve(string entityName, Guid id, ColumnSet columnSet) =>
            new(entityName, id)
            {
                ["customizationprefix"] = "asl",
                ["uniquename"] = "AllseticLabPublisher",
                ["friendlyname"] = "AllseticLabPublisher",
                ["customizationoptionvalueprefix"] = 10000
            };

        public void Delete(string entityName, Guid id) => throw new InvalidOperationException();
        public void Associate(string entityName, Guid entityId, Relationship relationship, EntityReferenceCollection relatedEntities) => throw new InvalidOperationException();
        public void Disassociate(string entityName, Guid entityId, Relationship relationship, EntityReferenceCollection relatedEntities) => throw new InvalidOperationException();

        private static Entity Clone(Entity source)
        {
            var copy = new Entity(source.LogicalName, source.Id);
            foreach (var attr in source.Attributes) copy[attr.Key] = attr.Value;
            return copy;
        }
    }
}
