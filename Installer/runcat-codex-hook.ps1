$ErrorActionPreference = "Stop"

$outputPath = $env:RUNCAT_OUT_FILE
if ([string]::IsNullOrWhiteSpace($outputPath)) {
    $outputPath = Join-Path $HOME ".codex\runcat-usage.json"
}

function New-PercentageMetric([string]$title, $usedPercentage) {
    if ($null -eq $usedPercentage) { return $null }
    $number = 0.0
    if (-not [double]::TryParse([string]$usedPercentage, [Globalization.NumberStyles]::Float, [Globalization.CultureInfo]::InvariantCulture, [ref]$number)) {
        return $null
    }
    $clamped = [math]::Max(0.0, [math]::Min($number, 100.0))
    $formatted = [string]::Format([Globalization.CultureInfo]::InvariantCulture, "{0:0.##}%", $clamped)
    return [ordered]@{
        title = $title
        formattedValue = $formatted
        normalizedValue = [math]::Round($clamped / 100.0, 4)
    }
}

function Get-WindowTitle($windowMinutes) {
    if ($null -eq $windowMinutes) { return $null }
    $minutes = 0.0
    if (-not [double]::TryParse([string]$windowMinutes, [Globalization.NumberStyles]::Float, [Globalization.CultureInfo]::InvariantCulture, [ref]$minutes)) {
        return $null
    }
    if ($minutes -gt 0 -and $minutes % 1440 -eq 0) { return "{0:0.##}d" -f ($minutes / 1440) }
    if ($minutes -gt 0 -and $minutes % 60 -eq 0) { return "{0:0.##}h" -f ($minutes / 60) }
    return "{0:0.##}m" -f $minutes
}

function Get-LatestTokenCount([string]$transcriptPath) {
    if ([string]::IsNullOrWhiteSpace($transcriptPath) -or -not (Test-Path -LiteralPath $transcriptPath)) {
        $sessionRoot = Join-Path $HOME ".codex\sessions"
        $transcriptPath = Get-ChildItem -LiteralPath $sessionRoot -Recurse -File -Filter "*.jsonl" -ErrorAction SilentlyContinue |
            Sort-Object LastWriteTime -Descending |
            Select-Object -First 1 -ExpandProperty FullName
    }
    if ([string]::IsNullOrWhiteSpace($transcriptPath) -or -not (Test-Path -LiteralPath $transcriptPath)) { return $null }
    $latest = $null
    try {
        foreach ($line in Get-Content -LiteralPath $transcriptPath -Encoding UTF8) {
            try {
                $event = $line | ConvertFrom-Json
                if ($event.payload.type -eq "token_count") { $latest = $event.payload }
            } catch {
                continue
            }
        }
    } catch {
        return $null
    }
    return $latest
}

try {
    $rawHookInput = [Console]::In.ReadToEnd()
    try {
        $hookInput = $rawHookInput | ConvertFrom-Json
    } catch {
        # Some Windows command hosts collapse doubled backslashes on stdin.
        # Repair only backslashes that are not valid JSON escape sequences.
        $repairedHookInput = [regex]::Replace($rawHookInput, '(?<!\\)\\(?!["\\/bfnrtu])', '$0$0')
        $hookInput = $repairedHookInput | ConvertFrom-Json
    }
    $model = [string]$hookInput.model
    if ([string]::IsNullOrWhiteSpace($model)) { $model = "Codex" }

    $tokenCount = Get-LatestTokenCount ([string]$hookInput.transcript_path)
    $metrics = [System.Collections.Generic.List[object]]::new()
    $metrics.Add([ordered]@{ title = "Model"; formattedValue = $model })

    $context = $null
    if ($null -ne $tokenCount) {
        $usedTokens = $tokenCount.info.last_token_usage.total_tokens
        $contextWindow = $tokenCount.info.model_context_window
        if ($null -ne $usedTokens -and $null -ne $contextWindow -and [double]$contextWindow -gt 0) {
            $context = New-PercentageMetric "Context" (([double]$usedTokens / [double]$contextWindow) * 100.0)
            if ($null -ne $context) { $metrics.Add($context) }
        }

        $limitMetrics = [System.Collections.Generic.List[object]]::new()
        $hasFiveHourLimit = $false
        foreach ($key in @("primary", "secondary")) {
            $limit = $tokenCount.rate_limits.$key
            if ($null -eq $limit) { continue }
            $title = Get-WindowTitle $limit.window_minutes
            $reportedRemaining = if ($null -ne $limit.used_percent) { [double]$limit.used_percent } else { $null }
            $reportedUsage = if ($null -ne $reportedRemaining) { 100.0 - $reportedRemaining } else { $null }
            $metric = if ($title) { New-PercentageMetric $title $reportedUsage } else { $null }
            if ($title -eq "5h") { $hasFiveHourLimit = $true }
            if ($null -ne $metric -and -not ($limitMetrics | Where-Object { $_.title -eq $title })) {
                $limitMetrics.Add($metric)
            }
        }

        if (-not $hasFiveHourLimit) {
            $limitMetrics.Insert(0, (New-PercentageMetric "5h" 100.0))
        }
        foreach ($metric in $limitMetrics) { $metrics.Add($metric) }
    }

    $snapshot = [ordered]@{
        title = "Codex"
        symbol = "camera.aperture"
        metrics = @($metrics)
        lastUpdatedDate = [DateTime]::UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", [Globalization.CultureInfo]::InvariantCulture)
    }
    if ($null -ne $context) { $snapshot.metricsBarValue = $context.formattedValue }

    $parent = Split-Path -Parent $outputPath
    [IO.Directory]::CreateDirectory($parent) | Out-Null
    $temporaryPath = Join-Path $parent (".runcat-" + [guid]::NewGuid().ToString("N") + ".json")
    $json = $snapshot | ConvertTo-Json -Depth 8 -Compress
    [IO.File]::WriteAllText($temporaryPath, $json, [Text.UTF8Encoding]::new($false))
    Move-Item -LiteralPath $temporaryPath -Destination $outputPath -Force
} catch {
    # A telemetry display must never interrupt a Codex turn.
}

Write-Output "{}"
