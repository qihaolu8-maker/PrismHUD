# Standalone in-memory event ordering tests. No SDK, client, logs or save files.
$ErrorActionPreference='Stop'
$src=(Resolve-Path "$PSScriptRoot\..\..\..\src").Path
Add-Type -Path "$src\HubTypes.cs","$src\CombatTotals.cs","$src\LastVictory.cs","$PSScriptRoot\Fixture.cs","$PSScriptRoot\Cases.cs"
"Last won combat: $([PrismHUD.VictoryCases]::Run()) assertions passed"
