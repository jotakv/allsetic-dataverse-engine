using System.ServiceModel;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;

/// <summary>
/// Waits and repeats one call when Dataverse refuses it because another customization is running.
/// That refusal arrives before the call changes anything, so repeating the call is safe. Repeating a whole
/// plan step would not be, because a step can hold several calls. Every other fault passes through.
/// </summary>
public sealed class CustomizationLockRetry(IOrganizationService inner, TimeSpan limit, Action<TimeSpan> wait) : IOrganizationService
{
    public const int CustomizationRunning = unchecked((int)0x80071151);

    T Run<T>(Func<T> call)
    {
        var waited = TimeSpan.Zero;
        for (var pause = TimeSpan.FromSeconds(5); ; pause = TimeSpan.FromSeconds(Math.Min(30, pause.TotalSeconds * 2)))
        {
            try { return call(); }
            catch (FaultException<OrganizationServiceFault> fault)
                when (fault.Detail?.ErrorCode == CustomizationRunning && waited + pause <= limit)
            {
                Console.Error.WriteLine($"[WAIT] Another customization is running. Trying again in {pause.TotalSeconds:0} s.");
            }
            wait(pause);
            waited += pause;
        }
    }

    void Run(Action call) => Run(() => { call(); return true; });

    public Guid Create(Entity entity) => Run(() => inner.Create(entity));
    public void Update(Entity entity) => Run(() => inner.Update(entity));
    public void Delete(string entityName, Guid id) => Run(() => inner.Delete(entityName, id));
    public OrganizationResponse Execute(OrganizationRequest request) => Run(() => inner.Execute(request));
    public Entity Retrieve(string entityName, Guid id, ColumnSet columnSet) => Run(() => inner.Retrieve(entityName, id, columnSet));
    public EntityCollection RetrieveMultiple(QueryBase query) => Run(() => inner.RetrieveMultiple(query));
    public void Associate(string entityName, Guid entityId, Relationship relationship, EntityReferenceCollection relatedEntities) =>
        Run(() => inner.Associate(entityName, entityId, relationship, relatedEntities));
    public void Disassociate(string entityName, Guid entityId, Relationship relationship, EntityReferenceCollection relatedEntities) =>
        Run(() => inner.Disassociate(entityName, entityId, relationship, relatedEntities));
}
