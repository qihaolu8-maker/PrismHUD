$ErrorActionPreference='Stop'
$src=(Resolve-Path "$PSScriptRoot\..\..\..\src").Path
Add-Type -Path "$src\CounterPlacement.cs","$src\MeterLayout.cs","$PSScriptRoot\Cases.cs"
"Adjustable damage window: $([PrismHUD.MeterCases]::Run()) assertions passed"
