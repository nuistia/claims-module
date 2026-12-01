using ClaimsModule.Application.Claims.AddParty;
using ClaimsModule.Application.Claims.ChangeStatus;
using ClaimsModule.Application.Claims.CreateClaim;
using ClaimsModule.Application.Claims.UpdateNotes;
using ClaimsModule.Application.Claims.WaiveValidationIssue;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Claims.Enums;

namespace ClaimsModule.Application.Tests.Claims;

public class ClaimMaintenanceValidatorTests
{
    private static readonly Guid ClaimId = Guid.NewGuid();

    #region UpdateClaimNotesCommandValidator tests

    // Boundary values: the limit counts the trimmed text (the domain stores it trimmed).
    [Theory]
    [InlineData(0, 0, true)]
    [InlineData(Claim.NotesMaxLength, 0, true)]
    [InlineData(Claim.NotesMaxLength, 3, true)]
    [InlineData(Claim.NotesMaxLength + 1, 0, false)]
    public void UpdateNotes_Length_Boundary(int length, int surroundingSpaces, bool expectedValid)
    {
        var spaces = new string(' ', surroundingSpaces);
        var command = new UpdateClaimNotesCommand(ClaimId, spaces + new string('n', length) + spaces);

        Assert.Equal(expectedValid, new UpdateClaimNotesCommandValidator().Validate(command).IsValid);
    }

    [Fact]
    public void UpdateNotes_Null_IsValid()
    {
        Assert.True(new UpdateClaimNotesCommandValidator().Validate(new UpdateClaimNotesCommand(ClaimId, null)).IsValid);
    }

    #endregion

    #region WaiveValidationIssueCommandValidator tests

    // Spec 4.2 "or all waived" needs a reason (decisions.md D8); the column holds 500 characters.
    [Theory]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData("x", true)]
    public void Waive_ReasonRequired(string? reason, bool expectedValid)
    {
        var result = new WaiveValidationIssueCommandValidator().Validate(new WaiveValidationIssueCommand(ClaimId, Guid.NewGuid(), reason));

        Assert.Equal(expectedValid, result.IsValid);
        if (!expectedValid)
        {
            Assert.Equal(ClaimErrors.WaiveReasonRequired.Code, Assert.Single(result.Errors).ErrorCode);
        }
    }

    [Theory]
    [InlineData(ClaimValidationIssue.MessageMaxLength, true)]
    [InlineData(ClaimValidationIssue.MessageMaxLength + 1, false)]
    public void Waive_ReasonLength_Boundary(int length, bool expectedValid)
    {
        var command = new WaiveValidationIssueCommand(ClaimId, Guid.NewGuid(), new string('r', length));

        Assert.Equal(expectedValid, new WaiveValidationIssueCommandValidator().Validate(command).IsValid);
    }

    #endregion

    #region AddClaimPartyCommandValidator tests

    // Spec 9.3: the party's errors are keyed by the field itself, as at intake.
    [Fact]
    public void AddParty_PersonWithoutLastName_ReportsLastName()
    {
        var command = new AddClaimPartyCommand(ClaimId, new NewClaimParty { Role = PartyRole.Witness, Type = PartyType.Person, FirstName = "Ann" });

        var result = new AddClaimPartyCommandValidator().Validate(command);

        Assert.Equal("LastName", Assert.Single(result.Errors).PropertyName);
    }

    [Fact]
    public void AddParty_ValidCompany_IsValid()
    {
        var command = new AddClaimPartyCommand(ClaimId, new NewClaimParty { Role = PartyRole.Insured, Type = PartyType.Company, CompanyName = "Meridian" });

        Assert.True(new AddClaimPartyCommandValidator().Validate(command).IsValid);
    }

    #endregion

    #region ChangeClaimStatusCommandValidator tests

    [Fact]
    public void ChangeStatus_MissingTarget_ReportsTargetRequired()
    {
        var result = new ChangeClaimStatusCommandValidator().Validate(new ChangeClaimStatusCommand(ClaimId, null, null, false));

        Assert.Equal("Claim.Status.TargetRequired", Assert.Single(result.Errors).ErrorCode);
    }

    [Fact]
    public void ChangeStatus_UnknownTarget_ReportsTargetInvalid()
    {
        var result = new ChangeClaimStatusCommandValidator().Validate(new ChangeClaimStatusCommand(ClaimId, (ClaimStatus)99, null, false));

        Assert.Equal("Claim.Status.TargetInvalid", Assert.Single(result.Errors).ErrorCode);
    }

    // Spec 4.2 / BR-ST-04: withdrawing and reopening need a reason; other moves don't.
    [Theory]
    [InlineData(ClaimStatus.Withdrawn, null, false)]
    [InlineData(ClaimStatus.Withdrawn, "   ", false)]
    [InlineData(ClaimStatus.Withdrawn, "Claimant withdrew.", true)]
    [InlineData(ClaimStatus.Reopened, null, false)]
    [InlineData(ClaimStatus.Reopened, "", false)]
    [InlineData(ClaimStatus.Reopened, "New evidence.", true)]
    [InlineData(ClaimStatus.Open, null, true)]
    [InlineData(ClaimStatus.UnderInvestigation, null, true)]
    [InlineData(ClaimStatus.PendingPayment, null, true)]
    [InlineData(ClaimStatus.Closed, null, true)]
    public void ChangeStatus_ReasonRequiredOnlyToWithdrawOrReopen(ClaimStatus target, string? reason, bool expectedValid)
    {
        var result = new ChangeClaimStatusCommandValidator().Validate(new ChangeClaimStatusCommand(ClaimId, target, reason, false));

        Assert.Equal(expectedValid, result.IsValid);
        if (!expectedValid)
        {
            var error = Assert.Single(result.Errors);
            Assert.Equal(ClaimErrors.StatusReasonRequired.Code, error.ErrorCode);
            Assert.Equal("Reason", error.PropertyName);
        }
    }

    // Boundary values: Claims.ClosureReason holds 500 characters; the limit counts the trimmed text.
    [Theory]
    [InlineData(Claim.ClosureReasonMaxLength, 0, true)]
    [InlineData(Claim.ClosureReasonMaxLength, 2, true)]
    [InlineData(Claim.ClosureReasonMaxLength + 1, 0, false)]
    public void ChangeStatus_ReasonLength_Boundary(int length, int surroundingSpaces, bool expectedValid)
    {
        var spaces = new string(' ', surroundingSpaces);
        var command = new ChangeClaimStatusCommand(ClaimId, ClaimStatus.Closed, spaces + new string('r', length) + spaces, true);

        var result = new ChangeClaimStatusCommandValidator().Validate(command);

        Assert.Equal(expectedValid, result.IsValid);
        if (!expectedValid)
        {
            Assert.Equal("Claim.Status.ReasonTooLong", Assert.Single(result.Errors).ErrorCode);
        }
    }

    #endregion
}
