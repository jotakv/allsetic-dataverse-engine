using Microsoft.Crm.Sdk.Messages;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Metadata;
using static SchemaValidator;

public sealed class RoleService(IOrganizationService service)
{
    public static IEnumerable<(PrivilegeType Type, PrivilegeDepth? Depth)> Grants(GrantDefinition g)
    {
        foreach (var (type, value) in new[]{
            (PrivilegeType.Create,g.Create),(PrivilegeType.Read,g.Read),(PrivilegeType.Write,g.Write),
            (PrivilegeType.Delete,g.Delete),(PrivilegeType.Append,g.Append),(PrivilegeType.AppendTo,g.AppendTo),
            (PrivilegeType.Assign,g.Assign),(PrivilegeType.Share,g.Share)})
        {
            if (value == "") continue;
            PrivilegeDepth? depth = value switch
            {
                "None" => null,
                "Basic" or "User" => PrivilegeDepth.Basic,
                "Local" or "BusinessUnit" => PrivilegeDepth.Local,
                "Deep" or "ParentChildBusinessUnit" => PrivilegeDepth.Deep,
                "Global" or "Organization" => PrivilegeDepth.Global,
                _ => throw new SchemaException($"Invalid depth {g.Table}.{type}")
            };
            yield return (type, depth);
        }
    }

    public void Prepare(RoleDefinition r, string solution, ChangePlan plan, Func<string, EntityMetadata?> known, Func<string, EntityMetadata> load)
    {
        var db = new SolutionService(service);
        var root = db.Find("businessunit", [], ("parentbusinessunitid", null)) ?? throw new SchemaException("Root BU missing");
        var unit = r.BusinessUnit ?? root.Id;
        if (unit != root.Id) Check(db.Find("businessunit", [], ("businessunitid", unit), ("isdisabled", false)) != null, "Invalid BU");
        var old = db.Find("role", ["roletemplateid", "ismanaged", "parentroleid"], ("name", r.Name), ("businessunitid", unit));
        Check(r.ExistingId == null || old?.Id == r.ExistingId, $"Role ID mismatch {r.Name}");
        Check(old == null || (old.GetAttributeValue<bool?>("ismanaged") == false && !old.Contains("roletemplateid") &&
            !old.Contains("parentroleid")), $"Protected role {r.Name}");
        RolePrivilege[] current = old == null ? [] : ((RetrieveRolePrivilegesRoleResponse)service.Execute(
            new RetrieveRolePrivilegesRoleRequest { RoleId = old.Id })).RolePrivileges;
        List<RolePrivilege> Resolve(Func<string, EntityMetadata?> lookup)
        {
            var changes = new List<RolePrivilege>();
            foreach (var grant in r.Privileges)
            {
                var metadata = lookup(grant.Table);
                if (metadata == null) continue;
                foreach (var (type, depth) in Grants(grant))
                {
                    var p = metadata.Privileges.SingleOrDefault(x => x.PrivilegeType == type)
                        ?? throw new SchemaException($"Missing privilege {grant.Table}.{type}");
                    var prior = current.FirstOrDefault(x => x.PrivilegeId == p.PrivilegeId);
                    if (prior?.Depth == depth) continue;
                    Check(prior == null, $"Changing or removing existing depth unsupported: {grant.Table}.{type}");
                    Check(depth switch
                    {
                        PrivilegeDepth.Basic => p.CanBeBasic,
                        PrivilegeDepth.Local => p.CanBeLocal,
                        PrivilegeDepth.Deep => p.CanBeDeep,
                        PrivilegeDepth.Global => p.CanBeGlobal,
                        _ => false
                    }, $"Invalid depth {grant.Table}.{type}");
                    changes.Add(new RolePrivilege { PrivilegeId = p.PrivilegeId, Depth = depth!.Value });
                }
            }
            return changes;
        }
        var pending = Resolve(known);
        if (old != null && pending.Count == 0 && r.Privileges.All(g => known(g.Table) != null))
        {
            plan.Add("NO CHANGE", r.Name);
            return;
        }
        Check(old == null || r.ExistingId == old.Id, $"Set existingId to approve custom role {r.Name} ({old?.Id})");
        if (old != null)
        {
            var owner = db.Find("solution", [], ("uniquename", solution));
            Check(unit == root.Id && owner != null && db.Find("solutioncomponent", [],
                ("solutionid", owner.Id), ("objectid", old.Id), ("componenttype", 20)) != null,
                $"Existing role must be a root role in solution {solution}");
        }
        foreach (var grant in r.Privileges)
            foreach (var (type, depth) in Grants(grant))
                plan.Add("REQUEST", $"{r.Name} {grant.Table}.{type} {depth?.ToString() ?? "None"}");
        plan.Add(old == null ? "CREATE" : "UPDATE", "role " + r.Name, () =>
        {
            var grants = Resolve(load);
            var role = new Entity("role") { ["name"] = r.Name, ["businessunitid"] = new EntityReference("businessunit", unit) };
            var id = old?.Id ?? (unit == root.Id ? db.Create(role, solution) : service.Create(role));
            Console.WriteLine($"Role {r.Name} {id}");
            if (grants.Count > 0) service.Execute(new AddPrivilegesRoleRequest { RoleId = id, Privileges = grants.ToArray() });
            var actual = ((RetrieveRolePrivilegesRoleResponse)service.Execute(new RetrieveRolePrivilegesRoleRequest { RoleId = id })).RolePrivileges;
            Check(grants.All(p => actual.Any(a => a.PrivilegeId == p.PrivilegeId && a.Depth == p.Depth)), $"Unconfirmed grants {r.Name}");
        });
    }
}
