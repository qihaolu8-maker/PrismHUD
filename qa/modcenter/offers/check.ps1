# Compile the actual reader and scoring code in memory, with disposable
# scene objects and a deterministic (offline) vocabulary only.
$ErrorActionPreference='Stop'
$src=(Resolve-Path "$PSScriptRoot/../../../src").Path
$base=$src
Add-Type -Path "$base/DeckAnalysis.cs","$base/RelicLens.cs","$src/OfferReview.cs","$src/OfferReader.cs","$PSScriptRoot/Scene.cs","$PSScriptRoot/Cases.cs"
"Offer review: $([PrismHUD.OfferCases]::Run()) assertions passed"
