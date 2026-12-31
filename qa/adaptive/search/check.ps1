$ErrorActionPreference='Stop'
$src=(Resolve-Path "$PSScriptRoot\..\..\..\src").Path
Add-Type -Path "$src\TacticalCore.cs","$src\Projection.cs","$src\TurnStudy.cs","$src\BranchSearch.cs","$PSScriptRoot\Cases.cs"
"Visible branch search: $([PrismHUD.BranchCases]::Run()) assertions passed"
