#requires -Version 7.5
# Compile locally; never write to the game's mods or profile directories.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Game,
    [string]$AdvisorDll
)
$ErrorActionPreference='Stop'
$Game=(Get-Item -LiteralPath $Game).FullName
$lib=Join-Path $Game 'data_sts2_windows_x86_64'
if(!$AdvisorDll){$AdvisorDll=Join-Path $Game 'mods\AlphaDefectAdvisor\AlphaDefectAdvisor-0.115.0.dll'}
$adapter=(Get-Item -LiteralPath $AdvisorDll).FullName
$info=Get-Content -Raw -LiteralPath (Join-Path $Game 'release_info.json') | ConvertFrom-Json
if($info.version -ne 'v0.115.0'){throw 'This build targets Slay the Spire 2 v0.115.0.'}
if((Get-FileHash -LiteralPath $adapter).Hash -ne '03EA00DED4BC32956E641483CDE3152C4710835416291D6E5E17EEF1E53FA1E1'){
    throw 'Unexpected AlphaDefectAdvisor SDK. Check the version before building.'
}
$src=Join-Path $PSScriptRoot 'src'
$manifest=Get-Content -LiteralPath "$src\PrismHUD.json" -Raw | ConvertFrom-Json
if($manifest.id -ne 'PrismHUD' -or $manifest.version -notmatch '^\d+\.\d+\.\d+$'){throw 'Invalid manifest'}
$names='mscorlib','netstandard','System.Private.CoreLib','System.Runtime','System.Collections','System.Linq','System.Console','System.Runtime.Extensions','System.IO.FileSystem','System.Text.RegularExpressions','System.Threading.Tasks','System.Text.Json','System.Memory','System.Threading','System.ObjectModel','System.Collections.Concurrent','System.Runtime.InteropServices','System.Collections.Immutable','System.Threading.Thread','System.Numerics.Vectors','System.Runtime.Numerics','GodotSharp','sts2'
$names+='0Harmony','System.Reflection.Emit.ILGeneration','System.Reflection.Emit.Lightweight','System.Reflection.Primitives'
$names+='System.Security.Cryptography','System.Diagnostics.Process','System.Diagnostics.TraceSource','System.ComponentModel.Primitives','System.ComponentModel.TypeConverter','System.Threading.Tasks.Extensions','System.Net.Http','System.Private.Uri','System.Net.Primitives'
$refs=[Microsoft.CodeAnalysis.MetadataReference[]]@(
    foreach($name in $names){[Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile("$lib\$name.dll")}
    [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile($adapter)
)
$roots=$src,"$PSScriptRoot\Native20\Shared","$PSScriptRoot\Native20\Native"
$trees=[Microsoft.CodeAnalysis.SyntaxTree[]]@(
    foreach($file in Get-ChildItem -LiteralPath $roots -File -Filter '*.cs'){
        [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText([IO.File]::ReadAllText($file.FullName),$null,$file.Name)
    }
)
$opts=[Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new([Microsoft.CodeAnalysis.OutputKind]::DynamicallyLinkedLibrary)
$opts=$opts.WithOptimizationLevel([Microsoft.CodeAnalysis.OptimizationLevel]::Release).WithDeterministic($true)
$code=[Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create('PrismHUD',$trees,$refs,$opts)
. "$PSScriptRoot\emit-focus.ps1"
$stream=[IO.MemoryStream]::new()
try {
    $result=Write-PrismAssembly $code $stream
    $result.Diagnostics | Where-Object Severity -in 'Error','Warning' | ForEach-Object ToString
    if(!$result.Success){throw 'Build failed'}
    $dest=$PSScriptRoot
    foreach($folder in 'dist','PrismHUD'){
        $dest=Join-Path $dest $folder
        if(([IO.Directory]::CreateDirectory($dest)).LinkType){throw "Redirected build directory: $dest"}
    }
    $files='PrismHUD.dll','PrismHUD.json','prism.png'
    foreach($file in $files){
        $item=Get-Item -LiteralPath "$dest\$file" -Force -ErrorAction SilentlyContinue
        if($item.LinkType){throw "Redirected output: $file"}
    }
    [IO.File]::WriteAllBytes("$dest\PrismHUD.dll",$stream.ToArray())
    Copy-Item -LiteralPath "$src\PrismHUD.json","$src\prism.png" -Destination $dest -Force
    "PrismHUD $($manifest.version) built in $dest"
    foreach($file in $files){"$((Get-FileHash -LiteralPath "$dest\$file").Hash)  $file"}
} finally {
    $stream.Dispose()
}
