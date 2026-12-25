using Microsoft.Crm.Sdk.Messages;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Metadata;
using Microsoft.Xrm.Sdk.Query;
using System.ServiceModel;
using System.Xml;
using System.Xml.Linq;
using static SchemaValidator;

public sealed class ModelDrivenAppService(IOrganizationService service)
{
    public const int ComponentTypeEntity = 1;
    public const int ComponentTypeView = 26;
    public const int ComponentTypeForm = 60;
    public const int ComponentTypeSiteMap = 62;
    public const int ComponentTypeAppModule = 80;
    public static readonly Guid DefaultWebResourceId = Guid.Parse("953b9fac-1e5e-e611-80d6-00155ded156f");

    static readonly string[] AppColumns = ["appmoduleid", "appmoduleidunique", "name", "description", "clienttype", "ismanaged"];
    static readonly string[] SiteMapColumns = ["sitemapid", "sitemapname", "sitemapxml", "ismanaged"];

    readonly SolutionService db = new(service);

    sealed record Binding(int Type, string Table, Guid Id, string Label);

    public static string EffectiveSitemapUniqueName(ModelDrivenAppDefinition app) =>
        string.IsNullOrWhiteSpace(app.SitemapUniqueName) ? app.UniqueName : app.SitemapUniqueName;

    public static string EffectiveSitemapDisplayName(ModelDrivenAppDefinition app) =>
        string.IsNullOrWhiteSpace(app.SitemapDisplayName) ? app.DisplayName : app.SitemapDisplayName;

    /// <summary>Canonical form: no declaration, comments or formatting whitespace; attributes sorted by name.</summary>
    public static XElement NormalizeSiteMapXml(string xml)
    {
        static XElement Normalize(XElement x) => new(
            x.Name,
            x.Attributes().OrderBy(a => a.Name.ToString(), StringComparer.Ordinal).Select(a => new XAttribute(a)),
            x.Nodes().Select(object? (n) => n switch
            {
                XElement child => Normalize(child),
                XText text when !string.IsNullOrWhiteSpace(text.Value) => text.Value,
                _ => null
            }));
        return Normalize(XElement.Parse(xml));
    }

    public static bool SiteMapXmlEquals(string? left, string? right)
    {
        if (string.IsNullOrWhiteSpace(left) || string.IsNullOrWhiteSpace(right)) return false;
        try { return XNode.DeepEquals(NormalizeSiteMapXml(left), NormalizeSiteMapXml(right)); }
        catch (XmlException) { return false; }
    }

    /// <summary>Declaration-free, comment-free, single-line XML that preserves the authored attribute order.</summary>
    public static string CompactSiteMapXml(string xml)
    {
        var root = XElement.Parse(xml);
        var noise = root.DescendantNodes()
            .Where(n => n is XComment || (n is XText t && string.IsNullOrWhiteSpace(t.Value)))
            .ToList();
        foreach (var node in noise) node.Remove();
        return root.ToString(SaveOptions.DisableFormatting);
    }

