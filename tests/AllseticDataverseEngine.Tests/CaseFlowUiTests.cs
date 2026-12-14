using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Metadata;
using Microsoft.Xrm.Sdk.Query;
using System.Xml.Linq;
using Xunit;

public class CaseFlowUiTests
{
    private static string UiSchemaPath =>
        Path.GetFullPath(Path.Combine(
            System.AppContext.BaseDirectory,
            "..", "..", "..", "..", "..", "schemas", "caseflow-ui.yaml"));

    private static readonly Dictionary<string, Dictionary<string, int>> TestChoiceValues = new(StringComparer.OrdinalIgnoreCase)
    {
        ["requeststatus"] = new(StringComparer.OrdinalIgnoreCase)
        {
            ["Draft"] = 120910000,
            ["Submitted"] = 120910001,
            ["Assigned to Officer"] = 120910002,
            ["In Review"] = 120910003,
            ["More Information Required"] = 120910004,
            ["Assigned to Technician"] = 120910005,
            ["In Progress"] = 120910006,
            ["Work Completed"] = 120910007,
            ["Returned to Technician"] = 120910008,
            ["Pending Final Decision"] = 120910009,
            ["Approved"] = 120910010,
            ["Rejected"] = 120910011,
            ["Closed"] = 120910012
        },
        ["assignmentrole"] = new(StringComparer.OrdinalIgnoreCase)
        {
            ["Officer"] = 120910000,
            ["Technician"] = 120910001,
            ["Approver"] = 120910002,
            ["Reviewer"] = 120910003
        },
        ["assignmentstatus"] = new(StringComparer.OrdinalIgnoreCase)
        {
            ["Active"] = 120910000,
            ["Completed"] = 120910001,
            ["Superseded"] = 120910002,
            ["Cancelled"] = 120910003
        },
        ["workitemstatus"] = new(StringComparer.OrdinalIgnoreCase)
        {
            ["Pending"] = 120910000,
            ["Assigned"] = 120910001,
            ["In Progress"] = 120910002,
            ["Submitted"] = 120910003,
            ["Returned"] = 120910004,
            ["Accepted"] = 120910005,
            ["Cancelled"] = 120910006
        },
        ["reportstatus"] = new(StringComparer.OrdinalIgnoreCase)
        {
            ["Draft"] = 120910000,
            ["Submitted"] = 120910001,
            ["Accepted"] = 120910002,
            ["Superseded"] = 120910003
        }
    };

    private static int MockResolveChoice(string table, string column, string label)
    {
        if (TestChoiceValues.TryGetValue(column, out var map) && map.TryGetValue(label, out var val))
            return val;
        throw new InvalidOperationException($"No test choice value for {table}.{column}.{label}");
    }

    [Fact]
    public void CaseFlowUiYaml_LoadsImportsPreservesSolutionAndValidatesOffline()
    {
        var schema = SchemaService.Load(UiSchemaPath);
        new SchemaValidator(schema).Validate();

        Assert.Equal("CaseFlow", schema.Solution.Name);
        Assert.Equal("0bc6ef74-5af6-f111-a2ce-6045bd8c2903", schema.Solution.Id);
        Assert.Equal("Allsetic", schema.Solution.Publisher);
        Assert.Equal("al", schema.Solution.Prefix);

        // 12 Main forms (1 per table) and 36 views (12 general + 14 trays + 10 subgrids)
        Assert.Equal(12, schema.Forms.Count);
        Assert.Equal(schema.Tables.Count, schema.Forms.Select(f => f.Table).Distinct().Count());
        Assert.All(schema.Forms, f => Assert.Equal("Main", f.Type));
        Assert.Equal(36, schema.Views.Count);
        Assert.Empty(schema.SecurityRoles);
    }

    [Fact]
    public void SchemaService_RejectsMissingAndCircularImports()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"cf-import-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var missingYaml = Path.Combine(tempDir, "missing.yaml");
            File.WriteAllText(missingYaml, "version: 1\nimports:\n  - does-not-exist.yaml\n");
            Assert.Throws<FileNotFoundException>(() => SchemaService.Load(missingYaml));

