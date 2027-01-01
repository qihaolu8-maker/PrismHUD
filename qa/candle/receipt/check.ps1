# Production candle rule and display adapter; synthetic actors and observations only.
$ErrorActionPreference='Stop'
. "$PSScriptRoot/../../cost/guard/compile.ps1"
"Candle display / native overlay: $([PrismHUD.CandleReceiptCases]::Run()) assertions passed"
