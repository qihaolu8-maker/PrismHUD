# Read-only fixtures: compile the combat reader in memory.
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot\..\..\..").Path
$files="$root\src\TacticalCore.cs","$root\src\Projection.cs","$root\src\ThreatOrder.cs",
       "$root\src\CombatReadout.cs","$root\qa\revive\RespawnProbe.cs","$PSScriptRoot\Cases.cs"
$trees=[Microsoft.CodeAnalysis.SyntaxTree[]]@(
    foreach($path in $files){
        $code=[IO.File]::ReadAllText($path)
        $file=[IO.Path]::GetFileName($path)
        [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText($code,$null,$file)
    }
)
$refs=[Microsoft.CodeAnalysis.MetadataReference[]]@(Get-ChildItem "$PSHOME\ref" -Filter '*.dll' |
    ForEach-Object {[Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile($_.FullName)})
$opts=[Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new([Microsoft.CodeAnalysis.OutputKind]::DynamicallyLinkedLibrary)
$assembly=[Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create('ThreatOrderProbe',$trees,$refs,$opts)
$ms=[IO.MemoryStream]::new()
try{
    $result=$assembly.Emit($ms)
    if(!$result.Success){$result.Diagnostics|Where-Object Severity -eq Error|ForEach-Object ToString;throw 'Threat probe failed to compile'}
    $probe=[Reflection.Assembly]::Load($ms.ToArray()).GetType('PrismHUD.ThreatCases')
    "Visible enemy threats: $($probe.GetMethod('Run').Invoke($null,$null)) assertions passed"
}finally{$ms.Dispose()}
