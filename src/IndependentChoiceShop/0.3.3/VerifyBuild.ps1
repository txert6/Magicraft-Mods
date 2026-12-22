[CmdletBinding()]
param([Parameter(Mandatory=$true)][string]$GameDir)
$ErrorActionPreference='Stop'
$dll=Join-Path $PSScriptRoot 'IndependentChoiceShop.dll'
$assembly=Join-Path $GameDir 'Magicraft_Data\Managed\Assembly-CSharp.dll'
$old=Join-Path $GameDir 'BepInEx\plugins\IndependentChoiceShop.dll'
$cecil=Join-Path $GameDir 'BepInEx\core\Mono.Cecil.dll'
$base=(Get-FileHash -LiteralPath $assembly -Algorithm SHA256).Hash
if($base -ne '238DA63A6CFEF221A42718CBDDC3DBA2EA42033051BE1A5EE6530290A4E7422D'){throw 'Unexpected Assembly-CSharp build hash'}
$installed=(Get-FileHash -LiteralPath $old -Algorithm SHA256).Hash
if($installed -ne 'B812FACC30CBC010F718685FC0893D5036CC6DFB614F904A6543DB99490729B4'){throw 'Installed version differs from the expected pre-patch v0.3.1; rerun on a known baseline only'}
[void][Reflection.Assembly]::LoadFrom($cecil)
$def=[Mono.Cecil.AssemblyDefinition]::ReadAssembly($dll)
function ExpandTypes($types){foreach($t in $types){$t;if($t.HasNestedTypes){ExpandTypes $t.NestedTypes}}}
try {
 $types=@(ExpandTypes $def.MainModule.Types)
 $plugin=$types|Where-Object FullName -EQ 'Jasper.Magicraft.FreeShop.ChoiceShop'
 $a=$plugin.CustomAttributes|Where-Object AttributeType -Like 'BepInEx.BepInPlugin'
 if(!$a -or $a.ConstructorArguments[0].Value -ne 'jasper.magicraft.independentshop' -or $a.ConstructorArguments[2].Value -ne '0.3.3'){throw 'Wrong plug-in metadata'}
 $ops=@(foreach($t in $types){foreach($m in $t.Methods){if($m.HasBody){foreach($i in $m.Body.Instructions){if($i.Operand -is [Mono.Cecil.MemberReference]){$i.Operand.FullName}}}}})
 $must=@('Item::GetFinalPrice','SlotDataArrayExtend::Bag_SetSlot','SlotDataArrayExtend::Bag_CanSetSpell','BattleData::bagSpellDatas','BattleData::coinCount','ABResources::LoadAsset','SpellConfig::GetIconPath','SpellConfig::GetDes','SlotData::GetAdditionalInfo','UIInfoSpell::spriteCommonFrame','UIInfoSpell::spriteRareBGImageFrame','UnityEngine.UI.Button::','UnityEngine.UI.ScrollRect::','PauseRequest::Pause','EventMgr::coinCountChange','BattleData::potionIDs','UIPotionsController::UpdateAllUI','UIPlayerDataMgr::UISlotPotionInfoUpdate','BattleData::wandCfgs','WandConfig::Copy','WandConfig::ApplyCurrentModeSpellReplacements','Wand::Initialize','SlotDataArrayExtend::Bag_DeepCopy','SlotDataArrayExtend::Bag_SetSlotWithPush')
 foreach($call in $must){ if(!($ops -match [regex]::Escape($call))){throw ('Missing binding: '+$call)} }
 $blocked='PlayerController::StopMotion|PlayerController::(Unmotionable|NonInteractive)(Register|Unregister)|UnityEngine.Cursor::set_|UnityEngine.Time::set_timeScale|QuickCreateSystem::(CreateItem|CreateMixedEtt)|GUILayout::|UnityEngine.GUI::Button|::RefreshStoreItems|::SpawnDroppedWand|PlayerMgr::WandPickUp|PlayerItemController::PotionPickup|FlySpellPickup|EntityManager::CreateEntity\(|Bag_PushToLeft|Bag_PushToRight|PlayerMgr::ChangeCoin|PlayerPrefs::|SaveMgr::|SteamAchievementMgr::|SteamUserStats::'
 $bad=$ops -match $blocked;if($bad.Count){throw ('Unexpected game mutation path: '+($bad -join '; '))}
 'Verified metadata: '+(($a.ConstructorArguments|ForEach-Object Value) -join ' / ')
 $view=$types|Where-Object FullName -EQ 'Magicraft.ChoiceShop.UnityUI.ShopWindow'
 foreach($handler in @('OnDisable','OnDestroy','Update','Open')){
  $m=$view.Methods|Where-Object Name -EQ $handler
  if(!($m.Body.Instructions|Where-Object {$_.Operand -is [Mono.Cecil.MethodReference] -and $_.Operand.FullName -match 'ShopWindow::Close\('})){throw "Missing close guard on $handler"}
 }
 if(!($ops -match 'ModalCleanup::Run') -or !($ops -match 'ShopPauseLease::Acquire') -or !($ops -match 'TimeControlRequest::Release|PauseRequest::Release')){throw 'Missing owned pause cleanup'}
 'Verified native move locks and cursor setters are absent; native shop pause has guarded release on every close route.'
 $mod=$types|Where-Object FullName -EQ 'Jasper.Magicraft.FreeShop.ChoiceShop'
 $entry=$types|Where-Object FullName -EQ 'Jasper.Magicraft.FreeShop.WorldShopOrb'
 if(!$entry -or $mod.Methods.Name -contains 'OnGUI'){throw 'Entry must be a world orb, not a screen-space presentation'}
 $interception=@($entry.Methods|Where-Object Name -in @('NativeUse','NativeTarget','Create'))
 if($interception.Count -ne 3 -or !($ops -match 'InteractiveObj::RegisterDotsInteractiveObj') -or !($ops -match 'OrbPolicy::(Select|Request|Consume)')){throw 'Missing native world proximity hooks'}
 foreach($pair in @(@($mod,'BuildCatalogue'),@(($types|Where-Object FullName -EQ 'Jasper.Magicraft.FreeShop.NativeCheckout'),'Current'))){
  $m=$pair[0].Methods|Where-Object Name -eq $pair[1]
  if(!($m.Body.Instructions|Where-Object {$_.Operand -is [Mono.Cecil.MethodReference] -and $_.Operand.FullName -match 'SpellSaleRules::Allows'})){throw "Missing normal-spell grade gate on $($pair[1])"}
 }
 'Verified world-only entry, own native proximity route, and level policy at catalog and sale.'
 $all=@(foreach($t in $types){foreach($m in $t.Methods){if($m.HasBody){foreach($j in $m.Body.Instructions){if([string]$j.OpCode.Code -eq 'Ldstr'){$j.Operand}}}}})
 foreach($required in @('TryPlanWandTransfer','FinishSlotLayout','SlotLayout')){if($required -notin $all){throw "Missing required native reflection binding ($required)"}}
 $push=@(foreach($t in $types){foreach($m in $t.Methods){if($m.HasBody -and ($m.Body.Instructions | Where-Object {$_.Operand -is [Mono.Cecil.MethodReference] -and $_.Operand.Name -eq 'Bag_SetSlotWithPush'})){$m}}})
 if($push.Count -ne 1 -or $push[0].DeclaringType.Name -ne 'NativeBagShadow' -or $push[0].Name -ne 'Plan'){throw 'Push must stay within the staged bag shadow route'}
 $native=[Mono.Cecil.AssemblyDefinition]::ReadAssembly($assembly)
 try{
  $n=$native.MainModule.GetType('Wand')
  $m=$n.Methods|Where-Object Name -Eq 'TryPlanWandTransfer'
  if($m.Count -ne 1 -or $m.IsPublic -or !$m.IsStatic -or $m.Parameters.Count -ne 5){throw 'Unexpected native wand planner signature'}
  $fin=$n.Methods|Where-Object Name -Eq 'FinishSlotLayout'
  if($fin.Count -ne 1 -or $fin.IsPublic -or $fin.IsStatic -or $fin.Parameters.Count -ne 2){throw 'Unexpected native wand hydration signature'}
 }finally{$native.Dispose()}
 "Verified $($must.Count) game API bindings plus exact wand planner and hydration targets. No item spawn, legacy refund, or direct save links."
 'Game assembly hash: '+$base
 'Verified pre-patch v0.3.1: '+$installed
 'Candidate v0.3.3 DLL SHA-256: '+(Get-FileHash -LiteralPath $dll -Algorithm SHA256).Hash
 'Game was not launched by this verification.'
}finally{$def.Dispose()}