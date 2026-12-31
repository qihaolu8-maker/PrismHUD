# Compile the same embedded artwork into both the mod and its offline renderer.
# No PCK, game textures, browser processes or extra deployment files at runtime.
function Write-PrismAssembly($Compilation,[IO.Stream]$Stream){
    $sheet="$PSScriptRoot\src\focus-e.png"
    if((Get-FileHash -LiteralPath $sheet).Hash -ne '6D60B4308A4A81C5D62ED67F17395A8836DEEDACFCFB8C0ADEA17D9BE7E4B005'){throw 'Unexpected focus artwork'}
    $read=[Func[IO.Stream]]{[io.file]::OpenRead($sheet)}
    $resources=[Microsoft.CodeAnalysis.ResourceDescription[]]@(
        [Microsoft.CodeAnalysis.ResourceDescription]::new('PrismHUD.focus-e.png',$read,$false)
    )
    return $Compilation.Emit($Stream,$null,$null,$null,$resources,$null,[Threading.CancellationToken]::None)
}
