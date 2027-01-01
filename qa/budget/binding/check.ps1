# Bind the production reader to synthetic SDK history and an isolated session.
# No client, save path, filesystem probe, plugin or local player data is used.
$ErrorActionPreference='Stop'
$src=(Resolve-Path "$PSScriptRoot/../../../src").Path
Add-Type -Path "$src/CampLedger.cs","$src/CampLedgerReader.cs","$PSScriptRoot/Fixture.cs","$PSScriptRoot/Cases.cs"
"Camp ledger live bindings: $([PrismHUD.CampBindingCases]::Run()) assertions passed"
