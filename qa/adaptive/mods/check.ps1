# Compile the production scanner, SDK boundary and enchantment decoder
# against disposable model objects. No game, files, account or network.
$ErrorActionPreference='Stop'
$src=(Resolve-Path "$PSScriptRoot/../../../src").Path
Add-Type -Path "$src/AdaptiveFacts.cs","$src/AdaptiveReader.cs","$src/ModFacts.cs","$PSScriptRoot/Fixture.cs","$PSScriptRoot/Cases.cs"
"Adaptive mechanism checks: $([PrismHUD.AdaptiveCases]::Run()) assertions passed"
