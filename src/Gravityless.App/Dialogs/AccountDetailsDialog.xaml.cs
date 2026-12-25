using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Gravityless.App.Services;
using Gravityless.Core.Models;
using Gravityless.Core.Services;
using Wpf.Ui.Controls;
using WpfControls = System.Windows.Controls;

namespace Gravityless.App.Dialogs;

public partial class AccountDetailsDialog
{
    private readonly AccountProfile _account;
    private readonly AccountPoolService _accountPool;
    private readonly InstanceService _instanceService;
    private readonly ProxyConfig? _proxyConfig;

    public AccountDetailsDialog(
        AccountProfile account,
        AccountPoolService accountPool,
        InstanceService instanceService,
        ProxyConfig? proxyConfig = null)
    {
        InitializeComponent();
        ThemeService.ApplyTheme(this);
        _account = account;
        _accountPool = accountPool;
        _instanceService = instanceService;
        _proxyConfig = proxyConfig;

        LoadAccountData(showStoredError: true);
    }

    private void LoadAccountData(bool showStoredError = false)
    {
        DisplayNameBox.Text = string.IsNullOrEmpty(_account.DisplayName) ? _account.Email : _account.DisplayName;
        EmailText.Text = _account.Email;

        InstallationIdText.Text = _account.InstallationId;

        if (!string.IsNullOrEmpty(_account.BoundInstanceId))
        {
            var inst = _instanceService.Instances.FirstOrDefault(i => i.Id == _account.BoundInstanceId);
            if (inst != null)
            {
                BoundInstanceNameText.Text = inst.DisplayNameWithShortId;
                BoundInstanceIdText.Text = string.Format(
                    LocalizationService.GetString("AccountDetails_BoundInstanceIdFormat", "实例 ID: {0}"),
                    _account.BoundInstanceId);
            }
            else
            {
                BoundInstanceNameText.Text = string.Format(
                    LocalizationService.GetString("AccountDetails_BoundInstanceFormat", "已绑定 (ID: {0})"),
                    _account.BoundInstanceId);
                BoundInstanceIdText.Text = $"ID: {_account.BoundInstanceId}";
            }
            CopyInstanceIdBtn.Visibility = Visibility.Visible;
        }
        else
        {
            BoundInstanceNameText.Text = LocalizationService.GetString("AccountDetails_NotBound", "未绑定");
            BoundInstanceIdText.Text = LocalizationService.GetString("AccountDetails_NotAssigned", "未分配");
            CopyInstanceIdBtn.Visibility = Visibility.Collapsed;
        }

        RenderTokenStatus();

        var tierLabel = _account.FormatTierSummary();
        if (!string.IsNullOrWhiteSpace(tierLabel))
        {
            AccountTierText.Text = tierLabel;
            AccountTierBadge.Visibility = Visibility.Visible;
        }
        else
        {
            AccountTierBadge.Visibility = Visibility.Collapsed;
        }

        var metaParts = new List<string>();
        var creditsSummary = _account.FormatCreditsSummary();
        if (!string.IsNullOrWhiteSpace(creditsSummary))
        {
            metaParts.Add(string.Format(
                LocalizationService.GetString("AccountDetails_CreditsFormat", "Credits 门槛: {0}"),
                creditsSummary));
        }
        var bankedSummary = _account.FormatBankedResetsSummary();
        if (!string.IsNullOrWhiteSpace(bankedSummary))
        {
            metaParts.Add(string.Format(
                LocalizationService.GetString("AccountDetails_BankedResetsFormat", "Banked Resets: {0}"),
                bankedSummary));
        }
        if (_account.ModelAvailabilities is { Count: > 0 })
        {
            var degraded = _account.ModelAvailabilities
                .Where(m => !string.IsNullOrWhiteSpace(m.State)
                    && !m.State.Contains("OPERATIONAL", StringComparison.OrdinalIgnoreCase)
                    && !m.State.Contains("UNSPECIFIED", StringComparison.OrdinalIgnoreCase))
                .ToList();
            if (degraded.Count > 0)
            {
                metaParts.Add(string.Join(", ", degraded.Select(m => $"{m.ModelId}: {m.State}")));
            }
        }
        if (_account.TelemetryEnabled.HasValue)
        {
            metaParts.Add($"Telemetry: {(_account.TelemetryEnabled.Value ? "On" : "Off")}");
        }
        if (metaParts.Count > 0)
        {
            AccountSubscriptionMetaText.Text = string.Join("  ·  ", metaParts);
            AccountSubscriptionMetaText.Visibility = Visibility.Visible;
        }
        else
        {
            AccountSubscriptionMetaText.Visibility = Visibility.Collapsed;
        }

        if (_account.QuotaLastFetchedAt.HasValue)
        {
            QuotaLastFetchedText.Text = string.Format(
                LocalizationService.GetString("AccountDetails_QuotaSyncedFormat", "同步于: {0}"),
                _account.QuotaLastFetchedAt.Value.ToLocalTime().ToString("HH:mm:ss"));
        }
        else
        {
            QuotaLastFetchedText.Text = LocalizationService.GetString("AccountDetails_QuotaNotCached", "未同步");
        }

        RenderQuotaGroups();
        RenderModelSpecs();

        if (showStoredError && !string.IsNullOrWhiteSpace(_account.QuotaLastError))
        {
            SetRefreshStatus(
                string.Format(
                    LocalizationService.GetString("AccountDetails_QuotaSyncWarningPrefix", "配额同步异常: {0}"),
                    _account.QuotaLastError),
                InfoBarSeverity.Warning,
                closable: true);
        }
    }

