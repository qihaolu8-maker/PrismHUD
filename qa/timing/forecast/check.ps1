$ErrorActionPreference='Stop'
$src=(Resolve-Path "$PSScriptRoot/../../../src").Path
Add-Type -Path "$src/ForecastCadence.cs","$PSScriptRoot/Cases.cs"
"Combat HUD cadence: $([PrismHUD.ForecastChecks]::Run()) assertions passed"
