param([Parameter(Mandatory=$true)][string]$GameDir)
$ErrorActionPreference='Stop'
$r=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$sdk=((dotnet --list-sdks | Select-Object -First 1) -split '\s+')[0]
$csc=Join-Path "$env:ProgramFiles\dotnet\sdk\$sdk" 'Roslyn\bincore\csc.dll'
$m=Join-Path $GameDir 'Magicraft_Data\Managed'
$c=Join-Path $GameDir 'BepInEx\core'
$p=Join-Path $PSScriptRoot 'test-bin'
[void][IO.Directory]::CreateDirectory($p)
$refs=@('mscorlib','System','System.Core'|ForEach-Object{"/reference:$r\$_.dll"})
$refs+=@('Assembly-CSharp','UnityEngine','UnityEngine.CoreModule','Unity.Entities','Unity.Mathematics'|ForEach-Object{"/reference:$m\$_.dll"})
$refs+=@("/reference:$m\netstandard.dll","/reference:$c\0Harmony.dll","/reference:$PSScriptRoot\UniqueRelicStacks.dll")
$exe=Join-Path $p 'StackSmoke.exe'
& dotnet $csc /nologo /nostdlib+ /target:exe /langversion:latest "/out:$exe" @refs "$PSScriptRoot\StackSmoke.cs"
if($LASTEXITCODE -ne 0){ throw 'StackSmoke failed to compile' }
& python "$PSScriptRoot\run-mono.py" $GameDir
if($LASTEXITCODE -ne 0){ throw "StackSmoke exit $LASTEXITCODE" }
