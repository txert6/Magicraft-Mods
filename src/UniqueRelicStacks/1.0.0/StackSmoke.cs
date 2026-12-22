// Offline .NET Framework process. The UI and scene callbacks after ability calculation need Unity.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using HarmonyLib;
using MagicraftMods.UniqueRelicStacks;

class StackSmoke
{
    static int Main(string[] directories)
    {
        AppDomain.CurrentDomain.AssemblyResolve += (sender, e) => {
            var name = new AssemblyName(e.Name).Name + ".dll";
            foreach (var directory in directories)
            {
                string path = Path.Combine(directory,name);
                if (File.Exists(path)) return Assembly.LoadFrom(path);
            }
            return null;
        };
        try { Run(); return 0; }
        catch (Exception e) { Console.WriteLine(e); return 1; }
    }

    static T Empty<T>() { return (T)FormatterServices.GetUninitializedObject(typeof(T)); }
    static void Check(bool test, string label)
    {
        if (!test) throw new InvalidOperationException("Failed: " + label);
        Console.WriteLine("OK " + label);
    }

    // Only in this test process, stop after the game's own increment and stat calculation.
    static IEnumerable<CodeInstruction> HeadlessReceipt(IEnumerable<CodeInstruction> instructions)
    {
        foreach (var op in instructions)
        {
            yield return op;
            if ((op.operand as MethodInfo)?.Name == "CalculateAbility" &&
                ((MethodInfo)op.operand).DeclaringType == typeof(RelicConfig))
            {
                yield return new CodeInstruction(OpCodes.Ret);
                yield break;
            }
        }
        throw new Exception("Cannot locate the end of the stat calculation.");
    }

    static IEnumerable<CodeInstruction> HeadlessRestore(IEnumerable<CodeInstruction> instructions)
    {
        foreach (var op in instructions)
        {
            if ((op.operand as MethodInfo)?.Name == "RefreshCurseSuppression")
            {
                op.opcode = OpCodes.Pop;
                op.operand = null;
                yield return op;
                yield return new CodeInstruction(OpCodes.Ret);
                yield break;
            }
            yield return op;
        }
        throw new Exception("Could not isolate the relic restore loop.");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static void Run()
    {
        var mod = new Harmony("local.test.stackplugin");
        var helper = new Harmony("local.test.scene");
        AccessTools.Method(typeof(StackPatches), "Install").Invoke(null, new object[]{ mod });
        Check(mod.GetPatchedMethods().Count() == 4, "Installed all four Harmony hooks on Assembly-CSharp");
        helper.Patch(AccessTools.Method(typeof(PlayerItemController), "RelicAdd"),
            transpiler:new HarmonyMethod(AccessTools.Method(typeof(StackSmoke), "HeadlessReceipt")));
        var restore = AccessTools.Method(typeof(PlayerMgr), "RestoreArchivedState");
        helper.Patch(restore, transpiler:new HarmonyMethod(AccessTools.Method(typeof(StackSmoke), "HeadlessRestore")));
        var table = new Dictionary<int,RelicConfig>();
        var battle = Empty<BattleData>();
        battle.relicCfgs = new List<RelicConfig>();
        var world = Empty<WorldData>();
        AccessTools.Field(typeof(WorldData), "battleData11").SetValue(world, battle);
        AccessTools.Field(typeof(DataMgr), "<selectedWorldData>k__BackingField").SetValue(null, world);
        AccessTools.Field(typeof(PlayerMgr), "<Inst>k__BackingField").SetValue(null, Empty<PlayerMgr>());
        AccessTools.Field(typeof(RelicConfig), "_dic").SetValue(null, table);
        AccessTools.Field(typeof(RelicConfig), "_endlessRelicDic").SetValue(null, table);
        var controller = Empty<PlayerItemController>();
        AccessTools.Field(typeof(PlayerMgr),"ItemCtrller").SetValue(PlayerMgr.Inst,controller);
        AccessTools.Field(typeof(BattleData),"curseIDs").SetValue(battle,new List<int>());
        AccessTools.Field(typeof(BattleData),"curseLevels").SetValue(battle,new List<int>());
        var resolve = AccessTools.Method(typeof(BattleData),"ResolveReservedRelicDrop");
        Func<int,int,int> receive = (id, count) => ((ItemInfo)resolve.Invoke(battle,
            new object[]{ new ItemInfo {id=id,type=ItemType.Relic,relicCount=count} })).relicCount;
        foreach (int id in new[]{934,939,1})
        {
            int cap = id == 939 ? 1 : 2;
            var item = Empty<RelicConfig>();
            item.id = id;
            item.maxCount = cap;
            item.dropType = id == 1 ? ItemDropType.Common : ItemDropType.Special;
            item.abilityType = (RelicAbilityType)id;
            item.level = 1;
            if (id == 934) { item.float1.value=2; item.float1.valueUpgrade=1; }
            table.Add(id, item);
            var owned = (RelicConfig)AccessTools.Method(typeof(object),"MemberwiseClone").Invoke(item,null);
            owned.level = cap;
            battle.relicCfgs.Add(owned);
            Check(battle.GetRemainingRelicLevels(id,true) == 0, id+" native drop pool remains capped");
            if (id == 1)
            {
                Check(receive(id,1)==0 && PlayerItemController.GetRelicFlyPreProcess(id,false)==null, "ordinary pickup blocked");
                controller.RelicAdd(id,false,false,false);
                Check(owned.level==cap, "ordinary receipt blocked");
                continue;
            }
            Check(receive(id,3)==3 && receive(id,0)==0, id+" preserves quantity");
            for (int k=cap+1;k<=64;k++)
            {
                if (receive(id,1)!=1 || PlayerItemController.GetRelicFlyPreProcess(id,false)!=id)
                    throw new Exception("Rejected " + id + " at " + k);
                controller.RelicAdd(id,false,false,false);
                if (owned.level!=k) throw new Exception("Level " + owned.level + " expected " + k);
                if (id==934 && owned.float1.result!=k+1) throw new Exception("Reaper ability error");
            }
            Check(item.maxCount==cap && owned.level==64 && battle.GetRemainingRelicLevels(id,false)==0,
                  id+" to level 64, original stock unchanged");
            owned.level=int.MaxValue-1;
            Check(receive(id,3)==1,"only one int slot remains");
            owned.level=int.MaxValue;
            controller.RelicAdd(id,false,false,false);
            Check(receive(id,1)==0 && owned.level==int.MaxValue,"overflow guard");
            owned.level=64;
        }
        Check(receive(1234567,1)==0,"unknown id");
        battle.relicCfgs.Find(x=>x.id==1).level=9;
        restore.Invoke(PlayerMgr.Inst,new object[]{false,null});
        Check(battle.relicCfgs.Find(x=>x.id==934).level==64 &&
            battle.relicCfgs.Find(x=>x.id==934).float1.result==65 &&
            battle.relicCfgs.Find(x=>x.id==939).level==64 && battle.relicCfgs.Find(x=>x.id==1).level==2,
            "restore loop retains special levels and stats and limits ordinary relics");
        mod.UnpatchSelf();
        Check(receive(934,1)==0 && !mod.GetPatchedMethods().Any(),"unpatched, vanilla cap restored");
        helper.UnpatchSelf();
    }
}
