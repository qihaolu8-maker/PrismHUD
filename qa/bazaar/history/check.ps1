# Invoke both the history projection and the SDK binding over in-memory data.
$ErrorActionPreference='Stop'
$src=(Resolve-Path "$PSScriptRoot/../../../src").Path
Add-Type -Path "$src/PurchaseLedger.cs","$src/PurchaseReader.cs","$PSScriptRoot/Fixture.cs","$PSScriptRoot/Cases.cs"
"Shop purchase history: $([PrismHUD.PurchaseCases]::Run()) assertions passed"
