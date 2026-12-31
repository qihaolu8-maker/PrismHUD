# The same production PilotGuard and icon reader used by the gate fixture.
# Synthetic callbacks only; no interaction with a client or a game clock.
$ErrorActionPreference='Stop'
& "$PSScriptRoot/../../insight/gate/check.ps1" -Timing
