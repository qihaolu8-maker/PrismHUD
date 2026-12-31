# Standalone memory-only unit probe; no game process or save files.
$ErrorActionPreference='Stop'
$src=(Resolve-Path "$PSScriptRoot\..\..\..\src").Path
Add-Type -Path "$src\TacticalCore.cs","$src\Projection.cs","$src\TurnStudy.cs","$PSScriptRoot\Cases.cs"
"Turn planner assertions: $([PrismHUD.PlanProbe]::Run())"
