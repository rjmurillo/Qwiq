#!/usr/bin/env pwsh
<#
.SYNOPSIS
    Counts CS8xxx nullable reference type warnings across all source projects.

.DESCRIPTION
    This script builds each source project with CS8xxx warnings temporarily enabled
    and counts the warnings by type. Useful for baseline measurement and tracking
    progress during nullable reference type migration.

.PARAMETER ReportPath
    Optional path to save the report. Defaults to .agents/CS8xxx-baseline.md

.EXAMPLE
    ./build/scripts/Count-NullableWarnings.ps1
    Outputs warning counts to console and saves to .agents/CS8xxx-baseline.md

.EXAMPLE
    ./build/scripts/Count-NullableWarnings.ps1 -ReportPath ./warnings-report.md
    Saves report to custom location
#>

[CmdletBinding()]
param(
    [Parameter(Mandatory = $false)]
    [string]$ReportPath = ".agents/CS8xxx-baseline.md"
)

# Keep both entry points on the same report implementation.
& "$PSScriptRoot/../../scripts/Count-NullableWarnings.ps1" @PSBoundParameters
