# Pure preview tests. No game, model, credentials, profile or network needed.
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot\..\..\..").Path
$src="$root\src"
Add-Type -Path "$src\TacticalCore.cs","$src\Projection.cs","$src\TurnStudy.cs","$src\RouteCompare.cs","$src\RouteEvidence.cs","$PSScriptRoot\Cases.cs","$PSScriptRoot\ProofCases.cs","$PSScriptRoot\ProofFixture.cs"
"Route comparison: $([PrismHUD.CompareCases]::Run()) assertions passed"
