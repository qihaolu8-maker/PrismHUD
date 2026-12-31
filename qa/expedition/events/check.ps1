# No game assemblies or saves: the actual ledger reads a synthetic screen.
$ErrorActionPreference='Stop'
$src=(Resolve-Path "$PSScriptRoot\..\..\..\src").Path
Add-Type -Path "$src\EventLedger.cs","$src\EventLedgerReader.cs","$PSScriptRoot\Fixture.cs","$PSScriptRoot\Cases.cs"
"Visible event ledger: $([PrismHUD.EventCases]::Run()) assertions passed"
