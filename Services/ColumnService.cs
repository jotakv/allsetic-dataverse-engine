using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Metadata;

public class ColumnService
{
    private readonly IOrganizationService _service;

    public ColumnService(IOrganizationService service)
    {
        _service = service;
    }

    public void Create(
        string tableLogicalName,
        AttributeMetadata metadata,
        string solutionName)
    {
        var request = new CreateAttributeRequest
        {
            EntityName = tableLogicalName,
            Attribute = metadata,
            SolutionUniqueName = solutionName
        };

        _service.Execute(request);

        Console.WriteLine(
            $"[CREATED COLUMN] {tableLogicalName}.{metadata.SchemaName}");
    }
}
