// Copyright 2026
//
// Licensed under the Apache License, Version 2.0.

using System.Globalization;
using System.Text;
using System.Text.Json;

namespace RunCat365
{
    internal sealed class CodexMetricInfo
    {
        internal CodexMetricInfo(string title, string formattedValue, double? normalizedValue)
        {
            Title = title;
            FormattedValue = formattedValue;
            NormalizedValue = normalizedValue;
        }

        internal string Title { get; }
        internal string FormattedValue { get; }
        internal double? NormalizedValue { get; }
    }

    internal sealed class CodexUsageInfo
    {
        internal CodexUsageInfo(
            string title,
            IReadOnlyList<CodexMetricInfo> metrics,
            DateTimeOffset? lastUpdatedDate,
            string menuText,
            string tooltipText
        )
        {
            Title = title;
            Metrics = metrics;
            LastUpdatedDate = lastUpdatedDate;
            MenuText = menuText;
            TooltipText = tooltipText;
        }

        internal string Title { get; }
        internal IReadOnlyList<CodexMetricInfo> Metrics { get; }
        internal DateTimeOffset? LastUpdatedDate { get; }
        internal string MenuText { get; }
        internal string TooltipText { get; }
    }

    internal sealed class CodexUsageRepository
    {
        private readonly string snapshotPath = Environment.GetEnvironmentVariable("RUNCAT_OUT_FILE")
            ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                ".codex",
                "runcat-usage.json"
            );

