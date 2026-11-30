using ClaimsModule.Domain.Common.Results;
using ClaimsModule.Domain.Reserves.Enums;

namespace ClaimsModule.Domain.Reserves;

/// <summary>Expected failures of the ReserveComponent aggregate. The codes are stable; clients and tests may rely on them.</summary>
public static class ReserveErrors
{
    public static Error CurrencyMismatch(string reserveCurrency) => Error.Validation(
        "Reserve.CurrencyMismatch", $"This reserve is held in {reserveCurrency}.").ForField("Amount");

    /// <summary>BR-C-06, with the spec's warning text.</summary>
    public static readonly Error PolicyRequired = Error.BusinessRule(
        "Reserve.PolicyRequired",
        "No policy linked — claim requires policy association before financial actions are permitted.");

    /// <summary>The reserve component id doesn't belong to the claim.</summary>
    public static readonly Error ComponentNotFound = Error.NotFound(
        "Reserve.Component.NotFound", "The reserve component does not belong to this claim.");

    /// <summary>Decision B22: an Adjust or Reverse needs a component that an Add has opened.</summary>
    public static Error ComponentNotOpened(ReserveComponentType componentType) => Error.BusinessRule(
        "Reserve.Component.NotOpened", $"The claim has no {componentType} reserve yet; open it with an Add transaction.")
        .ForField("Component");

    public static readonly Error ComponentNotActive = Error.BusinessRule(
        "Reserve.ComponentNotActive", "This reserve component is closed.");

    /// <summary>BR-R-01, with the spec's message (spec 8).</summary>
    public static readonly Error AmountMustBePositive = Error.Validation(
        "Reserve.AmountMustBePositive", "Reserve amount must be greater than zero.").ForField("Amount");

    public static readonly Error AmountMustNotBeZero = Error.Validation(
        "Reserve.AmountMustNotBeZero", "Reserve amount must not be zero.").ForField("Amount");

    /// <summary>Decision B5: only SubrogationRecoverable may go below zero.</summary>
    public static readonly Error BalanceWouldBeNegative = Error.BusinessRule(
        "Reserve.BalanceWouldBeNegative", "The reserve balance can't go below zero.").ForField("Amount");

    public static readonly Error NothingToReverse = Error.BusinessRule(
        "Reserve.NothingToReverse", "The reserve balance is already zero.");

    /// <summary>Decision B20: a reversal is for the balance at submission time.</summary>
    public static readonly Error BalanceChangedSinceReversal = Error.BusinessRule(
        "Reserve.BalanceChangedSinceReversal",
        "The reserve balance changed after this reversal was submitted; retract it and submit a new one.");

    public static readonly Error ChangeReasonRequired = Error.Validation(
        "Reserve.ChangeReasonRequired", "A change reason is required.").ForField("ChangeReason");

    public static readonly Error TransactionNotFound = Error.NotFound(
        "Reserve.Transaction.NotFound", "The reserve transaction does not belong to this reserve.");

    /// <summary>Spec 6.4: only a pending transaction can be approved, rejected or retracted.</summary>
    public static readonly Error TransactionNotPending = Error.BusinessRule(
        "Reserve.Transaction.NotPending", "Only a reserve pending approval can be approved, rejected or retracted.");

    /// <summary>BR-R-03, with the spec's message.</summary>
    public static readonly Error SelfApproval = Error.BusinessRule(
        "Reserve.SelfApproval", "Self-approval is not permitted.");

    /// <summary>Decision B19: the submitter retracts instead.</summary>
    public static readonly Error SelfRejection = Error.BusinessRule(
        "Reserve.SelfRejection", "You can't reject your own reserve; retract it instead.");

    /// <summary>BR-R-02, with the spec's message (spec 8).</summary>
    public static readonly Error InsufficientAuthority = Error.BusinessRule(
        "Reserve.InsufficientAuthority", "Your role does not have authority to approve this reserve amount.");

    public static readonly Error RejectionReasonRequired = Error.Validation(
        "Reserve.RejectionReasonRequired", "A rejection reason is required.").ForField("Reason");

    /// <summary>Spec 6.4 and 12: only the submitter may retract.</summary>
    public static readonly Error OnlySubmitterCanRetract = Error.Forbidden(
        "Reserve.OnlySubmitterCanRetract", "Only the submitter can retract a pending reserve.");

    /// <summary>Spec 11.3: only a Failed GL posting has a retry button.</summary>
    public static readonly Error PostingNotFailed = Error.BusinessRule(
        "Reserve.Posting.NotFailed", "Only a failed GL posting can be retried.");

    /// <summary>BR-R-05: the approval would take the claim above $10M and the claim has no override.</summary>
    public static readonly Error ClaimLimitOverrideRequired = Error.BusinessRule(
        "Reserve.ClaimLimitOverrideRequired",
        "Total reserves will exceed $10,000,000. A Manager must set the override flag on the claim first.");
}