    private void RenderQuotaGroups()
    {
        QuotaGroupsPanel.Children.Clear();

        var groups = _account.GetDisplayQuotaGroups().ToList();
        var ordered = new List<QuotaGroupInfo>();

        void Pull(string poolKey, QuotaGroupInfo fallbackPlaceholder)
        {
            var found = groups.FirstOrDefault(g => string.Equals(g.PoolKey, poolKey, StringComparison.OrdinalIgnoreCase));
            if (found != null)
            {
                ordered.Add(found);
                groups.Remove(found);
            }
            else
            {
                ordered.Add(fallbackPlaceholder);
            }
        }

        Pull("gemini", new QuotaGroupInfo
        {
            PoolKey = "gemini",
            Name = LocalizationService.GetString("AccountDetails_GeminiPool", "Gemini 算力池 (Pro & Flash)")
        });
        Pull("claude_gpt", new QuotaGroupInfo
        {
            PoolKey = "claude_gpt",
            Name = LocalizationService.GetString("AccountDetails_ClaudeGptPool", "Claude & GPT 算力池 (Sonnet / GPT)")
        });

        // Append any extra / newly introduced pools (e.g. Neon, Carbon, Hydrogen).
        ordered.AddRange(groups);

        for (int i = 0; i < ordered.Count; i++)
        {
            if (i > 0)
            {
                QuotaGroupsPanel.Children.Add(new WpfControls.Separator
                {
                    Margin = new Thickness(0, 6, 0, 10),
                    Opacity = 0.15
                });
            }

            AddQuotaGroupSection(ordered[i]);
        }
    }

    private static readonly Regex ThinkingDisplayNameRegex = new(
        @"^(?<base>.+?)\s*\((?<effort>Minimal|Low|Medium|High|XHigh|Max|Thinking)\)\s*$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex ThinkingModelIdRegex = new(
        @"^(?<base>.+?)-(?<effort>minimal|low|medium|high|xhigh|max|thinking)$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private sealed record ParsedModelVariant(
        ModelContextSpec Spec,
        string BaseName,
        string? EffortLabel,
        int EffortRank);

    private static ParsedModelVariant ParseModelVariant(ModelContextSpec spec)
    {
        var displayName = spec.DisplayName?.Trim() ?? spec.ModelId;
        string baseName = displayName;
        string? effort = null;

        var mName = ThinkingDisplayNameRegex.Match(displayName);
        if (mName.Success)
        {
            baseName = mName.Groups["base"].Value.Trim();
            effort = NormalizeEffortLabel(mName.Groups["effort"].Value);
        }
        else if (!string.IsNullOrWhiteSpace(spec.ModelId))
        {
            var mId = ThinkingModelIdRegex.Match(spec.ModelId.Trim());
            if (mId.Success)
            {
                effort = NormalizeEffortLabel(mId.Groups["effort"].Value);
            }
        }

        return new ParsedModelVariant(spec, baseName, effort, GetEffortRank(effort));
    }

    private static string NormalizeEffortLabel(string raw) => raw.Trim().ToLowerInvariant() switch
    {
        "minimal" => "Minimal",
        "low" => "Low",
        "medium" => "Medium",
        "high" => "High",
        "xhigh" => "XHigh",
        "max" => "Max",
        "thinking" => "Thinking",
        _ => raw.Trim()
    };

    private static int GetEffortRank(string? effort) => effort?.ToLowerInvariant() switch
    {
        "minimal" => 1,
        "low" => 2,
        "medium" => 3,
        "high" => 4,
        "xhigh" => 5,
        "max" => 6,
        "thinking" => 7,
        _ => 0
    };

    private static string FormatCapRange(IEnumerable<long> values, string format)
    {
        var positive = values.Where(v => v > 0).Distinct().OrderBy(v => v).ToList();
        if (positive.Count == 0) return string.Empty;
        var capText = positive.Count == 1
            ? ModelContextSpec.FormatK(positive[0])
            : $"{ModelContextSpec.FormatK(positive[0])}–{ModelContextSpec.FormatK(positive[^1])}";
        return string.Format(format, capText);
    }

    private static string BuildCompactModelIdSummary(IReadOnlyList<ParsedModelVariant> variants)
    {
        if (variants.Count == 1) return variants[0].Spec.ModelId;

        var ids = variants.Select(v => v.Spec.ModelId).Where(id => !string.IsNullOrWhiteSpace(id)).ToList();
        if (ids.Count == 0) return string.Empty;

        var prefix = ids[0];
        for (int i = 1; i < ids.Count; i++)
        {
            int len = 0;
            int max = Math.Min(prefix.Length, ids[i].Length);
            while (len < max && char.ToLowerInvariant(prefix[len]) == char.ToLowerInvariant(ids[i][len]))
            {
                len++;
            }
            prefix = prefix[..len];
        }

        var trimmedPrefix = prefix.TrimEnd('-', '_', '.');
        var suffixes = ids
            .Select(id => id.Length > prefix.Length ? id[prefix.Length..].TrimStart('-', '_', '.') : string.Empty)
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (!string.IsNullOrWhiteSpace(trimmedPrefix) && suffixes.Count == ids.Count)
        {
            return $"{trimmedPrefix}-{{{string.Join("|", suffixes)}}}";
        }

        return ids[0];
    }

