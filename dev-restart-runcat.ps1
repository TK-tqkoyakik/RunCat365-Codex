$ErrorActionPreference = "Stop"

$repoRoot = $PSScriptRoot
$projectPath = Join-Path $repoRoot "RunCat365\RunCat365.csproj"
$outputDirectory = [IO.Path]::GetFullPath((Join-Path $repoRoot "..\..\outputs\RunCat-Codex"))
$outputExe = Join-Path $outputDirectory "RunCat365.exe"

function Show-RestartError([string] $message) {
    try {
        Add-Type -AssemblyName System.Windows.Forms
        [System.Windows.Forms.MessageBox]::Show(
            $message,
            "RunCat-Codex update failed",
            [System.Windows.Forms.MessageBoxButtons]::OK,
            [System.Windows.Forms.MessageBoxIcon]::Error
        ) | Out-Null
    }
    catch {
        Write-Error $message
    }
}

function Stop-CurrentRunCat {
    $targetPaths = @([IO.Path]::GetFullPath($outputExe))
    $releaseRoot = Join-Path $repoRoot "RunCat365\bin"
    $releaseExecutables = @(Get-ChildItem -LiteralPath $releaseRoot -Recurse -Filter "RunCat 365.exe" -File -ErrorAction SilentlyContinue)
    foreach ($releaseExecutable in $releaseExecutables) {
        $targetPaths += [IO.Path]::GetFullPath($releaseExecutable.FullName)
    }

    foreach ($processName in @("RunCat365", "RunCat 365")) {
        foreach ($process in @(Get-Process -Name $processName -ErrorAction SilentlyContinue)) {
            try {
                if ($process.Path -and ($targetPaths -contains [IO.Path]::GetFullPath($process.Path))) {
                    Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue
                }
            }
            catch {
                # Ignore processes that already exited.
            }
            finally {
                $process.Dispose()
            }
        }
    }
    Start-Sleep -Milliseconds 800
}

try {
    if (-not (Test-Path -LiteralPath $projectPath)) {
        throw "RunCat365.csproj was not found.`n$projectPath"
    }

    $sourceFiles = Get-ChildItem -LiteralPath (Join-Path $repoRoot "RunCat365") -Recurse -File |
        Where-Object { $_.FullName -notmatch "\\(bin|obj)\\" }
    $latestSource = $sourceFiles |
        Sort-Object LastWriteTimeUtc -Descending |
        Select-Object -First 1
    $releaseRoot = Join-Path $repoRoot "RunCat365\bin"
    $releaseExecutable = Get-ChildItem -LiteralPath $releaseRoot -Recurse -Filter "RunCat 365.exe" -File -ErrorAction SilentlyContinue |
        Sort-Object LastWriteTimeUtc -Descending |
        Select-Object -First 1
    $needsBuild = $null -eq $releaseExecutable -or
        $latestSource.LastWriteTimeUtc -gt $releaseExecutable.LastWriteTimeUtc

    if ($needsBuild) {
        Stop-CurrentRunCat

        $buildArguments = @(
            "build",
            $projectPath,
            "--configuration", "Release",
            "--no-restore",
            "--nologo"
        )
        $startInfo = New-Object System.Diagnostics.ProcessStartInfo
        $startInfo.FileName = "dotnet"
        $startInfo.UseShellExecute = $false
        $startInfo.CreateNoWindow = $true
        $startInfo.Arguments = ($buildArguments | ForEach-Object {
            if ($_ -match "\s") { '"' + $_ + '"' } else { $_ }
        }) -join " "

        $publisher = New-Object System.Diagnostics.Process
        $publisher.StartInfo = $startInfo
        if (-not $publisher.Start()) {
            throw "Could not start dotnet publish."
        }
        $publisher.WaitForExit()
        $exitCode = $publisher.ExitCode
        $publisher.Dispose()
        if ($exitCode -ne 0) {
            throw "Build failed. Exit code: $exitCode"
        }
    }

    $releaseExecutable = Get-ChildItem -LiteralPath $releaseRoot -Recurse -Filter "RunCat 365.exe" -File -ErrorAction SilentlyContinue |
        Sort-Object LastWriteTimeUtc -Descending |
        Select-Object -First 1
    if ($null -eq $releaseExecutable) {
        throw "Built RunCat 365.exe was not found under`n$releaseRoot"
    }

    Stop-CurrentRunCat
    $runInfo = New-Object System.Diagnostics.ProcessStartInfo
    $runInfo.FileName = "dotnet"
    $runInfo.WorkingDirectory = $repoRoot
    $runInfo.UseShellExecute = $false
    $runInfo.CreateNoWindow = $true
    $runArguments = @(
        "run",
        "--project", $projectPath,
        "--configuration", "Release",
        "--no-build",
        "--no-restore",
        "--no-launch-profile"
    )
    $runInfo.Arguments = ($runArguments | ForEach-Object {
        if ($_ -match "\s") { '"' + $_ + '"' } else { $_ }
    }) -join " "
    $runner = New-Object System.Diagnostics.Process
    $runner.StartInfo = $runInfo
    if (-not $runner.Start()) {
        throw "Could not start dotnet run."
    }
    $runner.Dispose()
}
catch {
    Show-RestartError $_.Exception.Message
    exit 1
}
