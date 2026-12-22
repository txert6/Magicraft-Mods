param([Parameter(Mandatory=$true)][string]$GameDir)
$ErrorActionPreference='Stop'
$managed=Join-Path $GameDir 'Magicraft_Data\Managed'
$core=Join-Path $GameDir 'BepInEx\core'
$sdk=((dotnet --list-sdks | Select-Object -First 1) -split '\s+')[0]
$csc=Join-Path "$env:ProgramFiles\dotnet\sdk\$sdk" 'Roslyn\bincore\csc.dll'
$output=Join-Path $PSScriptRoot 'UniqueRelicStacks.dll'
$refs=@('mscorlib','System','System.Core','netstandard','Assembly-CSharp','UnityEngine','UnityEngine.CoreModule','Unity.Entities' |
    ForEach-Object { '/reference:'+(Join-Path $managed "$_.dll") })
$refs+=@("/reference:$core\BepInEx.dll","/reference:$core\0Harmony.dll")
& dotnet $csc /nologo /nostdlib+ /target:library /langversion:latest /optimize+ /deterministic+ "/out:$output" @refs "$PSScriptRoot\UniqueRelicStacks.cs"
if ($LASTEXITCODE -ne 0) { throw "Build failed ($LASTEXITCODE)" }
Get-FileHash -LiteralPath $output -Algorithm SHA256 | Format-List Hash,Path