    private static string BuildVariantTooltip(ModelContextSpec spec)
    {
        var lines = new List<string> { $"{spec.DisplayName} ({spec.ModelId})" };
        if (spec.MaxTokens > 0) lines.Add($"MaxTokens: {ModelContextSpec.FormatK(spec.MaxTokens)}");
        if (spec.CheckpointerMaxTokens > 0) lines.Add($"Checkpointer: {ModelContextSpec.FormatK(spec.CheckpointerMaxTokens)}");
        if (spec.CheckpointerThreshold > 0)
        {
            var overhead = spec.CheckpointerOverheadRatio.HasValue
                ? $" / {spec.CheckpointerOverheadRatio.Value * 100:0}%"
                : string.Empty;
            lines.Add($"Threshold: {ModelContextSpec.FormatK(spec.CheckpointerThreshold)}{overhead}");
        }
        if (spec.MaxOutputTokens > 0) lines.Add($"MaxOutput: {ModelContextSpec.FormatK(spec.MaxOutputTokens)}");
        if (spec.MinThinkingBudget.HasValue) lines.Add($"MinThinkingBudget: {spec.MinThinkingBudget.Value}");
        if (!string.IsNullOrWhiteSpace(spec.TagDescription)) lines.Add(spec.TagDescription);
        return string.Join("\n", lines);
    }

    private static string? BuildEffortDiffSummary(IReadOnlyList<ParsedModelVariant> variants)
    {
        if (variants.Count <= 1) return null;

        bool diffMaxTokens = variants.Select(v => v.Spec.MaxTokens).Distinct().Count() > 1;
        bool diffCheckpointer = variants.Select(v => v.Spec.CheckpointerMaxTokens).Distinct().Count() > 1;
        bool diffThreshold = variants.Select(v => v.Spec.CheckpointerThreshold).Distinct().Count() > 1;
        bool diffOutput = variants.Select(v => v.Spec.MaxOutputTokens).Distinct().Count() > 1;
        bool diffThink = variants.Select(v => v.Spec.MinThinkingBudget).Distinct().Count() > 1;

        if (!diffMaxTokens && !diffCheckpointer && !diffThreshold && !diffOutput && !diffThink)
        {
            return null;
        }

        var parts = new List<string>();
        foreach (var v in variants)
        {
            var label = v.EffortLabel ?? v.Spec.ModelId;
            var metrics = new List<string>();
            if (diffThink && v.Spec.MinThinkingBudget.HasValue) metrics.Add($"Think≥{v.Spec.MinThinkingBudget.Value}");
            if (diffMaxTokens && v.Spec.MaxTokens > 0) metrics.Add($"Max {ModelContextSpec.FormatK(v.Spec.MaxTokens)}");
            if (diffCheckpointer && v.Spec.CheckpointerMaxTokens > 0) metrics.Add($"CP {ModelContextSpec.FormatK(v.Spec.CheckpointerMaxTokens)}");
            if (diffThreshold && v.Spec.CheckpointerThreshold > 0) metrics.Add($"Thr {ModelContextSpec.FormatK(v.Spec.CheckpointerThreshold)}");
            if (diffOutput && v.Spec.MaxOutputTokens > 0) metrics.Add($"Out {ModelContextSpec.FormatK(v.Spec.MaxOutputTokens)}");
            if (metrics.Count > 0)
            {
                parts.Add($"{label}: {string.Join(" / ", metrics)}");
            }
        }

        return parts.Count > 0
            ? $"{LocalizationService.GetString("AccountDetails_ThinkingDiffPrefix", "思考档位差异")}: {string.Join("  ·  ", parts)}"
            : null;
    }

