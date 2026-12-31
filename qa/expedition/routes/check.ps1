# Compile the preview reader against disposable maps and shop offers only.
$ErrorActionPreference='Stop'
$src=(Resolve-Path "$PSScriptRoot\..\..\..\src").Path
Add-Type -Path "$src\RouteStudy.cs","$src\PilotWatch.cs","$src\ExpeditionRoutes.cs","$src\ExpeditionMap.cs","$PSScriptRoot\Fakes.cs","$PSScriptRoot\Cases.cs"
"Expedition routes and savings: $([PrismHUD.ExpeditionCases]::Run()) assertions passed"
