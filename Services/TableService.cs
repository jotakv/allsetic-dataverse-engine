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

    public void Create(
        TableDefinition table,
        SolutionDefinition solution,
        int languageCode)
    {
        var request = new CreateEntityRequest
        {
            Entity = new EntityMetadata
            {
                SchemaName = $"{solution.Prefix}_{table.Name}",
                DisplayName = new Label(table.DisplayName, languageCode),
                DisplayCollectionName = new Label(table.PluralName, languageCode),
                OwnershipType = OwnershipTypes.UserOwned,
                IsQuickCreateEnabled = table.QuickCreate,
                IsActivity = false
            },
            PrimaryAttribute = new StringAttributeMetadata
            {
                SchemaName = $"{solution.Prefix}_{table.PrimaryName}",
                DisplayName = new Label(table.PrimaryName, languageCode),
                MaxLength = 200,
                RequiredLevel = new AttributeRequiredLevelManagedProperty(
                    AttributeRequiredLevel.ApplicationRequired)
            },
            SolutionUniqueName = solution.Name
        };

        _service.Execute(request);

        Console.WriteLine($"[CREATED TABLE] {request.Entity.SchemaName}");
    }
}
