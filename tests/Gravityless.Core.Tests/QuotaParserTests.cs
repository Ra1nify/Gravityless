using Gravityless.Core.Models;
using Gravityless.Core.Services;

namespace Gravityless.Core.Tests;

public class QuotaParserTests
{
    // 2.43+ shape: one "All Models" group, per-model buckets with only a fraction.
    private const string NewSummaryJson = """
        {
          "description": "View your available model quota.",
          "groups": [{
            "displayName": "All Models",
            "description": "Gemini Pro, Gemini Flash, and Claude/GPT models have separate quota pools, each with a per-week and per-5-hour cap; this shows the one closest to being reached.",
            "buckets": [
              {"bucketId": "gemini-4-carbon-medium", "displayName": "Gemini 4 Carbon (Medium)", "remainingFraction": 0.8},
              {"bucketId": "gemini-4-carbon-high", "displayName": "Gemini 4 Carbon (High)", "remainingFraction": 1},
              {"bucketId": "claude-opus-5-5-high", "displayName": "Claude Opus 5.5 (High)", "remainingFraction": 0.4}
            ]
          }]
        }
        """;

    // Pre-2.43 shape: per-pool groups with windowed buckets + reset times.
    private const string OldSummaryJson = """
        {
          "groups": [
            {"displayName": "Gemini Models", "buckets": [
              {"bucketId": "gemini-pro-5h", "window": "5h", "remainingFraction": 0.8, "resetTime": "2026-12-24T12:00:00Z"},
              {"bucketId": "gemini-pro-7d", "window": "weekly", "remainingFraction": 0.5, "resetTime": "2026-12-29T12:00:00Z"}
            ]},
            {"displayName": "Claude and GPT models", "buckets": [
              {"bucketId": "claude-5h", "window": "5h", "remainingFraction": 0.9, "resetTime": "2026-12-24T12:00:00Z"}
            ]}
          ]
        }
        """;

    [Fact]
    public void NewSummary_SplitsPoolsPerBucket_AndShowsBarePercent()
    {
        var result = AccountPoolService.ParseQuotaResponse(NewSummaryJson, "retrieveUserQuotaSummary");
        result.SyncLegacyScalarProperties();

        Assert.Equal(2, result.Groups.Count);
        var gemini = Assert.Single(result.Groups, g => g.PoolKey == "gemini");
        var claude = Assert.Single(result.Groups, g => g.PoolKey == "claude_gpt");
        Assert.Equal(2, gemini.Buckets.Count);
        Assert.Single(claude.Buckets);
        Assert.Equal("80%", gemini.FormatWindowsSummary());
        Assert.Equal("40%", claude.FormatWindowsSummary());
        Assert.Null(gemini.FiveHourFraction);
        Assert.Null(result.Gemini5hFraction);
    }

    [Fact]
    public void NewSummary_AccountRemainingFractionUsesBucketMinimum()
    {
        var result = AccountPoolService.ParseQuotaResponse(NewSummaryJson);
        var account = new AccountProfile { Email = "u@example.com", QuotaGroups = result.Groups };
        Assert.Equal(0.8, account.GeminiRemainingFraction);
        Assert.Equal(0.4, account.ClaudeGptRemainingFraction);
    }

    [Fact]
    public void OldSummary_WindowedGroups_PreserveLegacyBehavior()
    {
        var result = AccountPoolService.ParseQuotaResponse(OldSummaryJson, "retrieveUserQuotaSummary");
        result.SyncLegacyScalarProperties();

        Assert.Equal(2, result.Groups.Count);
        Assert.Equal(0.8, result.Gemini5hFraction);
        Assert.Equal(0.5, result.Gemini7dFraction);
        Assert.Equal(0.9, result.Claude5hFraction);
        var gemini = Assert.Single(result.Groups, g => g.PoolKey == "gemini");
        Assert.Equal("80%(5h)/50%(7d)", gemini.FormatWindowsSummary());
    }

    [Fact]
    public void ModelsShape_QuotaInfoFractionOnly_SplitsPools()
    {
        const string json = """
            {
              "models": {
                "gemini-4-carbon-medium": {"displayName": "Gemini 4 Carbon (Medium)", "quotaInfo": {"remainingFraction": 0.7}},
                "claude-sonnet-5-5-max": {"displayName": "Claude Sonnet 5.5 (Max)", "quotaInfo": {"remainingFraction": 0.2}}
              }
            }
            """;
        var result = AccountPoolService.ParseQuotaResponse(json, "fetchAvailableModels");
        Assert.Equal(2, result.Groups.Count);
        Assert.Equal("70%", Assert.Single(result.Groups, g => g.PoolKey == "gemini").FormatWindowsSummary());
        Assert.Equal("20%", Assert.Single(result.Groups, g => g.PoolKey == "claude_gpt").FormatWindowsSummary());
    }

    [Fact]
    public void LoadCodeAssist_NewShape_AllowedTiers()
    {
        const string json = """
            {
              "allowedTiers": [
                {"id": "free-tier", "name": "Antigravity"},
                {"id": "standard-tier", "name": "Antigravity", "userDefinedCloudaicompanionProject": true, "isDefault": true, "usesGcpTos": true}
              ],
              "ineligibleTiers": [{"reasonCode": "GOOGLE_TOS_NOT_SUPPORTED_BY_CLIENT", "tierId": "free-tier", "tierName": "Antigravity"}],
              "isWorkspaceUser": false
            }
            """;
        var info = AccountPoolService.ParseLoadCodeAssist(json);
        Assert.Equal("standard-tier", info.TierId);
        Assert.Equal("Antigravity", info.TierName);
        Assert.True(info.UsesGcpTos);
        Assert.Null(info.ProjectId);
    }

    [Fact]
    public void LoadCodeAssist_OldShape_PaidTierWins()
    {
        const string json = """
            {
              "cloudaicompanionProject": {"id": "proj-1"},
              "paidTier": {
                "id": "g1-pro", "name": "Google AI Pro", "usesGcpTos": false,
                "upgradeSubscriptionType": "GOOGLE_ONE_HELIUM",
                "availableCredits": [{"creditType": "AI_CREDITS", "minimumCreditAmountForUsage": "100"}]
              },
              "allowedTiers": [{"id": "standard-tier", "name": "Antigravity", "isDefault": true, "usesGcpTos": true}]
            }
            """;
        var info = AccountPoolService.ParseLoadCodeAssist(json);
        Assert.Equal("proj-1", info.ProjectId);
        Assert.Equal("g1-pro", info.TierId);
        Assert.Equal("GOOGLE_ONE_HELIUM", info.SubscriptionType);
        Assert.False(info.UsesGcpTos);
        Assert.Single(info.Credits!);
    }
}
