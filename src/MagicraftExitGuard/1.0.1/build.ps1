param([Parameter(Mandatory=$true)][string]$GameDir)
$ErrorActionPreference='Stop'
$managed=Join-Path $GameDir 'Magicraft_Data\Managed'
$core=Join-Path $GameDir 'BepInEx\core'
$sdk=((dotnet --list-sdks | Select-Object -First 1) -split '\s+')[0]
$csc=Join-Path "$env:ProgramFiles\dotnet\sdk\$sdk" 'Roslyn\bincore\csc.dll'
$names='mscorlib','System','System.Core','netstandard','UnityEngine','UnityEngine.CoreModule','UnityEngine.UI','UnityEngine.UIModule','UnityEngine.TextRenderingModule','UnityEngine.AnimationModule','UnityEngine.AudioModule','UnityEngine.ImageConversionModule','UnityEngine.IMGUIModule','UnityEngine.InputLegacyModule','Unity.Entities','Unity.Mathematics','Unity.Collections','UnityEngine.Physics2DModule','Unity.InputSystem','Assembly-CSharp','Assembly-CSharp-firstpass','Unity.Burst'
$refs=@($names|ForEach-Object {"/reference:$managed\$_.dll"})
$refs+=@("/reference:$core\BepInEx.dll","/reference:$core\0Harmony.dll")
$output=Join-Path $PSScriptRoot 'MagicraftExitGuard.dll'
& dotnet $csc /nologo /nostdlib+ /target:library /langversion:latest /optimize+ /deterministic+ "/out:$output" @refs "$PSScriptRoot\MagicraftExitGuard.cs"
if($LASTEXITCODE -ne 0){throw "Compilation failed ($LASTEXITCODE)"}
Get-FileHash -LiteralPath $output -Algorithm SHA256
