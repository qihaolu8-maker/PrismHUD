# Synthetic monotonic-clock cases only. Never open an engine, save or model.
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot\..\..\..").Path
$src="$root\src"
Add-Type -Path "$src\PilotWatch.cs","$src\PilotPulse.cs","$src\PulseAdapter.cs","$root\qa\health\watch\Fakes.cs","$PSScriptRoot\Cases.cs"
"F7/F8 burst timing (simulated 1/3/10/20x): $([PrismHUD.PulseTimingCases]::Run()) assertions passed"
