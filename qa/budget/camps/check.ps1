# In-memory camp facts only: no game runtime, file-based progress or network.
$ErrorActionPreference='Stop'
$src=(Resolve-Path "$PSScriptRoot/../../../src").Path
Add-Type -Path "$src/CampLedger.cs","$PSScriptRoot/Cases.cs"
"Camp history summary: $([PrismHUD.CampLedgerCases]::Run()) assertions passed"
