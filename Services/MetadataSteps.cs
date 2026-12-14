using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Metadata;

public sealed partial class ProvisioningService
{
    void Choices()
    {
        if (schema.Choices.Count == 0) return;
        var sets = ((RetrieveAllOptionSetsResponse)service.Execute(new RetrieveAllOptionSetsRequest
        { RetrieveAsIfPublished = true })).OptionSetMetadata;
        foreach (var c in schema.Choices)
        {
            var name = Logical(c.Name);
            var desired = new OptionSetMetadata
            {
                Name = name,
                IsGlobal = true,
                OptionSetType = OptionSetType.Picklist,
                DisplayName = new Label(ComponentXml.Title(c.DisplayName, c.Name), Lcid),
                Description = new Label(c.Description, Lcid)
            };
            foreach (var o in c.Options)
            {
                var label = new Label(o.Label, Lcid);
                foreach (var pair in o.Labels) label.LocalizedLabels.Add(new LocalizedLabel(pair.Value, pair.Key));
                desired.Options.Add(new OptionMetadata(label, o.Value));
            }
            var found = sets.SingleOrDefault(s => s.Name == name);
            if (found == null)
            {
                plan.Add("CREATE", name, () => service.Execute(new CreateOptionSetRequest
                { OptionSet = desired, SolutionUniqueName = Solution.Name }));
                continue;
            }
            if (found is not OptionSetMetadata old || old.OptionSetType != OptionSetType.Picklist)
            {
                plan.Add("CONFLICT", name);
                continue;
            }
            if (!Same(old.DisplayName, ComponentXml.Title(c.DisplayName, c.Name)) ||
                (c.Description != "" && !Same(old.Description, c.Description)))
            {
                var labels = new OptionSetMetadata
                {
                    MetadataId = old.MetadataId,
                    Name = name,
                    IsGlobal = true,
                    OptionSetType = OptionSetType.Picklist,
                    DisplayName = desired.DisplayName,
                    Description = c.Description == "" ? old.Description : desired.Description
                };
                plan.Add("UPDATE", name + " labels", () => service.Execute(new UpdateOptionSetRequest
                { OptionSet = labels, MergeLabels = true, SolutionUniqueName = Solution.Name }));
            }
            else plan.Add("EXISTS", name);
            foreach (var o in desired.Options)
            {
                var primaryText = o.Label.LocalizedLabels.First(l => l.LanguageCode == Lcid).Label;
                var current = o.Value.HasValue
                    ? old.Options.SingleOrDefault(x => x.Value == o.Value)
                    : old.Options.FirstOrDefault(x => x.Label.LocalizedLabels.Any(l => l.LanguageCode == Lcid && string.Equals(l.Label, primaryText, StringComparison.OrdinalIgnoreCase)));
                var key = o.Value.HasValue ? $"{name}[{o.Value}]" : $"{name}[{primaryText}]";
                if (current == null)
                    plan.Add("CREATE", key, () => service.Execute(new InsertOptionValueRequest
                    { OptionSetName = name, Label = o.Label, Value = o.Value, SolutionUniqueName = Solution.Name }));
                else if (o.Label.LocalizedLabels.Any(l => !current.Label.LocalizedLabels.Any(x => x.LanguageCode == l.LanguageCode && x.Label == l.Label)))
                    plan.Add("UPDATE", key + " labels", () => service.Execute(new UpdateOptionValueRequest
                    { OptionSetName = name, Value = current.Value!.Value, Label = o.Label, MergeLabels = true, SolutionUniqueName = Solution.Name }));
                else plan.Add("NO CHANGE", key);
            }
        }
    }

