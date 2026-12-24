using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using System.Text.Json;
using Xunit;

public class EngineContractTests
{
    [Fact]
    public void EngineResultSerializesUnifiedFactoryEnvelope()
    {
        var result = new EngineResult
        {
            Success = true,
            ExitCode = 0,
            Operation = "validate",
            Environment = "DEV",
            RuntimeVerified = false,
            Summary = new EngineSummary
            {
                Created = ["al_request"],
                Updated = ["al_request.al_name"],
                Unchanged = ["al_workitem"],
                Blocked = []
            },
            Dependencies = ["solution:CaseFlow"],
            DurationMs = 42
        };

        var json = result.ToJson();
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        Assert.Equal(1, root.GetProperty("schemaVersion").GetInt32());
        Assert.True(root.GetProperty("success").GetBoolean());
        Assert.Equal(0, root.GetProperty("exitCode").GetInt32());
        Assert.Equal("validate", root.GetProperty("operation").GetString());
        Assert.Equal("allsetic-dataverse-engine", root.GetProperty("engine").GetString());
        Assert.Equal("DEV", root.GetProperty("environment").GetString());
        Assert.Equal(42, root.GetProperty("durationMs").GetInt64());
        Assert.Equal(1, root.GetProperty("summary").GetProperty("created").GetArrayLength());
    }

    [Fact]
    public void ConnectionBannerWritesThreeLinesToSuppliedWriterOnly()
    {
        var originalOut = Console.Out;
        using var capturedStdout = new StringWriter();
        using var banner = new StringWriter();
        try
        {
            Console.SetOut(capturedStdout);
            DataverseConnection.WriteConnectionBanner(banner, "DEV", "https://example.crm.dynamics.com", "Interactive");
        }
        finally
        {
            Console.SetOut(originalOut);
        }

        var lines = banner.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(
            ["Connected to: DEV", "Environment: https://example.crm.dynamics.com", "Auth mode: Interactive"],
            lines);
        Assert.Equal(string.Empty, capturedStdout.ToString());
    }

    [Fact]
    public void ChangePlanReturnsExitCode2ForConflictsAndUnapprovedUpdates()
    {
        var clean = new ChangePlan();
        clean.Add("NO CHANGE", "al_request");
        clean.Add("CREATE", "al_workitem");
        Assert.Equal(0, clean.DetermineExitCode(apply: false, approve: false));
        var cleanSummary = clean.ToSummary();
        Assert.Single(cleanSummary.Created);
        Assert.Single(cleanSummary.Unchanged);

        var withUpdate = new ChangePlan();
        withUpdate.Add("UPDATE", "al_request.al_name");
        Assert.Equal(2, withUpdate.DetermineExitCode(apply: false, approve: false));
        Assert.Equal(0, withUpdate.DetermineExitCode(apply: true, approve: true));

        var withConflict = new ChangePlan();
        withConflict.Add("CONFLICT", "al_request type");
        Assert.Equal(2, withConflict.DetermineExitCode(apply: false, approve: true));
        Assert.Single(withConflict.ToSummary().Blocked);
    }

    [Fact]
    public void EnvironmentGuardBlocksNonDevelopmentAndOrgIdMismatch()
    {
        var orgId = Guid.NewGuid();
        var otherOrgId = Guid.NewGuid();

        var dv = new DataverseSettings { ExpectedOrganizationId = orgId.ToString() };
        var devExec = new ExecutionSettings { EnvironmentType = "Development" };
        EnvironmentGuard.ValidateForApply(dv, devExec, orgId);

        var prodExec = new ExecutionSettings { EnvironmentType = "Production" };
        var prodEx = Assert.Throws<BlockedException>(() => EnvironmentGuard.ValidateForApply(dv, prodExec, orgId));
        Assert.Contains("Production", prodEx.Message);

        var mismatchEx = Assert.Throws<BlockedException>(() => EnvironmentGuard.ValidateForApply(dv, devExec, otherOrgId));
        Assert.Contains("OrganizationId mismatch", mismatchEx.Message);
    }

    [Fact]
    public void InspectSolutionReturnsMetadataAndComponentCounts()
    {
        var solId = Guid.NewGuid();
        var pubId = Guid.NewGuid();
        var fake = new InspectFakeOrgService(solId, pubId);
        var sol = new SolutionService(fake).InspectSolution(new SolutionDefinition { Name = "CaseFlow" });

        Assert.Equal(solId, sol.SolutionId);
        Assert.Equal("CaseFlow", sol.UniqueName);
        Assert.Equal("Allsetic", sol.PublisherName);
        Assert.Equal("al", sol.Prefix);
        Assert.False(sol.IsManaged);
        Assert.Single(sol.EntityIds);
        Assert.Single(sol.OptionSetIds);
        Assert.Single(sol.RoleIds);
    }

    sealed class InspectFakeOrgService(Guid solId, Guid pubId) : IOrganizationService
    {
        public Entity Retrieve(string entityName, Guid id, ColumnSet columnSet)
        {
            Assert.Equal("publisher", entityName);
            return new Entity("publisher", pubId)
            {
                ["uniquename"] = "allsetic",
                ["friendlyname"] = "Allsetic",
                ["customizationprefix"] = "al",
                ["customizationoptionvalueprefix"] = 12091
            };
        }

        public EntityCollection RetrieveMultiple(QueryBase query)
        {
            var q = (QueryExpression)query;
            if (q.EntityName == "solution")
            {
                return new EntityCollection([
                    new Entity("solution", solId)
                    {
                        ["uniquename"] = "CaseFlow",
                        ["friendlyname"] = "CaseFlow",
                        ["ismanaged"] = false,
                        ["publisherid"] = new EntityReference("publisher", pubId)
                    }
                ]);
            }
            if (q.EntityName == "solutioncomponent")
            {
                return new EntityCollection([
                    new Entity("solutioncomponent") { ["objectid"] = Guid.NewGuid(), ["componenttype"] = new OptionSetValue(1), ["rootcomponentbehavior"] = new OptionSetValue(0) },
                    new Entity("solutioncomponent") { ["objectid"] = Guid.NewGuid(), ["componenttype"] = new OptionSetValue(9) },
                    new Entity("solutioncomponent") { ["objectid"] = Guid.NewGuid(), ["componenttype"] = new OptionSetValue(20) }
                ]);
            }
            return new EntityCollection();
        }

        public Guid Create(Entity entity) => throw new NotImplementedException();
        public void Update(Entity entity) => throw new NotImplementedException();
        public void Delete(string entityName, Guid id) => throw new NotImplementedException();
        public OrganizationResponse Execute(OrganizationRequest request) => throw new NotImplementedException();
        public void Associate(string entityName, Guid entityId, Relationship relationship, EntityReferenceCollection relatedEntities) => throw new NotImplementedException();
        public void Disassociate(string entityName, Guid entityId, Relationship relationship, EntityReferenceCollection relatedEntities) => throw new NotImplementedException();
    }
}
