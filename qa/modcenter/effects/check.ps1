# Disposable observations only: no engine, profile or real inventory.
$ErrorActionPreference='Stop'
$src=(Resolve-Path "$PSScriptRoot\..\..\..\src").Path
Add-Type -Path "$src\ModFacts.cs","$src\EffectLens.cs","$src\EffectLensReader.cs","$PSScriptRoot\Fixture.cs","$PSScriptRoot\Cases.cs"
"Static effect lens: $([PrismHUD.EffectCases]::Run()) assertions passed"