            var aYaml = Path.Combine(tempDir, "a.yaml");
            var bYaml = Path.Combine(tempDir, "b.yaml");
            File.WriteAllText(aYaml, "version: 1\nimports:\n  - b.yaml\n");
            File.WriteAllText(bYaml, "version: 1\nimports:\n  - a.yaml\n");
            Assert.Throws<SchemaException>(() => SchemaService.Load(aYaml));
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void FormXml_MapsAutonumberEmailOwnerReadOnlyReadableLabelsAndSubgrids()
    {
        var schema = SchemaService.Load(UiSchemaPath);
        var viewGuid = Guid.Parse("11111111-2222-3333-4444-555555555555");
        var xml = new ComponentXml(schema, MockResolveChoice, (_, _) => viewGuid);

        // 1. Request form: Autonumber, ownerid without al_ prefix, readOnly status/dates, readable labels, 6 subgrids
        var reqForm = xml.Form(schema.Forms.Single(f => f.Table == "request"));
        var reqControls = reqForm.Descendants("control").Where(c => c.Attribute("datafieldname") != null).ToList();

        var reqNum = reqControls.Single(c => c.Attribute("datafieldname")!.Value == "al_requestnumber");
        Assert.Equal("{4273EDBD-AC1D-40D3-9FB2-095C621B552D}", reqNum.Attribute("classid")!.Value);
        Assert.Equal("true", reqNum.Attribute("disabled")!.Value);

        var ownerCtrl = reqControls.Single(c => c.Attribute("datafieldname")!.Value == "ownerid");
        Assert.Equal("{270BD3DB-D9AF-4782-9025-509E298DEC0A}", ownerCtrl.Attribute("classid")!.Value);
        Assert.Equal("true", ownerCtrl.Attribute("disabled")!.Value);

        var statusCtrl = reqControls.Single(c => c.Attribute("datafieldname")!.Value == "al_requeststatus");
        Assert.Equal("true", statusCtrl.Attribute("disabled")!.Value);
        Assert.Equal("Request Status", statusCtrl.Parent!.Element("labels")!.Element("label")!.Attribute("description")!.Value);

        // Subgrids on Request Main (6 subgrids covering Assignments, Work Items, Info Requests, Resolutions, Status History, Comms)
        var subgrids = reqForm.Descendants("control")
            .Where(c => c.Attribute("indicationOfSubgrid")?.Value == "true").ToList();
        Assert.Equal(6, subgrids.Count);
        Assert.All(subgrids, sg =>
        {
            Assert.Equal("{E7A81278-8635-4d9e-8D4D-59480B391C5B}", sg.Attribute("classid")!.Value);
            var p = sg.Element("parameters")!;
            Assert.Equal(viewGuid.ToString("B").ToUpperInvariant(), p.Element("ViewId")!.Value);
            Assert.StartsWith("al_", p.Element("RelationshipName")!.Value);
            Assert.StartsWith("al_", p.Element("TargetEntityType")!.Value);
        });

        // 2. Communication Log form: Email control ClassID + all fields readOnly
        var commForm = xml.Form(schema.Forms.Single(f => f.Table == "communicationlog"));
        var commControls = commForm.Descendants("control").Where(c => c.Attribute("datafieldname") != null).ToList();
        var emailCtrl = commControls.Single(c => c.Attribute("datafieldname")!.Value == "al_recipientemail");
        Assert.Equal("{ADA2203E-B4CD-49be-9DDF-234642B43B52}", emailCtrl.Attribute("classid")!.Value);
        Assert.All(commControls, c => Assert.Equal("true", c.Attribute("disabled")!.Value));

        // 3. Section columns attribute uses Dataverse FormXML format ("1", "11")
        var sections = reqForm.Descendants("section").ToList();
        Assert.Contains(sections, s => s.Attribute("columns")!.Value == "11");
        Assert.Contains(sections, s => s.Attribute("columns")!.Value == "1");

        // 4. Historical / controlled forms have every field readOnly
        foreach (var readOnlyTable in new[] { "assignment", "workreport", "review", "resolution", "statushistory", "informationresponse", "communicationlog" })
        {
            var f = xml.Form(schema.Forms.Single(x => x.Table == readOnlyTable));
            var ctrls = f.Descendants("control").Where(c => c.Attribute("datafieldname") != null).ToList();
            Assert.NotEmpty(ctrls);
            Assert.All(ctrls, c => Assert.Equal("true", c.Attribute("disabled")!.Value));
        }
    }

