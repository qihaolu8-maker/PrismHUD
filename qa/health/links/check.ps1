# Stub the assembly registry and game clock, not the production inspection code.
$ErrorActionPreference='Stop'
$src=(Resolve-Path "$PSScriptRoot\..\..\..\src").Path
Add-Type -Path "$src\LinkHealth.cs","$PSScriptRoot\Fakes.cs","$PSScriptRoot\Cases.cs"
"Link diagnostics: $([PrismHUD.LinkCases]::Run()) assertions passed"
