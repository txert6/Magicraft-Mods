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
if($installed -ne 'B47324AE27AD69C09FA32BDF9042267E194C54BA0C2EF142F1C703EC90494BBD' -and $installed -ne 'C220B355B3A3918FA1DF0F8E6D170BAD05DCE26A0DD42545D51F652AFC428870' -and $installed -ne 'AF0160567BABB26DA5C76FD7DF7D6A12A8789BBB2D83E8FAA7F05E7DDAF985ED' -and $installed -ne 'F9B4F031DA2010D4D3B819D0C1880FF9AE2D392956637A1F410AAF1A8462656B' -and $installed -ne '9E0B28B7DCC7D98AF52F3AD0FF5710564A823E8800098E9612B4A5ECF0916DC7' -and $installed -ne (Get-FileHash -LiteralPath $dll).Hash){throw 'Installed version differs from the known 0.3.5 / 0.4.0 / 0.4.1 / 0.4.2 / 0.4.3 files or this build; rerun on a known baseline only'}
[void][Reflection.Assembly]::LoadFrom($cecil)
$def=[Mono.Cecil.AssemblyDefinition]::ReadAssembly($dll)
function ExpandTypes($types){foreach($t in $types){$t;if($t.HasNestedTypes){ExpandTypes $t.NestedTypes}}}
try {
 $types=@(ExpandTypes $def.MainModule.Types)
 if(($types|Where-Object Name -eq SpellSaleRules).Fields.Name -contains 'NormalMaxTier'){throw 'Unexpected shop cap'}
 $plugin=$types|Where-Object FullName -EQ 'Jasper.Magicraft.FreeShop.ChoiceShop'
 $a=$plugin.CustomAttributes|Where-Object AttributeType -Like 'BepInEx.BepInPlugin'
 if(!$a -or $a.ConstructorArguments[0].Value -ne 'jasper.magicraft.independentshop' -or $a.ConstructorArguments[2].Value -ne '0.5.1'){throw 'Wrong plug-in metadata'}
 $ops=@(foreach($t in $types){foreach($m in $t.Methods){if($m.HasBody){foreach($i in $m.Body.Instructions){if($i.Operand -is [Mono.Cecil.MemberReference]){$i.Operand.FullName}}}}})
 $must=@('SpellId::Family','SpellId::First','WandConfig::dropStage','WandConfig::angle','SpellConfig::useType','PotionConfig::abilityType','Shelf::Apply','OrderMath::Valid','Item::GetFinalPrice','SlotDataArrayExtend::Bag_SetSlot','SlotDataArrayExtend::Bag_CanSetSpell','BattleData::bagSpellDatas','BattleData::coinCount','ABResources::LoadAsset','SpellConfig::GetIconPath','SpellConfig::GetDes','SlotData::GetAdditionalInfo','UIInfoSpell::spriteCommonFrame','UIInfoSpell::spriteRareBGImageFrame','UnityEngine.UI.Button::','UnityEngine.UI.ScrollRect::','PauseRequest::Pause','EventMgr::coinCountChange','BattleData::potionIDs','UIPotionsController::UpdateAllUI','UIPlayerDataMgr::UISlotPotionInfoUpdate','BattleData::wandCfgs','WandConfig::Copy','WandConfig::ApplyCurrentModeSpellReplacements','Wand::Initialize','SlotDataArrayExtend::Bag_DeepCopy','SlotDataArrayExtend::Bag_SetSlotWithPush')
 foreach($call in $must){ if(!($ops -match [regex]::Escape($call))){throw ('Missing binding: '+$call)} }
 $blocked='PlayerController::StopMotion|PlayerController::(Unmotionable|NonInteractive)(Register|Unregister)|UnityEngine.Cursor::set_|UnityEngine.Time::set_timeScale|QuickCreateSystem::(CreateItem|CreateMixedEtt)|GUILayout::|UnityEngine.GUI::Button|::RefreshStoreItems|::SpawnDroppedWand|PlayerMgr::WandPickUp|PlayerItemController::PotionPickup|FlySpellPickup|EntityManager::CreateEntity\(|Bag_PushToLeft|Bag_PushToRight|PlayerMgr::ChangeCoin|PlayerPrefs::|SaveMgr::|SteamAchievementMgr::|SteamUserStats::'
 $bad=$ops -match $blocked;if($bad.Count){throw ('Unexpected game mutation path: '+($bad -join '; '))}
 'Verified metadata: '+(($a.ConstructorArguments|ForEach-Object Value) -join ' / ')
 $view=$types|Where-Object FullName -EQ 'Magicraft.ChoiceShop.UnityUI.ShopWindow'
 if($ops -match 'RelicConfig::|BattleData::relicCfgs|::RelicRemove|::BackRelicToPool'){throw 'The shop must have no relic inventory or mutation bindings'}
 foreach($handler in 'OwnedItems','SaleOffer','Sell'){
  $m=$plugin.Methods|Where-Object Name -EQ $handler
  if(!($m.Body.Instructions.Operand.FullName -match 'Sales::Supports')){throw "Missing sale allowlist on $handler"}
 }
 foreach($handler in 'CreateLayout','Switch'){
  $m=$view.Methods|Where-Object Name -EQ $handler
  if(!($m.Body.Instructions.Operand.FullName -match 'Sales::CategoryAt')){throw "Missing allowlisted navigation on $handler"}
 }
 'Verified 0.5.1 shop has no relic bindings; inventory, quotes, orders and navigation use the allowlist.'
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

 $makeOrb=$entry.Methods|Where-Object Name -EQ 'Create'
 $makeOps=@($makeOrb.Body.Instructions|ForEach-Object {$_.Operand})
 if(!($makeOps -contains 'InteractiveObj') -or !($makeOps | Where-Object {"$_" -match 'UnityEngine.GameObject::set_tag'}) -or !($makeOps | Where-Object {"$_" -match 'WorldShopOrb::Solidify'})){throw 'Missing native interactive-tag and world-solid gate'}
 $solid=$entry.Methods|Where-Object Name -EQ 'Solidify'
 $solidOps=@($solid.Body.Instructions|ForEach-Object {"$($_.Operand)"})
 if(!($solidOps -match 'SetCollisionResponse') -or !($solidOps -match 'GetCollisionResponse') -or !($solidOps -match 'Filter_PlayerCollider') -or !($solidOps -match 'DTool::SetCollider')){throw 'Crystal must be solid in native player physics'}
 $worldArt=$entry.Methods|Where-Object Name -EQ 'BuildArt'
 if($worldArt.Body.Instructions|Where-Object {"$($_.Operand)" -match 'UI.Button|GraphicRaycaster|Keyboard::|Input::GetKey'}){throw 'Crystal must not be a UI button or global key'}
 $survey=$mod.Methods|Where-Object Name -EQ 'Survey'
 $surveyOps=@($survey.Body.Instructions|ForEach-Object {"$($_.Operand)"})
 if(!($surveyOps -match 'SpecialObj18') -or ($surveyOps -match 'PlayerMgr|PlayerPointIgnoreZ') -or !($ops -match 'LevelMgr::get_RoomCtrllers') -or !($ops -match 'Tool2D::PointOnNavMeshNearPlane')){throw 'Orb inventory must be driven by actual room anchors and walkable placement, not player approach'}
 $spawns=@(foreach($t in $types){foreach($m in $t.Methods){if($m.HasBody -and ($m.Body.Instructions|Where-Object {"$($_.Operand)" -match 'EntityManager::Instantiate\('})){$m}}})
 if($spawns.Count -ne 1 -or $spawns[0].DeclaringType.Name -ne 'NativeOverflow' -or $spawns[0].Name -ne 'Commit'){throw 'Only verified overflow may create one native item'}
 $drop=$spawns[0];$dropOps=@($drop.Body.Instructions|ForEach-Object {"$($_.Operand)"})
 foreach($edge in @('EntityManager::SetEnabled','Item::isStore','Item::belongRoomMapPos','WandConfigComponent::cfg','NativeOverflow::Remove','Action::Invoke')){if(!($dropOps -match [regex]::Escape($edge))){throw "Missing overflow verification: $edge"}}
 if(!($ops -match 'UIPlayerDataMgr::get_IsDraging') -or ($ops -match '::ClearDragData|::CancelDrag|::UISlot.+DragBegin|::UIWandEventDragBegin')){throw 'A valid purchase must never emulate or cancel other drag operations'}
 'Verified solid original-effect orb attached to room lifetime; native interact key only. Native ground item creation is confined to verified overflow.'

 foreach($pair in @(@($mod,'BuildCatalogue'),@(($types|Where-Object FullName -EQ 'Jasper.Magicraft.FreeShop.NativeCheckout'),'Current'))){
  $m=$pair[0].Methods|Where-Object Name -eq $pair[1]
  if(!($m.Body.Instructions|Where-Object {$_.Operand -is [Mono.Cecil.MethodReference] -and $_.Operand.FullName -match 'SpellSaleRules::Allows'})){throw "Missing native grade check on $($pair[1])"}
 }
 'Verified world-only entry, own native proximity route, and level policy at catalog and sale.'

 $theme=$mod.Methods|Where-Object Name -eq 'PrepareTheme'
 $themeOps=@($theme.Body.Instructions|ForEach-Object {if($_.Operand -is [Mono.Cecil.MemberReference]){$_.Operand.FullName}})
 foreach($art in @('UIPlayerDataMgr::pfb_UIWandDetail','UIWand::pfb_UISlotWand','UIWand::image_BG','UISlotWand::sprite_Normal_Unhover','UISlotWand::sprite_Normal_Hover','UISlotPotion::sprite_Unhover')){if(!($themeOps -match [regex]::Escape($art))){throw "Missing native UI reference $art"}}
 if($themeOps -match 'UnityEngine.Object::Instantiate|::SetActive\('){throw 'Native UI behavior must not be cloned'}
 $allWithBuy=@(foreach($t in $types){foreach($m in $t.Methods){if($m.HasBody -and ($m.Body.Instructions | Where-Object {$_.Operand -is [Mono.Cecil.MethodReference] -and $_.Operand.FullName -match 'CheckoutGuard::Buy\('})){$m}}})
 if($allWithBuy.Count -ne 1 -or $allWithBuy[0].DeclaringType -ne $view -or $allWithBuy[0].Name -ne 'Purchase'){throw 'Only the explicit purchase entry point may use the transaction guard'}
 foreach($previewRoute in @('HookHover','ShowTooltip','PositionTooltip','ScrollTooltip','CheckTooltip','HideTooltip','OnApplicationFocus')){
  $previewMethod=$view.Methods|Where-Object Name -EQ $previewRoute
  if(!$previewMethod -or !$previewMethod.HasBody){throw "Missing $previewRoute"}
  if(($previewMethod.Body.Instructions|ForEach-Object {if($_.Operand -is [Mono.Cecil.MemberReference]){$_.Operand.FullName}}) -match 'CheckoutGuard|SetSelectedGameObject|UnityEngine.GameObject::.ctor|AcquireMenuInput|ShopWindow::(Purchase|Pick|SelectRank|BeginOrder|CheckReceipt|ResetSelection|selected|quote|chosenFamily)\b'){throw "Preview cannot select, pause, spawn a window or buy: $previewRoute"}
 }
 $hover=$types|Where-Object FullName -EQ 'Magicraft.ChoiceShop.UnityUI.ShopHover'
 foreach($name in @('OnPointerEnter','OnPointerMove','OnPointerExit','OnDisable')){
  if(!$hover -or $hover.Methods.Name -notcontains $name){throw "Missing hover event $name"}
 }
 if($hover.Methods.Name -match 'OnPointerClick|OnPointerDown|OnPointerUp'){throw 'Preview must be independent of button presses'}
 $tip=($view.Methods|Where-Object Name -EQ 'BuildTooltip').Body.Instructions.Operand.FullName
 foreach($binding in @('CanvasGroup::set_blocksRaycasts','CanvasGroup::set_interactable','Graphic::set_raycastTarget')){
  if(!($tip -match $binding)){throw "Missing pointer passthrough $binding"}
 }
 if(!($ops -match 'UnityEngine.RectTransformUtility::ScreenPointToLocalPointInRectangle') -or !($ops -match 'UnityEngine.UI.AspectRatioFitter::set_aspectRatio')){throw 'Missing cursor placement or square native slot layout'}
 foreach($handler in @('Card','Pick')){
  if(!(($view.Methods|Where-Object Name -EQ $handler).Body.Instructions.Operand.FullName -match 'ShopWindow::HookHover')){throw "No hover on $handler"}
 }
 foreach($handler in @('ToggleTag','ClearTags')){
  if(!(($view.Methods|Where-Object Name -EQ $handler).Body.Instructions.Operand.FullName -match 'ShopWindow::Rebuild')){throw "Shelf must refresh immediately on $handler"}
 }
 if(($view.Methods|Where-Object Name -EQ 'BuildSidebar').Body.Instructions.Operand.FullName -match 'ShopWindow::Shade|ShopWindow::Purchase|CheckoutGuard'){throw 'Filters cannot create a modal or buy'}
 'Verified cursor hover, non-blocking preview, separate selection, tag updates and explicit purchase.'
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
 "Verified $($must.Count) game API bindings plus exact wand planner and hydration targets. No legacy shelf creation, code-driven cursor drag, refund, or direct save links."
 'Game assembly hash: '+$base
 'Verified installed DLL: '+$installed
 'Candidate v0.5.1 DLL SHA-256: '+(Get-FileHash -LiteralPath $dll -Algorithm SHA256).Hash
 'Game was not launched by this verification.'
}finally{$def.Dispose()}
