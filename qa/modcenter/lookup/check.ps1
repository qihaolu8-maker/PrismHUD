$ErrorActionPreference='Stop'
$src=(Resolve-Path "$PSScriptRoot/../../../src").Path
Add-Type -Path "$src/ModelVocabulary.cs","$PSScriptRoot/Cases.cs"
"Coverage lookup: $([PrismHUD.VocabularyCases]::Run()) assertions passed"
