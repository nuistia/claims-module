using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Claims.Enums;
using ClaimsModule.Domain.Users.Enums;

namespace ClaimsModule.Domain.Tests.Claims;

public class ClaimStatusTransitionTests
{
    #region Create tests

    // Decision A9: a seeded row of the ClaimStatusTransitions table.
    [Fact]
    public void Create_StoresPairAndRequiredRole()
    {
        var id = Guid.NewGuid();

        var transition = ClaimStatusTransition.Create(id, ClaimStatus.Closed, ClaimStatus.Reopened, UserRole.Supervisor);

        Assert.Equal(id, transition.Id);
        Assert.Equal(ClaimStatus.Closed, transition.FromStatus);
        Assert.Equal(ClaimStatus.Reopened, transition.ToStatus);
        Assert.Equal(UserRole.Supervisor, transition.RequiredRole);
    }

    // Spec 4.2: a transition changes the status; same-status pairs are not in the table.
    [Theory]
    [InlineData(ClaimStatus.Draft)]
    [InlineData(ClaimStatus.Open)]
    [InlineData(ClaimStatus.Closed)]
    public void Create_SameFromAndTo_Throws(ClaimStatus status)
    {
        Assert.Throws<ArgumentException>(() => ClaimStatusTransition.Create(Guid.NewGuid(), status, status, UserRole.Handler));
    }

    [Fact]
    public void Create_EmptyId_Throws()
    {
        Assert.Throws<ArgumentException>(() => ClaimStatusTransition.Create(Guid.Empty, ClaimStatus.Draft, ClaimStatus.Open, UserRole.Handler));
    }

    #endregion
}
