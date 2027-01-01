# Synthetic room, map, player and selector. No game, I/O or action submission.
$ErrorActionPreference='Stop'
$src=(Resolve-Path "$PSScriptRoot/../../../src").Path
Add-Type -Path "$src/CampGate.cs","$PSScriptRoot/Cases.cs"
"Camp receipts and map-exit guard: $([PrismHUD.CampCases]::Run()) assertions passed"
