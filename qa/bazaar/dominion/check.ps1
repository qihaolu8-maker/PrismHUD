$ErrorActionPreference='Stop'
$src=(Resolve-Path "$PSScriptRoot/../../../src").Path
$names='TacticalCore','Projection','TurnStudy','BranchSearch','DreadFacts','DreadRules'
Add-Type -Path (@($names|ForEach-Object {"$src/$_.cs"})+"$PSScriptRoot/Cases.cs")
"Dread loss and route limits: $([PrismHUD.DominionCases]::Run()) assertions passed"
