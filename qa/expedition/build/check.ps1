# Pure snapshots only. No game, network, SDK, account or save files.
$ErrorActionPreference='Stop'
$src=(Resolve-Path "$PSScriptRoot\..\..\..\src").Path
Add-Type -Path "$src\DeckAnalysis.cs","$src\BuildRoadmap.cs","$PSScriptRoot\Cases.cs"
"Build roadmap: $([PrismHUD.RoadmapCases]::Run()) assertions passed"
