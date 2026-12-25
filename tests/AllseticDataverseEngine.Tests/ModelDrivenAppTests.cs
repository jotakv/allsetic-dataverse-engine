using Microsoft.Crm.Sdk.Messages;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Metadata;
using Microsoft.Xrm.Sdk.Query;
using System.ServiceModel;
using System.Xml.Linq;
using Xunit;

public class ModelDrivenAppTests
{
    const string AppName = "al_caseflowbackoffice";
    const string FormName = "CaseFlow Request Main";
    const string ViewName = "CaseFlow - All Requests";
    const string RoleName = "CaseFlow - Officer";

    const string SitemapXml = """
        <?xml version="1.0" encoding="utf-8"?>
        <!-- Back Office navigation -->
        <SiteMap>
          <Area Id="Cases" Title="Cases">
            <Group Id="Main" Title="Main">
              <!-- requests -->
              <SubArea Id="Requests" Entity="al_request" />
            </Group>
          </Area>
        </SiteMap>
        """;

    const string Yaml = """
        version: 1
        languageCode: 1033
        solution:
          name: CaseFlow
          publisher: Allsetic
          prefix: al
        modelDrivenApps:
          - uniqueName: al_caseflowbackoffice
            displayName: CaseFlow Back Office
            description: Back Office app.
            clientType: 4
            sitemapUniqueName: al_caseflowbackoffice
            sitemapDisplayName: CaseFlow Back Office
            sitemapXmlPath: caseflow-mda-sitemap.xml
            entities:
              - logicalName: al_request
                standard: false
                forms:
                  - CaseFlow Request Main
                views:
                  - CaseFlow - All Requests
              - logicalName: contact
                standard: true
                forms: []
                views: []
            securityRoles:
              - CaseFlow - Officer
        """;

    static SchemaDefinition Schema() => new()
    {
        Solution = new() { Name = "CaseFlow", Prefix = "al", Publisher = "Allsetic" },
        ModelDrivenApps =
        [
            new()
            {
                UniqueName = AppName,
                DisplayName = "CaseFlow Back Office",
                Description = "Back Office app.",
                SitemapXml = SitemapXml,
                Entities =
                [
                    new() { LogicalName = "al_request", Forms = [FormName], Views = [ViewName] },
                    new() { LogicalName = "contact", Standard = true }
                ],
                SecurityRoles = [RoleName]
            }
        ]
    };

