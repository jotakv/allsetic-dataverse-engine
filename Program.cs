using Microsoft.Crm.Sdk.Messages;
using Microsoft.Extensions.Configuration;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Metadata;
using Microsoft.Xrm.Sdk.Query;
using System.Diagnostics;
using System.ServiceModel;
using System.Text.RegularExpressions;
using System.Xml.Linq;

var sw = Stopwatch.StartNew();
var cli = args.ToList();
var command = cli.FirstOrDefault()?.ToLowerInvariant() ?? "";
var jsonMode = cli.Remove("--json");
var approve = cli.Remove("--approve-updates");
string? environment = null;

// In --json mode stdout must carry only the JSON envelope. Keep the real stdout for
// the envelope and route any incidental Console.Out writes (service progress lines,
// connection banner) to stderr so they cannot corrupt the machine-readable output.
var jsonOut = Console.Out;
if (jsonMode)
    Console.SetOut(Console.Error);

try
{
    for (var i = 0; i < cli.Count - 1; i++)
    {
        if (cli[i] is "--env" or "--environment" or "-e")
        {
            environment = cli[i + 1];
            SchemaValidator.Check(!string.IsNullOrWhiteSpace(environment), "Missing environment");
            cli.RemoveRange(i, 2);
            break;
        }
    }

    SchemaValidator.Check(
        (!approve || command == "apply") &&
        (!jsonMode || command is "validate" or "plan" or "diff" or "apply" or "verify" or "inspect") &&
        (command == "connect" && cli.Count == 1 ||
         cli.Count == 2 && command is "validate" or "plan" or "diff" or "apply" or "verify" or "inspect" or "export" or "publish"),
        "Usage: connect | validate/plan/diff/apply/verify <yaml> | inspect/export/publish <solution> [--approve-updates for apply] [--json] [--env name]");

    var envLabel = string.IsNullOrWhiteSpace(environment) ? "local" : environment;
    SchemaDefinition? schema = null;
    if (command is "validate" or "plan" or "diff" or "apply" or "verify")
    {
        schema = SchemaService.Load(cli[1]);
        new SchemaValidator(schema).Validate();
        if (command == "validate")
        {
            if (jsonMode)
            {
                var res = new EngineResult
                {
                    Success = true,
                    ExitCode = 0,
                    Operation = "validate",
                    Environment = envLabel,
                    RuntimeVerified = false,
                    Dependencies = string.IsNullOrWhiteSpace(schema.Solution.Name) ? [] : [$"solution:{schema.Solution.Name}"],
                    Evidence = new()
                    {
                        ["schemaPath"] = cli[1],
                        ["solution"] = schema.Solution.Name,
                        ["prefix"] = schema.Solution.Prefix,
                        ["tables"] = schema.Tables.Count,
                        ["choices"] = schema.Choices.Count,
                        ["relationships"] = schema.Relationships.Count,
                        ["keys"] = schema.Keys.Count,
                        ["forms"] = schema.Forms.Count,
                        ["views"] = schema.Views.Count,
                        ["securityRoles"] = schema.SecurityRoles.Count,
                        ["environmentVariables"] = schema.EnvironmentVariables.Count,
                        ["modelDrivenApps"] = schema.ModelDrivenApps.Count
                    },
                    DurationMs = sw.ElapsedMilliseconds
                };
                jsonOut.WriteLine(res.ToJson());
            }
            else
            {
                Console.WriteLine("Valid schema (offline)");
            }
            return 0;
        }
    }

    if (command is "inspect" or "publish" or "export")
        SchemaValidator.Check(Regex.IsMatch(cli[1], "^[a-zA-Z][a-zA-Z0-9_]*$"), "Invalid solution name");

    var configuration = DataverseConnection.LoadConfiguration(environment);
    var dvSettings = configuration.GetSection("Dataverse").Get<DataverseSettings>() ?? new();
    var execution = configuration.GetSection("Execution").Get<ExecutionSettings>() ?? new();
    using var client = await DataverseConnection.ConnectAsync(configuration, bannerWriter: jsonMode ? Console.Error : Console.Out);

    if (command == "connect")
    {
        var who = (WhoAmIResponse)client.Execute(new WhoAmIRequest());
        Console.WriteLine($"User ID: {who.UserId}\nOrganization ID: {who.OrganizationId}\nBusiness Unit ID: {who.BusinessUnitId}");
        return 0;
    }

    if (command == "inspect")
    {
        var sol = new SolutionService(client).InspectSolution(new SolutionDefinition { Name = cli[1] });
        if (jsonMode)
        {
            var res = new EngineResult
            {
                Success = true,
                ExitCode = 0,
                Operation = "inspect",
                Environment = envLabel,
                RuntimeVerified = true,
                Dependencies = [$"solution:{sol.UniqueName}"],
                Evidence = new()
                {
                    ["solutionId"] = sol.SolutionId,
                    ["uniqueName"] = sol.UniqueName,
                    ["friendlyName"] = sol.FriendlyName,
                    ["isManaged"] = sol.IsManaged,
                    ["publisherName"] = sol.PublisherName,
                    ["prefix"] = sol.Prefix,
                    ["optionValuePrefix"] = sol.OptionValuePrefix,
                    ["entityCount"] = sol.EntityIds.Count,
                    ["optionSetCount"] = sol.OptionSetIds.Count,
                    ["roleCount"] = sol.RoleIds.Count,
                    ["formCount"] = sol.FormIds.Count,
                    ["viewCount"] = sol.ViewIds.Count,
                    ["environmentVariableDefinitionCount"] = sol.EnvironmentVariableDefinitionIds.Count,
                    ["environmentVariableValueCount"] = sol.EnvironmentVariableValueIds.Count,
                    ["appModuleCount"] = sol.AppModuleIds.Count,
                    ["siteMapCount"] = sol.SiteMapIds.Count
                },
                DurationMs = sw.ElapsedMilliseconds
            };
            jsonOut.WriteLine(res.ToJson());
        }
        else
        {
            Console.WriteLine($"Solution: {sol.UniqueName} ({sol.FriendlyName}) | Id={sol.SolutionId} | Managed={sol.IsManaged} | Publisher={sol.PublisherName} | Prefix={sol.Prefix}");
            Console.WriteLine($"Components: Entities={sol.EntityIds.Count}, Choices={sol.OptionSetIds.Count}, Roles={sol.RoleIds.Count}, Forms={sol.FormIds.Count}, Views={sol.ViewIds.Count}, EnvVarDefs={sol.EnvironmentVariableDefinitionIds.Count}, EnvVarVals={sol.EnvironmentVariableValueIds.Count}, AppModules={sol.AppModuleIds.Count}, SiteMaps={sol.SiteMapIds.Count}");
        }
        return 0;
    }

    if (command is "publish" or "export")
    {
        new SolutionService(client).Process(cli[1], command == "export");
        return 0;
    }

    if (command == "verify")
    {
        var (missing, present, solutionName) = VerifySchema(client, schema!, quiet: jsonMode);
        var exitCode = missing.Count > 0 ? 2 : 0;
        if (jsonMode)
        {
            var res = new EngineResult
            {
                Success = exitCode == 0,
                ExitCode = exitCode,
                Operation = "verify",
                Environment = envLabel,
                RuntimeVerified = true,
                Dependencies = [$"solution:{solutionName}"],
                Summary = new EngineSummary { Unchanged = present, Blocked = missing },
                Warnings = missing.Count > 0 ? [$"{missing.Count} declared component(s) missing or drifted"] : [],
                Evidence = new() { ["schemaPath"] = cli[1], ["solution"] = solutionName },
                DurationMs = sw.ElapsedMilliseconds
            };
            jsonOut.WriteLine(res.ToJson());
        }
        return exitCode;
    }

    if (command == "apply")
    {
        var who = (WhoAmIResponse)client.Execute(new WhoAmIRequest());
        EnvironmentGuard.ValidateForApply(dvSettings, execution, who.OrganizationId);
    }

    var envVarOverrides = DataverseConnection.BindEnvironmentVariableOverrides(configuration);
    ChangePlan plan;
    try
    {
        plan = new ProvisioningService(new CustomizationLockRetry(client, TimeSpan.FromMinutes(10), Thread.Sleep)).Execute(
            schema!,
            command == "apply",
            approve,
            execution.PublishAfterApply,
            envVarOverrides,
            quiet: jsonMode);
    }
    catch (SchemaException ex) when (ex.Message is "Resolve conflicts before applying" or "Review diff and use --approve-updates")
    {
        throw new BlockedException(ex.Message);
    }

    var planExit = plan.DetermineExitCode(command == "apply", approve);
    if (jsonMode)
    {
        var warnings = new List<string>();
        if (plan.HasUnapprovedUpdates(approve))
            warnings.Add("Plan contains updates requiring --approve-updates");
        if (plan.HasConflicts)
            warnings.Add("Plan contains conflicts or unsupported updates");

        var res = new EngineResult
        {
            Success = planExit == 0,
            ExitCode = planExit,
            Operation = command,
            Environment = envLabel,
            RuntimeVerified = command == "apply",
            Dependencies = [$"solution:{schema!.Solution.Name}"],
            Summary = plan.ToSummary(),
            Warnings = warnings,
            Evidence = new() { ["schemaPath"] = cli[1], ["solution"] = schema.Solution.Name },
            DurationMs = sw.ElapsedMilliseconds
        };
        jsonOut.WriteLine(res.ToJson());
    }
    return planExit;
}
catch (BlockedException e)
{
    EmitError(jsonOut, jsonMode, command, environment, 2, e.Message, sw.ElapsedMilliseconds);
    return 2;
}
catch (SchemaException e)
{
    EmitError(jsonOut, jsonMode, command, environment, 1, e.Message, sw.ElapsedMilliseconds);
}
catch (FileNotFoundException e)
{
    EmitError(jsonOut, jsonMode, command, environment, 1, $"File missing: {e.FileName}", sw.ElapsedMilliseconds);
}
catch (YamlDotNet.Core.YamlException e)
{
    EmitError(jsonOut, jsonMode, command, environment, 1, $"Invalid YAML at {e.Start}", sw.ElapsedMilliseconds);
}
catch (FaultException<OrganizationServiceFault> e)
{
    EmitError(jsonOut, jsonMode, command, environment, 1, $"Dataverse fault {e.Detail.ErrorCode:X8}, activity {e.Detail.ActivityId}: {e.Detail.Message}", sw.ElapsedMilliseconds);
}
catch (Exception e)
{
    var details = new List<string> { $"Execution failed ({e.GetType().Name}): {e.Message}" };
    var inner = e.InnerException;
    while (inner != null)
    {
        details.Add($"Detail: {inner.Message}");
        inner = inner.InnerException;
    }
    EmitError(jsonOut, jsonMode, command, environment, 1, string.Join(" | ", details), sw.ElapsedMilliseconds);
}
return 1;

