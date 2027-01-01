$ErrorActionPreference='Stop'
. "$PSScriptRoot/compile.ps1"
"Self-hit cost and combat item filtering: $([PrismHUD.CostCases]::Run()) assertions passed"
