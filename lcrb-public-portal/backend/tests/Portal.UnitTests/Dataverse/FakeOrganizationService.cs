using Microsoft.PowerPlatform.Dataverse.Client;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;

namespace Portal.UnitTests.Dataverse;

// Records each call and answers with the given handlers; unused members throw.
internal sealed class FakeOrganizationService : IOrganizationServiceAsync2
{
    public List<object> Calls { get; } = [];

    public Func<QueryBase, EntityCollection> OnQuery { get; set; } = _ => new EntityCollection();

    public Func<OrganizationRequest, OrganizationResponse> OnExecute { get; set; } =
        _ => new OrganizationResponse();

    public Func<Entity, Guid> OnCreate { get; set; } = entity => entity.Id;

    public Func<string, Guid, Entity> OnRetrieve { get; set; } =
        (table, id) => new Entity(table, id);

    public Task<EntityCollection> RetrieveMultipleAsync(
        QueryBase query,
        CancellationToken cancellationToken
    )
    {
        Calls.Add(query);
        return Task.FromResult(OnQuery(query));
    }

    public Task<OrganizationResponse> ExecuteAsync(
        OrganizationRequest request,
        CancellationToken cancellationToken
    )
    {
        Calls.Add(request);
        return Task.FromResult(OnExecute(request));
    }

    public Task<Guid> CreateAsync(Entity entity, CancellationToken cancellationToken)
    {
        Calls.Add(entity);
        return Task.FromResult(OnCreate(entity));
    }

    public Task AssociateAsync(
        string entityName,
        Guid entityId,
        Relationship relationship,
        EntityReferenceCollection relatedEntities,
        CancellationToken cancellationToken
    ) => throw new NotSupportedException();

    public Task<Entity> CreateAndReturnAsync(Entity entity, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task DeleteAsync(string entityName, Guid id, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task DisassociateAsync(
        string entityName,
        Guid entityId,
        Relationship relationship,
        EntityReferenceCollection relatedEntities,
        CancellationToken cancellationToken
    ) => throw new NotSupportedException();

    public Task<Entity> RetrieveAsync(
        string entityName,
        Guid id,
        ColumnSet columnSet,
        CancellationToken cancellationToken
    )
    {
        Calls.Add(columnSet);
        return Task.FromResult(OnRetrieve(entityName, id));
    }

    public Task UpdateAsync(Entity entity, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task AssociateAsync(
        string entityName,
        Guid entityId,
        Relationship relationship,
        EntityReferenceCollection relatedEntities
    ) => throw new NotSupportedException();

    public Task<Guid> CreateAsync(Entity entity) => throw new NotSupportedException();

    public Task DeleteAsync(string entityName, Guid id) => throw new NotSupportedException();

    public Task DisassociateAsync(
        string entityName,
        Guid entityId,
        Relationship relationship,
        EntityReferenceCollection relatedEntities
    ) => throw new NotSupportedException();

    public Task<OrganizationResponse> ExecuteAsync(OrganizationRequest request) =>
        throw new NotSupportedException();

    public Task<Entity> RetrieveAsync(string entityName, Guid id, ColumnSet columnSet) =>
        throw new NotSupportedException();

    public Task<EntityCollection> RetrieveMultipleAsync(QueryBase query) =>
        throw new NotSupportedException();

    public Task UpdateAsync(Entity entity) => throw new NotSupportedException();

    public Guid Create(Entity entity) => throw new NotSupportedException();

    public Entity Retrieve(string entityName, Guid id, ColumnSet columnSet) =>
        throw new NotSupportedException();

    public void Update(Entity entity) => throw new NotSupportedException();

    public void Delete(string entityName, Guid id) => throw new NotSupportedException();

    public OrganizationResponse Execute(OrganizationRequest request) =>
        throw new NotSupportedException();

    public void Associate(
        string entityName,
        Guid entityId,
        Relationship relationship,
        EntityReferenceCollection relatedEntities
    ) => throw new NotSupportedException();

    public void Disassociate(
        string entityName,
        Guid entityId,
        Relationship relationship,
        EntityReferenceCollection relatedEntities
    ) => throw new NotSupportedException();

    public EntityCollection RetrieveMultiple(QueryBase query) => throw new NotSupportedException();
}
