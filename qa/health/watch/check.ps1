# Real guard and SDK adapter against synthetic objects only; no engine, model or saves.
$ErrorActionPreference='Stop'
$src=(Resolve-Path "$PSScriptRoot\..\..\..\src").Path
Add-Type -Path "$src\PilotWatch.cs","$src\PilotPulse.cs","$src\PulseAdapter.cs","$PSScriptRoot\Fakes.cs","$PSScriptRoot\Cases.cs"
"F7/F8 repeated candidate watchdog: $([PrismHUD.WatchCases]::Run()) assertions passed"
