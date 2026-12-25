using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Metadata;
using static SchemaValidator;

public sealed class ChangePlan
{
    readonly List<(string Status, string Name, Action? Run)> steps = [];
    public IReadOnlyList<(string Status, string Name)> Steps => steps.Select(s => (s.Status, s.Name)).ToList();
    public bool HasConflicts => steps.Any(s => s.Status is "CONFLICT" or "UNSUPPORTED UPDATE");
    public bool HasUnapprovedUpdates(bool approve) => !approve && steps.Any(s => s.Status == "UPDATE");
    public int DetermineExitCode(bool apply, bool approve) => HasConflicts || HasUnapprovedUpdates(approve) ? 2 : 0;

    public EngineSummary ToSummary()
    {
        var summary = new EngineSummary();
        foreach (var (status, name, _) in steps)
        {
            switch (status)
            {
                case "CREATE": summary.Created.Add(name); break;
                case "UPDATE": summary.Updated.Add(name); break;
                case "NO CHANGE":
                case "EXISTS": summary.Unchanged.Add(name); break;
                case "CONFLICT":
                case "UNSUPPORTED UPDATE":
                case "WAIT": summary.Blocked.Add($"{status}: {name}"); break;
            }
        }
        return summary;
    }

    public void Add(string status, string name, Action? run = null) => steps.Add((status, name, run));
    public void Execute(bool apply, bool approve, bool quiet = false)
    {
        if (!quiet)
            foreach (var s in steps) Console.WriteLine($"[{s.Status}] {s.Name}");
        Check(!HasConflicts, "Resolve conflicts before applying");
        if (!apply) return;
        Check(approve || !steps.Any(s => s.Status == "UPDATE"), "Review diff and use --approve-updates");
        int completed = 0;
        try
        {
            foreach (var s in steps.Where(s => s.Run != null))
            {
                if (!quiet) Console.WriteLine($"[RUN] {s.Name}");
                s.Run!();
                completed++;
                if (!quiet) Console.WriteLine($"[DONE] {s.Name}");
            }
        }
        finally
        {
            if (!quiet) Console.WriteLine($"Completed {completed}/{steps.Count(s => s.Run != null)} operations");
        }
    }
}

public sealed partial class ProvisioningService(IOrganizationService service)
{
    SchemaDefinition schema = null!;
    SolutionDefinition Solution => schema.Solution;
    int Lcid => schema.LanguageCode;
    string Logical(string name) => $"{Solution.Prefix}_{name}".ToLowerInvariant();
    string Physical(string name) => $"{Solution.Prefix}_{name}";
    readonly Dictionary<string, EntityMetadata> existing = new();
    ChangePlan plan = new();

    EntityMetadata Read(string logical) => ((RetrieveEntityResponse)service.Execute(new RetrieveEntityRequest
    {
        LogicalName = logical,
        EntityFilters = EntityFilters.All,
        RetrieveAsIfPublished = true
    })).EntityMetadata;

