# In-memory game registry, assemblies and link diagnostics. No client or network.
$ErrorActionPreference='Stop'
$src=(Resolve-Path "$PSScriptRoot/../../../src").Path
Add-Type -Path "$src/ModCatalog.cs","$src/ModCatalogReader.cs","$PSScriptRoot/Fixture.cs","$PSScriptRoot/Cases.cs"
"Loaded mod catalog: $([PrismHUD.CatalogCases]::Run()) assertions passed"
