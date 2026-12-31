$ErrorActionPreference='Stop'
$src=(Resolve-Path -LiteralPath "$PSScriptRoot\..\..\src").Path
Add-Type -Path "$src\TacticalCore.cs","$src\Projection.cs","$src\CombatReadout.cs","$src\ThreatOrder.cs","$PSScriptRoot\RespawnProbe.cs"
"Combat readout: $([RespawnProbe]::Run()) assertions passed"
