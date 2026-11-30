using System.Net.Http.Json;
using System.Text.Json;
using ClaimsModule.IntegrationTests.Infrastructure;

namespace ClaimsModule.IntegrationTests.Claims;

/// <summary>Builds FNOL request bodies and looks up seeded reference data through the API.</summary>
internal static class ClaimRequests
{
    public const string MeridianPolicyNumber = "POL-2024-001001";
    public const string ArchivedPolicyNumber = "POL-2023-000099";

    /// <summary>A loss date inside the Meridian policy (2024-01-01 to 2026-12-31) and not in the future.</summary>
    public static readonly DateTimeOffset LossDateInMeridianPeriod = new(2025, 6, 15, 10, 30, 0, TimeSpan.Zero);

    public static async Task<Guid> PolicyIdAsync(this HttpClient client, string policyNumber)
    {
        var policies = await client.GetFromJsonAsync<JsonElement>($"/api/policies/search?q={policyNumber}");
        return policies.EnumerateArray().Single().GetProperty("id").GetGuid();
    }

    /// <summary>A complete FNOL body: policy, claimant and one primary risk object, so it raises no Critical issue.</summary>
    public static Dictionary<string, object?> ValidBody(Guid? policyId) => new()
    {
        ["policyId"] = policyId,
        ["lossDate"] = LossDateInMeridianPeriod,
        ["lossDescription"] = "Truck rear-ended at a red light on Interstate 95.",
        ["causeOfLossCode"] = "COL-VEH-COL",
        ["lossLocation"] = "I-95, Exit 12",
        ["estimatedLossAmount"] = 12500.50m,
        ["policeReportNumber"] = "PR-2025-0042",
        ["severity"] = "Critical",
        ["parties"] = new[]
        {
            new Dictionary<string, object?>
            {
                ["role"] = "Claimant", ["type"] = "Company", ["companyName"] = "Meridian Transport LLC",
                ["email"] = "claims@meridian.test", ["phone"] = "+1 555 0100",
            },
            new Dictionary<string, object?>
            {
                ["role"] = "Witness", ["type"] = "Person", ["firstName"] = "Ann", ["lastName"] = "Lee",
            },
        },
        ["riskObjects"] = new[]
        {
            new Dictionary<string, object?>
            {
                ["assetType"] = "Vehicle", ["assetDescription"] = "2022 Freightliner Cascadia",
                ["damageDescription"] = "Rear bumper and trailer doors", ["assetReference"] = "VIN 1FUJHHDR0CLBP1234",
                ["isPrimary"] = true,
            },
        },
    };

    public static async Task<JsonElement> CreateClaimAsync(this HttpClient client, Dictionary<string, object?> body)
    {
        using var response = await client.PostAsJsonAsync("/api/claims", body);
        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException($"POST /api/claims gave {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        }

        return await response.ReadJsonAsync();
    }
}
