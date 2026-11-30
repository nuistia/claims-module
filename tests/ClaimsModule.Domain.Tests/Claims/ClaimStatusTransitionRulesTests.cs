using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Claims.Enums;
using ClaimsModule.Domain.Users.Enums;

namespace ClaimsModule.Domain.Tests.Claims;

public class ClaimStatusTransitionRulesTests
{
    /// <summary>The valid transitions, copied from the spec's table in section 4.2.</summary>
    private static readonly (ClaimStatus From, ClaimStatus To)[] SpecTransitions =
    [
        (ClaimStatus.Draft, ClaimStatus.Open),
        (ClaimStatus.Open, ClaimStatus.UnderInvestigation),
        (ClaimStatus.Open, ClaimStatus.PendingPayment),
        (ClaimStatus.Open, ClaimStatus.Closed),
        (ClaimStatus.Open, ClaimStatus.Withdrawn),
        (ClaimStatus.UnderInvestigation, ClaimStatus.Open),
        (ClaimStatus.UnderInvestigation, ClaimStatus.PendingPayment),
        (ClaimStatus.UnderInvestigation, ClaimStatus.Closed),
        (ClaimStatus.UnderInvestigation, ClaimStatus.Withdrawn),
        (ClaimStatus.PendingPayment, ClaimStatus.Closed),
        (ClaimStatus.Closed, ClaimStatus.Reopened),
        (ClaimStatus.Reopened, ClaimStatus.Open),
    ];

    public static TheoryData<ClaimStatus, ClaimStatus> AllowedPairs()
    {
        var data = new TheoryData<ClaimStatus, ClaimStatus>();
        foreach (var (from, to) in SpecTransitions)
        {
            data.Add(from, to);
        }

        return data;
    }

    public static TheoryData<ClaimStatus, ClaimStatus> ForbiddenPairs()
    {
        var data = new TheoryData<ClaimStatus, ClaimStatus>();
        foreach (var from in Enum.GetValues<ClaimStatus>())
        {
            foreach (var to in Enum.GetValues<ClaimStatus>())
            {
                if (!SpecTransitions.Contains((from, to)))
                {
                    data.Add(from, to);
                }
            }
        }

        return data;
    }

    #region All tests

    // Spec 4.2 / BR-ST-01: the rule list is exactly the spec's table, nothing more and nothing less.
    [Fact]
    public void All_MatchesSpecTransitionTableExactly()
    {
        var actual = ClaimStatusTransitionRules.All.Select(r => (r.From, r.To)).ToHashSet();

        Assert.Equal(SpecTransitions.Length, ClaimStatusTransitionRules.All.Count);
        Assert.True(actual.SetEquals(SpecTransitions));
    }

    // Spec 4.2: every listed transition is allowed.
    [Theory]
    [MemberData(nameof(AllowedPairs))]
    public void All_SpecTransition_IsAllowed(ClaimStatus from, ClaimStatus to)
    {
        Assert.Contains(ClaimStatusTransitionRules.All, r => r.From == from && r.To == to);
    }

    // Spec 4.2 / BR-ST-01: "Any transition not listed is invalid". Covers all 37 unlisted pairs, including same-status pairs.
    [Theory]
    [MemberData(nameof(ForbiddenPairs))]
    public void All_UnlistedTransition_IsNotAllowed(ClaimStatus from, ClaimStatus to)
    {
        Assert.DoesNotContain(ClaimStatusTransitionRules.All, r => r.From == from && r.To == to);
    }

    // Assessment BR-C-06 reading (decision in ARCHITECTURE 9): a Draft claim can't go directly to Closed.
    [Fact]
    public void All_DraftToClosed_IsNotAllowed()
    {
        Assert.DoesNotContain(ClaimStatusTransitionRules.All, r => r.From == ClaimStatus.Draft && r.To == ClaimStatus.Closed);
    }

    // BR-ST-04: a closed claim reopens through Reopened, never straight to Open.
    [Fact]
    public void All_ClosedHasOnlyReopenedAsNextStatus()
    {
        var next = ClaimStatusTransitionRules.All.Where(r => r.From == ClaimStatus.Closed).Select(r => r.To);

        Assert.Equal(new[] { ClaimStatus.Reopened }, next);
    }