    public void Prepare(SchemaDefinition schema, ChangePlan plan)
    {
        if (schema.ModelDrivenApps.Count == 0) return;
        var solution = schema.Solution;
        var rootBusinessUnit = RootBusinessUnit(schema);

        foreach (var app in schema.ModelDrivenApps)
        {
            var oldApp = FindLatest("appmodule", AppColumns, "uniquename", app.UniqueName);
            var oldSitemap = FindSitemap(app);

            var problems = new List<string>();
            var bindings = ResolveBindings(app, problems);
            var roles = ResolveRoles(app, rootBusinessUnit, problems);
            foreach (var problem in problems)
                plan.Add("CONFLICT", $"{problem} (missing, required by appmodule {app.UniqueName})");

            var sitemapId = oldSitemap?.Id ?? Guid.Empty;
            PlanSitemap(app, oldSitemap, solution, plan, id => sitemapId = id);

            var appId = oldApp?.Id ?? Guid.Empty;
            var appUniqueId = oldApp == null ? Guid.Empty : UniqueId(oldApp);
            PlanApp(app, oldApp, solution, plan, id =>
            {
                appId = id;
                appUniqueId = ReadUniqueId(id);
            });

            var bound = oldApp == null ? [] : BoundComponents(appUniqueId);
            var missing = bindings.Where(b => !bound.Contains((b.Type, b.Id))).ToList();
            var sitemapMissing = oldSitemap == null || !bound.Contains((ComponentTypeSiteMap, oldSitemap.Id));
            var missingCount = missing.Count + (sitemapMissing ? 1 : 0);
            if (missingCount == 0)
                plan.Add("NO CHANGE", $"appmodule-components {app.UniqueName}");
            else
                plan.Add("CREATE", $"appmodule-components {app.UniqueName} (+{missingCount} bindings)", () =>
                {
                    var refs = new EntityReferenceCollection();
                    // Evaluated here because the sitemap may have been created earlier in this run.
                    if (sitemapMissing) refs.Add(new EntityReference("sitemap", sitemapId));
                    refs.AddRange(missing.Select(b => new EntityReference(b.Table, b.Id)));
                    service.Execute(new AddAppComponentsRequest { AppId = appId, Components = refs });
                });

            var linked = oldApp == null ? [] : LinkedRoles(appId, appUniqueId);
            var missingRoles = roles.Where(r => !linked.Contains(r.Id)).ToList();
            foreach (var (name, roleId) in missingRoles)
                plan.Add("CREATE", $"appmodule-role {app.UniqueName} -> {name}", () =>
                {
                    // Re-read so a link added since planning does not fail as a duplicate.
                    if (LinkedRoles(appId, appUniqueId).Contains(roleId)) return;
                    service.Associate("appmodule", appId, new Relationship("appmoduleroles_association"),
                        new EntityReferenceCollection { new EntityReference("role", roleId) });
                });
            if (missingRoles.Count == 0 && roles.Count == app.SecurityRoles.Count)
                plan.Add("NO CHANGE", $"appmodule-roles {app.UniqueName}");
        }
    }

    void PlanSitemap(ModelDrivenAppDefinition app, Entity? old, SolutionDefinition solution, ChangePlan plan, Action<Guid> created)
    {
        var uniqueName = EffectiveSitemapUniqueName(app);
        var displayName = EffectiveSitemapDisplayName(app);
        var label = $"sitemap {uniqueName}";
        if (old == null)
            plan.Add("CREATE", label, () => created(db.Create(new Entity("sitemap")
            {
                ["sitemapname"] = displayName,
                ["sitemapnameunique"] = uniqueName,
                ["sitemapxml"] = CompactSiteMapXml(app.SitemapXml)
            }, solution.Name)));
        else if (SiteMapXmlEquals(old.GetAttributeValue<string>("sitemapxml"), app.SitemapXml) &&
            old.GetAttributeValue<string>("sitemapname") == displayName)
            plan.Add("NO CHANGE", label);
        else if (old.GetAttributeValue<bool>("ismanaged"))
            plan.Add("CONFLICT", label + " (managed)");
        else
            plan.Add("UPDATE", label, () => Update(new Entity("sitemap", old.Id)
            {
                ["sitemapname"] = displayName,
                ["sitemapxml"] = CompactSiteMapXml(app.SitemapXml)
            }, solution.Name));
    }

    void PlanApp(ModelDrivenAppDefinition app, Entity? old, SolutionDefinition solution, ChangePlan plan, Action<Guid> created)
    {
        var label = $"appmodule {app.UniqueName}";
        if (old == null)
            plan.Add("CREATE", label, () => created(db.Create(new Entity("appmodule")
            {
                ["name"] = app.DisplayName,
                ["uniquename"] = app.UniqueName,
                ["description"] = app.Description,
                ["clienttype"] = app.ClientType,
                ["webresourceid"] = DefaultWebResourceId, // Uniqueidentifier column, not a lookup
                ["navigationtype"] = new OptionSetValue(0)
            }, solution.Name)));
        else if (old.GetAttributeValue<string>("name") == app.DisplayName &&
            (old.GetAttributeValue<string>("description") ?? "") == (app.Description ?? ""))
            plan.Add("NO CHANGE", label);
        else if (old.GetAttributeValue<bool>("ismanaged"))
            plan.Add("CONFLICT", label + " (managed)");
        else
            plan.Add("UPDATE", label, () => Update(new Entity("appmodule", old.Id)
            {
                ["name"] = app.DisplayName,
                ["description"] = app.Description
            }, solution.Name));
    }

