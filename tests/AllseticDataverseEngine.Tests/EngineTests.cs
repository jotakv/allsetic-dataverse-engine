using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Metadata;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Query;
using Xunit;

public class EngineTests
{
    static string Root => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../schemas"));
    static SchemaDefinition Full() => SchemaService.Load(Path.Combine(Root, "examples/full.yaml"));

    [Fact]
    public void AllExamplesValidateOffline()
    {
        foreach (var path in Directory.GetFiles(Root, "*.yaml", SearchOption.AllDirectories))
            new SchemaValidator(SchemaService.Load(path)).Validate();
    }

    [Fact]
    public void InvalidReferencesFailBeforeConnecting()
    {
        void Reject(Action<SchemaDefinition> change)
        {
            var s = Full();
            change(s);
            Assert.Throws<SchemaException>(() => new SchemaValidator(s).Validate());
        }
        Reject(s => s.Tables.RemoveAt(2));
        Reject(s => s.Keys[0].Columns.Add("Description"));
        Reject(s => s.Choices.Clear());
        Reject(s => s.Choices[0].Options[0].Value = 100000001);
        Reject(s => s.Forms[0].Tabs[0].Sections[0].Fields.Add("Missing"));
        Reject(s => s.Views[0].Filter[0].Operator = "unknown");
        Reject(s => s.Views[1].Links[0].From = "Missing");
        Reject(s => s.SecurityRoles[0].Privileges[0].Read = "Admin");
    }

    [Theory]
    [InlineData("String", typeof(StringAttributeMetadata))]
    [InlineData("Memo", typeof(MemoAttributeMetadata))]
    [InlineData("Decimal", typeof(DecimalAttributeMetadata))]
    [InlineData("Money", typeof(MoneyAttributeMetadata))]
    [InlineData("Integer", typeof(IntegerAttributeMetadata))]
    [InlineData("Boolean", typeof(BooleanAttributeMetadata))]
    [InlineData("DateTime", typeof(DateTimeAttributeMetadata))]
    [InlineData("File", typeof(FileAttributeMetadata))]
    [InlineData("Choice", typeof(PicklistAttributeMetadata))]
    [InlineData("MultiSelectChoice", typeof(MultiSelectPicklistAttributeMetadata))]
    public void MapsSdkTypes(string kind, Type expected)
    {
        var attr = MetadataFactory.Create(new() { Name = "Field", Type = kind, GlobalChoice = "Stage" }, "asl", 1033);
        Assert.IsType(expected, attr);
        if (attr is EnumAttributeMetadata e) Assert.Equal("asl_stage", e.OptionSet.Name);
    }

    [Fact]
    public void XmlUsesLogicalNamesAndEscapesValues()
    {
        var s = Full();
        var xml = new ComponentXml(s);
        var form = xml.Form(s.Forms[0]);
        Assert.Equal(3, form.Descendants("row").Count());
        Assert.Single(form.Descendants("control"), x => x.Attribute("isrequired") != null);
        Assert.Equal("asl_code", (string?)form.Descendants("control").ElementAt(1).Attribute("datafieldname"));
        Assert.Equal("false", (string?)form.Descendants("cell").Last().Attribute("visible"));
        s.Views[0].Filter[0].Value = "A&B";
        var (fetch, layout) = xml.View(s.Views[0], 10001);
        Assert.Contains("A&amp;B", fetch.ToString());
        Assert.Equal("asl_projectid", (string?)layout.Element("row")!.Attribute("id"));
        var linked = xml.View(s.Views[1], 10002);
        Assert.Contains("project.asl_name", linked.Layout.ToString());
        Assert.Contains("asl_projectid", linked.Fetch.ToString());
    }

    [Fact]
    public void ApprovalAndConflictsBlockEntirePlan()
    {
        var log = new List<int>();
        var plan = new ChangePlan();
        plan.Add("CREATE", "first", () => log.Add(1));
        plan.Add("UPDATE", "second", () => log.Add(2));
        plan.Execute(false, false);
        Assert.Throws<SchemaException>(() => plan.Execute(true, false));
        Assert.Empty(log);
        plan.Execute(true, true);
        Assert.Equal(new[] { 1, 2 }, log);
        plan.Add("CONFLICT", "third");
        Assert.Throws<SchemaException>(() => plan.Execute(true, true));
        Assert.Equal(2, log.Count);
    }

