# Pure managed fixture: no game assembly, process or profile.
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot\..\..\..").Path
Add-Type -Path "$root\src\HubTypes.cs","$root\src\CombatTotals.cs","$PSScriptRoot\Fixture.cs","$PSScriptRoot\Cases.cs"
"Combat damage totals: $([PrismHUD.DamageCases]::Run()) assertions passed"
