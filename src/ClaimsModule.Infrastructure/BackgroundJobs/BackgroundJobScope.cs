namespace ClaimsModule.Infrastructure.BackgroundJobs;

/// <summary>
/// The tenant a background job works in. A job has no JWT, so it sets the organisation from its arguments before it
/// sends a command; <see cref="Identity.CurrentUser"/> then returns it, and the tenant filter and new rows use it
/// (decisions.md B23). One per DI scope, so per job.
/// </summary>
public sealed class BackgroundJobScope
{
    public Guid? OrganizationEntityId { get; private set; }

    public void Enter(Guid organizationEntityId)
    {
        if (OrganizationEntityId is { } current && current != organizationEntityId)
        {
            throw new InvalidOperationException("A background job scope serves one organisation only.");
        }

        OrganizationEntityId = organizationEntityId;
    }
}
