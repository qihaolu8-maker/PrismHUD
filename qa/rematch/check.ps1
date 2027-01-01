# Standalone, memory only: no game assembly, run files or model are loaded.
$ErrorActionPreference='Stop'
$src=(Resolve-Path "$PSScriptRoot\..\..\src").Path
Add-Type -Path "$src\TacticalCore.cs","$src\Projection.cs","$src\PilotWatch.cs","$src\RematchPlan.cs","$src\AttemptDiff.cs","$src\Rematch.cs","$PSScriptRoot\RematchChecks.cs"
"Rematch adapter and branch assertions: $([PrismHUD.RematchChecks]::Run())"
