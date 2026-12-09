param([switch]$Tests)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$assets=Join-Path $root assets
$fx=Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319'
$out=New-Item -ItemType Directory -Force (Join-Path $PSScriptRoot bin)
$rt=Join-Path $out 'runtime'
Expand-Archive -LiteralPath "$assets/runtime.zip" -DestinationPath $rt -Force
$flags=@('/nologo','/platform:x64','/optimize+','/codepage:65001',"/r:$fx/netstandard.dll",'/r:System.Windows.Forms.dll','/r:System.Drawing.dll')
foreach($n in 'CodeWalker.Core.dll','SharpDX.dll','SharpDX.Mathematics.dll'){
 $f=Join-Path $PSScriptRoot "managed/$n"
 $flags+="/r:$f"; $flags+="/resource:$f,$n"
}
foreach($f in Get-ChildItem $rt -File){$flags+="/resource:$($f.FullName),$($f.Name)"}
$flags+=@("/resource:$assets/black.bik,black.bik","/resource:$assets/logo.png,AkioAppLogo.png","/win32icon:$assets/shrinker-v.ico")
$files=@('StudioArchiveWriter.cs','StudioCompactAudio.cs','akio_shrinker_gtav_v2.cs')|ForEach-Object {Join-Path $PSScriptRoot $_}
if($Tests){$flags+=@('/target:exe','/main:StudioTests',"/out:$out/studio_tests.exe");$files+=Join-Path $PSScriptRoot 'studio_tests.cs'}
else{$flags+=@('/target:winexe',"/out:$out/Shrinker V by akiooo - Studio 08.exe")}
& "$fx/csc.exe" @flags @files
if($LASTEXITCODE){throw 'Studio compilation failed'}
