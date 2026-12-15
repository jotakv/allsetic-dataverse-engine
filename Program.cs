using Microsoft.Crm.Sdk.Messages;
using Microsoft.Extensions.Configuration;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Metadata;
using Microsoft.Xrm.Sdk.Query;
using System.ServiceModel;
using System.Text.RegularExpressions;
using System.Xml.Linq;

try
{
    var cli = args.ToList();
    var command = cli.FirstOrDefault()?.ToLowerInvariant();
    string? environment = null;
    var approve = cli.Remove("--approve-updates");
    if (cli.Count >= 3 && cli[^2] is "--env" or "--environment" or "-e")
    {
        environment = cli[^1];
        SchemaValidator.Check(!string.IsNullOrWhiteSpace(environment), "Missing environment");
        cli.RemoveRange(cli.Count - 2, 2);
    }
    SchemaValidator.Check((!approve || command == "apply") &&
        (command == "connect" && cli.Count == 1 || cli.Count == 2 &&
         command is "validate" or "plan" or "diff" or "apply" or "verify" or "export" or "publish"),
        "Usage: connect | validate/plan/diff/apply/verify <yaml> | export/publish <solution> [--approve-updates for apply] [--env name]");
    SchemaDefinition? schema = null;
    if (command is "validate" or "plan" or "diff" or "apply" or "verify")
    {
        schema = SchemaService.Load(cli[1]);
        new SchemaValidator(schema).Validate();
        if (command == "validate") { Console.WriteLine("Valid schema (offline)"); return 0; }
    }
    if (command is "publish" or "export")
        SchemaValidator.Check(Regex.IsMatch(cli[1], "^[a-zA-Z][a-zA-Z0-9_]*$"), "Invalid solution name");
    var configuration = DataverseConnection.LoadConfiguration(environment);
    using var client = await DataverseConnection.ConnectAsync(configuration);
    if (command == "connect")
    {
        var who = (WhoAmIResponse)client.Execute(new WhoAmIRequest());
        Console.WriteLine($"User ID: {who.UserId}\nOrganization ID: {who.OrganizationId}\nBusiness Unit ID: {who.BusinessUnitId}");
    }
    else if (command is "publish" or "export")
        new SolutionService(client).Process(cli[1], command == "export");
    else if (command == "verify")
        VerifySchema(client, schema!);
    else
    {
        var execution = configuration.GetSection("Execution").Get<ExecutionSettings>() ?? new();
        var envVarOverrides = DataverseConnection.BindEnvironmentVariableOverrides(configuration);
        new ProvisioningService(client).Execute(schema!, command == "apply", approve, execution.PublishAfterApply, envVarOverrides);
    }
    return 0;
}
catch (SchemaException e) { Console.Error.WriteLine(e.Message); }
catch (FileNotFoundException e) { Console.Error.WriteLine($"File missing: {e.FileName}"); }
catch (YamlDotNet.Core.YamlException e) { Console.Error.WriteLine($"Invalid YAML at {e.Start}"); }
catch (FaultException<OrganizationServiceFault> e)
{
    Console.Error.WriteLine($"Dataverse fault {e.Detail.ErrorCode:X8}, activity {e.Detail.ActivityId}: {e.Detail.Message}");
}
catch (Exception e)
{
    Console.Error.WriteLine($"Execution failed ({e.GetType().Name}): {e.Message}");
    var inner = e.InnerException;
    while (inner != null)
    {
        Console.Error.WriteLine($"  Detail: {inner.Message}");
        inner = inner.InnerException;
    }
}
return 1;

