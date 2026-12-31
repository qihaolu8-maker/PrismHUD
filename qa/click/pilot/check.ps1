# Standalone, in-memory tests of the real quick-control gate; no game or profiles.
$ErrorActionPreference='Stop'
$src=(Resolve-Path "$PSScriptRoot\..\..\..\src").Path
Add-Type -Path "$src\HubTypes.cs","$src\RailGuard.cs","$PSScriptRoot\Fakes.cs","$PSScriptRoot\Cases.cs"
"Rail pilot guard: $([PrismHUD.RailCases]::Run()) assertions passed"
