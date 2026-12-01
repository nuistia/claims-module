using ClaimsModule.Domain.Common;

namespace ClaimsModule.Domain.Claims;

/// <summary>The loss incident behind a claim (spec 9.2). Exactly one per claim, part of the Claim aggregate.</summary>
public sealed class LossEvent : Entity
{
    public const int LossDescriptionMinLength = 20;
    public const int LossLocationMaxLength = 500;
    public const int PoliceReportNumberMaxLength = 100;

    private LossEvent()
    {
        // For EF Core.
    }

    private LossEvent(
        Guid claimId,
        DateTimeOffset lossDate,
        string lossDescription,
        string? lossLocation,
        string causeOfLossCode,
        Money? estimatedLoss,
        DateTimeOffset reportDate,
        string? policeReportNumber)
    {
        ClaimId = claimId;
        LossDate = lossDate;
        LossDescription = lossDescription;
        LossLocation = lossLocation;
        CauseOfLossCode = causeOfLossCode;
        EstimatedLossAmount = estimatedLoss?.Amount;
        EstimatedLossCurrency = estimatedLoss?.Currency;
        ReportDate = reportDate;
        PoliceReportNumber = policeReportNumber;
    }

    public Guid ClaimId { get; private set; }

    public DateTimeOffset LossDate { get; private set; }

    public string LossDescription { get; private set; } = null!;

    public string? LossLocation { get; private set; }

    /// <summary>References <c>CauseOfLossCodes.Code</c>.</summary>
    public string CauseOfLossCode { get; private set; } = null!;

    /// <summary>The initial estimate's amount. Null when no estimate was given.</summary>
    public decimal? EstimatedLossAmount { get; private set; }

    /// <summary>The initial estimate's currency. Set exactly when <see cref="EstimatedLossAmount"/> is.</summary>
    public string? EstimatedLossCurrency { get; private set; }

    public DateTimeOffset ReportDate { get; private set; }

    public string? PoliceReportNumber { get; private set; }

    public Money? EstimatedLoss =>
        EstimatedLossAmount is { } amount ? new Money(amount, EstimatedLossCurrency!) : null;

    internal static LossEvent Create(
        Guid claimId,
        DateTimeOffset lossDate,
        string lossDescription,
        string? lossLocation,
        string causeOfLossCode,
        Money? estimatedLoss,
        DateTimeOffset reportDate,
        string? policeReportNumber)
    {
        // Field rules (future date, description length, active code) are checked by the command
        // validator and return 422 before we get here (ARCHITECTURE.md, section 9). These guards
        // only stop an invalid object from ever existing.
        ArgumentException.ThrowIfNullOrWhiteSpace(lossDescription);
        ArgumentException.ThrowIfNullOrWhiteSpace(causeOfLossCode);
        if (estimatedLoss is { Amount: < 0 })
        {
            throw new ArgumentOutOfRangeException(nameof(estimatedLoss), "An estimated loss cannot be negative.");
        }

        return new LossEvent(
            claimId,
            lossDate,
            lossDescription.Trim(),
            string.IsNullOrWhiteSpace(lossLocation) ? null : lossLocation.Trim(),
            causeOfLossCode.Trim(),
            estimatedLoss,
            reportDate,
            string.IsNullOrWhiteSpace(policeReportNumber) ? null : policeReportNumber.Trim());
    }
}
