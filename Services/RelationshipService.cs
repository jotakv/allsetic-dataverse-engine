using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Metadata;

public class RelationshipService
{
    private readonly IOrganizationService _service;

    public RelationshipService(IOrganizationService service)
    {
        _service = service;
    }

    public void CreateOneToMany(
        RelationshipDefinition relationship,
        SolutionDefinition solution,
        int languageCode)
    {
        var prefix = solution.Prefix;

        var request = new CreateOneToManyRequest
        {
            OneToManyRelationship = new OneToManyRelationshipMetadata
            {
                SchemaName = $"{prefix}_{relationship.Name}",
                ReferencedEntity = $"{prefix}_{relationship.Parent}".ToLowerInvariant(),
                ReferencingEntity = $"{prefix}_{relationship.Child}".ToLowerInvariant(),
                CascadeConfiguration = new CascadeConfiguration
                {
                    Delete = CascadeType.Restrict,
                    Assign = CascadeType.NoCascade,
                    Share = CascadeType.NoCascade,
                    Unshare = CascadeType.NoCascade,
                    Reparent = CascadeType.NoCascade,
                    Merge = CascadeType.NoCascade
                }
            },
            Lookup = new LookupAttributeMetadata
            {
                SchemaName = $"{prefix}_{relationship.Lookup}",
                DisplayName = new Label(relationship.DisplayName.Length == 0 ? relationship.Lookup : relationship.DisplayName, languageCode)
            },
            SolutionUniqueName = solution.Name
        };

        _service.Execute(request);

        Console.WriteLine(
            $"[CREATED RELATIONSHIP] {request.OneToManyRelationship.SchemaName}");
    }
}