    void Update(Entity target, string solution)
    {
        var request = new UpdateRequest { Target = target };
        request["SolutionUniqueName"] = solution;
        service.Execute(request);
    }

    /// <summary>IDs of the declared apps and sitemaps, looked up when publishing so new components are included.</summary>
    public (List<Guid> AppModuleIds, List<Guid> SiteMapIds) ResolvePublishIds(SchemaDefinition schema)
    {
        var apps = schema.ModelDrivenApps.Select(a => FindLatest("appmodule", ["appmoduleid"], "uniquename", a.UniqueName));
        var sitemaps = schema.ModelDrivenApps.Select(FindSitemap);
        return (apps.OfType<Entity>().Select(e => e.Id).ToList(), sitemaps.OfType<Entity>().Select(e => e.Id).ToList());
    }

    public void Verify(
        SchemaDefinition schema,
        HashSet<Guid> appIdsInSol,
        HashSet<Guid> sitemapIdsInSol,
        List<string> missing,
        List<string> present,
        Action<string> log)
    {
        if (schema.ModelDrivenApps.Count == 0) return;
        var rootBusinessUnit = RootBusinessUnit(schema);

        void Report(string label, string problem)
        {
            log($"  {label} | {(problem == "" ? "OK" : problem)}");
            if (problem == "") present.Add(label);
            else missing.Add($"{label} ({problem})");
        }

        foreach (var app in schema.ModelDrivenApps)
        {
            var appRow = FindLatest("appmodule", AppColumns, "uniquename", app.UniqueName);
            var sitemap = FindSitemap(app);
            log($"MDA {app.UniqueName} | Id={appRow?.Id} | SiteMapId={sitemap?.Id}");

            var bound = appRow == null ? [] : BoundComponents(UniqueId(appRow));
            var linked = appRow == null ? [] : LinkedRoles(appRow.Id, UniqueId(appRow));

            Report($"appmodule:{app.UniqueName}",
                appRow == null ? "missing" :
                !appIdsInSol.Contains(appRow.Id) ? "not in solution" : "");
            Report($"sitemap:{EffectiveSitemapUniqueName(app)}",
                sitemap == null ? "missing" :
                !sitemapIdsInSol.Contains(sitemap.Id) ? "not in solution" :
                !SiteMapXmlEquals(sitemap.GetAttributeValue<string>("sitemapxml"), app.SitemapXml) ? "XML drift" :
                !bound.Contains((ComponentTypeSiteMap, sitemap.Id)) ? "not bound to app" : "");

            var problems = new List<string>();
            foreach (var b in ResolveBindings(app, problems))
                Report($"appmodule-component:{app.UniqueName}:{b.Label}",
                    bound.Contains((b.Type, b.Id)) ? "" : "not bound to app");
            foreach (var (name, id) in ResolveRoles(app, rootBusinessUnit, problems))
                Report($"appmodule-role:{app.UniqueName}:{name}", linked.Contains(id) ? "" : "not associated");
            foreach (var problem in problems)
                Report($"appmodule-dependency:{app.UniqueName}:{problem}", "missing");
        }
    }

    Entity? FindSitemap(ModelDrivenAppDefinition app) =>
        FindLatest("sitemap", SiteMapColumns, "sitemapnameunique", EffectiveSitemapUniqueName(app));

    // appmodule and sitemap are publishable: a regular query omits rows never published and returns stale
    // values for pending edits, which would make plan/apply non-idempotent until the next publish.
    Entity? FindLatest(string entity, string[] columns, string key, string value)
    {
        var query = new QueryExpression(entity) { ColumnSet = new ColumnSet(columns) };
        query.Criteria.AddCondition(key, ConditionOperator.Equal, value);
        var rows = ((RetrieveUnpublishedMultipleResponse)service.Execute(
            new RetrieveUnpublishedMultipleRequest { Query = query })).EntityCollection.Entities;
        Check(rows.Count < 2, $"Ambiguous {entity} match");
        return rows.SingleOrDefault();
    }

    // Falls back to appmoduleid only when the attribute is absent.
    static Guid UniqueId(Entity app) => app.GetAttributeValue<Guid?>("appmoduleidunique") ?? app.Id;

