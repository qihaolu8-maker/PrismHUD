$ErrorActionPreference='Stop'
$src=(Resolve-Path "$PSScriptRoot/../../../src").Path
Add-Type -Path "$src/DeckAnalysis.cs","$src/RelicLens.cs","$src/RelicReader.cs","$PSScriptRoot/Cases.cs","$PSScriptRoot/ReaderFixture.cs","$PSScriptRoot/ReaderCases.cs"
"Relic synergies and conflicts: $([PrismHUD.RelicCases]::Run()) assertions passed"
"Visible relic reader: $([PrismHUD.ReaderCases]::Run()) assertions passed"
