# In-memory, single-process potion checks. No game, config, API or save access.
$ErrorActionPreference='Stop'
$src=(Resolve-Path "$PSScriptRoot\..\..\..\src").Path
Add-Type -Path "$src\TacticalCore.cs","$src\Projection.cs","$src\PilotWatch.cs","$src\PotionEconomy.cs","$PSScriptRoot\Fixture.cs","$PSScriptRoot\Cases.cs"
"Potion economy: $([PrismHUD.PotionCases]::Run()) assertions passed"
