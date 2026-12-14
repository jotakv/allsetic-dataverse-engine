using Microsoft.Crm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Metadata;
using Xunit;

public class CaseFlowSecurityTests
{
    private static string SecuritySchemaPath =>
        Path.GetFullPath(Path.Combine(
            System.AppContext.BaseDirectory,
            "..", "..", "..", "..", "..", "schemas", "caseflow-security.yaml"));

    [Fact]
    public void CaseFlowSecurityYaml_LoadsWithImportsAndValidatesOffline()
    {
        var schema = SchemaService.Load(SecuritySchemaPath);
        new SchemaValidator(schema).Validate();

        Assert.Equal("CaseFlow", schema.Solution.Name);
        Assert.Equal("0bc6ef74-5af6-f111-a2ce-6045bd8c2903", schema.Solution.Id);
        Assert.Equal("Allsetic", schema.Solution.Publisher);
        Assert.Equal("al", schema.Solution.Prefix);
        Assert.Equal(12, schema.Tables.Count);
        Assert.Equal(6, schema.SecurityRoles.Count);

        var roleNames = schema.SecurityRoles.Select(r => r.Name).ToHashSet();
        Assert.Contains("CaseFlow - Officer", roleNames);
        Assert.Contains("CaseFlow - Technician", roleNames);
        Assert.Contains("CaseFlow - Reviewer", roleNames);
        Assert.Contains("CaseFlow - Approver", roleNames);
        Assert.Contains("CaseFlow - Portal & Integration", roleNames);
        Assert.Contains("CaseFlow - Administrator", roleNames);
    }

    [Fact]
    public void CaseFlowSecurityYaml_RespectsOrganizationOwnedRules()
    {
        var schema = SchemaService.Load(SecuritySchemaPath);
        var orgOwnedTables = schema.Tables
            .Where(t => TableService.ParseOwnership(t.Ownership) == OwnershipTypes.OrganizationOwned)
            .Select(t => t.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        Assert.Equal(7, orgOwnedTables.Count);

        foreach (var role in schema.SecurityRoles)
        {
            foreach (var grant in role.Privileges.Where(p => orgOwnedTables.Contains(p.Table)))
            {
                foreach (var (type, depth) in RoleService.Grants(grant))
                {
                    Assert.NotEqual(PrivilegeType.Assign, type);
                    Assert.NotEqual(PrivilegeType.Share, type);
                    Assert.True(depth is null or PrivilegeDepth.Global,
                        $"Role '{role.Name}' requested invalid depth {depth} for OrganizationOwned table '{grant.Table}.{type}'.");
                }
            }
        }
    }

    [Fact]
    public void CaseFlowSecurityYaml_ForbidsDeleteOnHistoricalAndAuditTables()
    {
        var schema = SchemaService.Load(SecuritySchemaPath);
        var protectedTables = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "statushistory",
            "communicationlog",
            "resolution",
            "review",
            "assignment"
        };

        foreach (var role in schema.SecurityRoles)
        {
            foreach (var grant in role.Privileges.Where(p => protectedTables.Contains(p.Table)))
            {
                Assert.True(string.IsNullOrWhiteSpace(grant.Delete) || grant.Delete == "None",
                    $"Role '{role.Name}' must not grant Delete on protected historical table '{grant.Table}'.");
            }
        }
    }

    [Fact]
    public void SchemaValidator_RejectsInvalidDepthOrAssignOnOrganizationOwnedTable()
    {
        var schema = SchemaService.Load(SecuritySchemaPath);
        schema.SecurityRoles[0].Privileges.First(p => p.Table == "requesttype").Read = "Basic";
        Assert.Throws<SchemaException>(() => new SchemaValidator(schema).Validate());

        var schema2 = SchemaService.Load(SecuritySchemaPath);
        schema2.SecurityRoles[0].Privileges.First(p => p.Table == "requesttype").Assign = "Global";
        Assert.Throws<SchemaException>(() => new SchemaValidator(schema2).Validate());
    }
}
