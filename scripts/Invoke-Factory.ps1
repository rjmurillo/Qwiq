#!/usr/bin/env pwsh
<#
.SYNOPSIS
    Runs a station of the Qwiq software factory.
.DESCRIPTION
    Check   Validates the checked-in plugin settings and the target framework policy. Needs no agent CLI.
    Assess  Runs the GitHub Copilot modernization agent in assessment-only mode. Uses Copilot credits.
    Gate    Runs Check, builds the solution, and runs the net10.0 unit tests.
    See docs/factory.md for the full flow.
.PARAMETER Stage
    Station to run. Defaults to Check.
.PARAMETER Configuration
    Build configuration for Gate. Defaults to Release.
.EXAMPLE
    ./scripts/Invoke-Factory.ps1 -Stage Gate
#>
[CmdletBinding()]
param(
    [ValidateSet("Check", "Assess", "Gate")]
    [string]$Stage = "Check",

    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Release"
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot

$toolkit = "project-toolkit@ai-agents"
$modernization = "github-copilot-modernization@github-copilot-modernization"

# Claude Code cannot load the modernization marketplace, so only Copilot declares it.
$requiredPlugins = [ordered]@{
    ".claude/settings.json"         = @($toolkit)
    ".github/copilot/settings.json" = @($toolkit, $modernization)
}

# These projects depend on the TFS SOAP client object model, which exists only for .NET Framework.
$frameworkOnlyProjects = @("Qwiq.Client.Soap", "Qwiq.Identity.Soap")

function Get-TargetFramework([string]$ProjectPath) {
    $xml = [xml](Get-Content -Raw -LiteralPath $ProjectPath)
    $nodes = $xml.SelectNodes("//*[local-name()='TargetFramework' or local-name()='TargetFrameworks']")
    return @($nodes | ForEach-Object { $_.InnerText -split ";" } | ForEach-Object { $_.Trim() } | Where-Object { $_ })
}

function Invoke-Native([string]$Command, [string[]]$Arguments) {
    & $Command @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$Command $($Arguments[0]) failed with exit code $LASTEXITCODE" }
}

function Invoke-Check {
    $problems = @()

    foreach ($file in $requiredPlugins.Keys) {
        $path = Join-Path $root $file
        if (-not (Test-Path -LiteralPath $path)) { $problems += "${file}: file is missing"; continue }

        $settings = Get-Content -Raw -LiteralPath $path | ConvertFrom-Json -AsHashtable
        foreach ($plugin in $requiredPlugins[$file]) {
            $marketplace = ($plugin -split "@")[1]
            if (-not ($settings["enabledPlugins"] -and $settings["enabledPlugins"][$plugin] -eq $true)) {
                $problems += "${file}: $plugin is not enabled"
            }
            if (-not ($settings["extraKnownMarketplaces"] -and $settings["extraKnownMarketplaces"][$marketplace])) {
                $problems += "${file}: marketplace $marketplace is not declared"
            }
        }
    }

    $projects = @(Get-ChildItem -Path (Join-Path $root "src") -Filter "*.csproj" -Recurse)
    if ($projects.Count -eq 0) { $problems += "src: no projects found" }
    foreach ($project in $projects) {
        $frameworks = Get-TargetFramework $project.FullName
        if ($project.BaseName -notin $frameworkOnlyProjects -and "net10.0" -notin $frameworks) {
            $problems += "$($project.Name): does not target net10.0 (found: $($frameworks -join ', '))"
        }
    }

    if ($problems.Count -gt 0) {
        $problems | ForEach-Object { Write-Host "FAIL: $_" -ForegroundColor Red }
        throw "Factory check failed with $($problems.Count) problem(s)"
    }
    Write-Host "Factory check passed: plugin settings and $($projects.Count) src projects" -ForegroundColor Green
}

function Invoke-Assess {
    if (-not (Get-Command copilot -ErrorAction SilentlyContinue)) { throw "GitHub Copilot CLI is not on PATH" }

    $installed = (& copilot plugin list 2>&1) -join "`n"
    if ($installed -notmatch [regex]::Escape($modernization)) {
        throw "$modernization is not installed. Run 'copilot' in the repository root, trust the folder, wait for the install, then retry."
    }

    # The modernize agent's hooks read this variable. The plugin's VS Code extension sets it, but Copilot CLI does not,
    # and the guard hook then blocks the assessment.
    $copilotHome = if ($env:COPILOT_HOME) { $env:COPILOT_HOME } else { Join-Path $HOME ".copilot" }
    $pluginName, $marketplace = $modernization -split "@"
    $hookScripts = Join-Path $copilotHome "installed-plugins/$marketplace/$pluginName/com.github.copilot/hooks/scripts"
    if (-not (Test-Path -LiteralPath $hookScripts)) { throw "Plugin hook scripts not found: $hookScripts" }

    $prompt = @"
Assess this .NET repository for modernization. Stop after the assessment: do not plan, do not execute, do not commit.
Write output only under .github/modernize. Do not edit any other file.
When you call run-appcat, pass --run-dir as a path relative to the repository root, and run it from that root.
On Linux, .NET AppCAT writes an absolute report path under the current directory, and the report is then not found.
Pass the same report to verify-artifacts with --appcat-report.
Constraints for every recommendation:
- Keep every shipped target framework (net472, net48, net481, net10.0) and the public API.
- $($frameworkOnlyProjects -join ' and ') stay on net472 because the TFS SOAP client has no modern .NET build.
"@
    $before = (& git -C $root status --porcelain) -join "`n"
    $started = Get-Date
    $previousHookScripts = $env:APPMOD_HOOK_SCRIPTS_DIR
    $env:APPMOD_HOOK_SCRIPTS_DIR = $hookScripts
    Push-Location $root
    try {
        Invoke-Native "copilot" @(
            "--agent=github-copilot-modernization:modernize", "--allow-all-tools", "--no-ask-user",
            "--deny-tool=shell(git push)", "--deny-tool=shell(git commit)", "-p", $prompt)
    }
    finally {
        Pop-Location
        $env:APPMOD_HOOK_SCRIPTS_DIR = $previousHookScripts
    }

    $after = (& git -C $root status --porcelain) -join "`n"
    if ($before -ne $after) { throw "The assessment changed files outside .github/modernize. Review 'git status'." }

    # Copilot exits 0 even when the agent stops early, so require a new report.
    $reports = @(Get-ChildItem -Path (Join-Path $root ".github/modernize") -Recurse -File -Force -ErrorAction SilentlyContinue |
            Where-Object { $_.LastWriteTime -ge $started })
    if ($reports.Count -eq 0) { throw "The assessment wrote no report to .github/modernize. Read the Copilot output above." }
    Write-Host "Factory assessment wrote $($reports.Count) file(s) to .github/modernize" -ForegroundColor Green
}

function Invoke-Gate {
    Invoke-Check
    Push-Location $root
    try {
        Invoke-Native "dotnet" @("build", "Qwiq.sln", "-c", $Configuration)

        # Package.Tests needs the .nupkg files that only the Windows build creates.
        $tests = @(Get-ChildItem -Path "test" -Filter "*Tests.csproj" -Recurse | Where-Object {
                $_.BaseName -notmatch "Benchmark|Package\.Tests" -and "net10.0" -in (Get-TargetFramework $_.FullName)
            })
        if ($tests.Count -eq 0) { throw "No net10.0 test projects found" }

        # Same filter as TEST_FILTER in .github/workflows/main.yml.
        $filter = "TestCategory!=localOnly&TestCategory!=Benchmark&TestCategory!=SOAP&TestCategory!=REST&TestCategory!=IntegrationTests"
        foreach ($test in $tests) {
            Invoke-Native "dotnet" @(
                "test", $test.FullName, "-c", $Configuration, "--no-build", "--framework", "net10.0", "--filter", $filter)
        }
    }
    finally { Pop-Location }
    Write-Host "Factory gate passed: build and $($tests.Count) net10.0 test projects" -ForegroundColor Green
}

switch ($Stage) {
    "Check" { Invoke-Check }
    "Assess" { Invoke-Assess }
    "Gate" { Invoke-Gate }
}
