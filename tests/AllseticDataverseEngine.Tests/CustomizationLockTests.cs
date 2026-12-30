using System.ServiceModel;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Query;
using Xunit;

public class CustomizationLockTests
{
    const int Lock = unchecked((int)0x80071151);

    [Fact]
    public void WaitsAndContinuesWhenAnotherCustomizationIsRunning()
    {
        var inner = new Fake(Lock, failures: 2);
        var waits = new List<TimeSpan>();
        var id = new CustomizationLockRetry(inner, TimeSpan.FromMinutes(5), waits.Add).Create(new Entity("sy_item"));
        Assert.Equal(Fake.Id, id);
        Assert.Equal(3, inner.Calls);
        Assert.Equal(2, waits.Count);
    }

    [Fact]
    public void OtherFaultsAreNotRetried()
    {
        var inner = new Fake(unchecked((int)0x80040237), failures: 1);
        var service = new CustomizationLockRetry(inner, TimeSpan.FromMinutes(5), _ => { });
        Assert.Throws<FaultException<OrganizationServiceFault>>(() => { service.Execute(new WhoAmIFake()); });
        Assert.Equal(1, inner.Calls);
    }

    [Fact]
    public void StopsAtTheTimeLimitWithTheOriginalFault()
    {
        var inner = new Fake(Lock, failures: int.MaxValue);
        var waited = TimeSpan.Zero;
        var service = new CustomizationLockRetry(inner, TimeSpan.FromMinutes(1), w => waited += w);
        var fault = Assert.Throws<FaultException<OrganizationServiceFault>>(() => { service.Update(new Entity("sy_item")); });
        Assert.Equal(Lock, fault.Detail.ErrorCode);
        Assert.True(waited <= TimeSpan.FromMinutes(1));
        Assert.True(inner.Calls > 1);
    }

    sealed class WhoAmIFake : OrganizationRequest { }

    sealed class Fake(int code, int failures) : IOrganizationService
    {
        public static readonly Guid Id = Guid.NewGuid();
        public int Calls;
        void Hit()
        {
            if (Calls++ < failures)
                throw new FaultException<OrganizationServiceFault>(new OrganizationServiceFault { ErrorCode = code, Message = "synthetic" }, "synthetic");
        }
        public Guid Create(Entity entity) { Hit(); return Id; }
        public void Update(Entity entity) => Hit();
        public OrganizationResponse Execute(OrganizationRequest request) { Hit(); return new OrganizationResponse(); }
        public Entity Retrieve(string entityName, Guid id, ColumnSet columnSet) => throw new NotImplementedException();
        public EntityCollection RetrieveMultiple(QueryBase query) => throw new NotImplementedException();
        public void Delete(string entityName, Guid id) => throw new NotImplementedException();
        public void Associate(string entityName, Guid entityId, Relationship relationship, EntityReferenceCollection relatedEntities) => throw new NotImplementedException();
        public void Disassociate(string entityName, Guid entityId, Relationship relationship, EntityReferenceCollection relatedEntities) => throw new NotImplementedException();
    }
}
