using System.Security.Claims;
using ClaimsModule.Domain.Reserves;
using ClaimsModule.Domain.Reserves.Enums;
using ClaimsModule.IntegrationTests.Infrastructure;
using ClaimsModule.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;

namespace ClaimsModule.IntegrationTests.Claims;

/// <summary>
/// Puts reserves straight into the test database. The claim status tests only need the reserve facts their rules
/// read (a balance, a pending or an approved transaction), so they don't go through the reserve endpoints.
/// </summary>
internal static class ReserveTestData
{
    /// <summary>Adds a reserve component with the given current amount, stamped with the client user's tenant.</summary>
    public static async Task<Guid> AddReserveComponentAsync(
        this ClaimsApiFactory factory, HttpClient client, Guid claimId, ReserveComponentType type, decimal currentAmount)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        ActAsClientUser(scope.ServiceProvider, client);

        var db = scope.ServiceProvider.GetRequiredService<ClaimsDbContext>();
        var component = ReserveComponent.Create(claimId, type);
        db.ReserveComponents.Add(component);
        await db.SaveChangesAsync();
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE ClaimReserveComponents SET CurrentAmount = {currentAmount} WHERE ReserveComponentId = {component.Id}");
        return component.Id;
    }

    /// <summary>Adds the component's first transaction (change sequence 1) with the given approval status.</summary>
    public static async Task AddReserveTransactionAsync(
        this ClaimsApiFactory factory, HttpClient client, Guid componentId, Guid claimId, ApprovalStatus approvalStatus)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var token = ClientToken(client);
        var userId = Guid.Parse(token.Subject);
        var organizationId = Guid.Parse(token.GetClaim("org").Value);
        var now = DateTimeOffset.UtcNow;

        var db = scope.ServiceProvider.GetRequiredService<ClaimsDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO ReserveHistory
                (ReserveComponentId, ClaimId, ChangeSequence, TransactionType, Amount, Currency, ChangeReason,
                 RequiredAuthority, ApprovalStatus, SubmittedByUserId, SubmittedAt, PostingStatus, IdempotencyKey,
                 CreatedAt, UpdatedAt, OrganizationEntityId)
            VALUES
                ({componentId}, {claimId}, 1, {nameof(ReserveTransactionType.Add)}, {5000m}, 'USD', 'Test reserve',
                 {nameof(RequiredAuthority.None)}, {approvalStatus.ToString()}, {userId}, {now},
                 {nameof(PostingStatus.NotApplicable)}, {$"Reserve:{componentId}:Change:1"}, {now}, {now}, {organizationId})
            """);
    }

    /// <summary>New rows are stamped with the signed-in user's tenant, so the scope acts as the client's user.</summary>
    private static void ActAsClientUser(IServiceProvider services, HttpClient client)
    {
        services.GetRequiredService<IHttpContextAccessor>().HttpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(ClientToken(client).Claims, "Test")),
        };
    }

    private static JsonWebToken ClientToken(HttpClient client) =>
        new(client.DefaultRequestHeaders.Authorization!.Parameter);
}
