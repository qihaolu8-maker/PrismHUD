# Standalone rolling-window logic and Task completions. No game or model required.
$ErrorActionPreference='Stop'
$src=(Resolve-Path "$PSScriptRoot\..\..\..\src").Path
Add-Type -Path "$src\LatencyWindow.cs","$PSScriptRoot\Cases.cs"
"Inference latency: $([PrismHUD.LatencyCases]::Run()) assertions passed"
