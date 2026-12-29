# PowerShell 7 ships Roslyn. Compile against the game's Mono assemblies only.
function Build-ULRMLAssembly {
    param([string[]]$Sources,[string[]]$References,[string]$Destination,[string]$Notice)
    $ErrorActionPreference='Stop'
    if ($PSVersionTable.PSVersion.Major -lt 7) { throw 'Build with PowerShell 7 (pwsh).' }
    Add-Type -AssemblyName Microsoft.CodeAnalysis,Microsoft.CodeAnalysis.CSharp
    $trees=[Microsoft.CodeAnalysis.SyntaxTree[]]@(
        foreach($path in $Sources){
            [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText([IO.File]::ReadAllText($path),$null,[IO.Path]::GetFileName($path))
        }
    )
    $metadata=[Microsoft.CodeAnalysis.MetadataReference[]]@(
        foreach($path in $References){[Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile($path)}
    )
    $options=[Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new([Microsoft.CodeAnalysis.OutputKind]::DynamicallyLinkedLibrary).WithOptimizationLevel([Microsoft.CodeAnalysis.OptimizationLevel]::Release).WithDeterministic($true)
    $compiler=[Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create('ULRML',$trees,$metadata,$options)
    $provider=[Func[IO.Stream]]{[IO.File]::OpenRead($Notice)}
    $resources=[Microsoft.CodeAnalysis.ResourceDescription[]]@([Microsoft.CodeAnalysis.ResourceDescription]::new('ULRML.MoreLoadouts.LICENSE',$provider,$true))
    $stream=[IO.MemoryStream]::new()
    try {
        $result=$compiler.Emit($stream,$null,$null,$null,$resources)
        foreach($diag in $result.Diagnostics){if($diag.Id -notin 'CS1701','CS1702' -and $diag.Severity -in 'Error','Warning'){Write-Output $diag.ToString()}}
        if(!$result.Success){throw 'Plugin build failed.'}
        [IO.File]::WriteAllBytes($Destination,$stream.ToArray())
    } finally {$stream.Dispose()}
}