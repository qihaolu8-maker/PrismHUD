# Pure statistics and the production end-of-run observer over synthetic in-memory histories.
$ErrorActionPreference='Stop'
$src=(Resolve-Path "$PSScriptRoot/../../../src").Path
Add-Type -Path "$src/ReviewBook.cs","$src/RunReport.cs","$src/ReportReader.cs","$PSScriptRoot/Fixture.cs","$PSScriptRoot/Cases.cs"
"Report and end-of-run evidence: $([PrismHUD.ReportCases]::Run()) assertions passed"
