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
    $targetPath = [IO.Path]::GetFullPath($outputExe)
    foreach ($processName in @("RunCat365", "RunCat 365")) {
        foreach ($process in @(Get-Process -Name $processName -ErrorAction SilentlyContinue)) {
            try {
                if ($process.Path -and ([IO.Path]::GetFullPath($process.Path) -ieq $targetPath)) {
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
    $needsPublish = -not (Test-Path -LiteralPath $outputExe) -or
        $latestSource.LastWriteTimeUtc -gt (Get-Item -LiteralPath $outputExe).LastWriteTimeUtc

    if ($needsPublish) {
        Stop-CurrentRunCat
        New-Item -ItemType Directory -Path $outputDirectory -Force | Out-Null

        $publishArguments = @(
            "publish",
            $projectPath,
            "--configuration", "Release",
            "--runtime", "win-x64",
            "--self-contained", "false",
            "--output", $outputDirectory,
            "-p:AssemblyName=RunCat365"
        )
        $startInfo = New-Object System.Diagnostics.ProcessStartInfo
        $startInfo.FileName = "dotnet"
        $startInfo.UseShellExecute = $false
        $startInfo.CreateNoWindow = $true
        $startInfo.Arguments = ($publishArguments | ForEach-Object {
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
            throw "Publish failed. Exit code: $exitCode"
        }
    }

    if (-not (Test-Path -LiteralPath $outputExe)) {
        throw "Published RunCat365.exe was not found.`n$outputExe"
    }

    Stop-CurrentRunCat
    Start-Process -FilePath $outputExe -WorkingDirectory $outputDirectory
}
catch {
    Show-RestartError $_.Exception.Message
    exit 1
}
