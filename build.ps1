param([string]$Game = 'C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option')
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$managed = Join-Path $Game 'NuclearOption_Data\Managed'
$core = Join-Path $Game 'BepInEx\core'
$blue = Get-ChildItem -LiteralPath (Join-Path $Game 'BepInEx\plugins\com.nikkorap.blueprinter') -Filter 'Blueprinter*.dll' -File
if (@($blue).Count -ne 1) {throw 'Expected exactly one Blueprinter DLL in the Blueprinter plugin directory.'}
. "$here\Compile.ps1"
$out = Join-Path $here 'build'
[void](New-Item -ItemType Directory -Force -Path $out)
$files = @(Get-ChildItem -LiteralPath $here -Filter 'ULRML.*.cs' -File | Sort-Object Name | Select-Object -ExpandProperty FullName)
$refs = @('mscorlib.dll','System.dll','System.Core.dll','UniTask.dll','netstandard.dll','UnityEngine.dll','UnityEngine.CoreModule.dll','UnityEngine.PhysicsModule.dll','UnityEngine.UIModule.dll','UnityEngine.IMGUIModule.dll','UnityEngine.UI.dll','Unity.TextMeshPro.dll','UnityEngine.TextRenderingModule.dll','UnityEngine.InputLegacyModule.dll','Assembly-CSharp.dll','Mirage.dll','Mirage.SocketLayer.dll','Mirage.SteamworksSocket.dll','com.rlabrecque.steamworks.net.dll') | ForEach-Object {Join-Path $managed $_}
$refs += @((Join-Path $core 'BepInEx.dll'),(Join-Path $core '0Harmony.dll'),$blue.FullName)
$files+=@(Get-ChildItem -LiteralPath "$here\Fitting" -Filter '*.cs' -File | Sort-Object Name | Select-Object -ExpandProperty FullName)
Build-ULRMLAssembly $files $refs "$out\ULRML.dll" "$here\Fitting\LICENSE"
Write-Output "Built $out\ULRML.dll"