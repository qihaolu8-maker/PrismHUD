$ErrorActionPreference='Stop'
$src=(Resolve-Path "$PSScriptRoot/../../../src").Path
Add-Type -Path "$src/MarketPlan.cs","$src/Basket.cs","$PSScriptRoot/Cases.cs"
"Read-only basket: $([PrismHUD.BasketCases]::Run()) assertions passed"
