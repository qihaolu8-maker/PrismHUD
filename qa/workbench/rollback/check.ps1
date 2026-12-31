# Test only synthetic files under a fresh temporary directory. Never launch a program.
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot\..\..\..").Path
Add-Type -Path "$root\rollback\Restore.cs","$PSScriptRoot\Cases.cs"
"Offline rollback: $([PrismRecovery.Tests]::Run()) assertions passed"
