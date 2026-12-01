using System.Globalization;
using ClaimsModule.Domain.Reserves.Enums;

namespace ClaimsModule.Application.Reserves.GlPosting;

/// <summary>
/// The simulated double-entry journal of a reserve change (spec 6.5): an increase debits "Change in Outstanding
/// Reserves" and credits "Outstanding Loss Reserves"; a decrease is the opposite entry, always with a positive amount
/// (decisions.md B24).
/// </summary>
internal static class GlJournal
{
    public const string ChangeInOutstandingReserves = "Change in Outstanding Reserves";
    public const string OutstandingLossReserves = "Outstanding Loss Reserves";

    public static GlJournalEntry For(ReserveComponentType component, decimal amount, string currency) =>
        amount >= 0m
            ? new GlJournalEntry(component, ChangeInOutstandingReserves, OutstandingLossReserves, amount, currency)
            : new GlJournalEntry(component, OutstandingLossReserves, ChangeInOutstandingReserves, -amount, currency);
}

/// <summary>One journal line pair: the debit account, the credit account and the (positive) amount.</summary>
internal sealed record GlJournalEntry(ReserveComponentType Component, string Debit, string Credit, decimal Amount, string Currency)
{
    /// <summary>The spec's wording: "DR … / CR …, Amount = …".</summary>
    public string Describe() => string.Create(
        CultureInfo.InvariantCulture, $"Simulated GL posting: DR {Debit} / CR {Credit}, Amount = {Amount:N2} {Currency}.");
}