    private void RenderModelSpecs()
    {
        if (ModelSpecsPanel == null) return;
        ModelSpecsPanel.Children.Clear();

        var specs = _account.ModelSpecs;
        if (specs == null || specs.Count == 0)
        {
            ModelSpecsPanel.Children.Add(new WpfControls.TextBlock
            {
                Text = LocalizationService.GetString("AccountDetails_ModelSpecsEmpty", "点击下方「刷新 Token 与配额」后展示服务端下发的模型上限与压缩阈值"),
                FontSize = 11.5,
                Opacity = 0.6,
                TextWrapping = TextWrapping.Wrap
            });
            return;
        }

        // Group thinking-effort variants (Low/Medium/High/XHigh/Thinking) under their base model.
        var grouped = new List<(string BaseName, bool Disabled, List<ParsedModelVariant> Variants)>();
        var groupIndex = new Dictionary<(string Key, bool Disabled), int>();

        foreach (var spec in specs)
        {
            var parsed = ParseModelVariant(spec);
            var key = (parsed.BaseName.ToLowerInvariant(), spec.Disabled);
            if (!groupIndex.TryGetValue(key, out var idx))
            {
                idx = grouped.Count;
                groupIndex[key] = idx;
                grouped.Add((parsed.BaseName, spec.Disabled, new List<ParsedModelVariant>()));
            }
            grouped[idx].Variants.Add(parsed);
        }

        for (int i = 0; i < grouped.Count; i++)
        {
            var (baseName, isDisabled, rawVariants) = grouped[i];
            var variants = rawVariants
                .OrderBy(v => v.EffortRank)
                .ThenBy(v => v.Spec.DisplayName, StringComparer.OrdinalIgnoreCase)
                .ToList();
            var primary = variants[0].Spec;

            if (i > 0)
            {
                ModelSpecsPanel.Children.Add(new WpfControls.Separator
                {
                    Margin = new Thickness(0, 7, 0, 7),
                    Opacity = 0.12
                });
            }

            var row = new WpfControls.Grid
            {
                Opacity = isDisabled ? 0.58 : 1.0,
                ToolTip = variants.Count == 1
                    ? BuildVariantTooltip(primary)
                    : (string.IsNullOrWhiteSpace(primary.TagDescription) ? null : primary.TagDescription)
            };
            row.ColumnDefinitions.Add(new WpfControls.ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new WpfControls.ColumnDefinition { Width = GridLength.Auto });

            var left = new WpfControls.StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var nameRow = new WpfControls.WrapPanel { Orientation = WpfControls.Orientation.Horizontal };
            nameRow.Children.Add(new WpfControls.TextBlock
            {
                Text = baseName,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            });

            var tagTitle = variants.Select(v => v.Spec.TagTitle).FirstOrDefault(t => !string.IsNullOrWhiteSpace(t));
            var badgeLabel = isDisabled
                ? (string.IsNullOrWhiteSpace(tagTitle)
                    ? LocalizationService.GetString("AccountDetails_ModelDisabledBadge", "未解锁")
                    : $"{tagTitle} · {LocalizationService.GetString("AccountDetails_ModelDisabledBadge", "未解锁")}")
                : tagTitle;

            if (!string.IsNullOrWhiteSpace(badgeLabel))
            {
                var badgeForeground = isDisabled
                    ? ResolveBrush("TextFillColorSecondaryBrush", Colors.Silver)
                    : string.Equals(tagTitle, "New", StringComparison.OrdinalIgnoreCase)
                        ? ResolveBrush("StatusSuccessBrush", Colors.LightGreen)
                        : ResolveBrush("StatusCautionBrush", Colors.Orange);

                nameRow.Children.Add(new WpfControls.Border
                {
                    CornerRadius = new CornerRadius(4),
                    Padding = new Thickness(5, 1, 5, 1),
                    Margin = new Thickness(6, 0, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                    Background = ResolveBrush("BrandAccentFillStrongerBrush", Colors.DimGray),
                    Child = new WpfControls.TextBlock
                    {
                        Text = badgeLabel,
                        FontSize = 9.5,
                        FontWeight = FontWeights.SemiBold,
                        Foreground = badgeForeground
                    }
                });
            }

            // Render ordered thinking-effort chips inline (hover for exact per-tier specs).
            var effortVariants = variants.Where(v => !string.IsNullOrWhiteSpace(v.EffortLabel)).ToList();
            foreach (var ev in effortVariants)
            {
                nameRow.Children.Add(new WpfControls.Border
                {
                    CornerRadius = new CornerRadius(4),
                    Padding = new Thickness(5, 1, 5, 1),
                    Margin = new Thickness(5, 0, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                    Background = ResolveBrush("SubtleFillColorSecondaryBrush", Colors.DimGray),
                    BorderBrush = ResolveBrush("ControlStrokeColorDefaultBrush", Colors.Gray),
                    BorderThickness = new Thickness(1),
                    ToolTip = BuildVariantTooltip(ev.Spec),
                    Child = new WpfControls.TextBlock
                    {
                        Text = ev.EffortLabel,
                        FontSize = 9.5,
                        FontWeight = FontWeights.Medium,
                        Opacity = 0.88
                    }
                });
            }

            left.Children.Add(nameRow);

            var subParts = new List<string>();
            var idSummary = BuildCompactModelIdSummary(variants);
            if (!string.IsNullOrWhiteSpace(idSummary))
            {
                subParts.Add(idSummary);
            }

            var thresholds = variants.Select(v => v.Spec.CheckpointerThreshold).Where(t => t > 0).Distinct().ToList();
            if (thresholds.Count == 1)
            {
                var overhead = primary.CheckpointerOverheadRatio.HasValue
                    ? $" / {primary.CheckpointerOverheadRatio.Value * 100:0}%"
                    : string.Empty;
                subParts.Add($"Threshold {ModelContextSpec.FormatK(thresholds[0])}{overhead}");
            }

            var minBudgets = variants.Select(v => v.Spec.MinThinkingBudget).Distinct().ToList();
            if (minBudgets.Count == 1 && minBudgets[0] is int minBudget)
            {
                subParts.Add($"Think≥{minBudget}");
            }

            left.Children.Add(new WpfControls.TextBlock
            {
                Text = string.Join(" · ", subParts),
                FontSize = 10.5,
                Opacity = 0.55,
                Margin = new Thickness(0, 2, 0, 0),
                TextTrimming = TextTrimming.CharacterEllipsis
            });

            var diffSummary = BuildEffortDiffSummary(variants);
            if (!string.IsNullOrWhiteSpace(diffSummary))
            {
                left.Children.Add(new WpfControls.TextBlock
                {
                    Text = diffSummary,
                    FontSize = 10.5,
                    Foreground = ResolveBrush("BrandAccentTextBrush", Colors.DeepSkyBlue),
                    Opacity = 0.85,
                    Margin = new Thickness(0, 2, 0, 0),
                    TextWrapping = TextWrapping.Wrap
                });
            }

            WpfControls.Grid.SetColumn(left, 0);
            row.Children.Add(left);

            var rightParts = new List<string>();
            var maxCap = FormatCapRange(
                variants.Select(v => v.Spec.MaxTokens),
                LocalizationService.GetString("AccountDetails_HardwareCapFormat", "硬件上限 {0}"));
            if (!string.IsNullOrEmpty(maxCap)) rightParts.Add(maxCap);

            var cpCap = FormatCapRange(
                variants.Select(v => v.Spec.CheckpointerMaxTokens),
                LocalizationService.GetString("AccountDetails_CheckpointerCapFormat", "Checkpointer {0}"));
            if (!string.IsNullOrEmpty(cpCap)) rightParts.Add(cpCap);

            var outCap = FormatCapRange(
                variants.Select(v => v.Spec.MaxOutputTokens),
                LocalizationService.GetString("AccountDetails_OutputCapFormat", "输出 {0}"));
            if (!string.IsNullOrEmpty(outCap)) rightParts.Add(outCap);

            var rightText = new WpfControls.TextBlock
            {
                Text = string.Join("  ·  ", rightParts),
                FontSize = 11,
                FontWeight = FontWeights.Medium,
                Opacity = 0.85,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(12, 0, 0, 0)
            };
            WpfControls.Grid.SetColumn(rightText, 1);
            row.Children.Add(rightText);

            ModelSpecsPanel.Children.Add(row);
        }
    }

    private void AddQuotaGroupSection(QuotaGroupInfo group)
    {
        bool isClaude = string.Equals(group.PoolKey, "claude_gpt", StringComparison.OrdinalIgnoreCase);

        var primaryBrush = isClaude
            ? ResolveBrush("BrandAccentTextBrush", Colors.MediumPurple)
            : ResolveBrush("BrandAccentBrush", Colors.DeepSkyBlue);
        var secondaryBrush = isClaude
            ? ResolveBrush("StatusCautionBrush", Colors.Orange)
            : ResolveBrush("StatusSuccessBrush", Colors.LightGreen);

        // Section header
        var headerRow = new WpfControls.StackPanel
        {
            Orientation = WpfControls.Orientation.Horizontal,
            Margin = new Thickness(0, 0, 0, 4)
        };
        headerRow.Children.Add(new SymbolIcon
        {
            Symbol = isClaude ? SymbolRegular.Brain24 : SymbolRegular.Sparkle24,
            FontSize = 15,
            Foreground = primaryBrush,
            Margin = new Thickness(0, 0, 6, 0),
            VerticalAlignment = VerticalAlignment.Center
        });
        headerRow.Children.Add(new WpfControls.TextBlock
        {
            Text = ResolvePoolTitle(group),
            FontWeight = FontWeights.Bold,
            FontSize = 13,
            VerticalAlignment = VerticalAlignment.Center
        });
        QuotaGroupsPanel.Children.Add(headerRow);

        if (!string.IsNullOrWhiteSpace(group.Description))
        {
            QuotaGroupsPanel.Children.Add(new WpfControls.TextBlock
            {
                Text = group.Description,
                FontSize = 11,
                Opacity = 0.55,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(21, 0, 0, 6)
            });
        }

        bool hasSyncedAny = group.HasAnyQuota;

        // Since 2.43 the quota summary reports one fraction per model (the window
        // closest to its cap) with no per-window split or reset times. Show that as a
        // single closest-window row instead of empty 5h/weekly rows.
        bool hasWindowedFractions = group.FiveHourFraction.HasValue
            || group.DailyFraction.HasValue
            || group.WeeklyFraction.HasValue;
        if (!hasWindowedFractions && group.HasAnyQuota)
        {
            double? closest = null;
            foreach (var bucket in group.Buckets)
            {
                if (bucket.Disabled || !bucket.RemainingFraction.HasValue) continue;
                closest = closest.HasValue
                    ? Math.Min(closest.Value, bucket.RemainingFraction.Value)
                    : bucket.RemainingFraction.Value;
            }

            if (closest.HasValue)
            {
                var closestLabel = LocalizationService.GetString("AccountDetails_ClosestWindow", "最接近上限的窗口");
                AddQuotaWindowRow(
                    closestLabel,
                    closest,
                    null,
                    "HH:mm",
                    primaryBrush,
                    closestLabel,
                    string.Empty);
            }
        }
        else
        {
        var label5h = LocalizationService.GetString("AccountDetails_5hWindow", "5 小时滚动刷新窗口 (5h)");
        var fallback5h = hasSyncedAny
            ? LocalizationService.GetString("AccountDetails_NoWindowData", "接口未返回该窗口数据 (null)")
            : LocalizationService.GetString("AccountDetails_NoQuota5h", "暂无 5h 配额缓存");
        AddQuotaWindowRow(
            label5h,
            group.FiveHourFraction,
            group.FiveHourResetTime,
            "HH:mm",
            primaryBrush,
            LocalizationService.GetString("AccountDetails_Rolling5h", "5 小时滚动窗口"),
            fallback5h);

        if (group.DailyFraction.HasValue)
        {
            AddQuotaWindowRow(
                LocalizationService.GetString("AccountDetails_DailyWindow", "每日周期窗口 (Daily)"),
                group.DailyFraction,
                group.DailyResetTime,
                "MM-dd HH:mm",
                primaryBrush,
                LocalizationService.GetString("AccountDetails_DailyWindow", "每日周期窗口 (Daily)"),
                string.Empty);
        }

        var labelWeekly = LocalizationService.GetString("AccountDetails_7dWindow", "每周总量上限 (Weekly)");
        var fallbackWeekly = hasSyncedAny
            ? LocalizationService.GetString("AccountDetails_NoWindowData", "接口未返回该窗口数据 (null)")
            : LocalizationService.GetString("AccountDetails_NoQuota7d", "暂无 7d 配额缓存");
        AddQuotaWindowRow(
            labelWeekly,
            group.WeeklyFraction,
            group.WeeklyResetTime,
            "MM-dd HH:mm",
            secondaryBrush,
            LocalizationService.GetString("AccountDetails_WeeklyCeiling7d", "7 天周期上限"),
            fallbackWeekly);
        }

        // Render any extra non-standard windows (e.g. "5d", "12h") returned by CloudCode.
        var renderedExtraWindows = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var bucket in group.Buckets)
        {
            if (!bucket.RemainingFraction.HasValue) continue;
            var win = bucket.Window.Trim().ToLowerInvariant();
            if (win is "" or "5h" or "daily" or "1d" or "24h" or "weekly" or "7d") continue;
            if (!renderedExtraWindows.Add(win)) continue;

            var winTitle = !string.IsNullOrWhiteSpace(bucket.DisplayName)
                ? bucket.DisplayName
                : string.Format(LocalizationService.GetString("AccountDetails_WindowFormat", "{0} 周期窗口"), win);
            AddQuotaWindowRow(winTitle, bucket.RemainingFraction, bucket.ResetTime, "MM-dd HH:mm", secondaryBrush, winTitle, string.Empty);
        }

        // Per-model remaining fractions (2.43+ summary): one bucket per model, each the
        // fraction left in the window closest to its cap. Assist the pool-level row with
        // a per-model breakdown, closest-to-the-limit first.
        if (!hasWindowedFractions)
        {
            var perModel = group.Buckets
                .Where(b => !b.Disabled && b.RemainingFraction.HasValue && !string.IsNullOrWhiteSpace(b.BucketId))
                .GroupBy(b => b.BucketId, StringComparer.OrdinalIgnoreCase)
                .Select(g => g.OrderBy(b => b.RemainingFraction!.Value).First())
                .OrderBy(b => b.RemainingFraction!.Value)
                .ThenBy(b => b.DisplayName, StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (perModel.Count > 1)
            {
                foreach (var bucket in perModel)
                {
                    var modelTitle = !string.IsNullOrWhiteSpace(bucket.DisplayName)
                        ? bucket.DisplayName
                        : bucket.BucketId;
                    AddQuotaWindowRow(modelTitle, bucket.RemainingFraction, bucket.ResetTime, "MM-dd HH:mm", secondaryBrush, string.Empty, string.Empty);
                }
            }
        }
    }

    private string ResolvePoolTitle(QuotaGroupInfo group)
    {
        return group.PoolKey switch
        {
            "gemini" => string.IsNullOrWhiteSpace(group.Name) || group.Name == "Gemini Models"
                ? LocalizationService.GetString("AccountDetails_GeminiPool", "Gemini 算力池 (Pro & Flash)")
                : group.Name,
            "claude_gpt" => string.IsNullOrWhiteSpace(group.Name) || group.Name == "Claude and GPT models"
                ? LocalizationService.GetString("AccountDetails_ClaudeGptPool", "Claude & GPT 算力池 (Sonnet / GPT)")
                : group.Name,
            _ => group.Name
        };
    }

    private void AddQuotaWindowRow(
        string title,
        double? fraction,
        DateTime? resetTime,
        string resetFormat,
        Brush accentBrush,
        string defaultStatusText,
        string nullStatusText)
    {
        var labelRow = new WpfControls.Grid { Margin = new Thickness(4, 4, 0, 2) };
        labelRow.ColumnDefinitions.Add(new WpfControls.ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        labelRow.ColumnDefinitions.Add(new WpfControls.ColumnDefinition { Width = GridLength.Auto });

        var titleText = new WpfControls.TextBlock
        {
            Text = title,
            FontSize = 11,
            Opacity = 0.75,
            VerticalAlignment = VerticalAlignment.Center
        };
        WpfControls.Grid.SetColumn(titleText, 0);

        int pct = fraction.HasValue ? (int)Math.Round(fraction.Value * 100) : 0;
        var valueBrush = fraction.HasValue && pct == 0
            ? ResolveBrush("StatusCriticalBrush", Colors.IndianRed)
            : accentBrush;
        var pctText = new WpfControls.TextBlock
        {
            Text = fraction.HasValue ? $"{pct}%" : "-",
            FontWeight = FontWeights.Bold,
            FontSize = 11,
            Foreground = valueBrush,
            VerticalAlignment = VerticalAlignment.Center
        };
        WpfControls.Grid.SetColumn(pctText, 1);
        labelRow.Children.Add(titleText);
        labelRow.Children.Add(pctText);
        QuotaGroupsPanel.Children.Add(labelRow);

        QuotaGroupsPanel.Children.Add(new WpfControls.ProgressBar
        {
            Height = 5,
            Value = pct,
            Maximum = 100,
            Margin = new Thickness(4, 0, 0, 2),
            Foreground = valueBrush
        });

        string subText = fraction.HasValue
            ? (resetTime.HasValue ? FormatResetLine(resetTime.Value, resetFormat) : defaultStatusText)
            : nullStatusText;

        QuotaGroupsPanel.Children.Add(new WpfControls.TextBlock
        {
            Text = subText,
            FontSize = 11,
            Opacity = 0.55,
            Margin = new Thickness(6, 0, 0, 6)
        });
    }

    /// <summary>"Reset: 14:30 (in 2h 5m)" — the absolute time plus a countdown.</summary>
    private static string FormatResetLine(DateTime targetUtc, string timeFormat)
    {
        return string.Format(
            LocalizationService.GetString("AccountDetails_ResetFormat", "重置: {0} ({1})"),
            targetUtc.ToLocalTime().ToString(timeFormat),
            FormatCountdown(targetUtc));
    }

    /// <summary>Formats relative time to a reset instant.</summary>
    private static string FormatCountdown(DateTime targetUtc)
    {
        var remaining = targetUtc - DateTime.UtcNow;
        if (remaining <= TimeSpan.Zero)
        {
            return LocalizationService.GetString("AccountDetails_ResetSoon", "即将重置");
        }

        if (remaining.TotalHours >= 24)
        {
            return string.Format(
                LocalizationService.GetString("AccountDetails_CountdownDaysFormat", "{0} 天 {1} 小时后"),
                (int)remaining.TotalDays, remaining.Hours);
        }

        return string.Format(
            LocalizationService.GetString("AccountDetails_CountdownHoursFormat", "{0} 小时 {1} 分后"),
            (int)remaining.TotalHours, remaining.Minutes);
    }

    private void OnDisplayNameKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            OnSaveDisplayNameClicked(sender, e);
            e.Handled = true;
        }
    }

    private void OnSaveDisplayNameClicked(object sender, RoutedEventArgs e)
    {
        var newName = DisplayNameBox.Text.Trim();
        if (!string.IsNullOrEmpty(newName))
        {
            _account.DisplayName = newName;
            _accountPool.UpdateAccountDisplayName(_account.Id, newName);
            SetRefreshStatus(
                LocalizationService.GetString("AccountDetails_NameSaved", "账号名称已更新。"),
                InfoBarSeverity.Success,
                closable: true);
        }
    }

    private async void FlashCopyFeedback(object sender)
    {
        if (sender is not WpfControls.Button btn || btn.Content is not SymbolIcon icon) return;
        var origSymbol = icon.Symbol;
        var origBrush = icon.Foreground;
        var origOpacity = icon.Opacity;
        icon.Symbol = SymbolRegular.Checkmark24;
        icon.Foreground = ResolveBrush("StatusSuccessBrush", Colors.LightGreen);
        icon.Opacity = 1.0;
        await Task.Delay(1400);
        icon.Symbol = origSymbol;
        icon.Foreground = origBrush;
        icon.Opacity = origOpacity;
    }

    private void OnCopyInstallationIdClicked(object sender, RoutedEventArgs e)
    {
        try
        {
            Clipboard.SetText(_account.InstallationId);
            FlashCopyFeedback(sender);
        }
        catch { }
    }

    private void OnCopyInstanceIdClicked(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(_account.BoundInstanceId)) return;
        try
        {
            Clipboard.SetText(_account.BoundInstanceId);
            FlashCopyFeedback(sender);
        }
        catch { }
    }

