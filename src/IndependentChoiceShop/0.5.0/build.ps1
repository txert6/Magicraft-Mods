param([Parameter(Mandatory=$true)][string]$GameDir)
$ErrorActionPreference='Stop'
$m=Join-Path $GameDir 'Magicraft_Data\Managed'
$sdk=((dotnet --list-sdks | Select-Object -First 1) -split '\s+')[0]
$csc=Join-Path "$env:ProgramFiles\dotnet\sdk\$sdk" 'Roslyn\bincore\csc.dll'
$out=Join-Path $PSScriptRoot 'IndependentChoiceShop.dll'
$names='mscorlib','System','System.Core','netstandard','Assembly-CSharp','UnityEngine','UnityEngine.CoreModule','UnityEngine.IMGUIModule','UnityEngine.InputLegacyModule','Unity.InputSystem','UnityEngine.TextRenderingModule','UnityEngine.UI','UnityEngine.UIModule','UnityEngine.PhysicsModule','UnityEngine.InputModule','Unity.Mathematics','Unity.Collections','Unity.Entities','Unity.Transforms','Unity.Physics','UnityEngine.AIModule'
$refs=@($names | ForEach-Object {'/reference:'+(Join-Path $m ($_+'.dll'))})
$refs+=('/reference:'+(Join-Path $GameDir 'BepInEx\core\BepInEx.dll'))
$refs+=('/reference:'+(Join-Path $GameDir 'BepInEx\core\0Harmony.dll'))
$all='ChoiceShop','GameBindings','NativeCheckout','NativeOverflow','BagShadow','ShadowSlots','NativeWands','WandSlotRules','CheckoutPolicy.g','DirectCheckout','StagedInsertion','FirstVacantSlot','ShopPauseLease','WorldShopOrb','Sales','NativeSales','ShopSaleWindow','ShopPlacement','OrbPolicy','ShopCardButton','ShopViewBindings','ShopPresentation','ShopWindow','ShopHoverWindow','Shelf','ShopFilters','ShopLayout','ShopOrder','CounterArt'
$s=@($all|ForEach-Object{Join-Path $PSScriptRoot ($_+'.cs')})
& dotnet $csc /nologo /nostdlib+ /unsafe+ /target:library /langversion:latest /optimize+ /deterministic+ "/out:$out" @refs @s
if($LASTEXITCODE -ne 0){throw "Compiler exit $LASTEXITCODE"}
Get-FileHash -LiteralPath $out -Algorithm SHA256
