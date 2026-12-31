$ErrorActionPreference='Stop'
$src=(Resolve-Path "$PSScriptRoot/../../../src").Path
Add-Type -Path "$src/CompatibilityCache.cs","$PSScriptRoot/Cases.cs"
"Compatibility refresh: $([PrismHUD.CacheCases]::Run()) assertions passed"