static void EmitError(TextWriter jsonOut, bool jsonMode, string command, string? environment, int exitCode, string message, long durationMs)
{
    if (jsonMode)
    {
        var res = new EngineResult
        {
            Success = false,
            ExitCode = exitCode,
            Operation = command,
            Environment = string.IsNullOrWhiteSpace(environment) ? "local" : environment,
            RuntimeVerified = false,
            Errors = [message],
            DurationMs = durationMs
        };
        jsonOut.WriteLine(res.ToJson());
    }
    else
    {
        Console.Error.WriteLine(message);
    }
}

static (List<string> Missing, List<string> Present, string SolutionName) VerifySchema(IOrganizationService client, SchemaDefinition schema, bool quiet)
{
    var missing = new List<string>();
    var present = new List<string>();
    var solSvc = new SolutionService(client);
    var sol = solSvc.InspectSolution(schema.Solution);
    var prefix = schema.Solution.Prefix;

    void Log(string text) { if (!quiet) Console.WriteLine(text); }

    Log("=== SOLUTION ===");
    Log($"SolutionId={sol.SolutionId} | UniqueName={sol.UniqueName} | FriendlyName={sol.FriendlyName} | IsManaged={sol.IsManaged} | Publisher={sol.PublisherName} | Prefix={sol.Prefix} | OptionValuePrefix={sol.OptionValuePrefix}");

    Log($"=== GLOBAL CHOICES ({schema.Choices.Count}) ===");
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
            Log($"CHOICE {logical} | InSolution={inSol} | Id={meta.MetadataId} | Options=[{opts}]");
            present.Add($"choice:{logical}");
        }
        else
        {
            Log($"CHOICE {logical} | MISSING");
            missing.Add($"choice:{logical}");
        }
    }

    var tableIncludeAll = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
    Log($"=== TABLES ({schema.Tables.Count}) ===");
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
            Log($"TABLE {e.LogicalName} | Display={e.DisplayName?.UserLocalizedLabel?.Label} | Ownership={e.OwnershipType} | PrimaryId={e.PrimaryIdAttribute} | PrimaryName={e.PrimaryNameAttribute} | CustomCols={customCols.Count} | InSolution={inSol} | IncludeAllSubcomponents={incAll} | Id={e.MetadataId}");
            present.Add($"table:{e.LogicalName}");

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
                Log($"  COL {a.LogicalName} | Display={a.DisplayName?.UserLocalizedLabel?.Label} | Type={a.AttributeType} | Required={a.RequiredLevel?.Value} | {extra}");
            }

            foreach (var r in e.ManyToOneRelationships.Where(r => r.IsCustomRelationship == true).OrderBy(r => r.SchemaName))
                Log($"  REL {r.SchemaName} | Parent={r.ReferencedEntity} -> Child={r.ReferencingEntity}.{r.ReferencingAttribute} | Delete={r.CascadeConfiguration?.Delete}");

            foreach (var k in (e.Keys ?? Array.Empty<EntityKeyMetadata>()).OrderBy(k => k.LogicalName))
                Log($"  KEY {k.LogicalName} | Cols=[{string.Join("+", k.KeyAttributes ?? [])}] | Status={k.EntityKeyIndexStatus}");
        }
        catch (Exception ex)
        {
            Log($"TABLE {logical} | MISSING ({ex.Message})");
            missing.Add($"table:{logical}");
        }
    }

    if (schema.SecurityRoles.Count > 0)
    {
        Log($"=== SECURITY ROLES ({schema.SecurityRoles.Count}) ===");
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
                Log($"ROLE {roleDef.Name} | MISSING");
                missing.Add($"role:{roleDef.Name}");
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

            Log($"ROLE {roleDef.Name} | Id={roleEntity.Id} | InSolution={inSol} | TotalCaseFlowGrants={privs.Count(p => privilegeLookup.ContainsKey(p.PrivilegeId))}");
            present.Add($"role:{roleDef.Name}");
            foreach (var g in grouped)
            {
                var summary = string.Join(", ", g.OrderBy(x => x.Type.ToString()).Select(x => $"{x.Type}={x.Depth}"));
                Log($"  {g.Key}: {summary}");
            }
        }
    }

    if (schema.Forms.Count > 0)
    {
        Log($"=== FORMS ({schema.Forms.Count}) ===");
        foreach (var f in schema.Forms)
        {
            var table = $"{prefix}_{f.Table}".ToLowerInvariant();
            var name = ComponentXml.Title(f.DisplayName, f.Name);
            int type = f.Type switch { "Main" => 2, "QuickView" => 6, "QuickCreate" => 7, _ => 2 };
            var entity = solSvc.Find("systemform", ["formxml", "ismanaged", "isdefault"], ("objecttypecode", table), ("type", type), ("name", name));
            if (entity == null)
            {
                Log($"FORM {table}.{name} | MISSING");
                missing.Add($"form:{table}.{name}");
                continue;
            }
            var inSolDirect = sol.FormIds.Contains(entity.Id);
            var inSolViaTable = tableIncludeAll.GetValueOrDefault(table);
            var xml = XElement.Parse((string)entity["formxml"]);
            var tabs = xml.Descendants("tab").Count();
            var fields = xml.Descendants("control").Count(c => c.Attribute("datafieldname") != null);
            var readOnlyFields = xml.Descendants("control").Count(c => c.Attribute("datafieldname") != null && string.Equals(c.Attribute("disabled")?.Value, "true", StringComparison.OrdinalIgnoreCase));
            var subgrids = xml.Descendants("control").Count(c => string.Equals(c.Attribute("indicationOfSubgrid")?.Value, "true", StringComparison.OrdinalIgnoreCase));
            Log($"FORM {table}.{name} | Id={entity.Id} | Type={f.Type} | InSolution={inSolDirect || inSolViaTable} (direct={inSolDirect},viaTableAll={inSolViaTable}) | Tabs={tabs} | Fields={fields} | ReadOnly={readOnlyFields} | Subgrids={subgrids}");
            present.Add($"form:{table}.{name}");
        }
    }

    if (schema.Views.Count > 0)
    {
        Log($"=== VIEWS ({schema.Views.Count}) ===");
        foreach (var v in schema.Views)
        {
            var table = $"{prefix}_{v.Table}".ToLowerInvariant();
            var name = ComponentXml.Title(v.DisplayName, v.Name);
            var entity = solSvc.Find("savedquery", ["fetchxml", "layoutxml", "ismanaged", "isdefault"], ("returnedtypecode", table), ("name", name), ("querytype", 0));
            if (entity == null)
            {
                Log($"VIEW {table}.{name} | MISSING");
                missing.Add($"view:{table}.{name}");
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
            Log($"VIEW {table}.{name} | Id={entity.Id} | InSolution={inSolDirect || inSolViaTable} (direct={inSolDirect},viaTableAll={inSolViaTable}) | {fetchCheck}");
            present.Add($"view:{table}.{name}");
        }
    }

    if (schema.Views.Count > 0 || schema.ModelDrivenApps.Count > 0)
    {
        var appQuery = new QueryExpression("solutioncomponent") { ColumnSet = new ColumnSet("objectid") };
        appQuery.Criteria.AddCondition("solutionid", ConditionOperator.Equal, sol.SolutionId);
        appQuery.Criteria.AddCondition("componenttype", ConditionOperator.Equal, 80);
        var apps = client.RetrieveMultiple(appQuery).Entities;
        Log($"=== MODEL-DRIVEN APPS IN SOLUTION: {apps.Count} ===");
        if (schema.ModelDrivenApps.Count > 0)
            new ModelDrivenAppService(client).Verify(schema, sol.AppModuleIds, sol.SiteMapIds, missing, present, Log);
    }

    if (schema.EnvironmentVariables.Count > 0 && !quiet)
    {
        new EnvironmentVariableService(client).Verify(
            schema,
            sol.EnvironmentVariableDefinitionIds,
            sol.EnvironmentVariableValueIds,
            Console.Out);
    }

    return (missing, present, sol.UniqueName);
}
