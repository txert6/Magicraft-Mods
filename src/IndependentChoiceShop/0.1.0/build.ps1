param([Parameter(Mandatory=$true)][string]$GameDir)
$ErrorActionPreference='Stop'
$managed=Join-Path $GameDir 'Magicraft_Data\Managed'
$sdk=((dotnet --list-sdks | Select-Object -First 1) -split '\s+')[0]
$compiler=Join-Path "$env:ProgramFiles\dotnet\sdk\$sdk" 'Roslyn\bincore\csc.dll'
$out=Join-Path $PSScriptRoot 'IndependentChoiceShop.dll'
$source=Join-Path $PSScriptRoot 'ChoiceShop.cs'
$names='mscorlib','System','System.Core','netstandard','Assembly-CSharp','UnityEngine','UnityEngine.CoreModule','UnityEngine.IMGUIModule','UnityEngine.InputLegacyModule','UnityEngine.TextRenderingModule','Unity.Mathematics','Unity.Collections','Unity.Entities','Unity.Transforms'
$refs=@($names | ForEach-Object {'/reference:'+(Join-Path $managed ($_+'.dll'))})
$refs+=('/reference:'+(Join-Path $GameDir 'BepInEx\core\BepInEx.dll'))
& dotnet $compiler /nologo /nostdlib+ /target:library /langversion:latest /optimize+ /deterministic+ "/out:$out" @refs $source
if($LASTEXITCODE -ne 0){throw "Compiler exit $LASTEXITCODE"}
Get-FileHash -LiteralPath $out -Algorithm SHA256

