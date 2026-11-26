param([string]$GameDirectory = '')   # empty = find the Steam copy automatically
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'GamePath.ps1')
$GameDirectory = Resolve-SfsGameDirectory $GameDirectory
$managedPath = Join-Path $GameDirectory 'Spaceflight Simulator_Data\Managed'
Add-Type -Path (Join-Path $managedPath 'Mono.Cecil.dll')
$resolver = New-Object Mono.Cecil.DefaultAssemblyResolver
$resolver.AddSearchDirectory($managedPath)
$parameters = New-Object Mono.Cecil.ReaderParameters
$parameters.AssemblyResolver = $resolver
$mod = [Mono.Cecil.AssemblyDefinition]::ReadAssembly((Join-Path $PSScriptRoot 'dist\LocalPartEditor.dll'), $parameters)
$resolved = 0
foreach ($reference in $mod.MainModule.GetMemberReferences()) {
    if ($reference -is [Mono.Cecil.MethodReference] -or $reference -is [Mono.Cecil.FieldReference]) {
        if ($null -eq $reference.Resolve()) { throw "Unresolved member: $reference" }
        $resolved++
    }
}
$game = [Mono.Cecil.AssemblyDefinition]::ReadAssembly((Join-Path $managedPath 'Assembly-CSharp.dll'), $parameters)
$screen = $game.MainModule.Types | Where-Object { $_.FullName -eq 'SFS.Input.Screen_Game' }
$targets = @('ProcessInput', 'SFS.Input.I_Touchable.OnInputStart', 'SFS.Input.I_Touchable.OnInputStay',
    'SFS.Input.I_Touchable.OnInputEnd', 'SFS.Input.I_Touchable.OnTouchLongClick',
    'SFS.Input.I_Touchable.OnNotStationary', 'SFS.Input.I_Touchable.OnDrag', 'SFS.Input.I_Touchable.OnZoom')
foreach ($target in $targets) {
    $matchesFound = @($screen.Methods | Where-Object { $_.Name -eq $target })
    if ($matchesFound.Count -ne 1 -or $matchesFound[0].IsStatic -or $matchesFound[0].ReturnType.FullName -ne 'System.Void') {
        throw "Input patch target has changed: $target"
    }
}
$mod.Dispose()
$game.Dispose()
$resolver.Dispose()
Write-Output "PASS: $resolved compiled member references resolve against the installed game; all 8 input patch targets match."
Write-Output 'This is a static compatibility check, not an in-game playtest.'
