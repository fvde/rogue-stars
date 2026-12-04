namespace RogueStars.Sim.Tests;

/// <summary>
/// The balance report (owner 2026-12-04): simulation scenarios that measure pacing and economy are a report for the owner, not a
/// gate. They run only with <c>ROGUESTARS_BALANCE_REPORT=1</c> (on request, or nightly); a failure is a finding to report, never a
/// reason to adjust content or bands (BALANCE_TESTS.md). Without the variable they are skipped, so the default suite stays fast.
/// </summary>
public static class BalanceReport
{
    public const string EnvVar = "ROGUESTARS_BALANCE_REPORT";
    public static bool On => System.Environment.GetEnvironmentVariable(EnvVar) == "1";
    public const string SkipReason = "balance report: run with " + EnvVar + "=1";
}

/// <summary>A balance-report fact: skipped unless <see cref="BalanceReport.EnvVar"/> is 1.</summary>
public sealed class ReportFactAttribute : FactAttribute
{
    public ReportFactAttribute() { if (!BalanceReport.On) Skip = BalanceReport.SkipReason; }
}

/// <summary>A balance-report theory: skipped unless <see cref="BalanceReport.EnvVar"/> is 1.</summary>
public sealed class ReportTheoryAttribute : TheoryAttribute
{
    public ReportTheoryAttribute() { if (!BalanceReport.On) Skip = BalanceReport.SkipReason; }
}
