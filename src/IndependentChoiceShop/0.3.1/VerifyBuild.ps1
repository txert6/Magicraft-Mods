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
if($installed -ne '83AB5F3D12DBE178ABC1FB94A9A61B6B552F49EA5EA2BB63AFF220CB4CACC40C'){throw 'Installed old file changed from prior reported build'}
[void][Reflection.Assembly]::LoadFrom($cecil)
$def=[Mono.Cecil.AssemblyDefinition]::ReadAssembly($dll)
function ExpandTypes($types){foreach($t in $types){$t;if($t.HasNestedTypes){ExpandTypes $t.NestedTypes}}}
try {
 $types=@(ExpandTypes $def.MainModule.Types)
 $plugin=$types|Where-Object FullName -EQ 'Jasper.Magicraft.FreeShop.ChoiceShop'
 $a=$plugin.CustomAttributes|Where-Object AttributeType -Like 'BepInEx.BepInPlugin'
 if(!$a -or $a.ConstructorArguments[0].Value -ne 'jasper.magicraft.independentshop' -or $a.ConstructorArguments[2].Value -ne '0.3.1'){throw 'Wrong plug-in metadata'}
 $ops=@(foreach($t in $types){foreach($m in $t.Methods){if($m.HasBody){foreach($i in $m.Body.Instructions){if($i.Operand -is [Mono.Cecil.MemberReference]){$i.Operand.FullName}}}}})
 $must=@('Item::GetFinalPrice','SlotDataArrayExtend::Bag_SetSlot','SlotDataArrayExtend::Bag_CanSetSpell','BattleData::bagSpellDatas','BattleData::coinCount','ABResources::LoadAsset','SpellConfig::GetIconPath','SpellConfig::GetDes','SlotData::GetAdditionalInfo','UIInfoSpell::spriteCommonFrame','UIInfoSpell::spriteRareBGImageFrame','UnityEngine.UI.Button::','UnityEngine.UI.ScrollRect::','PauseRequest::Pause','EventMgr::coinCountChange','BattleData::potionIDs','UIPotionsController::UpdateAllUI','UIPlayerDataMgr::UISlotPotionInfoUpdate','BattleData::wandCfgs','WandConfig::Copy','WandConfig::ApplyCurrentModeSpellReplacements','Wand::Initialize','SlotDataArrayExtend::Bag_DeepCopy','SlotDataArrayExtend::Bag_SetSlotWithPush')
 foreach($call in $must){ if(!($ops -match [regex]::Escape($call))){throw ('Missing binding: '+$call)} }
 $blocked='QuickCreateSystem::|::SpawnDroppedWand|PlayerMgr::WandPickUp|PlayerItemController::PotionPickup|FlySpellPickup|EntityManager::CreateEntity\(|Bag_PushToLeft|Bag_PushToRight|PlayerMgr::ChangeCoin|PlayerPrefs::|SaveMgr::|SteamAchievementMgr::|SteamUserStats::'
 $bad=$ops -match $blocked;if($bad.Count){throw ('Unexpected game mutation path: '+($bad -join '; '))}
 'Verified metadata: '+(($a.ConstructorArguments|ForEach-Object Value) -join ' / ')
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
 'Installed v0.2.0 unchanged: '+$installed
 'Candidate v0.3.1 DLL SHA-256: '+(Get-FileHash -LiteralPath $dll -Algorithm SHA256).Hash
 'Game was not launched by this verification.'
}finally{$def.Dispose()}