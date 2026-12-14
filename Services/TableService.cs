using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Metadata;

public class TableService
{
    private readonly IOrganizationService _service;

    public TableService(IOrganizationService service)
    {
        _service = service;
    }

    public static OwnershipTypes ParseOwnership(string? ownership)
    {
        if (string.IsNullOrWhiteSpace(ownership))
            return OwnershipTypes.UserOwned;

        return ownership.Trim().ToLowerInvariant() switch
        {
            "userowned" or "user" or "userorteam" => OwnershipTypes.UserOwned,
            "organizationowned" or "organization" or "org" => OwnershipTypes.OrganizationOwned,
            _ => throw new NotSupportedException($"Unsupported ownership type: '{ownership}'.")
        };
    }

    public static CreateEntityRequest BuildCreateRequest(
        TableDefinition table,
        SolutionDefinition solution,
        int languageCode)
    {
        var primaryDisplay = string.IsNullOrWhiteSpace(table.PrimaryNameDisplayName)
            ? table.PrimaryName
            : table.PrimaryNameDisplayName;

        return new CreateEntityRequest
        {
            Entity = new EntityMetadata
            {
                SchemaName = $"{solution.Prefix}_{table.Name}",
                DisplayName = new Label(table.DisplayName, languageCode),
                DisplayCollectionName = new Label(table.PluralName, languageCode),
                OwnershipType = ParseOwnership(table.Ownership),
                IsQuickCreateEnabled = table.QuickCreate,
                IsActivity = false
            },
            PrimaryAttribute = new StringAttributeMetadata
            {
                SchemaName = $"{solution.Prefix}_{table.PrimaryName}",
                DisplayName = new Label(primaryDisplay, languageCode),
                MaxLength = table.PrimaryNameMaxLength > 0 ? table.PrimaryNameMaxLength : 200,
                RequiredLevel = new AttributeRequiredLevelManagedProperty(
                    table.PrimaryNameRequired
                        ? AttributeRequiredLevel.ApplicationRequired
                        : AttributeRequiredLevel.None)
            },
            SolutionUniqueName = solution.Name
        };
    }

    public void Create(
        TableDefinition table,
        SolutionDefinition solution,
        int languageCode)
    {
        var request = BuildCreateRequest(table, solution, languageCode);
        _service.Execute(request);
        Console.WriteLine($"[CREATED TABLE] {request.Entity.SchemaName}");
    }
}
