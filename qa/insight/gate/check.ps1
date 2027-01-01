# Offline only. Reuse the same synthetic actors as the readout test. No engine, plugin, or save is loaded.
param([switch]$Timing,[switch]$Candle)
$ErrorActionPreference='Stop'
if($Timing -and $Candle){throw 'Choose one gate fixture per process'}
$root=(Resolve-Path "$PSScriptRoot\..\..\..").Path
$production='PilotGuard','PilotWatch','TacticalCore','Projection','CombatReadout','ThreatOrder','PotionFocus','FoulGuard','CandleGuard'
$paths=@($production|%{"$root\src\$_.cs"})+"$root\qa\revive\RespawnProbe.cs"+"$PSScriptRoot\Fakes.cs"+"$PSScriptRoot\Cases.cs"
if($Timing){$paths+="$root\qa\timing\intent\Cases.cs"}
if($Candle){$paths+="$root\qa\candle\guard\Cases.cs"}
$trees=[Microsoft.CodeAnalysis.SyntaxTree[]]@(
    foreach($path in $paths){
        $source=[io.file]::ReadAllText($path)
        $name=[io.path]::GetFileName($path)
        if($name -eq 'PotionFocus.cs'){
            # Keep the actual Slot, Valid and CanAct code, omit only the unrelated drawing adapter.
            $source=$source.Substring(0,$source.IndexOf('internal sealed partial class Bridge'))
            $source=$source.Replace('using MegaCrit.Sts2.Core.Nodes.Potions;','')
        }elseif($name -eq 'RespawnProbe.cs'){
            # Add gate-only target fields to the shared fake in memory.
            $source=$source.Replace('public class CombatManager {','public partial class CombatManager {')
            $source=$source.Replace('public class Creature {','public partial class Creature {')
            $source=$source.Replace('public CombatManager CombatState=>CombatManager.Instance;',
                'public CombatManager CombatState=>CombatManager.Instance.IsInProgress?CombatManager.Instance:null;')
        }
        [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText($source,$null,$name)
    }
)
$refs=[Microsoft.CodeAnalysis.MetadataReference[]]@(Get-ChildItem "$PSHOME\ref" -Filter '*.dll'|%{[Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile($_.FullName)})
$opts=[Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new([Microsoft.CodeAnalysis.OutputKind]::DynamicallyLinkedLibrary)
$assembly=[Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create('GateProbe',$trees,$refs,$opts)
$ms=[io.memorystream]::new()
try{
    $result=$assembly.Emit($ms)
    if(!$result.Success){$result.Diagnostics|? Severity -eq 'Error'|% ToString;throw 'Gate probe failed to compile'}
    $loaded=[reflection.assembly]::Load($ms.ToArray())
    if($Candle){
        $probe=$loaded.GetType('CandleCases')
        "Blue Candle candidate filter and PilotGuard.Allow: $($probe.GetMethod('Run').Invoke($null,$null)) assertions passed"
    }elseif($Timing){
        $clock=$loaded.GetType('IntentCases')
        foreach($speed in 3,10,20){
            "Synthetic $($speed)x intent gate: $($clock.GetMethod('Run').Invoke($null,@($speed))) assertions passed"
        }
    }else{
        $gate=$loaded.GetType('GateCases')
        "F7/F8 PilotGuard.Allow gate: $($gate.GetMethod('Run').Invoke($null,$null)) assertions passed"
    }
}finally{$ms.Dispose()}
