param(
    # Leave empty to find the Steam copy of the game automatically.
    [string]$GameDirectory = ''
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'GamePath.ps1')
$GameDirectory = Resolve-SfsGameDirectory $GameDirectory
$managedPath = Join-Path $GameDirectory 'Spaceflight Simulator_Data\Managed'
$compilerPath = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path -LiteralPath $compilerPath)) { throw 'Windows .NET Framework C# compiler is missing.' }
if (!(Test-Path -LiteralPath (Join-Path $managedPath 'Assembly-CSharp.dll'))) { throw 'Set -GameDirectory to your Spaceflight Simulator Game folder.' }
$outputPath = Join-Path $PSScriptRoot 'dist'
New-Item -ItemType Directory -Path $outputPath -Force | Out-Null
$references = @('mscorlib.dll','System.dll','System.Core.dll','netstandard.dll','Assembly-CSharp.dll',
    'Assembly-CSharp-firstpass.dll','UnityEngine.dll','UnityEngine.CoreModule.dll',
    'UnityEngine.InputLegacyModule.dll','UnityEngine.TextRenderingModule.dll','UnityEngine.UIModule.dll',
    'UnityEngine.UI.dll','Unity.TextMeshPro.dll','0Harmony.dll')
$compilerArgs = @('/nologo','/noconfig','/target:library','/optimize+','/nostdlib+',('/out:' + (Join-Path $outputPath 'LocalPartEditor.dll')))
foreach ($reference in $references) {
    $referencePath = Join-Path $managedPath $reference
    if (!(Test-Path -LiteralPath $referencePath)) { throw "Missing game reference: $referencePath" }
    $compilerArgs += '/reference:' + $referencePath
}
$compilerArgs += (Join-Path $PSScriptRoot 'src\EditorValues.cs')
$compilerArgs += (Join-Path $PSScriptRoot 'src\PartEditor.cs')
& $compilerPath @compilerArgs
if ($LASTEXITCODE -ne 0) { throw 'Mod compilation failed.' }
$hash = Get-FileHash -LiteralPath (Join-Path $outputPath 'LocalPartEditor.dll') -Algorithm SHA256
($hash.Hash + '  LocalPartEditor.dll') | Set-Content -LiteralPath (Join-Path $outputPath 'SHA256.txt') -Encoding ASCII
Write-Output ('Built: ' + (Join-Path $outputPath 'LocalPartEditor.dll'))