    static void WithFiles(Action<string> test, bool writeSitemap = true)
    {
        var dir = Path.Combine(Path.GetTempPath(), $"allsetic-mda-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(dir, "apps"));
        try
        {
            File.WriteAllText(Path.Combine(dir, "apps", "app.yaml"), Yaml);
            if (writeSitemap) File.WriteAllText(Path.Combine(dir, "apps", "caseflow-mda-sitemap.xml"), SitemapXml);
            test(dir);
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    static ChangePlan Run(FakeOrg fake, SchemaDefinition? schema = null, bool apply = true, bool approve = false, bool publish = false) =>
        new ProvisioningService(fake).Execute(schema ?? Schema(), apply, approve, publish, quiet: true);

    static void AssertConverged(ChangePlan plan)
    {
        var summary = plan.ToSummary();
        Assert.Empty(summary.Created);
        Assert.Empty(summary.Updated);
        Assert.Empty(summary.Blocked);
        Assert.Equal(0, plan.DetermineExitCode(true, false));
    }

    static (List<string> Missing, List<string> Present) Verify(FakeOrg fake)
    {
        var schema = Schema();
        var sol = new SolutionService(fake).InspectSolution(schema.Solution);
        List<string> missing = [], present = [];
        new ModelDrivenAppService(fake).Verify(schema, sol.AppModuleIds, sol.SiteMapIds, missing, present, _ => { });
        return (missing, present);
    }

    [Fact]
    public void Load_ResolvesSitemapPathRelativeToDeclaringYaml() => WithFiles(dir =>
    {
        var schema = SchemaService.Load(Path.Combine(dir, "apps", "app.yaml"));
        new SchemaValidator(schema).Validate();
        var app = Assert.Single(schema.ModelDrivenApps);
        Assert.Contains("<SiteMap>", app.SitemapXml);
        Assert.Equal([false, true], app.Entities.Select(e => e.Standard));

        // The importing file lives in another directory
        var parent = Path.Combine(dir, "parent.yaml");
        File.WriteAllText(parent, "version: 1\nimports:\n  - apps/app.yaml\n");
        var merged = SchemaService.Load(parent);
        new SchemaValidator(merged).Validate();
        Assert.Equal(app.SitemapXml, Assert.Single(merged.ModelDrivenApps).SitemapXml);
    });

    [Fact]
    public void Load_MissingSitemapFileThrows() => WithFiles(dir =>
    {
        var ex = Assert.Throws<FileNotFoundException>(() => SchemaService.Load(Path.Combine(dir, "apps", "app.yaml")));
        Assert.EndsWith("caseflow-mda-sitemap.xml", ex.FileName);
    }, writeSitemap: false);

    [Fact]
    public void Validator_AcceptsValidAppAndRejectsInvalidDefinitions()
    {
        new SchemaValidator(Schema()).Validate();

        void Reject(Action<ModelDrivenAppDefinition> mutate, string message)
        {
            var schema = Schema();
            mutate(schema.ModelDrivenApps[0]);
            var ex = Assert.Throws<SchemaException>(() => new SchemaValidator(schema).Validate());
            Assert.Contains(message, ex.Message);
        }

        Reject(a => a.UniqueName = "other_app", "must start with");
        Reject(a => a.UniqueName = "al_bad-name", "duplicate modelDrivenApp");
        Reject(a => a.DisplayName = " ", "displayName");
        Reject(a => a.ClientType = 2, "clientType");
        Reject(a => a.SitemapUniqueName = "bad name", "sitemap");
        Reject(a => a.SitemapXml = "", "Missing sitemap XML");
        Reject(a => a.SitemapXml = "<SiteMap><Area>", "Malformed");
        Reject(a => a.SitemapXml = "<Other><Area/></Other>", "SiteMap root");
        Reject(a => a.SitemapXml = "<SiteMap/>", "at least one Area");
        Reject(a => a.Entities.Clear(), "no entities");
        Reject(a => a.Entities[1].LogicalName = "AL_REQUEST", "duplicate entity");
        Reject(a => a.Entities[0].Forms.Clear(), "explicit forms and views");
        Reject(a => a.Entities[0].Views.Clear(), "explicit forms and views");
        Reject(a => a.Entities[0].Forms.Add(FormName), "duplicate form");
        Reject(a => a.Entities[0].Views.Add(""), "duplicate view");
        Reject(a => a.Entities[1].Views.Add(""), "duplicate view");
        Reject(a => a.SecurityRoles.Add(RoleName.ToUpperInvariant()), "duplicate securityRole");

        var twice = Schema();
        twice.ModelDrivenApps.Add(Schema().ModelDrivenApps[0]);
        twice.ModelDrivenApps[1].UniqueName = AppName.ToUpperInvariant();
        Assert.Throws<SchemaException>(() => new SchemaValidator(twice).Validate());
    }

    [Fact]
    public void SitemapXml_ComparesSemanticallyAndCompacts()
    {
        Assert.True(ModelDrivenAppService.SiteMapXmlEquals(
            "<SiteMap><Area Title='T' Id='A'></Area></SiteMap>",
            "<?xml version='1.0'?>\n<SiteMap>\n  <!-- c -->\n  <Area Id=\"A\" Title=\"T\" />\n</SiteMap>"));
        Assert.False(ModelDrivenAppService.SiteMapXmlEquals(
            "<SiteMap><Area Id='A'/><Area Id='B'/></SiteMap>",
            "<SiteMap><Area Id='B'/><Area Id='A'/></SiteMap>"));
        Assert.False(ModelDrivenAppService.SiteMapXmlEquals("<broken", SitemapXml));

        var compact = ModelDrivenAppService.CompactSiteMapXml(SitemapXml);
        Assert.StartsWith("<SiteMap><Area Id=\"Cases\" Title=\"Cases\"><Group", compact);
        Assert.DoesNotContain("<!--", compact);
        Assert.DoesNotContain("\n", compact);
    }

    [Fact]
    public void Plan_PerformsNoWrites()
    {
        var fake = new FakeOrg();
        var plan = Run(fake, apply: false);
        Assert.Equal(4, plan.ToSummary().Created.Count);
        Assert.Contains(("CREATE", $"appmodule-components {AppName} (+4 bindings)"), plan.Steps);
        Assert.Equal(0, fake.Writes);
    }

    [Fact]
    public void Apply_CreatesAppWithExactBindingsAndThenConverges()
    {
        var fake = new FakeOrg();
        Run(fake);

        // Only the app and the sitemap are created: never forms, views or roles.
        Assert.Equal(["sitemap", "appmodule"], fake.Creates.Select(c => c.Target.LogicalName));
        Assert.All(fake.Creates, c => Assert.Equal("CaseFlow", c["SolutionUniqueName"]));

        var app = fake.Creates.Single(c => c.Target.LogicalName == "appmodule").Target;
        Assert.Equal(ModelDrivenAppService.DefaultWebResourceId, Assert.IsType<Guid>(app["webresourceid"]));
        Assert.Equal(4, app["clienttype"]);
        Assert.Equal(0, ((OptionSetValue)app["navigationtype"]).Value);

        var add = Assert.Single(fake.AddComponents);
        Assert.Equal(fake.App!.Id, add.AppId);
        Assert.Equal(
            [("sitemap", fake.Sitemap!.Id), ("systemform", fake.FormId), ("savedquery", fake.ViewId), ("contact", fake.ContactMetadataId)],
            add.Components.Select(c => (c.LogicalName, c.Id)));

        var (appId, relationship, roleId) = Assert.Single(fake.Associations);
        Assert.Equal(fake.App.Id, appId);
        Assert.Equal("appmoduleroles_association", relationship);
        Assert.Equal(fake.RoleId, roleId);

        var writes = fake.Writes;
        AssertConverged(Run(fake, apply: false));
        AssertConverged(Run(fake));
        Assert.Equal(writes, fake.Writes);
    }

    [Fact]
    public void CustomEntities_AreNeverBoundAsWholeEntity()
    {
        var schema = Schema();
        schema.ModelDrivenApps[0].Entities.RemoveAt(1);
        var fake = new FakeOrg();
        Run(fake, schema);
        Assert.DoesNotContain(Assert.Single(fake.AddComponents).Components, c => c.LogicalName == "al_request" || c.LogicalName == "entity");
    }

    [Theory]
    [InlineData("form")]
    [InlineData("view")]
    [InlineData("role")]
    [InlineData("entity")]
    public void MissingDependency_IsConflictAndBlocksApply(string kind)
    {
        var fake = new FakeOrg { Absent = kind };
        var plan = new ChangePlan();
        new ModelDrivenAppService(fake).Prepare(Schema(), plan);
        var conflict = Assert.Single(plan.Steps, s => s.Status == "CONFLICT");
        Assert.StartsWith(kind, conflict.Name);

        Assert.Throws<SchemaException>(() => Run(fake, approve: true));
        Assert.Equal(0, fake.Writes);
    }

    [Fact]
    public void MissingBindingAndRole_AreAddedWithoutTouchingExistingOnes()
    {
        var fake = new FakeOrg();
        Run(fake);
        var otherRole = Guid.NewGuid();
        fake.LinkedRoles.Clear();
        fake.LinkedRoles.Add(otherRole);
        fake.Bound.Remove((ModelDrivenAppService.ComponentTypeView, fake.ViewId));

        Run(fake);

        Assert.Equal([("savedquery", fake.ViewId)], fake.AddComponents.Last().Components.Select(c => (c.LogicalName, c.Id)));
        Assert.Equal([otherRole, fake.RoleId], fake.LinkedRoles);
        AssertConverged(Run(fake));
    }

    [Theory]
    [InlineData("sitemap")]
    [InlineData("appmodule")]
    public void UnmanagedDrift_RequiresApproval(string component)
    {
        var fake = new FakeOrg();
        Run(fake);
        fake.Drift(component);

        var plan = Run(fake, apply: false);
        Assert.Equal([$"{component} {AppName}"], plan.ToSummary().Updated);
        Assert.Throws<SchemaException>(() => Run(fake));
        Assert.Empty(fake.Updates);

        Run(fake, approve: true);
        var update = Assert.Single(fake.Updates);
        Assert.Equal(component, update.Target.LogicalName);
        Assert.Equal("CaseFlow", update["SolutionUniqueName"]);
        AssertConverged(Run(fake));
    }

    [Theory]
    [InlineData("sitemap")]
    [InlineData("appmodule")]
    public void ManagedDrift_IsConflictEvenWithApproval(string component)
    {
        var fake = new FakeOrg();
        Run(fake);
        fake.Drift(component);
        (component == "sitemap" ? fake.Sitemap! : fake.App!)["ismanaged"] = true;
        var writes = fake.Writes;

        var ex = Assert.Throws<SchemaException>(() => Run(fake, approve: true));
        Assert.Contains("conflicts", ex.Message);
        Assert.Equal(writes, fake.Writes);

        var plan = new ChangePlan();
        new ModelDrivenAppService(fake).Prepare(Schema(), plan);
        Assert.Contains(("CONFLICT", $"{component} {AppName} (managed)"), plan.Steps);
    }

    [Fact]
    public void Publish_IncludesAppsAndSitemapsFromApplyAndFromSolution()
    {
        var fake = new FakeOrg();
        Run(fake, publish: true);
        new SolutionService(fake).Process("CaseFlow", export: false);

        Assert.Equal(2, fake.Published.Count);
        foreach (var xml in fake.Published.Select(XElement.Parse))
        {
            Assert.Equal(fake.App!.Id.ToString("B"), xml.Element("appmodules")!.Element("appmodule")!.Value);
            Assert.Equal(fake.Sitemap!.Id.ToString("B"), xml.Element("sitemaps")!.Element("sitemap")!.Value);
        }
    }

    [Fact]
    public void Verify_ReportsCompleteAndIncompleteApps()
    {
        var fake = new FakeOrg();
        var (missing, _) = Verify(fake);
        Assert.Contains($"appmodule:{AppName} (missing)", missing);
        Assert.Contains($"sitemap:{AppName} (missing)", missing);

        Run(fake);
        (missing, var present) = Verify(fake);
        Assert.Empty(missing);
        Assert.Equal(6, present.Count); // app, sitemap, form, view, entity, role

        fake.Bound.Remove((ModelDrivenAppService.ComponentTypeForm, fake.FormId));
        fake.Bound.Remove((ModelDrivenAppService.ComponentTypeEntity, fake.ContactMetadataId));
        fake.LinkedRoles.Clear();
        fake.Drift("sitemap");
        (missing, _) = Verify(fake);
        Assert.Equal(
        [
            $"sitemap:{AppName} (XML drift)",
            $"appmodule-component:{AppName}:form al_request.{FormName} (not bound to app)",
            $"appmodule-component:{AppName}:entity contact (not bound to app)",
            $"appmodule-role:{AppName}:{RoleName} (not associated)"
        ], missing);

        fake.Absent = "view";
        (missing, _) = Verify(fake);
        Assert.Contains($"appmodule-dependency:{AppName}:view al_request.{ViewName} (missing)", missing);
    }

    /// <summary>In-memory org. appmodule/sitemap are visible only through the unpublished layer, as before a first publish.</summary>
    sealed class FakeOrg : IOrganizationService
    {
        public readonly Guid FormId = Guid.NewGuid(), ViewId = Guid.NewGuid(), RoleId = Guid.NewGuid(), ContactMetadataId = Guid.NewGuid();
        readonly Guid rootBu = Guid.NewGuid(), appUniqueId = Guid.NewGuid();

        public string Absent = "";
        public Entity? App, Sitemap;
        public readonly HashSet<(int Type, Guid Id)> Bound = [];
        public readonly List<Guid> LinkedRoles = [];
        public readonly List<CreateRequest> Creates = [];
        public readonly List<UpdateRequest> Updates = [];
        public readonly List<AddAppComponentsRequest> AddComponents = [];
        public readonly List<(Guid AppId, string Relationship, Guid RoleId)> Associations = [];
        public readonly List<string> Published = [];
        public int Writes => Creates.Count + Updates.Count + AddComponents.Count + Associations.Count + Published.Count;

        public void Drift(string component)
        {
            if (component == "sitemap") Sitemap!["sitemapxml"] = "<SiteMap><Area Id=\"Old\" /></SiteMap>";
            else App!["description"] = "Edited by hand";
        }

        public OrganizationResponse Execute(OrganizationRequest request)
        {
            switch (request)
            {
                case RetrieveAllEntitiesRequest:
                    return new RetrieveAllEntitiesResponse { Results = { ["EntityMetadata"] = Array.Empty<EntityMetadata>() } };
                case RetrieveEntityRequest retrieve:
                    Assert.Equal("contact", retrieve.LogicalName);
                    if (Absent == "entity") throw new FaultException<OrganizationServiceFault>(new OrganizationServiceFault(), "missing");
                    return new RetrieveEntityResponse
                    {
                        Results = { ["EntityMetadata"] = new EntityMetadata { LogicalName = "contact", MetadataId = ContactMetadataId } }
                    };
                case RetrieveUnpublishedMultipleRequest unpublished:
                    var query = (QueryExpression)unpublished.Query;
                    var (row, key) = query.EntityName == "appmodule" ? (App, "uniquename") : (Sitemap, "sitemapnameunique");
                    var rows = new EntityCollection();
                    if (row != null && Equals(Value(query, key), row[key])) rows.Entities.Add(row);
                    return new RetrieveUnpublishedMultipleResponse { Results = { ["EntityCollection"] = rows } };
                case RetrieveUnpublishedRequest single:
                    Assert.Equal(App!.Id, single.Target.Id);
                    return new RetrieveUnpublishedResponse { Results = { ["Entity"] = App } };
                case CreateRequest create:
                    Creates.Add(create);
                    var created = new Entity(create.Target.LogicalName, Guid.NewGuid()) { ["ismanaged"] = false };
                    foreach (var a in create.Target.Attributes) created[a.Key] = a.Value;
                    if (created.LogicalName == "appmodule")
                    {
                        created["appmoduleidunique"] = appUniqueId;
                        App = created;
                    }
                    else if (created.LogicalName == "sitemap") Sitemap = created;
                    else throw new InvalidOperationException($"Unexpected create {created.LogicalName}");
                    return new CreateResponse { Results = { ["id"] = created.Id } };
                case UpdateRequest update:
                    Updates.Add(update);
                    var target = update.Target.LogicalName == "appmodule" ? App! : Sitemap!;
                    Assert.Equal(target.Id, update.Target.Id);
                    foreach (var a in update.Target.Attributes) target[a.Key] = a.Value;
                    return new UpdateResponse();
                case AddAppComponentsRequest add:
                    AddComponents.Add(add);
                    foreach (var c in add.Components)
                        Bound.Add((c.LogicalName switch { "sitemap" => 62, "systemform" => 60, "savedquery" => 26, "contact" => 1, _ => -1 }, c.Id));
                    return new AddAppComponentsResponse();
                case PublishXmlRequest publish:
                    Published.Add(publish.ParameterXml);
                    return new PublishXmlResponse();
                default:
                    throw new InvalidOperationException(request.RequestName);
            }
        }

        static object? Value(QueryExpression q, string attribute) =>
            q.Criteria.Conditions.Single(c => c.AttributeName == attribute).Values.SingleOrDefault();

        public EntityCollection RetrieveMultiple(QueryBase query)
        {
            var q = (QueryExpression)query;
            var rows = new EntityCollection();
            void Match(bool found, Guid id) { if (found) rows.Entities.Add(new Entity(q.EntityName, id)); }
            switch (q.EntityName)
            {
                case "solution":
                    rows.Entities.Add(new Entity("solution", Guid.NewGuid())
                    {
                        ["uniquename"] = "CaseFlow",
                        ["ismanaged"] = false,
                        ["publisherid"] = new EntityReference("publisher", Guid.NewGuid())
                    });
                    break;
                case "businessunit": Match(true, rootBu); break;
                case "systemform":
                    Match(Absent != "form" && Equals(Value(q, "name"), FormName) && Equals(Value(q, "type"), 2) &&
                        Equals(Value(q, "objecttypecode"), "al_request"), FormId);
                    break;
                case "savedquery":
                    Match(Absent != "view" && Equals(Value(q, "name"), ViewName) && Equals(Value(q, "querytype"), 0) &&
                        Equals(Value(q, "returnedtypecode"), "al_request"), ViewId);
                    break;
                case "role":
                    Match(Absent != "role" && Equals(Value(q, "name"), RoleName) && Equals(Value(q, "businessunitid"), rootBu), RoleId);
                    break;
                case "appmodulecomponent":
                    if (!Equals(Value(q, "appmoduleidunique"), appUniqueId)) break;
                    foreach (var (type, id) in Bound)
                        rows.Entities.Add(new Entity("appmodulecomponent") { ["objectid"] = id, ["componenttype"] = new OptionSetValue(type) });
                    break;
                case "appmoduleroles":
                    // Single(): the documented table exposes appmoduleid only.
                    if (!Assert.Single(q.Criteria.Conditions, c => c.AttributeName == "appmoduleid").Values.Contains(App!.Id)) break;
                    foreach (var id in LinkedRoles)
                        rows.Entities.Add(new Entity("appmoduleroles") { ["roleid"] = id });
                    break;
                case "solutioncomponent":
                    var types = q.Criteria.Conditions.Single(c => c.AttributeName == "componenttype").Values;
                    foreach (var (type, row) in new[] { (80, App), (62, Sitemap) })
                        if (row != null && types.Contains(type))
                            rows.Entities.Add(new Entity("solutioncomponent") { ["objectid"] = row.Id, ["componenttype"] = new OptionSetValue(type) });
                    break;
                default: throw new InvalidOperationException(q.EntityName);
            }
            return rows;
        }

        public Entity Retrieve(string entityName, Guid id, ColumnSet columnSet)
        {
            Assert.Equal("publisher", entityName);
            return new Entity("publisher", id)
            {
                ["customizationprefix"] = "al",
                ["uniquename"] = "Allsetic",
                ["friendlyname"] = "Allsetic",
                ["customizationoptionvalueprefix"] = 10000
            };
        }

        public void Associate(string entityName, Guid entityId, Relationship relationship, EntityReferenceCollection relatedEntities)
        {
            Assert.Equal("appmodule", entityName);
            foreach (var role in relatedEntities)
            {
                Associations.Add((entityId, relationship.SchemaName, role.Id));
                LinkedRoles.Add(role.Id);
            }
        }

        public Guid Create(Entity entity) => throw new InvalidOperationException();
        public void Update(Entity entity) => throw new InvalidOperationException();
        public void Delete(string entityName, Guid id) => throw new InvalidOperationException();
        public void Disassociate(string entityName, Guid entityId, Relationship relationship, EntityReferenceCollection relatedEntities) =>
            throw new InvalidOperationException();
    }
}
