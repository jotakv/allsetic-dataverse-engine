using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Metadata;
using Microsoft.Xrm.Sdk.Query;
using Xunit;

public class CaseFlowEnvVarsTests
{
    private static string EnvVarsSchemaPath =>
        Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory,
            "..", "..", "..", "..", "..", "schemas", "caseflow-envvars.yaml"));

    [Fact]
    public void CaseFlowEnvVarsYaml_LoadsAndValidatesOfflineWithExpectedInventory()
    {
        var schema = SchemaService.Load(EnvVarsSchemaPath);
        new SchemaValidator(schema).Validate();

        Assert.Equal("CaseFlow", schema.Solution.Name);
        Assert.Equal("0bc6ef74-5af6-f111-a2ce-6045bd8c2903", schema.Solution.Id);
        Assert.Equal("Allsetic", schema.Solution.Publisher);
        Assert.Equal("al", schema.Solution.Prefix);

        // Modular standalone file: does not import tables/choices/UI/roles
        Assert.Empty(schema.Imports);
        Assert.Empty(schema.Tables);
        Assert.Empty(schema.Choices);
        Assert.Empty(schema.Forms);
        Assert.Empty(schema.Views);
        Assert.Empty(schema.SecurityRoles);

        // 2 pre-existing + 10 missing = 12 total
        Assert.Equal(12, schema.EnvironmentVariables.Count);
        Assert.All(schema.EnvironmentVariables, ev => Assert.False(ev.IncludeValueInSolution));
        Assert.All(schema.EnvironmentVariables, ev => Assert.Null(ev.CurrentValue));

        var byName = schema.EnvironmentVariables.ToDictionary(e => e.Name, StringComparer.Ordinal);

        Assert.Equal(("AL Internal App Base Url", "String", false), (byName["InternalAppBaseUrl"].DisplayName, byName["InternalAppBaseUrl"].Type, byName["InternalAppBaseUrl"].IsRequired));
        Assert.Equal(("AL Notifications Enabled", "String", false), (byName["NotificationsEnabled"].DisplayName, byName["NotificationsEnabled"].Type, byName["NotificationsEnabled"].IsRequired));
        Assert.Equal(("AL Portal Base Url", "String", false), (byName["PortalBaseUrl"].DisplayName, byName["PortalBaseUrl"].Type, byName["PortalBaseUrl"].IsRequired));
        Assert.Equal(("AL Environment Code", "String", true), (byName["EnvironmentCode"].DisplayName, byName["EnvironmentCode"].Type, byName["EnvironmentCode"].IsRequired));
        Assert.Equal(("AL Notification Sender Email", "String", false), (byName["NotificationSenderEmail"].DisplayName, byName["NotificationSenderEmail"].Type, byName["NotificationSenderEmail"].IsRequired));
        Assert.Equal(("AL Support Notification Email", "String", false), (byName["SupportNotificationEmail"].DisplayName, byName["SupportNotificationEmail"].Type, byName["SupportNotificationEmail"].IsRequired));
        Assert.Equal(("AL Test Notification Override Email", "String", false), (byName["TestNotificationOverrideEmail"].DisplayName, byName["TestNotificationOverrideEmail"].Type, byName["TestNotificationOverrideEmail"].IsRequired));
        Assert.Equal(("AL Notification Max Retries", "Number", true), (byName["NotificationMaxRetries"].DisplayName, byName["NotificationMaxRetries"].Type, byName["NotificationMaxRetries"].IsRequired));
        Assert.Equal(("AL Notification Retry Delay Minutes", "Number", true), (byName["NotificationRetryDelayMinutes"].DisplayName, byName["NotificationRetryDelayMinutes"].Type, byName["NotificationRetryDelayMinutes"].IsRequired));
        Assert.Equal(("AL Auto Assignment Enabled", "Boolean", true), (byName["AutoAssignmentEnabled"].DisplayName, byName["AutoAssignmentEnabled"].Type, byName["AutoAssignmentEnabled"].IsRequired));
        Assert.Equal(("AL Default Fallback Officer Team Id", "String", false), (byName["DefaultFallbackOfficerTeamId"].DisplayName, byName["DefaultFallbackOfficerTeamId"].Type, byName["DefaultFallbackOfficerTeamId"].IsRequired));
        Assert.Equal(("AL Auto Close On Resolution Notification", "Boolean", true), (byName["AutoCloseOnResolutionNotification"].DisplayName, byName["AutoCloseOnResolutionNotification"].Type, byName["AutoCloseOnResolutionNotification"].IsRequired));
    }

    [Fact]
    public void CaseFlowEnvVarsYaml_ContainsNoHardcodedEnvironmentUrlsEmailsOrGuids()
    {
        var schema = SchemaService.Load(EnvVarsSchemaPath);
        var envDependentNames = new[]
        {
            "InternalAppBaseUrl",
            "PortalBaseUrl",
            "NotificationSenderEmail",
            "SupportNotificationEmail",
            "TestNotificationOverrideEmail",
            "DefaultFallbackOfficerTeamId"
        };

        foreach (var name in envDependentNames)
        {
            var ev = schema.EnvironmentVariables.Single(e => e.Name == name);
            Assert.Null(ev.DefaultValue);
            Assert.Null(ev.CurrentValue);
        }

        // Also ensure no defaultValue across the file contains URLs, email addresses, or GUIDs
        foreach (var ev in schema.EnvironmentVariables.Where(e => e.DefaultValue != null))
        {
            Assert.DoesNotContain("http://", ev.DefaultValue!, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("https://", ev.DefaultValue!, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("@", ev.DefaultValue!, StringComparison.OrdinalIgnoreCase);
            Assert.False(Guid.TryParse(ev.DefaultValue, out _), $"Unexpected GUID defaultValue on {ev.Name}");
        }
    }

    [Fact]
    public void CaseFlowEnvVars_ProvisioningCreatesOnlyTenMissingAndIsIdempotent()
    {
        var schema = SchemaService.Load(EnvVarsSchemaPath);
        var fake = new CaseFlowEnvVarFake();

        // Seed the 2 pre-existing DEV variables exactly as observed in live Dataverse
        fake.SeedExisting(
            Guid.Parse("6bcaa5be-8df8-f111-a2d0-6045bd8c2903"),
            "al_InternalAppBaseUrl",
            "AL Internal App Base Url",
            EnvironmentVariableService.TypeString,
            "https://make.powerapps.com",
            false,
            "https://make.powerapps.com");

        fake.SeedExisting(
            Guid.Parse("e5ba6ddb-8df8-f111-a2d0-6045bd8c2903"),
            "al_NotificationsEnabled",
            "AL Notifications Enabled",
            EnvironmentVariableService.TypeString,
            "false",
            false,
            "false");

        var engine = new ProvisioningService(fake);

        // Plan must perform 0 writes
        engine.Execute(schema, apply: false);
        Assert.Equal(0, fake.CreateCount);
        Assert.Equal(0, fake.UpdateCount);

        // First apply: creates ONLY the 10 missing definitions inside CaseFlow; leaves 2 existing untouched
        engine.Execute(schema, apply: true);
        Assert.Equal(10, fake.CreateCount);
        Assert.Equal(0, fake.UpdateCount);
        Assert.Equal(12, fake.Definitions.Count);
        Assert.Equal(2, fake.Values.Count); // Pre-existing values untouched; no new values created
        Assert.All(fake.CreatedSolutions, sol => Assert.Equal("CaseFlow", sol));

        // Second apply: strictly idempotent (0 creates, 0 updates)
        engine.Execute(schema, apply: true);
        Assert.Equal(10, fake.CreateCount);
        Assert.Equal(0, fake.UpdateCount);
    }

    sealed class CaseFlowEnvVarFake : IOrganizationService
    {
        private readonly Guid solutionId = Guid.Parse("0bc6ef74-5af6-f111-a2ce-6045bd8c2903");
        public readonly Dictionary<string, Entity> Definitions = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<Guid, Entity> Values = new();
        public readonly List<string?> CreatedSolutions = [];
        public int CreateCount { get; private set; }
        public int UpdateCount { get; private set; }

        public void SeedExisting(Guid id, string schemaName, string displayName, int type, string defaultValue, bool isRequired, string currentValue)
        {
            Definitions[schemaName] = new Entity("environmentvariabledefinition", id)
            {
                ["schemaname"] = schemaName,
                ["displayname"] = displayName,
                ["type"] = new OptionSetValue(type),
                ["defaultvalue"] = defaultValue,
                ["isrequired"] = isRequired,
                ["ismanaged"] = false
            };
            Values[id] = new Entity("environmentvariablevalue", Guid.NewGuid())
            {
                ["environmentvariabledefinitionid"] = new EntityReference("environmentvariabledefinition", id),
                ["schemaname"] = schemaName,
                ["value"] = currentValue,
                ["ismanaged"] = false
            };
        }

        public OrganizationResponse Execute(OrganizationRequest request)
        {
            switch (request)
            {
                case RetrieveAllEntitiesRequest:
                    return new RetrieveAllEntitiesResponse { Results = { ["EntityMetadata"] = Array.Empty<EntityMetadata>() } };
                case CreateRequest create:
                    CreateCount++;
                    CreatedSolutions.Add(create.Parameters.TryGetValue("SolutionUniqueName", out var s) ? s as string : null);
                    var target = Clone(create.Target);
                    target.Id = Guid.NewGuid();
                    target["ismanaged"] = false;
                    Definitions[target.GetAttributeValue<string>("schemaname")!] = target;
                    return new CreateResponse { Results = { ["id"] = target.Id } };
                case UpdateRequest:
                    UpdateCount++;
                    return new UpdateResponse();
                default:
                    throw new InvalidOperationException(request.RequestName);
            }
        }

        public EntityCollection RetrieveMultiple(QueryBase query)
        {
            var q = (QueryExpression)query;
            var rows = new EntityCollection();
            if (q.EntityName == "solution")
            {
                rows.Entities.Add(new Entity("solution", solutionId)
                {
                    ["uniquename"] = "CaseFlow",
                    ["friendlyname"] = "CaseFlow",
                    ["ismanaged"] = false,
                    ["publisherid"] = new EntityReference("publisher", Guid.NewGuid())
                });
            }
            else if (q.EntityName == "environmentvariabledefinition")
            {
                var targetSchema = (string)q.Criteria.Conditions.Single(c => c.AttributeName == "schemaname").Values[0];
                if (Definitions.TryGetValue(targetSchema, out var def))
                    rows.Entities.Add(Clone(def));
            }
            else if (q.EntityName == "environmentvariablevalue")
            {
                var defId = (Guid)q.Criteria.Conditions.Single(c => c.AttributeName == "environmentvariabledefinitionid").Values[0];
                if (Values.TryGetValue(defId, out var val))
                    rows.Entities.Add(Clone(val));
            }
            return rows;
        }

        public Entity Retrieve(string entityName, Guid id, ColumnSet columnSet) =>
            new(entityName, id) { ["customizationprefix"] = "al", ["uniquename"] = "Allsetic", ["friendlyname"] = "Allsetic" };

        public Guid Create(Entity entity) => throw new InvalidOperationException();
        public void Delete(string entityName, Guid id) => throw new InvalidOperationException();
        public void Update(Entity entity) => throw new InvalidOperationException();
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