    // BR-ST-04: Reopened moves immediately to Open, and nowhere else.
    [Fact]
    public void All_ReopenedHasOnlyOpenAsNextStatus()
    {
        var next = ClaimStatusTransitionRules.All.Where(r => r.From == ClaimStatus.Reopened).Select(r => r.To);

        Assert.Equal(new[] { ClaimStatus.Open }, next);
    }

    // Spec 4.2: Withdrawn has no outgoing transition.
    [Fact]
    public void All_WithdrawnIsTerminal()
    {
        Assert.DoesNotContain(ClaimStatusTransitionRules.All, r => r.From == ClaimStatus.Withdrawn);
    }

    // Spec 4.1: nothing moves back into Draft.
    [Fact]
    public void All_NoTransitionLeadsBackToDraft()
    {
        Assert.DoesNotContain(ClaimStatusTransitionRules.All, r => r.To == ClaimStatus.Draft);
    }

    // BR-ST-04: Closed -> Reopened requires the Supervisor role (Managers inherit it, decision D9).
    [Fact]
    public void All_ClosedToReopened_RequiresSupervisor()
    {
        var rule = Assert.Single(ClaimStatusTransitionRules.All, r => r.From == ClaimStatus.Closed && r.To == ClaimStatus.Reopened);

        Assert.Equal(UserRole.Supervisor, rule.RequiredRole);
    }

    // Decision B7: a Handler may perform every other transition.
    [Fact]
    public void All_EveryOtherTransition_RequiresOnlyHandler()
    {
        var others = ClaimStatusTransitionRules.All.Where(r => !(r.From == ClaimStatus.Closed && r.To == ClaimStatus.Reopened));

        Assert.All(others, r => Assert.Equal(UserRole.Handler, r.RequiredRole));
    }

    [Fact]
    public void All_HasNoDuplicatePairs()
    {
        var pairs = ClaimStatusTransitionRules.All.Select(r => (r.From, r.To)).ToList();

        Assert.Equal(pairs.Count, pairs.Distinct().Count());
    }

    #endregion

    #region IsAllowed tests

    // Spec 4.2: every listed transition is allowed.
    [Theory]
    [MemberData(nameof(AllowedPairs))]
    public void IsAllowed_SpecTransition_ReturnsTrue(ClaimStatus from, ClaimStatus to)
    {
        Assert.True(ClaimStatusTransitionRules.IsAllowed(from, to));
    }

    // BR-ST-01: every unlisted pair, including same-status pairs, is refused.
    [Theory]
    [MemberData(nameof(ForbiddenPairs))]
    public void IsAllowed_UnlistedTransition_ReturnsFalse(ClaimStatus from, ClaimStatus to)
    {
        Assert.False(ClaimStatusTransitionRules.IsAllowed(from, to));
    }

    #endregion

    #region NextStatuses tests

    // BR-ST-01: the 422 lists the valid next statuses; for every status they are exactly the spec's targets.
    [Theory]
    [InlineData(ClaimStatus.Draft, new[] { ClaimStatus.Open })]
    [InlineData(ClaimStatus.Open, new[] { ClaimStatus.UnderInvestigation, ClaimStatus.PendingPayment, ClaimStatus.Closed, ClaimStatus.Withdrawn })]
    [InlineData(ClaimStatus.UnderInvestigation, new[] { ClaimStatus.Open, ClaimStatus.PendingPayment, ClaimStatus.Closed, ClaimStatus.Withdrawn })]
    [InlineData(ClaimStatus.PendingPayment, new[] { ClaimStatus.Closed })]
    [InlineData(ClaimStatus.Closed, new[] { ClaimStatus.Reopened })]
    [InlineData(ClaimStatus.Reopened, new[] { ClaimStatus.Open })]
    [InlineData(ClaimStatus.Withdrawn, new ClaimStatus[0])]
    public void NextStatuses_ReturnsSpecTargetsInOrder(ClaimStatus from, ClaimStatus[] expected)
    {
        Assert.Equal(expected, ClaimStatusTransitionRules.NextStatuses(from));
    }

    #endregion
}