    [Fact]
    public void Validator_RejectsOwnerIdOnOrganizationOwnedAndInvalidSubgrids()
    {
        var schema = SchemaService.Load(UiSchemaPath);
        schema.Forms.Single(f => f.Table == "requesttype").Tabs[0].Sections[0].Fields.Add("ownerid");
        Assert.Throws<SchemaException>(() => new SchemaValidator(schema).Validate());

        var schema2 = SchemaService.Load(UiSchemaPath);
        schema2.Forms.Single(f => f.Table == "request").Tabs[1].Sections[0].Subgrids[0].View = "NonExistentView";
        Assert.Throws<SchemaException>(() => new SchemaValidator(schema2).Validate());

        var schema3 = SchemaService.Load(UiSchemaPath);
        schema3.Forms.Single(f => f.Table == "request").Tabs[1].Sections[0].Subgrids[0].Relationship = "workitem_workreport";
        Assert.Throws<SchemaException>(() => new SchemaValidator(schema3).Validate());
    }

    [Fact]
    public void FetchXml_ResolvesChoicesAntiJoinsActorOperatorsAndExcludesSensitiveColumns()
    {
        var schema = SchemaService.Load(UiSchemaPath);
        var xml = new ComponentXml(schema, MockResolveChoice);

        // 1. Requests Pending Assignment: Submitted + outer anti-join on Officer/Active + distinct
        var pendingView = schema.Views.Single(v => v.Name == "RequestsPendingAssignment");
        var (pendingFetch, pendingLayout) = xml.View(pendingView, 10001);
        Assert.Equal("true", pendingFetch.Attribute("distinct")?.Value);
        var rootConditions = pendingFetch.Element("entity")!.Element("filter")!.Elements("condition").ToList();
        Assert.Contains(rootConditions, c => c.Attribute("attribute")?.Value == "al_requeststatus" && c.Attribute("value")?.Value == "120910001");
        Assert.Contains(rootConditions, c => c.Attribute("entityname")?.Value == "active_officer_asgn" && c.Attribute("attribute")?.Value == "al_assignmentid" && c.Attribute("operator")?.Value == "null");
        var link = pendingFetch.Element("entity")!.Element("link-entity")!;
        Assert.Equal("outer", link.Attribute("link-type")?.Value);
        Assert.Equal("al_assignment", link.Attribute("name")?.Value);
        Assert.Equal(2, link.Element("filter")!.Elements("condition").Count());
        Assert.Equal("al_requestid", pendingLayout.Element("row")!.Attribute("id")?.Value);

        // 2. My Requests vs My Team Requests: distinct actor operators
        var (myReqFetch, _) = xml.View(schema.Views.Single(v => v.Name == "MyRequests"), 10001);
        Assert.Contains(myReqFetch.Descendants("condition"), c => c.Attribute("attribute")?.Value == "ownerid" && c.Attribute("operator")?.Value == "eq-userid");
        var (myTeamFetch, _) = xml.View(schema.Views.Single(v => v.Name == "MyTeamRequests"), 10001);
        Assert.Contains(myTeamFetch.Descendants("condition"), c => c.Attribute("attribute")?.Value == "ownerid" && c.Attribute("operator")?.Value == "eq-userteams");

        // 3. Open Requests: explicit 11-state IN filter (excludes Draft 120910000 and Closed 120910012)
        var (openFetch, _) = xml.View(schema.Views.Single(v => v.Name == "OpenRequests"), 10001);
        var openInValues = openFetch.Descendants("condition").Single(c => c.Attribute("operator")?.Value == "in")
            .Elements("value").Select(v => v.Value).ToList();
        Assert.Equal(11, openInValues.Count);
        Assert.DoesNotContain("120910000", openInValues); // Draft excluded
        Assert.DoesNotContain("120910012", openInValues); // Closed excluded

        // 4. My Active Work Items: eq-useroruserteams + explicit non-terminal statuses (excludes Accepted & Cancelled)
        var (myWiFetch, _) = xml.View(schema.Views.Single(v => v.Name == "MyActiveWorkItems"), 10002);
        Assert.Contains(myWiFetch.Descendants("condition"), c => c.Attribute("attribute")?.Value == "ownerid" && c.Attribute("operator")?.Value == "eq-useroruserteams");
        var wiValues = myWiFetch.Descendants("condition").Single(c => c.Attribute("operator")?.Value == "in")
            .Elements("value").Select(v => v.Value).ToList();
        Assert.Equal(5, wiValues.Count);
        Assert.DoesNotContain("120910005", wiValues); // Accepted excluded
        Assert.DoesNotContain("120910006", wiValues); // Cancelled excluded

        // 5. Work Items Awaiting Review: inner join on submitted workreport + distinct
        var (awaitRevFetch, _) = xml.View(schema.Views.Single(v => v.Name == "WorkItemsAwaitingReview"), 10002);
        Assert.Equal("true", awaitRevFetch.Attribute("distinct")?.Value);
        Assert.Equal("inner", awaitRevFetch.Element("entity")!.Element("link-entity")!.Attribute("link-type")?.Value);

        // 6. Operational lists must not expose internal notes, error details, or recipient emails
        foreach (var v in schema.Views)
        {
            var (_, layout) = xml.View(v, 10001);
            var cellNames = layout.Descendants("cell").Select(c => c.Attribute("name")!.Value).ToHashSet();
            Assert.DoesNotContain("al_internalnotes", cellNames);
            Assert.DoesNotContain("al_errordetail", cellNames);
            Assert.DoesNotContain("al_recipientemail", cellNames);
        }

        // 7. Reject unknown symbolic choice label offline
        var badSchema = SchemaService.Load(UiSchemaPath);
        badSchema.Views.Single(v => v.Name == "ClosedRequests").Filter[0].ChoiceOption = "NonExistentStatus";
        Assert.Throws<SchemaException>(() => new SchemaValidator(badSchema).Validate());
    }

