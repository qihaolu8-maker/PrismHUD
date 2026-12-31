# Data only: no client, rendering, persistent review file or live run is used.
$ErrorActionPreference='Stop'
$src=(Resolve-Path "$PSScriptRoot\..\..\..\src").Path
Add-Type -Path "$src\ReviewBook.cs","$PSScriptRoot\Cases.cs"
"Review insights: $([PrismHUD.ReviewCases]::Run()) assertions passed"
