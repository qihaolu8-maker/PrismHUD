#requires -Version 7.5
# Offline, explicit input ZIPs. Build an independent Windows utility; it is
# never placed inside the mod or launched by it.
param([Parameter(Mandatory)][string]$PreviousZip,
      [Parameter(Mandatory)][string]$CurrentZip)
$ErrorActionPreference='Stop'
$before=(Get-Item -LiteralPath $PreviousZip).FullName
$now=(Get-Item -LiteralPath $CurrentZip).FullName
if((Get-FileHash -LiteralPath $before).Hash -ne 'D1CDF77FF02D9ED603DB22C55A4B601AF1CFE4363B0D242D71D4EF3D6810EC17'){
    throw 'Only the official v3.13.0 package can be embedded.'
}
$compiler="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if(!(Test-Path -LiteralPath $compiler)){throw 'Windows .NET Framework 4.x compiler not found'}
$root=(Get-Item "$PSScriptRoot\..").FullName
$dir=Split-Path -Parent $now
$output="$dir\PrismHUD-Rollback-v3.14.0-to-v3.13.0.exe"
$list="$dir\SHA256SUMS.txt"
$zipHash=(Get-FileHash -LiteralPath $now).Hash.ToLowerInvariant()
if((Get-Item $dir).LinkType -or (Get-Item $list).LinkType -or (Test-Path -LiteralPath $output) -or
   (Get-Content -LiteralPath $list -Raw).Trim() -cne "$zipHash  PrismHUD-v3.14.0.zip"){
    throw 'Expected a fresh v3.14.0 package and matching checksums.'
}
$work=[io.directory]::CreateTempSubdirectory('prism-kit-').FullName
$names='PrismHUD.dll','PrismHUD.json','prism.png'
function Fingerprints([string]$path,[bool]$embed){
    $archive=[IO.Compression.ZipFile]::OpenRead($path)
    try{
        if($archive.Entries.Count -ne 3 -or (Compare-Object @($names|%{"PrismHUD/$_"}) $archive.Entries.FullName -CaseSensitive)){throw 'ZIP entries'}
        $digests=foreach($name in $names){
            $entry=$archive.GetEntry("PrismHUD/$name")
            if($entry.Length -le 0 -or $entry.Length -gt 16MB){throw 'File size outside expected range'}
            $stream=$entry.Open();$bytes=[IO.MemoryStream]::new()
            try{$stream.CopyTo($bytes);$data=$bytes.ToArray()}finally{$stream.Dispose();$bytes.Dispose()}
            if($embed){[IO.File]::WriteAllBytes("$work\$name",$data)}
            elseif(![Linq.Enumerable]::SequenceEqual([IO.File]::ReadAllBytes("$root\dist\PrismHUD\$name"),$data)){throw "Not current build: $name"}
            [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($data))
        }
        $digests -join ':'
    }finally{$archive.Dispose()}
}
try{
    $v14=Fingerprints $now $false
    $v13=Fingerprints $before $true
    if([Reflection.AssemblyName]::GetAssemblyName("$root\dist\PrismHUD\PrismHUD.dll").Version.ToString() -ne '3.14.0.0'){throw 'Not v3.14.0'}
    [IO.File]::WriteAllText("$work\fingerprints",$v14+[char]10+$v13,[Text.Encoding]::ASCII)
    $resources=@(($names+'fingerprints')|%{"/resource:$work\$_,$_"} )
    & $compiler /nologo /target:winexe /optimize+ /codepage:65001 /reference:System.Windows.Forms.dll "/out:$work\kit.exe" @resources "$PSScriptRoot\Restore.cs" "$PSScriptRoot\Program.cs"
    if($LASTEXITCODE -ne 0){throw 'Offline helper compilation failed'}
    $kit=[Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$work\kit.exe"))
    $bundle=$kit.GetType('PrismRecovery.Bundle',$true)
    $loaded=$bundle.GetMethod('Files').Invoke($null,$null)
    if($bundle.GetMethod('Manifest').Invoke($null,$null) -cne ($v14+[char]10+$v13)){throw 'Embedded manifest mismatch'}
    for($i=0;$i -lt 3;$i++){
        if(![Linq.Enumerable]::SequenceEqual([IO.File]::ReadAllBytes("$work\$($names[$i])"),$loaded[$i])){throw 'Embedded data mismatch'}
    }
    [IO.File]::Copy("$work\kit.exe",$output,$false)
    $digest=(Get-FileHash -LiteralPath $output).Hash.ToLowerInvariant()
    [IO.File]::AppendAllText($list,$digest+"  "+[IO.Path]::GetFileName($output)+[char]10)
    "Verified embedded 3.13.0 files and both manifests: $digest"
}finally{
    foreach($file in ($names+'fingerprints'+'kit.exe')){
        $path=Join-Path $work $file
        if(Test-Path -LiteralPath $path -PathType Leaf){Remove-Item -LiteralPath $path}
    }
    [IO.Directory]::Delete($work)
}
