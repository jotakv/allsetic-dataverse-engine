using Microsoft.Crm.Sdk.Messages;
using Microsoft.Extensions.Configuration;
using System.Xml.Linq;

static void PrintUsage()
{
    Console.WriteLine("Usage:");
    Console.WriteLine("  dotnet run -- connect [--env <name>]");
    Console.WriteLine("  dotnet run -- plan <schema.yaml> [--env <name>]");
    Console.WriteLine("  dotnet run -- apply <schema.yaml> [--env <name>]");
}

static bool IsEnvFlag(string arg) =>
    arg == "--env" || arg == "--environment" || arg == "-e";

try
{
    if (args.Length == 0)
    {
        PrintUsage();
        return 1;
    }

    var command = args[0].ToLowerInvariant();
    string? schemaPath = null;
    string? environment = null;

    if (command == "connect")
    {
        if (args.Length == 3 && IsEnvFlag(args[1]) && !string.IsNullOrWhiteSpace(args[2]))
        {
            environment = args[2];
        }
        else if (args.Length != 1)
        {
            PrintUsage();
            return 1;
        }
    }
    else if (command == "plan" || command == "apply")
    {
        if (args.Length < 2)
        {
            PrintUsage();
            return 1;
        }

        schemaPath = args[1];

        if (args.Length == 4 && IsEnvFlag(args[2]) && !string.IsNullOrWhiteSpace(args[3]))
        {
            environment = args[3];
        }
        else if (args.Length != 2)
        {
            PrintUsage();
            return 1;
        }
    }
    else
    {
        PrintUsage();
        return 1;
    }

    var configuration = DataverseConnection.LoadConfiguration(environment);

    if (command == "connect")
    {
        using var connectClient = await DataverseConnection.ConnectAsync(configuration);
        var whoAmI = (WhoAmIResponse)connectClient.Execute(new WhoAmIRequest());

        Console.WriteLine($"User ID: {whoAmI.UserId}");
        Console.WriteLine($"Organization ID: {whoAmI.OrganizationId}");
        Console.WriteLine($"Business Unit ID: {whoAmI.BusinessUnitId}");
        return 0;
    }

    var apply = command == "apply";

    var execution = configuration
        .GetSection("Execution")
        .Get<ExecutionSettings>() ?? new ExecutionSettings();

    var schema = SchemaService.Load(schemaPath!);

    // Basic preflight validation
    if (schema.Version != 1)
        throw new InvalidOperationException("Unsupported schema version.");

    if (string.IsNullOrWhiteSpace(schema.Solution.Name) ||
        string.IsNullOrWhiteSpace(schema.Solution.Prefix))
        throw new InvalidOperationException(
            "Solution name and prefix are required.");

    var tableNames = schema.Tables
        .Select(t => t.Name)
        .ToHashSet(StringComparer.OrdinalIgnoreCase);

    if (tableNames.Count != schema.Tables.Count)
        throw new InvalidOperationException("Duplicate table definitions.");

    foreach (var table in schema.Tables)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            table.PrimaryName
        };

        foreach (var column in table.Columns)
        {
            if (!names.Add(column.Name))
                throw new InvalidOperationException(
                    $"Duplicate column: {column.Name}");

            MetadataFactory.Create(
                column,
                schema.Solution.Prefix,
                schema.LanguageCode);
        }
    }

    foreach (var relationship in schema.Relationships)
    {
        if (relationship.Type != "OneToMany")
            throw new NotSupportedException(
                "Only OneToMany relationships are supported.");

        if (!tableNames.Contains(relationship.Parent) ||
            !tableNames.Contains(relationship.Child))
            throw new InvalidOperationException(
                "Relationship references an undefined table.");
    }

    using var client = await DataverseConnection.ConnectAsync(configuration);

    Console.WriteLine($"Execution mode: {command.ToUpperInvariant()}");

    var provisioner = new ProvisioningService(client);
    provisioner.Execute(schema, apply);

    if (apply && execution.PublishAfterApply)
    {
        var xml = new XElement(
            "importexportxml",
            new XElement(
                "entities",
                schema.Tables.Select(t =>
                    new XElement(
                        "entity",
                        $"{schema.Solution.Prefix}_{t.Name}".ToLowerInvariant()))
            )
        );

        client.Execute(new PublishXmlRequest
        {
            ParameterXml = xml.ToString()
        });

        Console.WriteLine("Customizations published.");
    }

    Console.WriteLine("Execution completed.");
    return 0;
}
catch (Exception ex)
{
    Console.Error.WriteLine($"Execution failed: {ex.Message}");
    var inner = ex.InnerException;
    while (inner != null)
    {
        Console.Error.WriteLine($"  Detail: {inner.Message}");
        inner = inner.InnerException;
    }
    return 1;
}
