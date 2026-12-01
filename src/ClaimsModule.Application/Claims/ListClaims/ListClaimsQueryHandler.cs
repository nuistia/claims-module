using AutoMapper;
using AutoMapper.QueryableExtensions;
using ClaimsModule.Application.Abstractions.Persistence;
using ClaimsModule.Application.Common;
using ClaimsModule.Application.Messaging;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Common.Results;
using ClaimsModule.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace ClaimsModule.Application.Claims.ListClaims;

internal sealed class ListClaimsQueryHandler : IQueryHandler<ListClaimsQuery, PagedResult<ClaimSummaryDto>>
{
    private readonly IReadDbContext _readDb;
    private readonly IMapper _mapper;
    private readonly TimeProvider _timeProvider;

    public ListClaimsQueryHandler(IReadDbContext readDb, IMapper mapper, TimeProvider timeProvider)
    {
        _readDb = readDb;
        _mapper = mapper;
        _timeProvider = timeProvider;
    }

    public async Task<Result<PagedResult<ClaimSummaryDto>>> Handle(ListClaimsQuery request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var claims = ApplyFilters(_readDb.Claims, _readDb.AppUsers, request);
        var totalCount = await claims.CountAsync(cancellationToken);

        var items = await claims
            .OrderByDescending(c => c.ReportedDate)
            .ThenByDescending(c => c.Id)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ProjectTo<ClaimSummaryDto>(_mapper.ConfigurationProvider)
            .ToListAsync(cancellationToken);

        await ClaimReadModel.FillDerivedFieldsAsync(_readDb, items, _timeProvider.GetUtcNow(), cancellationToken);

        return new PagedResult<ClaimSummaryDto>(items, request.Page, request.PageSize, totalCount);
    }

    private static IQueryable<Claim> ApplyFilters(IQueryable<Claim> claims, IQueryable<AppUser> users, ListClaimsQuery request)
    {
        if (request.Status is { Count: > 0 } statuses)
        {
            claims = claims.Where(c => statuses.Contains(c.Status));
        }

        if (request.DateFrom is { } dateFrom)
        {
            var from = ToUtcStartOfDay(dateFrom);
            claims = claims.Where(c => c.LossEvent.LossDate >= from);
        }

        if (request.DateTo is { } dateTo)
        {
            // Inclusive: everything before the start of the next day.
            var before = ToUtcStartOfDay(dateTo.AddDays(1));
            claims = claims.Where(c => c.LossEvent.LossDate < before);
        }

        if (request.AssignedHandlerId is { } handlerId)
        {
            claims = claims.Where(c => c.AssignedHandlerId == handlerId);
        }

        if (!string.IsNullOrWhiteSpace(request.AssignedHandler))
        {
            var handlerPattern = $"%{LikePattern.Escape(request.AssignedHandler.Trim())}%";
            var handlerIds = users
                .Where(u => EF.Functions.Like(u.DisplayName, handlerPattern, LikePattern.EscapeCharacter))
                .Select(u => u.Id);
            claims = claims.Where(c => c.AssignedHandlerId != null && handlerIds.Contains(c.AssignedHandlerId.Value));
        }

        if (!string.IsNullOrWhiteSpace(request.CauseOfLossCode))
        {
            var code = request.CauseOfLossCode.Trim();
            claims = claims.Where(c => c.LossEvent.CauseOfLossCode == code);
        }

        if (request.PolicyId is { } policyId)
        {
            claims = claims.Where(c => c.PolicyId == policyId);
        }

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var pattern = $"%{LikePattern.Escape(request.Search.Trim())}%";

            // ClaimNumber is a value object stored as a string; the double cast lets EF Core compare the column
            // itself (it can't translate .Value on a converted property).
            claims = claims.Where(c =>
                EF.Functions.Like((string)(object)c.ClaimNumber, pattern, LikePattern.EscapeCharacter)
                || (c.ClientName != null && EF.Functions.Like(c.ClientName, pattern, LikePattern.EscapeCharacter)));
        }

        return claims;
    }

    private static DateTimeOffset ToUtcStartOfDay(DateOnly day) =>
        new(day.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
}
