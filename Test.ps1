$ErrorActionPreference = 'Stop'
$compilerPath = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$testOutput = Join-Path $PSScriptRoot 'tests\bin'
New-Item -ItemType Directory -Path $testOutput -Force | Out-Null
$testExe = Join-Path $testOutput 'EditorValuesTests.exe'
& $compilerPath /nologo /target:exe ('/out:' + $testExe) (Join-Path $PSScriptRoot 'src\EditorValues.cs') (Join-Path $PSScriptRoot 'tests\EditorValuesTests.cs')
if ($LASTEXITCODE -ne 0) { throw 'Test compilation failed.' }
& $testExe
if ($LASTEXITCODE -ne 0) { throw 'Tests failed.' }