    public ChangePlan Execute(
        SchemaDefinition definition,
        bool apply,
        bool approve = false,
        bool publish = false,
        IReadOnlyDictionary<string, string>? environmentVariableOverrides = null,
        bool quiet = false)
    {
        schema = definition;
        new SchemaValidator(schema).Validate();
        plan = new();
        existing.Clear();
        var solutions = new SolutionService(service);
        solutions.Prepare(Solution, plan);
        var catalog = ((RetrieveAllEntitiesResponse)service.Execute(new RetrieveAllEntitiesRequest
        {
            EntityFilters = EntityFilters.Entity,
            RetrieveAsIfPublished = true
        })).EntityMetadata.Select(t => t.LogicalName).ToHashSet();
        foreach (var t in schema.Tables)
        {
            var name = Logical(t.Name);
            var expectedOwnership = TableService.ParseOwnership(t.Ownership);
            if (!catalog.Contains(name))
                plan.Add("CREATE", name, () => new TableService(service).Create(t, Solution, Lcid));
            else
            {
                var old = existing[t.Name] = Read(name);
                var compatible = old.PrimaryNameAttribute == Logical(t.PrimaryName) && old.OwnershipType == expectedOwnership &&
                    (!t.QuickCreate || old.IsQuickCreateEnabled == true) && Same(old.DisplayName, t.DisplayName) &&
                    Same(old.DisplayCollectionName, t.PluralName);
                plan.Add(compatible ? "NO CHANGE" : "CONFLICT", name);
            }
        }
        Choices();
        foreach (var t in schema.Tables)
            foreach (var c in t.Columns)
            {
                var desired = MetadataFactory.Create(c, Solution.Prefix, Lcid);
                var old = existing.GetValueOrDefault(t.Name)?.Attributes.SingleOrDefault(a => a.LogicalName == Logical(c.Name));
                var name = $"{Logical(t.Name)}.{Logical(c.Name)}";
                if (old == null)
                {
                    var tableDef = t;
                    var colDef = c;
                    plan.Add("CREATE", name, () =>
                    {
                        var attrToCreate = desired;
                        if (!string.IsNullOrWhiteSpace(colDef.DefaultOption) && !string.IsNullOrWhiteSpace(colDef.GlobalChoice))
                        {
                            var globalName = Logical(colDef.GlobalChoice);
                            var retrieved = ((RetrieveOptionSetResponse)service.Execute(new RetrieveOptionSetRequest
                            {
                                Name = globalName,
                                RetrieveAsIfPublished = true
                            })).OptionSetMetadata as OptionSetMetadata;

                            if (retrieved != null)
                            {
                                attrToCreate = MetadataFactory.Create(
                                    colDef,
                                    Solution.Prefix,
                                    Lcid,
                                    new Dictionary<string, OptionSetMetadata>(StringComparer.OrdinalIgnoreCase) { [globalName] = retrieved });
                            }
                        }
                        new ColumnService(service).Create(Logical(tableDef.Name), attrToCreate, Solution.Name);
                    });
                }
                else if (old.GetType() != desired.GetType()) plan.Add("CONFLICT", name + " type");
                else
                {
                    var changed = new List<string>();
                    if (!Same(old.DisplayName, desired.DisplayName.LocalizedLabels.First().Label)) changed.Add("label");
                    if (c.Required.HasValue && old.RequiredLevel?.Value != desired.RequiredLevel.Value) changed.Add("required");
                    foreach (var prop in new[] { "MaxLength", "Precision", "MinValue", "MaxValue", "MaxSizeInKB", "Format", "AutoNumberFormat" })
                    {
                        var p = desired.GetType().GetProperty(prop);
                        if (p?.GetValue(desired) is object value && !Equals(value, p.GetValue(old))) changed.Add(prop);
                    }
                    if (desired is EnumAttributeMetadata e && e.OptionSet.IsGlobal == true && ((EnumAttributeMetadata)old).OptionSet?.Name != e.OptionSet.Name)
                        changed.Add("choice");
                    plan.Add(changed.Count == 0 ? "NO CHANGE" : "UNSUPPORTED UPDATE", name + " " + string.Join(",", changed));
                }
            }
        Relationships();
        Keys();
        UserInterface();
        var roles = new RoleService(service);
        foreach (var role in schema.SecurityRoles)
            roles.Prepare(role, Solution.Name, plan, t => existing.GetValueOrDefault(t), t => Read(Logical(t)));
        new EnvironmentVariableService(service).Prepare(schema, plan, environmentVariableOverrides);
        var modelDrivenApps = new ModelDrivenAppService(service);
        modelDrivenApps.Prepare(schema, plan);
        if (publish) plan.Add("PUBLISH", Solution.Name, () =>
        {
            var (appModuleIds, sitemapIds) = modelDrivenApps.ResolvePublishIds(schema);
            solutions.Publish(schema.Tables.Select(t => Logical(t.Name)), schema.Choices.Select(c => Logical(c.Name)),
                appModuleIds, sitemapIds);
        });
        plan.Execute(apply, approve, quiet);
        return plan;
    }

    bool Same(Label? label, string text) => label?.LocalizedLabels.Any(l => l.LanguageCode == Lcid && l.Label == text) == true;
}
