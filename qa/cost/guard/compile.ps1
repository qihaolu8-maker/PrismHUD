$src=(Resolve-Path "$PSScriptRoot/../../../src").Path
$receipt="$PSScriptRoot/../../candle/receipt"
$files=@('PlayableEnergy','CandleGuard','PilotWatch','CandleReview','FoulGuard','ItemRules','TacticalCore','Projection','CostProof')|ForEach-Object {"$src/$_.cs"}
Add-Type -Path ($files+@("$src/../Native20/Shared/PilotSignal.cs","$receipt/Fixture.cs","$receipt/Cases.cs","$PSScriptRoot/Fixture.cs","$PSScriptRoot/Cases.cs"))
