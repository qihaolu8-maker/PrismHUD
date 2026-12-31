# Offline scoring only: no game assembly, profile, inventory, or model process.
$ErrorActionPreference='Stop'
$src=(Resolve-Path "$PSScriptRoot\..\..\..\src").Path
Add-Type -Path "$src\MarketPlan.cs","$src\ShopScoring.cs","$PSScriptRoot\Cases.cs"
"Shopping plan assertions: $([PrismHUD.MarketCases]::Run())"
