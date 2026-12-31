$ErrorActionPreference='Stop'
$src=(Resolve-Path "$PSScriptRoot/../../../src").Path
Add-Type -Path "$src/ReleaseFeed.cs","$PSScriptRoot/Cases.cs"
"Release check: $([PrismHUD.ReleaseTests]::Run()) assertions passed"