    Guid ReadUniqueId(Guid appId)
    {
        // A plain Retrieve cannot see an app that has just been created and not published yet.
        var row = ((RetrieveUnpublishedResponse)service.Execute(new RetrieveUnpublishedRequest
        {
            Target = new EntityReference("appmodule", appId),
            ColumnSet = new ColumnSet("appmoduleidunique")
        })).Entity;
        return row.GetAttributeValue<Guid?>("appmoduleidunique") ?? appId;
    }

    HashSet<(int Type, Guid Id)> BoundComponents(Guid appUniqueId)
    {
        var query = new QueryExpression("appmodulecomponent") { ColumnSet = new ColumnSet("objectid", "componenttype") };
        query.Criteria.AddCondition("appmoduleidunique", ConditionOperator.Equal, appUniqueId);
        return service.RetrieveMultiple(query).Entities
            .Select(r => (r.GetAttributeValue<OptionSetValue>("componenttype").Value, r.GetAttributeValue<Guid>("objectid")))
            .ToHashSet();
    }

    // Unlike appmodulecomponent, appmoduleroles has no appmoduleidunique column: its app key is "appmoduleid".
    // Both identifiers are accepted as values so the match does not depend on which one the platform stores.
    HashSet<Guid> LinkedRoles(Guid appId, Guid appUniqueId)
    {
        var query = new QueryExpression("appmoduleroles") { ColumnSet = new ColumnSet("roleid") };
        query.Criteria.AddCondition("appmoduleid", ConditionOperator.In,
            new[] { appId, appUniqueId }.Distinct().Cast<object>().ToArray());
        return service.RetrieveMultiple(query).Entities
            .Select(r => r["roleid"] is EntityReference reference ? reference.Id : (Guid)r["roleid"])
            .ToHashSet();
    }

    List<Binding> ResolveBindings(ModelDrivenAppDefinition app, List<string> problems)
    {
        var bindings = new List<Binding>();
        foreach (var entity in app.Entities)
        {
            var table = entity.LogicalName.ToLowerInvariant();

            // A whole-entity reference means "include all" components, so it is limited to standard tables.
            if (entity.Standard && entity.Forms.Count == 0 && entity.Views.Count == 0)
            {
                if (EntityMetadataId(table) is { } metadataId)
                    // Pass the table's actual logical name (e.g. "contact"): passing "entity" binds the system entity metadata table in Dataverse.
                    bindings.Add(new(ComponentTypeEntity, table, metadataId, $"entity {table}"));
                else problems.Add($"entity {table}");
                continue;
            }

            void Add(Entity? row, int type, string componentTable, string label)
            {
                if (row == null) problems.Add(label);
                else bindings.Add(new(type, componentTable, row.Id, label));
            }
            foreach (var form in entity.Forms)
                Add(db.Find("systemform", [], ("objecttypecode", table), ("type", 2), ("name", form)),
                    ComponentTypeForm, "systemform", $"form {table}.{form}");
            foreach (var view in entity.Views)
                Add(db.Find("savedquery", [], ("returnedtypecode", table), ("querytype", 0), ("name", view)),
                    ComponentTypeView, "savedquery", $"view {table}.{view}");
        }
        return bindings;
    }

    Guid? EntityMetadataId(string logicalName)
    {
        try
        {
            return ((RetrieveEntityResponse)service.Execute(new RetrieveEntityRequest
            {
                LogicalName = logicalName,
                EntityFilters = EntityFilters.Entity,
                RetrieveAsIfPublished = true
            })).EntityMetadata?.MetadataId;
        }
        catch (FaultException<OrganizationServiceFault>)
        {
            return null; // Reported as missing, which blocks apply.
        }
    }

    Guid? RootBusinessUnit(SchemaDefinition schema) => schema.ModelDrivenApps.All(a => a.SecurityRoles.Count == 0)
        ? null
        : (db.Find("businessunit", [], ("parentbusinessunitid", null)) ?? throw new SchemaException("Root BU missing")).Id;

    List<(string Name, Guid Id)> ResolveRoles(ModelDrivenAppDefinition app, Guid? businessUnit, List<string> problems)
    {
        var roles = new List<(string, Guid)>();
        foreach (var name in app.SecurityRoles)
        {
            var role = db.Find("role", [], ("name", name), ("businessunitid", businessUnit));
            if (role == null) problems.Add($"role {name}");
            else roles.Add((name, role.Id));
        }
        return roles;
    }
}
