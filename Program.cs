using Microsoft.Crm.Sdk.Messages;
using Microsoft.Extensions.Configuration;
using Microsoft.Xrm.Sdk;
using System.ServiceModel;
using System.Text.RegularExpressions;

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
         command is "validate" or "plan" or "diff" or "apply" or "export" or "publish"),
        "Usage: connect | validate/plan/diff/apply <yaml> | export/publish <solution> [--approve-updates for apply] [--env name]");
    SchemaDefinition? schema = null;
    if (command is "validate" or "plan" or "diff" or "apply")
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
    else
    {
        var execution = configuration.GetSection("Execution").Get<ExecutionSettings>() ?? new();
        new ProvisioningService(client).Execute(schema!, command == "apply", approve, execution.PublishAfterApply);
    }
    return 0;
}
catch (SchemaException e) { Console.Error.WriteLine(e.Message); }
catch (FileNotFoundException e) { Console.Error.WriteLine($"File missing: {e.FileName}"); }
catch (YamlDotNet.Core.YamlException e) { Console.Error.WriteLine($"Invalid YAML at {e.Start}"); }
catch (FaultException<OrganizationServiceFault> e)
{
    Console.Error.WriteLine($"Dataverse fault {e.Detail.ErrorCode:X8}, activity {e.Detail.ActivityId}");
}
catch (Exception e) { Console.Error.WriteLine($"Execution failed ({e.GetType().Name}). Check input, configuration and permissions."); }
return 1;
