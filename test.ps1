$ErrorActionPreference='Stop'
$here = $PSScriptRoot
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$out=Join-Path $here 'build'
[void](New-Item -ItemType Directory -Force -Path $out)
$files=@(Get-ChildItem -LiteralPath $here -Filter '*.cs' -File | Sort-Object FullName | Select-Object -ExpandProperty FullName)
& $compiler /nologo /define:OFFLINE /warn:4 /target:exe "/out:$out\OfflineTests.exe" $files
if ($LASTEXITCODE -ne 0) { throw 'Test compilation failed.' }
& "$out\OfflineTests.exe"
if ($LASTEXITCODE -ne 0) { throw 'Test run failed.' }
