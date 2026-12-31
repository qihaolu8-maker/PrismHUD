# Entirely in memory. No game, saves, installation or external test dependencies.
$ErrorActionPreference='Stop'
$src=(Resolve-Path "$PSScriptRoot\..\..\..\src").Path
Add-Type -Path "$src\RouteStudy.cs","$src\PilotWatch.cs","$src\FieldReader.cs","$src\ReviewBook.cs","$PSScriptRoot\MapFixture.cs","$PSScriptRoot\RouteCases.cs"
"Dynamic map planning: $([PrismHUD.RouteCases]::Run()) assertions passed"