        private readonly string sessionRoot = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ".codex",
            "sessions"
        );

        internal bool IsAvailable => Directory.Exists(sessionRoot) || File.Exists(snapshotPath);

        internal CodexUsageInfo Get()
        {
            try
            {
                var snapshot = TryReadSnapshot();
                var liveTokenCount = TryReadLatestTokenCount();

                // The hook file is useful as a fallback, but it may only be updated
                // after a turn finishes. Reading the live session log keeps this view
                // aligned with the value Codex has most recently emitted.
                if (liveTokenCount is not null)
                {
                    var model = liveTokenCount.Model ?? FindModel(snapshot);
                    var liveUsage = BuildLiveUsage(model, liveTokenCount);
                    if (liveUsage is not null) return liveUsage;
                }

                return snapshot ?? Empty("Codex: waiting for the next turn");
            }
            catch (Exception exception) when (exception is IOException or JsonException or UnauthorizedAccessException)
            {
                return Empty("Codex: usage unavailable");
            }
        }

        private CodexUsageInfo? TryReadSnapshot()
        {
            if (!File.Exists(snapshotPath)) return null;

            using var document = JsonDocument.Parse(ReadSharedText(snapshotPath));
            var root = document.RootElement;
            var title = ReadString(root, "title") ?? "Codex";
            var metricInfos = new List<CodexMetricInfo>();
            DateTimeOffset? lastUpdatedDate = ParseTimestamp(ReadString(root, "lastUpdatedDate"));

            if (root.TryGetProperty("metrics", out var metrics) && metrics.ValueKind == JsonValueKind.Array)
            {
                foreach (var metric in metrics.EnumerateArray())
                {
                    var metricTitle = ReadString(metric, "title");
                    var formattedValue = ReadString(metric, "formattedValue");
                    if (string.IsNullOrWhiteSpace(metricTitle) || string.IsNullOrWhiteSpace(formattedValue)) continue;

                    double? normalizedValue = null;
                    if (metric.TryGetProperty("normalizedValue", out var normalized)
                        && normalized.ValueKind == JsonValueKind.Number
                        && normalized.TryGetDouble(out var parsedNormalized))
                    {
                        normalizedValue = Math.Clamp(parsedNormalized, 0.0, 1.0);
                    }

                    metricInfos.Add(new CodexMetricInfo(metricTitle, formattedValue, normalizedValue));
                }
            }

            return BuildUsage(title, metricInfos, lastUpdatedDate);
        }

        private LiveTokenCount? TryReadLatestTokenCount()
        {
            if (!Directory.Exists(sessionRoot)) return null;

            var candidates = Directory.EnumerateFiles(sessionRoot, "*.jsonl", SearchOption.AllDirectories)
                .Select(path => new { Path = path, LastWriteTimeUtc = GetLastWriteTimeUtc(path) })
                .Where(item => item.LastWriteTimeUtc.HasValue)
                .OrderByDescending(item => item.LastWriteTimeUtc!.Value)
                .Take(8)
                .ToList();

            LiveTokenCount? latest = null;
            foreach (var candidate in candidates)
            {
                string? model = null;
                try
                {
                    using var reader = new StreamReader(
                        new FileStream(candidate.Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete),
                        new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
                        detectEncodingFromByteOrderMarks: true
                    );

                    while (reader.ReadLine() is { } line)
                    {
                        try
                        {
                            using var document = JsonDocument.Parse(line);
                            var root = document.RootElement;
                            if (!root.TryGetProperty("payload", out var payload) || payload.ValueKind != JsonValueKind.Object) continue;

                            var payloadType = ReadString(payload, "type");
                            if (payloadType == "turn_context")
                            {
                                model = ReadString(payload, "model") ?? model;
                                continue;
                            }

                            if (payloadType != "token_count") continue;
                            var parsed = ParseLiveTokenCount(root, payload, model);
                            if (parsed is null) continue;
                            if (latest is null || parsed.Timestamp > latest.Timestamp) latest = parsed;
                        }
                        catch (JsonException)
                        {
                            // The final line can be incomplete while Codex is writing it.
                        }
                    }
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    // A live transcript can be replaced or locked between enumeration and read.
                }
            }

            return latest;
        }

        private static LiveTokenCount? ParseLiveTokenCount(JsonElement root, JsonElement payload, string? model)
        {
            if (!payload.TryGetProperty("info", out var info) || info.ValueKind != JsonValueKind.Object) return null;

            double? contextPercent = null;
            if (info.TryGetProperty("last_token_usage", out var lastUsage)
                && lastUsage.TryGetProperty("total_tokens", out var usedTokens)
                && usedTokens.TryGetDouble(out var used)
                && info.TryGetProperty("model_context_window", out var contextWindow)
                && contextWindow.TryGetDouble(out var window)
                && window > 0)
            {
                contextPercent = Math.Clamp(used / window, 0.0, 1.0);
            }

            var limits = new List<UsageLimit>();
            if (payload.TryGetProperty("rate_limits", out var rateLimits) && rateLimits.ValueKind == JsonValueKind.Object)
            {
                AddLimit(rateLimits, "primary", limits);
                AddLimit(rateLimits, "secondary", limits);
            }

            var timestamp = ParseTimestamp(ReadString(root, "timestamp"));
            if (!timestamp.HasValue) return null;
            return new LiveTokenCount(model, timestamp.Value, contextPercent, limits);
        }

        private static void AddLimit(JsonElement rateLimits, string propertyName, List<UsageLimit> limits)
        {
            if (!rateLimits.TryGetProperty(propertyName, out var limit) || limit.ValueKind != JsonValueKind.Object) return;
            if (!limit.TryGetProperty("used_percent", out var usedPercent) || !usedPercent.TryGetDouble(out var used)) return;
            if (!limit.TryGetProperty("window_minutes", out var windowMinutes) || !windowMinutes.TryGetDouble(out var minutes)) return;

            var title = FormatWindowTitle(minutes);
            if (title is null || limits.Any(item => item.Title == title)) return;
            // Codex currently reports the remaining share for this limit.
            // The dashboard is a usage view, so display the consumed share.
            var clamped = Math.Clamp(1.0 - used / 100.0, 0.0, 1.0);
            limits.Add(new UsageLimit(title, clamped));
        }

        private static CodexUsageInfo? BuildLiveUsage(string? model, LiveTokenCount liveTokenCount)
        {
            var metrics = new List<CodexMetricInfo>();
            if (!string.IsNullOrWhiteSpace(model)) metrics.Add(new CodexMetricInfo("Model", model, null));
            if (liveTokenCount.ContextPercent.HasValue)
            {
                metrics.Add(CreatePercentageMetric("Context", liveTokenCount.ContextPercent.Value));
            }

            // During the current limited-period offer Codex does not return a
            // five-hour window. Keep the row visible and explicit in that case.
            if (!liveTokenCount.Limits.Any(limit => string.Equals(limit.Title, "5h", StringComparison.OrdinalIgnoreCase)))
            {
                metrics.Add(CreatePercentageMetric("5h", 1.0));
            }

            foreach (var limit in liveTokenCount.Limits)
            {
                metrics.Add(CreatePercentageMetric(limit.Title, limit.NormalizedValue));
            }

            return metrics.Count == 0 ? null : BuildUsage("Codex", metrics, liveTokenCount.Timestamp);
        }

        private static CodexMetricInfo CreatePercentageMetric(string title, double normalizedValue)
        {
            var clamped = Math.Clamp(normalizedValue, 0.0, 1.0);
            return new CodexMetricInfo(
                title,
                string.Format(CultureInfo.InvariantCulture, "{0:0.##}%", clamped * 100.0),
                clamped
            );
        }

        private static CodexUsageInfo BuildUsage(
            string title,
            IReadOnlyList<CodexMetricInfo> metricInfos,
            DateTimeOffset? lastUpdatedDate
        )
        {
            if (metricInfos.Count == 0) return Empty($"{title}: no usage data");
            var rows = metricInfos.Select(metric => $"{metric.Title}: {metric.FormattedValue}").ToList();
            var menuText = string.Join("\n", new[] { title }.Concat(rows));
            var tooltipText = string.Join(" | ", new[] { title }.Concat(rows));
            return new(
                title,
                metricInfos,
                lastUpdatedDate,
                menuText,
                tooltipText.Length > 63 ? tooltipText[..63] : tooltipText
            );
        }

        private static string? FindModel(CodexUsageInfo? snapshot)
        {
            return snapshot?.Metrics.FirstOrDefault(metric => string.Equals(metric.Title, "Model", StringComparison.OrdinalIgnoreCase))?.FormattedValue;
        }

        private static string ReadSharedText(string path)
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false), detectEncodingFromByteOrderMarks: true);
            return reader.ReadToEnd();
        }

        private static DateTimeOffset? ParseTimestamp(string? value)
        {
            return DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsed)
                ? parsed
                : null;
        }

        private static DateTimeOffset? GetLastWriteTimeUtc(string path)
        {
            try { return File.GetLastWriteTimeUtc(path); }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { return null; }
        }

        private static string? FormatWindowTitle(double minutes)
        {
            if (minutes <= 0) return null;
            if (Math.Abs(minutes % 1440) < 0.001) return string.Format(CultureInfo.InvariantCulture, "{0:0.##}d", minutes / 1440);
            if (Math.Abs(minutes % 60) < 0.001) return string.Format(CultureInfo.InvariantCulture, "{0:0.##}h", minutes / 60);
            return string.Format(CultureInfo.InvariantCulture, "{0:0.##}m", minutes);
        }

        private static CodexUsageInfo Empty(string message)
        {
            return new("Codex", [], null, message, message);
        }

        private static string? ReadString(JsonElement element, string propertyName)
        {
            return element.TryGetProperty(propertyName, out var value) && value.ValueKind == JsonValueKind.String
                ? value.GetString()
                : null;
        }

        private sealed record UsageLimit(string Title, double NormalizedValue);

        private sealed record LiveTokenCount(
            string? Model,
            DateTimeOffset Timestamp,
            double? ContextPercent,
            IReadOnlyList<UsageLimit> Limits
        );
    }
}
