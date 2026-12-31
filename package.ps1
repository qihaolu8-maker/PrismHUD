#requires -Version 7.5
# Package a local build only. No network, install, Git or game operations.
[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
$src=Join-Path $PSScriptRoot 'src'
$dir=Join-Path $PSScriptRoot 'dist\PrismHUD'
$manifest=Get-Content -Raw -LiteralPath "$src\PrismHUD.json" | ConvertFrom-Json
$v=$manifest.version
if($manifest.id -cne 'PrismHUD' -or $v -notmatch '^\d+\.\d+\.\d+$'){throw 'Invalid version'}
$names='PrismHUD.dll','PrismHUD.json','prism.png'
if(Compare-Object $names @((Get-ChildItem -Force -LiteralPath $dir).Name) -CaseSensitive){
    throw 'Unexpected build contents. Build in a clean checkout.'
}
foreach($name in $names){
    $f=Get-Item -LiteralPath "$dir\$name" -Force
    if($f.LinkType -or $f.PSIsContainer){throw "Unexpected input $name"}
    if($name -ne 'PrismHUD.dll' -and (Get-FileHash -LiteralPath "$src\$name").Hash -ne (Get-FileHash -LiteralPath $f.FullName).Hash){
        throw "Stale build: $name"
    }
}
$assembly=[Reflection.AssemblyName]::GetAssemblyName("$dir\PrismHUD.dll")
if($assembly.Name -cne 'PrismHUD' -or $assembly.Version.ToString() -cne "$v.0"){throw 'Assembly and manifest versions differ'}
$output=Join-Path $PSScriptRoot 'artifacts'
if(([IO.Directory]::CreateDirectory($output)).LinkType){throw 'Redirected artifacts directory'}
$dest=Join-Path $output "v$v"
if(Test-Path -LiteralPath $dest){throw "Already exists: $dest. Refusing to overwrite a release."}
[void][IO.Directory]::CreateDirectory($dest)
$file="PrismHUD-v$v.zip"
$zip=Join-Path $dest $file
$archive=[IO.Compression.ZipFile]::Open($zip,[IO.Compression.ZipArchiveMode]::Create)
try {
    foreach($name in $names){
        $entry=$archive.CreateEntry("PrismHUD/$name",[IO.Compression.CompressionLevel]::Optimal)
        $entry.LastWriteTime=[DateTimeOffset]::new(2000,1,1,0,0,0,[TimeSpan]::Zero)
        $stream=$entry.Open()
        try {$stream.Write([IO.File]::ReadAllBytes("$dir\$name"))} finally {$stream.Dispose()}
    }
} finally {$archive.Dispose()}
$archive=[IO.Compression.ZipFile]::OpenRead($zip)
try {
    if(Compare-Object @($names|ForEach-Object {"PrismHUD/$_"}) @($archive.Entries.FullName) -CaseSensitive){
        throw 'Unexpected archive entries'
    }
    foreach($name in $names){
        $entry=$archive.GetEntry("PrismHUD/$name").Open()
        $bytes=[IO.MemoryStream]::new()
        try {
            $entry.CopyTo($bytes)
            if(![Linq.Enumerable]::SequenceEqual($bytes.ToArray(),[IO.File]::ReadAllBytes("$dir\$name"))){
                throw "ZIP contents differ: $name"
            }
        } finally {$entry.Dispose();$bytes.Dispose()}
    }
} finally {$archive.Dispose()}
$digest=(Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
[IO.File]::WriteAllText("$dest\SHA256SUMS.txt",$digest+'  '+$file+[char]10)
Get-ChildItem -LiteralPath $dest -File | Select-Object Name,Length
"SHA-256 $digest"
