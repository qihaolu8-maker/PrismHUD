# Shared production gate; fake actors, clocks and inventory only.
$ErrorActionPreference='Stop'
& "$PSScriptRoot/../../insight/gate/check.ps1" -Candle
