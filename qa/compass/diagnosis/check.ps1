# Offline facts only. No SDK, process, plugin, configuration or save access.
$ErrorActionPreference='Stop'
$src=(Resolve-Path "$PSScriptRoot/../../../src").Path
Add-Type -Path "$src\TacticalCore.cs","$src\Projection.cs","$src\PilotDiagnosis.cs","$PSScriptRoot\Cases.cs"
"Pilot diagnosis: $([PrismHUD.DiagnosisCases]::Run()) assertions passed"
