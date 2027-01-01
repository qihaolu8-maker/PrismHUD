# Real DreadReader over a synthetic in-memory SDK. No game, saves, network or hooks.
$ErrorActionPreference='Stop'
$src=(Resolve-Path "$PSScriptRoot/../../../src").Path
$names='TacticalCore','Projection','TurnStudy','DreadFacts','DreadRules','DreadReader','DreadBridge'
Add-Type -Path (@($names|ForEach-Object {"$src/$_.cs"})+"$PSScriptRoot/Fixture.cs"+"$PSScriptRoot/Cases.cs")
"Dread active bindings: $([PrismHUD.DreadBindingCases]::Run()) assertions passed"