    void Relationships()
    {
        var customTableNames = schema.Tables.Select(t => t.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        AssociatedMenuConfiguration Menu(string text) => new()
        {
            Behavior = text == "" ? AssociatedMenuBehavior.UseCollectionName : AssociatedMenuBehavior.UseLabel,
            Group = AssociatedMenuGroup.Details,
            Order = 10000,
            Label = text == "" ? null : new Label(text, Lcid)
        };
        foreach (var r in schema.Relationships)
        {
            var name = Physical(r.Name);
            bool Match(RelationshipMetadataBase m) => string.Equals(m.SchemaName, name, StringComparison.OrdinalIgnoreCase);
            if (r.Type == "OneToMany")
            {
                var child = existing.GetValueOrDefault(r.Child);
                var old = child?.ManyToOneRelationships.SingleOrDefault(Match);
                var expectedParent = RelationshipService.ResolveParentLogicalName(r, Solution.Prefix, customTableNames);
                if (old != null) plan.Add(old.ReferencedEntity == expectedParent && old.ReferencingAttribute == Logical(r.Lookup)
                    ? "NO CHANGE" : "CONFLICT", name);
                else if (child?.Attributes.Any(a => a.LogicalName == Logical(r.Lookup)) == true) plan.Add("CONFLICT", r.Lookup);
                else plan.Add("CREATE", name, () => new RelationshipService(service).CreateOneToMany(r, Solution, Lcid, customTableNames));
                continue;
            }
            var prior = existing.GetValueOrDefault(r.Table1)?.ManyToManyRelationships.SingleOrDefault(Match);
            if (prior != null)
            {
                var direct = prior.Entity1LogicalName == Logical(r.Table1);
                var match = (direct ? prior.Entity2LogicalName : prior.Entity1LogicalName) == Logical(r.Table2)
                    && prior.IntersectEntityName == Logical(r.IntersectEntity)
                    && (r.Navigation1 == "" || Same((direct ? prior.Entity1AssociatedMenuConfiguration : prior.Entity2AssociatedMenuConfiguration)?.Label, r.Navigation1))
                    && (r.Navigation2 == "" || Same((direct ? prior.Entity2AssociatedMenuConfiguration : prior.Entity1AssociatedMenuConfiguration)?.Label, r.Navigation2));
                plan.Add(match ? "NO CHANGE" : "CONFLICT", name);
                continue;
            }
            plan.Add("CREATE", name, () => service.Execute(new CreateManyToManyRequest
            {
                SolutionUniqueName = Solution.Name,
                IntersectEntitySchemaName = Physical(r.IntersectEntity),
                ManyToManyRelationship = new ManyToManyRelationshipMetadata
                {
                    SchemaName = name,
                    Entity1LogicalName = Logical(r.Table1),
                    Entity2LogicalName = Logical(r.Table2),
                    Entity1AssociatedMenuConfiguration = Menu(r.Navigation1),
                    Entity2AssociatedMenuConfiguration = Menu(r.Navigation2)
                }
            }));
        }
    }

    void Keys()
    {
        foreach (var k in schema.Keys)
        {
            var name = Physical(k.Name);
            var displayName = string.IsNullOrWhiteSpace(k.DisplayName) ? k.Name : k.DisplayName;
            var columns = k.Columns.Select(Logical).ToArray();
            EntityKeyMetadata? Find(EntityMetadata? t) => t?.Keys?.SingleOrDefault(x =>
                string.Equals(x.SchemaName, name, StringComparison.OrdinalIgnoreCase));
            var old = Find(existing.GetValueOrDefault(k.Table));
            if (old != null && (!columns.ToHashSet().SetEquals(old.KeyAttributes) || old.EntityKeyIndexStatus == EntityKeyIndexStatus.Failed))
                plan.Add("CONFLICT", $"{name} {old.EntityKeyIndexStatus} job {old.AsyncJob?.Id}");
            else if (old?.EntityKeyIndexStatus == EntityKeyIndexStatus.Active) plan.Add("NO CHANGE", name);
            else plan.Add(old == null ? "CREATE" : "WAIT", name, () =>
            {
                var table = Logical(k.Table);
                var keyId = old?.MetadataId;
                if (old == null) keyId = ((CreateEntityKeyResponse)service.Execute(new CreateEntityKeyRequest
                {
                    SolutionUniqueName = Solution.Name,
                    EntityName = table,
                    EntityKey = new EntityKeyMetadata { SchemaName = name, DisplayName = new Label(displayName, Lcid), KeyAttributes = columns }
                })).EntityKeyId;
                var timer = System.Diagnostics.Stopwatch.StartNew();
                while (timer.Elapsed < TimeSpan.FromMinutes(5))
                {
                    var key = ((RetrieveEntityKeyResponse)service.Execute(new RetrieveEntityKeyRequest
                    {
                        EntityLogicalName = table,
                        MetadataId = keyId!.Value,
                        RetrieveAsIfPublished = true
                    })).EntityKeyMetadata;
                    if (key?.EntityKeyIndexStatus == EntityKeyIndexStatus.Active) return;
                    if (key?.EntityKeyIndexStatus == EntityKeyIndexStatus.Failed)
                        throw new SchemaException($"Index failed {name}, job {key.AsyncJob?.Id}");
                    Thread.Sleep(3000);
                }
                throw new SchemaException($"Index not active after 5 minutes: {name}. Check jobs and retry.");
            });
        }
    }
}