    private void RenderTokenStatus()
    {
        var successBrush = ResolveBrush("StatusSuccessBrush", Colors.LightGreen);
        var cautionBrush = ResolveBrush("StatusCautionBrush", Colors.Orange);
        var criticalBrush = ResolveBrush("StatusCriticalBrush", Colors.IndianRed);
        var neutralBrush = ResolveBrush("StatusNeutralBrush", Colors.Gray);

        // 1. Access Token (short-lived runtime credential)
        var accessToken = _account.AccessToken;
        var atExpiry = _account.AccessTokenExpiresAt;
        bool hasAccess = !string.IsNullOrWhiteSpace(accessToken);

        if (!hasAccess)
        {
            AccessTokenStatusText.Text = LocalizationService.GetString("AccountDetails_AccessTokenNotFetched", "未获取");
            AccessTokenStatusText.Foreground = neutralBrush;
            AccessTokenStatusDot.Fill = neutralBrush;
        }
        else if (_account.IsAccessTokenExpired)
        {
            AccessTokenStatusText.Text = LocalizationService.GetString("AccountDetails_TokenExpired", "已过期");
            AccessTokenStatusText.Foreground = cautionBrush;
            AccessTokenStatusDot.Fill = cautionBrush;
        }
        else if (_account.NeedsRefresh)
        {
            AccessTokenStatusText.Text = LocalizationService.GetString("AccountDetails_TokenExpiringSoon", "即将过期");
            AccessTokenStatusText.Foreground = cautionBrush;
            AccessTokenStatusDot.Fill = cautionBrush;
        }
        else
        {
            AccessTokenStatusText.Text = LocalizationService.GetString("AccountDetails_TokenValid", "有效");
            AccessTokenStatusText.Foreground = successBrush;
            AccessTokenStatusDot.Fill = successBrush;
        }

        AccessTokenPreviewText.Text = FormatMaskedToken(accessToken);
        AccessTokenLastUsedText.Text = _account.AccessTokenLastUsedAt.HasValue
            ? string.Format(
                LocalizationService.GetString("AccountDetails_TokenLastUsedFormat", "最近使用: {0}"),
                _account.AccessTokenLastUsedAt.Value.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss"))
            : LocalizationService.GetString("AccountDetails_TokenNeverUsed", "最近使用: 未使用");

        if (atExpiry.HasValue)
        {
            var localTime = atExpiry.Value.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss");
            AccessTokenExpiryText.Text = atExpiry.Value <= DateTime.UtcNow
                ? string.Format(LocalizationService.GetString("AccountDetails_TokenExpiredAtFormat", "过期时间: {0} (已过期)"), localTime)
                : string.Format(LocalizationService.GetString("AccountDetails_TokenExpiryWithCountdownFormat", "过期时间: {0} ({1})"), localTime, FormatCountdown(atExpiry.Value));
        }
        else
        {
            AccessTokenExpiryText.Text = LocalizationService.GetString("AccountDetails_TokenExpiryUnknown", "过期时间: 未知");
        }

        // 2. Refresh Token (long-lived base credential)
        var refreshToken = _account.RefreshToken;
        var rtExpiry = _account.RefreshTokenExpiresAt;
        bool hasRefresh = !string.IsNullOrWhiteSpace(refreshToken);

        if (!hasRefresh)
        {
            RefreshTokenStatusText.Text = LocalizationService.GetString("AccountDetails_TokenMissing", "缺少 Refresh Token");
            RefreshTokenStatusText.Foreground = criticalBrush;
            RefreshTokenStatusDot.Fill = criticalBrush;
        }
        else if (_account.RefreshTokenRevoked)
        {
            RefreshTokenStatusText.Text = LocalizationService.GetString("AccountDetails_RefreshTokenRevoked", "已失效 (invalid_grant)");
            RefreshTokenStatusText.Foreground = criticalBrush;
            RefreshTokenStatusDot.Fill = criticalBrush;
        }
        else if (rtExpiry.HasValue && rtExpiry.Value <= DateTime.UtcNow)
        {
            RefreshTokenStatusText.Text = LocalizationService.GetString("AccountDetails_TokenExpired", "已过期");
            RefreshTokenStatusText.Foreground = criticalBrush;
            RefreshTokenStatusDot.Fill = criticalBrush;
        }
        else
        {
            RefreshTokenStatusText.Text = LocalizationService.GetString("AccountDetails_TokenValid", "有效");
            RefreshTokenStatusText.Foreground = successBrush;
            RefreshTokenStatusDot.Fill = successBrush;
        }

        RefreshTokenPreviewText.Text = FormatMaskedToken(refreshToken);
        RefreshTokenLastUsedText.Text = _account.RefreshTokenLastUsedAt.HasValue
            ? string.Format(
                LocalizationService.GetString("AccountDetails_TokenLastUsedFormat", "最近使用: {0}"),
                _account.RefreshTokenLastUsedAt.Value.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss"))
            : LocalizationService.GetString("AccountDetails_TokenNeverUsed", "最近使用: 未使用");

        if (_account.RefreshTokenRevoked)
        {
            RefreshTokenExpiryText.Text = LocalizationService.GetString("AccountDetails_RefreshTokenRevokedExpiry", "过期时间: 已失效（需重新捕获登录）");
        }
        else if (rtExpiry.HasValue)
        {
            var localTime = rtExpiry.Value.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss");
            RefreshTokenExpiryText.Text = rtExpiry.Value <= DateTime.UtcNow
                ? string.Format(LocalizationService.GetString("AccountDetails_TokenExpiredAtFormat", "过期时间: {0} (已过期)"), localTime)
                : string.Format(LocalizationService.GetString("AccountDetails_TokenExpiryWithCountdownFormat", "过期时间: {0} ({1})"), localTime, FormatCountdown(rtExpiry.Value));
        }
        else if (hasRefresh)
        {
            RefreshTokenExpiryText.Text = LocalizationService.GetString("AccountDetails_RefreshTokenLongLived", "过期时间: 长期有效（未下发过期时间）");
        }
        else
        {
            RefreshTokenExpiryText.Text = LocalizationService.GetString("AccountDetails_TokenExpiryUnknown", "过期时间: 未知");
        }
    }

    private static string FormatMaskedToken(string? token)
    {
        if (string.IsNullOrWhiteSpace(token)) return "—";
        var trimmed = token.Trim();
        if (trimmed.Length <= 14) return trimmed;
        return $"{trimmed[..8]}…{trimmed[^4..]}";
    }

    private async void OnRefreshTokenClicked(object sender, RoutedEventArgs e)
    {
        RefreshTokenBtn.IsEnabled = false;
        SetRefreshStatus(
            LocalizationService.GetString("AccountDetails_RefreshRunning", "正在刷新 Token 与配额…"),
            InfoBarSeverity.Informational,
            closable: false);

        try
        {
            var (tokenSuccess, quotaSuccess, msg) = await _accountPool.RefreshTokenAndQuotaAsync(_account.Id, _proxyConfig, autoRetry: true);

            if (tokenSuccess)
            {
                var severity = quotaSuccess && string.IsNullOrEmpty(_account.QuotaLastError)
                    ? InfoBarSeverity.Success
                    : InfoBarSeverity.Warning;
                SetRefreshStatus(msg, severity, closable: true);
            }
            else
            {
                SetRefreshStatus(msg, InfoBarSeverity.Error, closable: true);
            }

            LoadAccountData(showStoredError: false);
        }
        catch (Exception ex)
        {
            // async void handler: an unhandled exception would crash the UI thread.
            SetRefreshStatus(
                string.Format(LocalizationService.GetString("AccountDetails_RefreshFailedFormat", "刷新失败: {0}"), ex.Message),
                InfoBarSeverity.Error,
                closable: true);
        }
        finally
        {
            RefreshTokenBtn.IsEnabled = true;
        }
    }

    /// <summary>
    /// Resolves a theme brush by key, falling back to a literal colour when the theme does not
    /// define it. Keeps status dots on the theme palette instead of fixed RGB values.
    /// </summary>
    private Brush ResolveBrush(string key, Color fallback)
    {
        return TryFindResource(key) as Brush ?? new SolidColorBrush(fallback);
    }

    /// <summary>
    /// Updates the refresh InfoBar. Severity replaces the previous coloured text run, so the
    /// result reads the same in light, dark and contrast themes.
    /// </summary>
    private void SetRefreshStatus(string message, InfoBarSeverity severity, bool closable)
    {
        if (RefreshInfoBar == null) return;

        RefreshInfoBar.Severity = severity;
        RefreshInfoBar.Message = message;
        RefreshInfoBar.IsClosable = closable;
        RefreshInfoBar.IsOpen = true;
    }

    private void OnCloseClicked(object sender, RoutedEventArgs e)
    {
        // Persist an edited display name that was never saved explicitly.
        var newName = DisplayNameBox.Text.Trim();
        if (!string.IsNullOrEmpty(newName) && newName != _account.DisplayName)
        {
            _account.DisplayName = newName;
            _accountPool.UpdateAccountDisplayName(_account.Id, newName);
        }

        Close();
    }
}
