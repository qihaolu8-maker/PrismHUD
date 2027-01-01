# Only the SDK nodes, turn-input producer and advisor callbacks are simulated.
# Use the production watch, reader, turn study and comparison search.
$ErrorActionPreference='Stop'
$src=(Resolve-Path "$PSScriptRoot/../../../src").Path
$names='TacticalCore','Projection','PilotWatch','TurnStudy','BranchSearch','Horizon','Robust','CompassReader'
Add-Type -Path (@($names|ForEach-Object {"$src/$_.cs"})+"$PSScriptRoot/Fixture.cs"+"$PSScriptRoot/Cases.cs")
"Compass live bindings: $([PrismHUD.CompassReaderCases]::Run()) assertions passed"
