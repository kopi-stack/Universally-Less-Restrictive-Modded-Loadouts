$ErrorActionPreference='Stop'
$here = $PSScriptRoot
Add-Type -Path "$here\Geometry\Fixture.cs","$here\Fitting\Shape.cs","$here\Fitting\Shapes.cs"
Write-Output "$([GeometryChecks]::Run()) mesh checks passed."
Add-Type -Path "$here\Geometry\PreviewFixture.cs","$here\ULRML.Preview.cs","$here\ULRML.PresetData.cs"
Write-Output "$([PreviewChecks]::Run()) preset preview checks passed."
# Isolate the two fake Unity environments from each other.
$serviceJob = Start-Job -ArgumentList $here -ScriptBlock {
    param($root)
    $ErrorActionPreference='Stop'
    Add-Type -Path "$root\Geometry\ServiceFixture.cs","$root\ULRML.Service.cs","$root\ULRML.ServiceRules.cs","$root\ULRML.PresetData.cs" -CompilerOptions '/define:SERVICE_FIXTURE'
    [ULRML.Plugin]::Run()
}
$cases = Receive-Job -Job $serviceJob -Wait -AutoRemoveJob -ErrorAction Stop
if ($cases -ne 36) { throw 'Ground service fixture failed.' }
Write-Output "$cases ground service scenarios passed."
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$out=Join-Path $here 'build'
[void](New-Item -ItemType Directory -Force -Path $out)
$files=@(Get-ChildItem -LiteralPath $here -Filter '*.cs' -File | Sort-Object FullName | Select-Object -ExpandProperty FullName)
& $compiler /nologo /define:OFFLINE /warn:4 /target:exe "/out:$out\OfflineTests.exe" $files
if ($LASTEXITCODE -ne 0) { throw 'Test compilation failed.' }
& "$out\OfflineTests.exe"
if ($LASTEXITCODE -ne 0) { throw 'Test run failed.' }