static void VerifySchema(IOrganizationService client, SchemaDefinition schema)
{
    var solSvc = new SolutionService(client);
    var sol = solSvc.InspectSolution(schema.Solution);
    var prefix = schema.Solution.Prefix;

    Console.WriteLine("=== SOLUTION ===");
    Console.WriteLine($"SolutionId={sol.SolutionId} | UniqueName={sol.UniqueName} | FriendlyName={sol.FriendlyName} | IsManaged={sol.IsManaged} | Publisher={sol.PublisherName} | Prefix={sol.Prefix} | OptionValuePrefix={sol.OptionValuePrefix}");

    Console.WriteLine($"=== GLOBAL CHOICES ({schema.Choices.Count}) ===");
    var allSets = ((RetrieveAllOptionSetsResponse)client.Execute(new RetrieveAllOptionSetsRequest
    {
        RetrieveAsIfPublished = true
    })).OptionSetMetadata.OfType<OptionSetMetadata>().ToDictionary(o => o.Name, StringComparer.OrdinalIgnoreCase);

    foreach (var c in schema.Choices)
    {
        var logical = $"{prefix}_{c.Name}".ToLowerInvariant();
        if (allSets.TryGetValue(logical, out var meta))
        {
            var inSol = meta.MetadataId.HasValue && sol.OptionSetIds.Contains(meta.MetadataId.Value);
            var opts = string.Join(", ", meta.Options.Select(o => $"{o.Label?.UserLocalizedLabel?.Label}({o.Value})"));
            Console.WriteLine($"CHOICE {logical} | InSolution={inSol} | Id={meta.MetadataId} | Options=[{opts}]");
        }
        else
        {
            Console.WriteLine($"CHOICE {logical} | MISSING");
        }
    }

    var tableIncludeAll = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
    Console.WriteLine($"=== TABLES ({schema.Tables.Count}) ===");
    foreach (var t in schema.Tables)
    {
        var logical = $"{prefix}_{t.Name}".ToLowerInvariant();
        try
        {
            var e = ((RetrieveEntityResponse)client.Execute(new RetrieveEntityRequest
            {
                LogicalName = logical,
                EntityFilters = EntityFilters.All,
                RetrieveAsIfPublished = true
            })).EntityMetadata;

            var inSol = e.MetadataId.HasValue && sol.EntityIds.Contains(e.MetadataId.Value);
            var incAll = e.MetadataId.HasValue && sol.EntityIncludeAllIds.Contains(e.MetadataId.Value);
            tableIncludeAll[logical] = incAll;
            var customCols = e.Attributes.Where(a => a.IsCustomAttribute == true && a.AttributeOf == null).OrderBy(a => a.LogicalName).ToList();
            Console.WriteLine($"TABLE {e.LogicalName} | Display={e.DisplayName?.UserLocalizedLabel?.Label} | Ownership={e.OwnershipType} | PrimaryId={e.PrimaryIdAttribute} | PrimaryName={e.PrimaryNameAttribute} | CustomCols={customCols.Count} | InSolution={inSol} | IncludeAllSubcomponents={incAll} | Id={e.MetadataId}");

            foreach (var a in customCols)
            {
                var extra = a switch
                {
                    StringAttributeMetadata s when !string.IsNullOrWhiteSpace(s.AutoNumberFormat) => $"AutoNumber={s.AutoNumberFormat},MaxLen={s.MaxLength}",
                    StringAttributeMetadata s => $"MaxLen={s.MaxLength},Format={s.FormatName?.Value ?? s.Format?.ToString()}",
                    MemoAttributeMetadata m => $"MaxLen={m.MaxLength}",
                    DateTimeAttributeMetadata d => $"Format={d.Format},Behavior={d.DateTimeBehavior?.Value}",
                    PicklistAttributeMetadata p when p.OptionSet?.IsGlobal == true => $"GlobalChoice={p.OptionSet.Name},Default={p.DefaultFormValue}",
                    PicklistAttributeMetadata p => $"LocalChoice=[{string.Join(",", p.OptionSet?.Options.Select(o => $"{o.Label?.UserLocalizedLabel?.Label}({o.Value})") ?? [])}]",
                    LookupAttributeMetadata l => $"Targets=[{string.Join(",", l.Targets ?? [])}]",
                    _ => ""
                };
                Console.WriteLine($"  COL {a.LogicalName} | Display={a.DisplayName?.UserLocalizedLabel?.Label} | Type={a.AttributeType} | Required={a.RequiredLevel?.Value} | {extra}");
            }

            foreach (var r in e.ManyToOneRelationships.Where(r => r.IsCustomRelationship == true).OrderBy(r => r.SchemaName))
            {
                Console.WriteLine($"  REL {r.SchemaName} | Parent={r.ReferencedEntity} -> Child={r.ReferencingEntity}.{r.ReferencingAttribute} | Delete={r.CascadeConfiguration?.Delete}");
            }

            foreach (var k in (e.Keys ?? Array.Empty<EntityKeyMetadata>()).OrderBy(k => k.LogicalName))
            {
                Console.WriteLine($"  KEY {k.LogicalName} | Cols=[{string.Join("+", k.KeyAttributes ?? [])}] | Status={k.EntityKeyIndexStatus}");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"TABLE {logical} | MISSING ({ex.Message})");
        }
    }

    if (schema.SecurityRoles.Count > 0)
    {
        Console.WriteLine($"=== SECURITY ROLES ({schema.SecurityRoles.Count}) ===");
        var rootBu = solSvc.Find("businessunit", [], ("parentbusinessunitid", null));
        var privilegeLookup = new Dictionary<Guid, (string Table, PrivilegeType Type)>();

        foreach (var t in schema.Tables)
        {
            var logical = $"{prefix}_{t.Name}".ToLowerInvariant();
            var e = ((RetrieveEntityResponse)client.Execute(new RetrieveEntityRequest
            {
                LogicalName = logical,
                EntityFilters = EntityFilters.Privileges,
                RetrieveAsIfPublished = true
            })).EntityMetadata;
            foreach (var p in e.Privileges ?? [])
                privilegeLookup[p.PrivilegeId] = (logical, p.PrivilegeType);
        }

        foreach (var roleDef in schema.SecurityRoles)
        {
            var unit = roleDef.BusinessUnit ?? rootBu?.Id;
            var roleEntity = solSvc.Find("role", ["name", "ismanaged"], ("name", roleDef.Name), ("businessunitid", unit));
            if (roleEntity == null)
            {
                Console.WriteLine($"ROLE {roleDef.Name} | MISSING");
                continue;
            }

            var inSol = sol.RoleIds.Contains(roleEntity.Id);
            var privs = ((RetrieveRolePrivilegesRoleResponse)client.Execute(
                new RetrieveRolePrivilegesRoleRequest { RoleId = roleEntity.Id })).RolePrivileges;

            var grouped = privs
                .Where(p => privilegeLookup.ContainsKey(p.PrivilegeId))
                .Select(p => (privilegeLookup[p.PrivilegeId].Table, privilegeLookup[p.PrivilegeId].Type, p.Depth))
                .GroupBy(x => x.Table)
                .OrderBy(g => g.Key);

            Console.WriteLine($"ROLE {roleDef.Name} | Id={roleEntity.Id} | InSolution={inSol} | TotalCaseFlowGrants={privs.Count(p => privilegeLookup.ContainsKey(p.PrivilegeId))}");
            foreach (var g in grouped)
            {
                var summary = string.Join(", ", g.OrderBy(x => x.Type.ToString()).Select(x => $"{x.Type}={x.Depth}"));
                Console.WriteLine($"  {g.Key}: {summary}");
            }
        }
    }

    if (schema.Forms.Count > 0)
    {
        Console.WriteLine($"=== FORMS ({schema.Forms.Count}) ===");
        foreach (var f in schema.Forms)
        {
            var table = $"{prefix}_{f.Table}".ToLowerInvariant();
            var name = ComponentXml.Title(f.DisplayName, f.Name);
            int type = f.Type switch { "Main" => 2, "QuickView" => 6, "QuickCreate" => 7, _ => 2 };
            var entity = solSvc.Find("systemform", ["formxml", "ismanaged", "isdefault"], ("objecttypecode", table), ("type", type), ("name", name));
            if (entity == null)
            {
                Console.WriteLine($"FORM {table}.{name} | MISSING");
                continue;
            }
            var inSolDirect = sol.FormIds.Contains(entity.Id);
            var inSolViaTable = tableIncludeAll.GetValueOrDefault(table);
            var xml = XElement.Parse((string)entity["formxml"]);
            var tabs = xml.Descendants("tab").Count();
            var fields = xml.Descendants("control").Count(c => c.Attribute("datafieldname") != null);
            var readOnlyFields = xml.Descendants("control").Count(c => c.Attribute("datafieldname") != null && string.Equals(c.Attribute("disabled")?.Value, "true", StringComparison.OrdinalIgnoreCase));
            var subgrids = xml.Descendants("control").Count(c => string.Equals(c.Attribute("indicationOfSubgrid")?.Value, "true", StringComparison.OrdinalIgnoreCase));
            Console.WriteLine($"FORM {table}.{name} | Id={entity.Id} | Type={f.Type} | InSolution={inSolDirect || inSolViaTable} (direct={inSolDirect},viaTableAll={inSolViaTable}) | Tabs={tabs} | Fields={fields} | ReadOnly={readOnlyFields} | Subgrids={subgrids}");
        }
    }

    if (schema.Views.Count > 0)
    {
        Console.WriteLine($"=== VIEWS ({schema.Views.Count}) ===");
        foreach (var v in schema.Views)
        {
            var table = $"{prefix}_{v.Table}".ToLowerInvariant();
            var name = ComponentXml.Title(v.DisplayName, v.Name);
            var entity = solSvc.Find("savedquery", ["fetchxml", "layoutxml", "ismanaged", "isdefault"], ("returnedtypecode", table), ("name", name), ("querytype", 0));
            if (entity == null)
            {
                Console.WriteLine($"VIEW {table}.{name} | MISSING");
                continue;
            }
            var inSolDirect = sol.ViewIds.Contains(entity.Id);
            var inSolViaTable = tableIncludeAll.GetValueOrDefault(table);
            var fetchXml = entity.GetAttributeValue<string>("fetchxml") ?? "";
            string fetchCheck;
            try
            {
                var doc = XElement.Parse(fetchXml);
                doc.SetAttributeValue("top", "1");
                var rows = client.RetrieveMultiple(new FetchExpression(doc.ToString(SaveOptions.DisableFormatting)));
                fetchCheck = $"FetchOK(rows={rows.Entities.Count})";
            }
            catch (Exception ex)
            {
                fetchCheck = $"FetchERR({ex.Message})";
            }
            Console.WriteLine($"VIEW {table}.{name} | Id={entity.Id} | InSolution={inSolDirect || inSolViaTable} (direct={inSolDirect},viaTableAll={inSolViaTable}) | {fetchCheck}");
        }

        // Check if any Model-driven App exists in CaseFlow solution (componenttype=80)
        var appQuery = new QueryExpression("solutioncomponent") { ColumnSet = new ColumnSet("objectid") };
        appQuery.Criteria.AddCondition("solutionid", ConditionOperator.Equal, sol.SolutionId);
        appQuery.Criteria.AddCondition("componenttype", ConditionOperator.Equal, 80);
        var apps = client.RetrieveMultiple(appQuery).Entities;
        Console.WriteLine($"=== MODEL-DRIVEN APPS IN SOLUTION: {apps.Count} ===");
    }

    if (schema.EnvironmentVariables.Count > 0)
    {
        new EnvironmentVariableService(client).Verify(
            schema,
            sol.EnvironmentVariableDefinitionIds,
            sol.EnvironmentVariableValueIds,
            Console.Out);
    }
}
