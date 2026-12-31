# Production candle rule and display adapter; synthetic actors and observations only.
$ErrorActionPreference='Stop'
$src=(Resolve-Path "$PSScriptRoot/../../../src").Path
Add-Type -Path "$src/../Native20/Shared/PilotSignal.cs","$src/PlayableEnergy.cs","$src/CandleGuard.cs","$src/PilotWatch.cs","$src/CandleReview.cs","$PSScriptRoot/Fixture.cs","$PSScriptRoot/Cases.cs"
"Candle display / native overlay: $([PrismHUD.CandleReceiptCases]::Run()) assertions passed"
