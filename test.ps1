#requires -Version 7.5
# Each fixture defines its own in-memory game types. Keep processes separate.
$ErrorActionPreference='Stop'
foreach($suite in 'insight/gate','insight/review','atlas/market','atlas/route','atlas/driver','nexus/plan','nexus/driver','rematch','revive','hub/damage','hub/speed','hub/restart','pulse39/placement','click/victory','click/pilot','expedition/build','expedition/events','expedition/relic','expedition/routes','tactics/compare','tactics/threat','tactics/sequence','health/watch','health/links','health/time','health/potion','candle/guard','candle/receipt','cost/guard','modcenter/catalog','modcenter/effects','modcenter/offers','modcenter/lookup','modcenter/refresh','timing/pulse','timing/intent','timing/forecast','adaptive/search','adaptive/mods','adaptive/checkpoint','adaptive/handoff','retry/rail','compass/compare','compass/diff','compass/diagnosis','compass/reader','compass/camp','budget/plans','budget/camps','budget/binding','bazaar/basket','bazaar/stock','bazaar/history','bazaar/dread','bazaar/dominion','bazaar/impact','blast/risk','blast/reader','horizon/pressure','adaptive/shop','adaptive/transfer','workbench/meter','workbench/palette','workbench/report','workbench/updates','workbench/rollback'){
    & "$PSHOME/pwsh.exe" -NoProfile -NonInteractive -File "$PSScriptRoot/qa/$suite/check.ps1"
    if($LASTEXITCODE -ne 0){throw "$suite failed"}
}
