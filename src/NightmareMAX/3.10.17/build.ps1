param([Parameter(Mandatory=$true)][string]$GameDir)
$ErrorActionPreference='Stop'
# Rebuild in this source directory only. No writes to the game's installation.
$managed=Join-Path $GameDir 'Magicraft_Data\Managed'
$core=Join-Path $GameDir 'BepInEx\core'
$sdks=@(dotnet --list-sdks)
$line=$sdks | Where-Object { $_ -like '3.0.101 *' } | Select-Object -First 1
if(!$line){$line=$sdks | Select-Object -Last 1}
if(!$line -or $line -notmatch '^([^ ]+) \[(.+)\]'){throw 'Install a .NET SDK first'}
$csc=Join-Path $Matches[2] ($Matches[1]+'\Roslyn\bincore\csc.dll')
$target=Join-Path $PSScriptRoot 'EnchantingCoinDrop.dll'
$names='mscorlib','System','System.Core','netstandard','UnityEngine','UnityEngine.CoreModule','UnityEngine.UI','UnityEngine.UIModule','UnityEngine.TextRenderingModule','UnityEngine.AnimationModule','UnityEngine.AudioModule','UnityEngine.ImageConversionModule','UnityEngine.IMGUIModule','UnityEngine.InputLegacyModule','Unity.Entities','Unity.Mathematics','Unity.Collections','UnityEngine.Physics2DModule','Unity.InputSystem','Assembly-CSharp','Assembly-CSharp-firstpass','Unity.Burst'
$refs=@($names|ForEach-Object {"/reference:$managed\$_.dll"})
$refs+=@("/reference:$core\BepInEx.dll","/reference:$core\0Harmony.dll")
$inputs=@(0..19|ForEach-Object {$file='meme{0:00}.png' -f $_;"/resource:$PSScriptRoot\$file,EnchantingCoinDrop.$file"})
$inputs+="/resource:$PSScriptRoot\portrait.png,EnchantingCoinDrop.portrait.png"
foreach($name in 'CampBoostPatches','EnchantingCoinDropPlugin','ExtraDifficulty','NightmareMaxEnemies','NightmareMaxGrass','NightmareMaxMiniBoss'){
    $inputs+="$PSScriptRoot\$name.cs"
}
if(Test-Path -LiteralPath "$PSScriptRoot\NightmareMaxMap.cs"){
    $inputs+="$PSScriptRoot\NightmareMaxMap.cs"
    $inputs+="/resource:$PSScriptRoot\NightmareMaxMap.png,EnchantingCoinDrop.NightmareMaxMap.png"
}
foreach($name in 'ResearchInjection','RoomLoot','RoomRewardBoost','WhaleGirl','WhaleMod'){
    $inputs+="$PSScriptRoot\$name.cs"
}
& dotnet $csc /nologo /target:library /langversion:preview /nostdlib+ /utf8output /deterministic+ /optimize+ "/out:$target" @refs @inputs
if($LASTEXITCODE -ne 0){throw "Compiler exit $LASTEXITCODE. Check the game version listed in README.md."}
Get-FileHash -LiteralPath $target -Algorithm SHA256
