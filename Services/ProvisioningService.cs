using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Metadata;

public class ProvisioningService
{
    private readonly IOrganizationService _service;

    public ProvisioningService(IOrganizationService service)
    {
        _service = service;
    }

    public void Execute(SchemaDefinition schema, bool apply)
    {
        var tables = new TableService(_service);
        var columns = new ColumnService(_service);
        var relationships = new RelationshipService(_service);

        var prefix = schema.Solution.Prefix;

        var catalog = (RetrieveAllEntitiesResponse)_service.Execute(
            new RetrieveAllEntitiesRequest
            {
                EntityFilters = EntityFilters.Entity,
                RetrieveAsIfPublished = true
            }
        );

        var existingTables = catalog.EntityMetadata
            .Select(t => t.LogicalName)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        // PHASE 1: TABLES
        foreach (var table in schema.Tables)
        {
            var name = $"{prefix}_{table.Name}";

            if (existingTables.Contains(name))
            {
                Console.WriteLine($"[EXISTS TABLE] {name}");
                continue;
            }

            Console.WriteLine($"[CREATE TABLE] {name}");

            if (apply)
            {
                tables.Create(table, schema.Solution, schema.LanguageCode);
            }
        }

        // PHASE 2: COLUMNS
        foreach (var table in schema.Tables)
        {
            var logicalName = $"{prefix}_{table.Name}".ToLowerInvariant();
            var existingColumns = new HashSet<string>(
                StringComparer.OrdinalIgnoreCase);

            if (existingTables.Contains(logicalName) || apply)
            {
                var response = (RetrieveEntityResponse)_service.Execute(
                    new RetrieveEntityRequest
                    {
                        LogicalName = logicalName,
                        EntityFilters = EntityFilters.Attributes,
                        RetrieveAsIfPublished = true
                    });

                existingColumns = response.EntityMetadata.Attributes
                    .Select(a => a.LogicalName)
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);
            }

            foreach (var column in table.Columns)
            {
                var metadata = MetadataFactory.Create(
                    column,
                    prefix,
                    schema.LanguageCode);

                if (existingColumns.Contains(metadata.SchemaName))
                {
                    Console.WriteLine($"[EXISTS COLUMN] {metadata.SchemaName}");
                    continue;
                }

                Console.WriteLine($"[CREATE COLUMN] {metadata.SchemaName}");

                if (apply)
                {
                    columns.Create(logicalName, metadata, schema.Solution.Name);
                }
            }
        }

        // PHASE 3: RELATIONSHIPS
        foreach (var relationship in schema.Relationships)
        {
            var child = $"{prefix}_{relationship.Child}".ToLowerInvariant();
            var name = $"{prefix}_{relationship.Name}";
            var exists = false;

            if (existingTables.Contains(child) || apply)
            {
                var response = (RetrieveEntityResponse)_service.Execute(
                    new RetrieveEntityRequest
                    {
                        LogicalName = child,
                        EntityFilters = EntityFilters.Relationships,
                        RetrieveAsIfPublished = true
                    });

                exists = response.EntityMetadata.ManyToOneRelationships
                    .Any(r => string.Equals(
                        r.SchemaName,
                        name,
                        StringComparison.OrdinalIgnoreCase));
            }

            if (exists)
            {
                Console.WriteLine($"[EXISTS RELATIONSHIP] {name}");
                continue;
            }

            Console.WriteLine($"[CREATE RELATIONSHIP] {name}");

            if (apply)
            {
                relationships.CreateOneToMany(
                    relationship,
                    schema.Solution,
                    schema.LanguageCode);
            }
        }
    }
}
