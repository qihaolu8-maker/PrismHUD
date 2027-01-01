# Standalone adapter replay. No game, profile, network, compiler outputs or live hooks.
$ErrorActionPreference='Stop'
$source="$PSScriptRoot/../../../src/FinishReader.cs"
Add-Type -Path $source,"$PSScriptRoot/../../../src/DreadReader.cs","$PSScriptRoot/../../../src/DreadFacts.cs","$PSScriptRoot/Fixture.cs","$PSScriptRoot/Cases.cs"
"Finish reader: $([PrismHUD.FinishCases]::Run()) assertions passed"
