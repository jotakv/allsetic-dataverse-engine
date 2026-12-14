using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Metadata;

public class RelationshipService
{
    public static readonly HashSet<string> StandardDataverseTables = new(StringComparer.OrdinalIgnoreCase)
    {
        "contact",
        "account",
        "systemuser",
        "team",
        "businessunit",
        "annotation",
        "activitypointer"
    };

    private readonly IOrganizationService _service;

    public RelationshipService(IOrganizationService service)
    {
        _service = service;
    }

    public static string ResolveParentLogicalName(
        RelationshipDefinition relationship,
        string prefix,
        IReadOnlySet<string>? customTableNames = null)
    {
        if (relationship.ParentIsStandard ||
            (StandardDataverseTables.Contains(relationship.Parent) &&
             (customTableNames == null || !customTableNames.Contains(relationship.Parent))))
        {
            return relationship.Parent.ToLowerInvariant();
        }

        return $"{prefix}_{relationship.Parent}".ToLowerInvariant();
    }

    public static CascadeType ResolveDeleteCascade(
        RelationshipDefinition relationship,
        string referencedEntity,
        string referencingEntity)
    {
        if (!string.IsNullOrWhiteSpace(relationship.DeleteBehavior))
        {
            return relationship.DeleteBehavior.Trim().ToLowerInvariant() switch
            {
                "restrict" => CascadeType.Restrict,
                "removelink" => CascadeType.RemoveLink,
                "nocascade" => CascadeType.NoCascade,
                _ => throw new NotSupportedException(
                    $"Unsupported deleteBehavior '{relationship.DeleteBehavior}' on relationship '{relationship.Name}'.")
            };
        }

        if (string.Equals(referencedEntity, "systemuser", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(referencedEntity, "team", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(referencedEntity, referencingEntity, StringComparison.OrdinalIgnoreCase))
        {
            return CascadeType.RemoveLink;
        }

        return CascadeType.Restrict;
    }

    public static CreateOneToManyRequest BuildOneToManyRequest(
        RelationshipDefinition relationship,
        SolutionDefinition solution,
        int languageCode,
        IReadOnlySet<string>? customTableNames = null)
    {
        var prefix = solution.Prefix;
        var referencedEntity = ResolveParentLogicalName(relationship, prefix, customTableNames);
        var referencingEntity = $"{prefix}_{relationship.Child}".ToLowerInvariant();
        var deleteCascade = ResolveDeleteCascade(relationship, referencedEntity, referencingEntity);

        var lookup = new LookupAttributeMetadata
        {
            SchemaName = $"{prefix}_{relationship.Lookup}",
            DisplayName = new Label(
                relationship.DisplayName.Length == 0 ? relationship.Lookup : relationship.DisplayName,
                languageCode)
        };

        if (relationship.Required is bool required)
        {
            lookup.RequiredLevel = new AttributeRequiredLevelManagedProperty(
                required ? AttributeRequiredLevel.ApplicationRequired : AttributeRequiredLevel.None);
        }

        return new CreateOneToManyRequest
        {
            OneToManyRelationship = new OneToManyRelationshipMetadata
            {
                SchemaName = $"{prefix}_{relationship.Name}",
                ReferencedEntity = referencedEntity,
                ReferencingEntity = referencingEntity,
                CascadeConfiguration = new CascadeConfiguration
                {
                    Delete = deleteCascade,
                    Assign = CascadeType.NoCascade,
                    Share = CascadeType.NoCascade,
                    Unshare = CascadeType.NoCascade,
                    Reparent = CascadeType.NoCascade,
                    Merge = CascadeType.NoCascade
                }
            },
            Lookup = lookup,
            SolutionUniqueName = solution.Name
        };
    }

    public void CreateOneToMany(
        RelationshipDefinition relationship,
        SolutionDefinition solution,
        int languageCode,
        IReadOnlySet<string>? customTableNames = null)
    {
        var request = BuildOneToManyRequest(relationship, solution, languageCode, customTableNames);
        _service.Execute(request);
        Console.WriteLine($"[CREATED RELATIONSHIP] {request.OneToManyRelationship.SchemaName}");
    }
}