    [Fact]
    public void PlanReadsOnlyAndSecondApplySkipsExistingChoice()
    {
        var db = new Fake();
        var engine = new ProvisioningService(db);
        var s = Full();
        engine.Execute(s, false);
        Assert.Empty(db.Writes);
        s.Tables.Clear(); s.Forms.Clear(); s.Views.Clear(); s.Relationships.Clear(); s.SecurityRoles.Clear(); s.Keys.Clear();
        engine.Execute(s, true);
        engine.Execute(s, true);
        Assert.Equal(2, db.Writes.Count);
        Assert.Equal(100000000, db.Writes.First().Options.First().Value);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void KeysMustBecomeActiveBeforeCreatingForms(bool active)
    {
        var db = new Fake { SimulateCreation = true, Active = active };
        var s = Full();
        s.Views.Clear();
        s.SecurityRoles.Clear();
        var engine = new ProvisioningService(db);
        if (active) engine.Execute(s, true);
        else Assert.Throws<SchemaException>(() => engine.Execute(s, true));
        int Position<T>() => db.Calls.FindIndex(x => x is T);
        Assert.True(Position<CreateEntityRequest>() >= 0);
        Assert.True(Position<CreateOptionSetRequest>() > Position<CreateEntityRequest>());
        Assert.True(Position<CreateAttributeRequest>() > Position<CreateOptionSetRequest>());
        Assert.True(Position<CreateOneToManyRequest>() > Position<CreateAttributeRequest>());
        Assert.True(Position<CreateManyToManyRequest>() > Position<CreateOneToManyRequest>());
        Assert.True(Position<CreateEntityKeyRequest>() > Position<CreateManyToManyRequest>());
        Assert.True(Position<RetrieveEntityKeyRequest>() > Position<CreateEntityKeyRequest>());
        Assert.Equal(active ? 3 : 0, db.Calls.OfType<CreateRequest>().Count());
    }

    sealed class Fake : IOrganizationService
    {
        public bool SimulateCreation, Active;
        public List<OrganizationRequest> Calls = [];
        public readonly List<OptionSetMetadata> Writes = [];
        public OrganizationResponse Execute(OrganizationRequest request)
        {
            Calls.Add(request);
            if (SimulateCreation)
            {
                switch (request)
                {
                    case CreateEntityRequest or CreateAttributeRequest or CreateManyToManyRequest or CreateOneToManyRequest:
                        return new OrganizationResponse();
                    case CreateRequest:
                        return new CreateResponse { Results = { ["id"] = Guid.NewGuid() } };
                    case CreateEntityKeyRequest:
                        return new CreateEntityKeyResponse { Results = { ["EntityKeyId"] = Guid.NewGuid() } };
                    case RetrieveEntityKeyRequest:
                        var key = new EntityKeyMetadata();
                        typeof(EntityKeyMetadata).GetProperty("EntityKeyIndexStatus")!.SetValue(key,
                            Active ? EntityKeyIndexStatus.Active : EntityKeyIndexStatus.Failed);
                        return new RetrieveEntityKeyResponse { Results = { ["EntityKeyMetadata"] = key } };
                }
            }
            switch (request)
            {
                case RetrieveAllEntitiesRequest:
                    return new RetrieveAllEntitiesResponse { Results = { ["EntityMetadata"] = Array.Empty<EntityMetadata>() } };
                case RetrieveAllOptionSetsRequest:
                    return new RetrieveAllOptionSetsResponse { Results = { ["OptionSetMetadata"] = Writes.Cast<OptionSetMetadataBase>().ToArray() } };
                case CreateOptionSetRequest create:
                    Writes.Add((OptionSetMetadata)create.OptionSet);
                    return new CreateOptionSetResponse();
                default: throw new InvalidOperationException(request.RequestName);
            }
        }
        public EntityCollection RetrieveMultiple(QueryBase query)
        {
            var rows = new EntityCollection();
            switch (((QueryExpression)query).EntityName)
            {
                case "solution": rows.Entities.Add(new Entity("solution") { ["publisherid"] = new EntityReference("publisher", Guid.NewGuid()) }); break;
                case "businessunit": rows.Entities.Add(new Entity("businessunit", Guid.NewGuid())); break;
                case "role": break;
                default: throw new InvalidOperationException();
            }
            return rows;
        }
        public Entity Retrieve(string n, Guid id, ColumnSet c) => new(n, id) { ["customizationprefix"] = "asl", ["uniquename"] = "AllseticLabPublisher" };
        public Guid Create(Entity e) => throw new InvalidOperationException();
        public void Delete(string n, Guid id) => throw new InvalidOperationException();
        public void Update(Entity e) => throw new InvalidOperationException();
        public void Associate(string n, Guid id, Relationship r, EntityReferenceCollection c) => throw new InvalidOperationException();
        public void Disassociate(string n, Guid id, Relationship r, EntityReferenceCollection c) => throw new InvalidOperationException();
    }
}
