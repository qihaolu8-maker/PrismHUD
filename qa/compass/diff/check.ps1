# Pure values only. No SDK, client, inference, save or configuration access.
$ErrorActionPreference='Stop'
$src=(Resolve-Path "$PSScriptRoot/../../../src").Path
Add-Type -Path "$src/AttemptDiff.cs","$PSScriptRoot/Cases.cs"
"Attempt comparison: $([PrismHUD.AttemptCases]::Run()) assertions passed"