    [Fact]
    public void FormSemanticComparison_IgnoresVolatileGuidsAndSpacerCellsButDetectsRealChanges()
    {
        var schema = SchemaService.Load(UiSchemaPath);
        var viewGuid = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");
        var xml = new ComponentXml(schema, MockResolveChoice, (_, _) => viewGuid);
        var formDef = schema.Forms.Single(f => f.Table == "request");

        var form1 = xml.Form(formDef);
        var form2 = xml.Form(formDef); // Different random cell/tab/section GUIDs

        // Simulate Dataverse wrapping with header + empty spacer cell on save
        form2.Add(new XElement("header", new XAttribute("id", Guid.NewGuid().ToString("B"))));
        form2.Descendants("row").First().Add(new XElement("cell", new XAttribute("id", Guid.NewGuid().ToString("B")), new XAttribute("showlabel", "false")));

        Assert.True(XNode.DeepEquals(
            ComponentXml.NormalizeFormSemantics(form1),
            ComponentXml.NormalizeFormSemantics(form2)));

        // Mutate a real semantic property (unlock requeststatus) -> MUST be detected!
        form2.Descendants("control").First(c => c.Attribute("datafieldname")?.Value == "al_requeststatus")
            .SetAttributeValue("disabled", "false");

        Assert.False(XNode.DeepEquals(
            ComponentXml.NormalizeFormSemantics(form1),
            ComponentXml.NormalizeFormSemantics(form2)));
    }

    [Fact]
    public void UserInterfaceProvisioning_IsIdempotentRequiresApprovalForUpdatesAndBlocksManagedConflicts()
    {
        var schema = new SchemaDefinition
        {
            Solution = new() { Name = "CaseFlow", Prefix = "al", Publisher = "Allsetic" },
            Tables =
            [
                new()
                {
                    Name = "request",
                    DisplayName = "Request",
                    PluralName = "Requests",
                    PrimaryName = "name",
                    PrimaryNameDisplayName = "Name",
                    Columns = [new() { Name = "code", DisplayName = "Code", Type = "String", MaxLength = 50 }]
                }
            ],
            Views =
            [
                new() { Name = "AllReqs", Table = "request", DisplayName = "CaseFlow - All Reqs", Type = "Public", Columns = ["name", "code"] }
            ],
            Forms =
            [
                new()
                {
                    Name = "ReqMain",
                    Table = "request",
                    Type = "Main",
                    DisplayName = "CaseFlow Request Main",
                    Tabs = [new() { Name = "t1", DisplayName = "General", Sections = [new() { Name = "s1", DisplayName = "Details", Fields = ["name", "code"], ReadOnly = ["code"] }] }]
                }
            ]
        };

        var fake = new UiFakeOrgService();
        var svc = new ProvisioningService(fake);

        // 1st apply: creates View + Form
        svc.Execute(schema, apply: true);
        Assert.Equal(2, fake.CreateCount);
        Assert.Equal(0, fake.UpdateCount);

        // 2nd apply: idempotent (0 creates, 0 updates)
        svc.Execute(schema, apply: true);
        Assert.Equal(2, fake.CreateCount);
        Assert.Equal(0, fake.UpdateCount);

        // Semantic change on Form (remove readOnly on code): blocked without --approve-updates
        schema.Forms[0].Tabs[0].Sections[0].ReadOnly.Clear();
        Assert.Throws<SchemaException>(() => svc.Execute(schema, apply: true, approve: false));
        Assert.Equal(0, fake.UpdateCount);

        // With --approve-updates: updates Form in-place (never delete + recreate!)
        svc.Execute(schema, apply: true, approve: true);
        Assert.Equal(2, fake.CreateCount);
        Assert.Equal(1, fake.UpdateCount);

        // Managed form conflict: blocks apply even with --approve-updates
        fake.MarkFormManaged();
        schema.Forms[0].Tabs[0].Sections[0].ReadOnly.Add("code");
        Assert.Throws<SchemaException>(() => svc.Execute(schema, apply: true, approve: true));
    }

