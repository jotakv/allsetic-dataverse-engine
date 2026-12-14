using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Metadata;
using Xunit;

public class CaseFlowEngineTests
{
    private static string GetSchemaPath(string fileName) =>
        Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory,
            "..", "..", "..", "..", "..", "schemas", fileName));

    [Fact]
    public void CaseFlowYaml_ValidatesOfflineWithExpectedCountsAndExclusions()
    {
        var schema = SchemaService.Load(GetSchemaPath("caseflow.yaml"));
        new SchemaValidator(schema).Validate();

        Assert.Equal(1, schema.Version);
        Assert.Equal("CaseFlow", schema.Solution.Name);
        Assert.Equal("0bc6ef74-5af6-f111-a2ce-6045bd8c2903", schema.Solution.Id);
        Assert.Equal("Allsetic", schema.Solution.Publisher);
        Assert.Equal("al", schema.Solution.Prefix);

        Assert.Equal(12, schema.Choices.Count);
        Assert.Equal(12, schema.Tables.Count);
        Assert.Equal(31, schema.Relationships.Count);
        Assert.Equal(4, schema.Keys.Count);

        // All Global Choice options must leave Value null so Dataverse manages numeric values
        Assert.All(schema.Choices.SelectMany(c => c.Options), o => Assert.Null(o.Value));

        // Conditional tables must NOT be included
        var tableNames = schema.Tables.Select(t => t.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Assert.DoesNotContain("workitemhistory", tableNames);
        Assert.DoesNotContain("documentrecord", tableNames);
        Assert.DoesNotContain("licensedetails", tableNames);
        Assert.DoesNotContain("automationoperation", tableNames);

        // al_workitemtype must NOT be created yet
        var workItem = schema.Tables.Single(t => t.Name == "workitem");
        Assert.DoesNotContain(workItem.Columns, c => c.Name.Equals("workitemtype", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void TableService_SupportsOrganizationOwnedAndCustomPrimaryName()
    {
        var solution = new SolutionDefinition { Name = "CaseFlow", Prefix = "al" };
        var table = new TableDefinition
        {
            Name = "requesttype",
            DisplayName = "Request Type",
            PluralName = "Request Types",
            Ownership = "OrganizationOwned",
            PrimaryName = "name",
            PrimaryNameDisplayName = "Name",
            PrimaryNameMaxLength = 100,
            PrimaryNameRequired = true
        };

        var req = TableService.BuildCreateRequest(table, solution, 1033);

        Assert.Equal("al_requesttype", req.Entity.SchemaName);
        Assert.Equal(OwnershipTypes.OrganizationOwned, req.Entity.OwnershipType);
        Assert.Equal("al_name", req.PrimaryAttribute.SchemaName);
        Assert.Equal(100, req.PrimaryAttribute.MaxLength);
        Assert.Equal(AttributeRequiredLevel.ApplicationRequired, req.PrimaryAttribute.RequiredLevel.Value);
    }

    [Fact]
    public void MetadataFactory_SupportsAutonumberEmailDateAndTimeAndLocalChoices()
    {
        var autoCol = MetadataFactory.Create(new ColumnDefinition
        {
            Name = "requestnumber",
            DisplayName = "Request Number",
            Type = "Autonumber",
            MaxLength = 100,
            AutoNumberFormat = "CF-{SEQNUM:6}"
        }, "al", 1033);

        var autoStr = Assert.IsType<StringAttributeMetadata>(autoCol);
        Assert.Equal("CF-{SEQNUM:6}", autoStr.AutoNumberFormat);

        var emailCol = MetadataFactory.Create(new ColumnDefinition
        {
            Name = "recipientemail",
            DisplayName = "Recipient Email",
            Type = "Email",
            MaxLength = 200
        }, "al", 1033);

        var emailStr = Assert.IsType<StringAttributeMetadata>(emailCol);
        Assert.Equal(StringFormatName.Email, emailStr.FormatName);

        var dtCol = MetadataFactory.Create(new ColumnDefinition
        {
            Name = "submittedon",
            DisplayName = "Submitted On",
            Type = "DateTime",
            Format = "DateAndTime"
        }, "al", 1033);

        var dtMeta = Assert.IsType<DateTimeAttributeMetadata>(dtCol);
        Assert.Equal(DateTimeFormat.DateAndTime, dtMeta.Format);
        Assert.Equal(DateTimeBehavior.UserLocal, dtMeta.DateTimeBehavior);

        var globalOptionSet = new OptionSetMetadata { Name = "al_priority", IsGlobal = true };
        globalOptionSet.Options.Add(new OptionMetadata(new Label("Low", 1033), 100000000));
        globalOptionSet.Options.Add(new OptionMetadata(new Label("Normal", 1033), 100000001));

        var choiceCol = MetadataFactory.Create(new ColumnDefinition
        {
            Name = "priority",
            DisplayName = "Priority",
            Type = "Choice",
            GlobalChoice = "priority",
            DefaultOption = "Normal",
            Required = true
        }, "al", 1033, new Dictionary<string, OptionSetMetadata> { ["al_priority"] = globalOptionSet });

        var picklist = Assert.IsType<PicklistAttributeMetadata>(choiceCol);
        Assert.True(picklist.OptionSet.IsGlobal);
        Assert.Equal("al_priority", picklist.OptionSet.Name);
        Assert.Equal(100000001, picklist.DefaultFormValue);
        Assert.Equal(AttributeRequiredLevel.ApplicationRequired, picklist.RequiredLevel.Value);

        var localChoiceCol = MetadataFactory.Create(new ColumnDefinition
        {
            Name = "errorcategory",
            DisplayName = "Error Category",
            Type = "Choice",
            Options = [new() { Label = "Transient" }, new() { Label = "Functional" }]
        }, "al", 1033);

        var localPicklist = Assert.IsType<PicklistAttributeMetadata>(localChoiceCol);
        Assert.False(localPicklist.OptionSet.IsGlobal);
        Assert.Equal(2, localPicklist.OptionSet.Options.Count);
        Assert.All(localPicklist.OptionSet.Options, o => Assert.Null(o.Value));
    }

    [Fact]
    public void RelationshipService_SupportsStandardParentAndSelfLookupConservatively()
    {
        var solution = new SolutionDefinition { Name = "CaseFlow", Prefix = "al" };
        var customTables = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "request", "workreport" };

        var contactRel = RelationshipService.BuildOneToManyRequest(new RelationshipDefinition
        {
            Name = "contact_request_applicant",
            Type = "OneToMany",
            Parent = "contact",
            ParentIsStandard = true,
            Child = "request",
            Lookup = "applicantcontactid",
            DisplayName = "Applicant Contact"
        }, solution, 1033, customTables);

        Assert.Equal("contact", contactRel.OneToManyRelationship.ReferencedEntity);
        Assert.Equal("al_request", contactRel.OneToManyRelationship.ReferencingEntity);
        Assert.Equal(CascadeType.Restrict, contactRel.OneToManyRelationship.CascadeConfiguration.Delete);

        var selfRel = RelationshipService.BuildOneToManyRequest(new RelationshipDefinition
        {
            Name = "workreport_supersedes_workreport",
            Type = "OneToMany",
            Parent = "workreport",
            Child = "workreport",
            Lookup = "supersedesreportid",
            DisplayName = "Supersedes Report"
        }, solution, 1033, customTables);

        Assert.Equal("al_workreport", selfRel.OneToManyRelationship.ReferencedEntity);
        Assert.Equal("al_workreport", selfRel.OneToManyRelationship.ReferencingEntity);
        Assert.Equal(CascadeType.RemoveLink, selfRel.OneToManyRelationship.CascadeConfiguration.Delete);
    }
}
