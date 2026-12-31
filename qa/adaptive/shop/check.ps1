$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/../../..").Path
Add-Type -Path "$root/Native20/Shared/ShopLane.cs","$PSScriptRoot/Cases.cs"
"Shop reading lane: $([PrismHUD.Fusion.ShopChecks]::Run()) assertions passed"
