# Isolated source-level probe. No SpeedX, game process, user settings or writes.
$ErrorActionPreference='Stop'
$src=(Resolve-Path "$PSScriptRoot\..\..\..\src").Path
Add-Type -Path "$src\HubTypes.cs","$src\SpeedPanel.cs","$PSScriptRoot\Fixture.cs","$PSScriptRoot\Cases.cs"
"SpeedX menu: $([PrismHUD.SpeedCases]::Run()) assertions passed"
