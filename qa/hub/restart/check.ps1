# Pure in-memory gate probe. No Godot, game or plugin assembly is loaded.
$ErrorActionPreference='Stop'
$src=(Resolve-Path "$PSScriptRoot\..\..\..\src").Path
Add-Type -Path "$src\PilotWatch.cs","$src\HubTypes.cs","$src\RoomRestart.cs","$PSScriptRoot\Fakes.cs","$PSScriptRoot\Cases.cs"
"Quick Restart manual gate: $([PrismHUD.RestartCases]::Run()) assertions passed"
