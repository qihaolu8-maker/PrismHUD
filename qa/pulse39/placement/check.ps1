# Pure in-memory geometry. No client, assets, or user settings are needed.
$ErrorActionPreference='Stop'
$src=(Resolve-Path "$PSScriptRoot\..\..\..\src").Path
Add-Type -Path "$src\CounterPlacement.cs","$PSScriptRoot\Cases.cs"
"Counter placement: $([PrismHUD.PlacementCases]::Run()) assertions passed"
