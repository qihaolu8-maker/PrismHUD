$ErrorActionPreference='Stop'
$src=(Resolve-Path "$PSScriptRoot/../../../src").Path
Add-Type -Path "$src/TacticalCore.cs","$src/Projection.cs","$src/RematchPlan.cs","$PSScriptRoot/Cases.cs"
"Route receipts: $([PrismHUD.TransferCases]::Run()) assertions passed"