    sealed class UiFakeOrgService : IOrganizationService
    {
        public int CreateCount, UpdateCount;
        Entity? savedView;
        Entity? savedForm;

        public void MarkFormManaged() => savedForm!["ismanaged"] = true;

        public OrganizationResponse Execute(OrganizationRequest request)
        {
            switch (request)
            {
                case RetrieveAllEntitiesRequest:
                    return new RetrieveAllEntitiesResponse
                    {
                        Results = { ["EntityMetadata"] = new[] { BuildReqMeta() } }
                    };
                case RetrieveEntityRequest:
                    return new RetrieveEntityResponse { Results = { ["EntityMetadata"] = BuildReqMeta() } };
                case CreateRequest create:
                    CreateCount++;
                    var e = create.Target;
                    e.Id = Guid.NewGuid();
                    e["ismanaged"] = false;
                    e["isdefault"] = false;
                    if (e.LogicalName == "savedquery")
                    {
                        // Simulate Dataverse injecting savedqueryid onto <fetch> on save
                        var fxml = XElement.Parse((string)e["fetchxml"]);
                        fxml.SetAttributeValue("savedqueryid", e.Id.ToString());
                        e["fetchxml"] = fxml.ToString(SaveOptions.DisableFormatting);
                        savedView = e;
                    }
                    if (e.LogicalName == "systemform") savedForm = e;
                    return new CreateResponse { Results = { ["id"] = e.Id } };
                case UpdateRequest update:
                    UpdateCount++;
                    if (update.Target.LogicalName == "systemform")
                        savedForm!["formxml"] = update.Target["formxml"];
                    return new UpdateResponse();
                default:
                    throw new InvalidOperationException(request.RequestName);
            }
        }

        private static EntityMetadata BuildReqMeta()
        {
            var meta = new EntityMetadata
            {
                LogicalName = "al_request",
                SchemaName = "al_request",
                OwnershipType = OwnershipTypes.UserOwned,
                DisplayName = new Label("Request", 1033),
                DisplayCollectionName = new Label("Requests", 1033)
            };
            typeof(EntityMetadata).GetProperty("PrimaryNameAttribute")!.SetValue(meta, "al_name");
            typeof(EntityMetadata).GetProperty("ObjectTypeCode")!.SetValue(meta, 10050);
            var codeAttr = new StringAttributeMetadata { SchemaName = "al_code", MaxLength = 50, DisplayName = new Label("Code", 1033) };
            typeof(AttributeMetadata).GetProperty("LogicalName")!.SetValue(codeAttr, "al_code");
            typeof(EntityMetadata).GetProperty("Attributes")!.SetValue(meta, new AttributeMetadata[] { codeAttr });
            return meta;
        }

        public EntityCollection RetrieveMultiple(QueryBase query)
        {
            var q = (QueryExpression)query;
            var rows = new EntityCollection();
            if (q.EntityName == "solution")
                rows.Entities.Add(new Entity("solution", Guid.NewGuid()) { ["uniquename"] = "CaseFlow", ["ismanaged"] = false, ["publisherid"] = new EntityReference("publisher", Guid.NewGuid()) });
            else if (q.EntityName == "savedquery" && savedView != null)
                rows.Entities.Add(savedView);
            else if (q.EntityName == "systemform" && savedForm != null)
                rows.Entities.Add(savedForm);
            return rows;
        }

        public Entity Retrieve(string entityName, Guid id, ColumnSet columnSet) =>
            new(entityName, id) { ["customizationprefix"] = "al", ["uniquename"] = "Allsetic", ["friendlyname"] = "Allsetic" };

        public Guid Create(Entity entity) => throw new InvalidOperationException();
        public void Delete(string entityName, Guid id) => throw new InvalidOperationException();
        public void Update(Entity entity) => throw new InvalidOperationException();
        public void Associate(string entityName, Guid entityId, Relationship relationship, EntityReferenceCollection relatedEntities) => throw new InvalidOperationException();
        public void Disassociate(string entityName, Guid entityId, Relationship relationship, EntityReferenceCollection relatedEntities) => throw new InvalidOperationException();
    }
}
