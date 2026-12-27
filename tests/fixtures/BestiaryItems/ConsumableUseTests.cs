using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using BossRush;
using HarmonyLib;
using ItemStatsSystem;

internal static partial class Program
{
    private static void ConsumableUseTests()
    {
        var action = new CA_UseItem { characterController = new CharacterMainControl() };
        CharacterMainControl.Main = action.characterController;
        LevelManager.Instance = new LevelManager();
        var module = new BestiaryRuntimeModule();
        BestiaryRuntimeModule.Current = module;

        var lure = new Item { TypeID = BestiaryItemIds.Lure, Count = 1 };
        BestiaryConsumableUsage.Attach(lure);
        BuildItemUseFinish(false);
        Check(!BackMountainFruitUseFinishPatch.Prefix(action, lure), "官方完成点匹配失败时禁止扣耗材");
        var finish = BuildItemUseFinish(true);
        Check(BackMountainFruitUseFinishPatch.Prefix(action, lure), "官方完成点已接线");

        // 在读条入口均可用，之后目标离开、稀客刷出、或自动兽潮抢先启动。
        var tape = new Item { TypeID = BestiaryItemIds.SealingTape, Count = 1 };
        BestiarySealingTapeUsage.Attach(tape);
        module.Raid.TapeAllowed = true;
        Check(tape.GetComponent<BestiarySealingTapeUsage>().CanBeUsed(tape, action.characterController), "胶带允许读条");
        module.Raid.TapeAllowed = false;
        finish(tape, action.characterController, false);
        Eq(1, tape.Count, "拟态读条期间走远，保留最后一卷胶带");
        Eq(0, module.Raid.TapeApplications, "目标离开后不假用胶带");

        module.Consumables.VerdictValue = BestiaryUseVerdict.Use;
        Check(lure.GetComponent<BestiaryConsumableUsage>().CanBeUsed(lure, action.characterController), "诱饵允许读条");
        module.Consumables.VerdictValue = BestiaryUseVerdict.RareAlreadyOut;
        finish(lure, action.characterController, false);
        Eq(1, lure.Count, "稀客读条期间刷出，保留最后一件诱饵");
        Eq(0, module.Consumables.Applications, "稀客已经刷出时不投诱饵");

        var horn = new Item { TypeID = BestiaryItemIds.BeastTideHorn, Count = 1 };
        BestiaryBeastTideHornUsage.Attach(horn);
        module.Raid.CanStartHorde = true;
        Check(horn.GetComponent<BestiaryBeastTideHornUsage>().CanBeUsed(horn, action.characterController), "号角允许读条");
        module.Raid.CanStartHorde = false;
        finish(horn, action.characterController, false);
        Eq(1, horn.Count, "兽潮读条期间开始，保留最后一个号角");
        Eq(0, module.Raid.HornApplications, "兽潮已经开始时不重复开");

        // 联机客机：说明里写明只有房主能用；单机不多这一句。
        string note = BestiaryCheckedUsage.HostOnlyNote();
        Check(!horn.GetComponent<BestiaryBeastTideHornUsage>().DisplaySettings.description.Contains(note), "单机号角说明不提联机");
        BossRushCoop.IsClient = true;
        Check(horn.GetComponent<BestiaryBeastTideHornUsage>().DisplaySettings.description.EndsWith("\n" + note), "客机号角说明写明只有房主能用");
        BossRushCoop.IsClient = false;
        Check(BestiaryConsumableUsage.Describe(BestiaryConsumable.Neutralizer, BestiaryUseVerdict.HostOnly).EndsWith("\n" + note), "客机消耗品说明写明只有房主能用");

        module.Raid.TapeAllowed = module.Raid.CanStartHorde = true;
        module.Consumables.VerdictValue = BestiaryUseVerdict.Use;
        foreach (Item item in new[] { tape, lure, horn })
        {
            finish(item, action.characterController, false);
            Eq(1, item.Count, "可用但效果返回失败，仍保留耗材 " + item.TypeID);
        }
        module.Raid.TapeResult = module.Raid.HornResult = module.Consumables.UseResult = true;
        foreach (Item item in new[] { tape, lure, horn })
        {
            finish(item, action.characterController, false);
            Eq(0, item.Count, "成功后官方恰好扣一件 " + item.TypeID);
            Eq(1, item.Debits, "成功是唯一经过扣件指令的分支 " + item.TypeID);
        }

        // 所有 PC1 消耗品共用同一回执，包括需要先落巢穴信物事实的类型。
        for (int kind = (int)BestiaryConsumable.SeedBait; kind <= (int)BestiaryConsumable.InsulatingPatch; kind++)
        {
            int typeId = BestiaryConsumableRules.TypeIdOf((BestiaryConsumable)kind);
            int maxStack = BestiaryItemCatalog.MaxStackOf(typeId);
            var item = new Item { TypeID = typeId, Count = maxStack };
            BestiaryConsumableUsage.Attach(item);
            module.Consumables.VerdictValue = BestiaryUseVerdict.Use;
            module.Consumables.UseResult = false;
            finish(item, action.characterController, false);
            Eq(maxStack, item.Count, "满叠耗材执行失败，原数保留 " + typeId);
        }

        module.Consumables.UseResult = true;
        var bait = new Item { TypeID = BestiaryItemIds.Lure, Count = 2 };
        BestiaryConsumableUsage.Attach(bait);
        bait.BeforeUse = () => module.Consumables.VerdictValue = BestiaryUseVerdict.RareAlreadyOut;
        finish(bait, action.characterController, false);
        Eq(2, bait.Count, "调用官方 Item.Use 的前置回调使条件失效，仍保留物品");
        module.Consumables.VerdictValue = BestiaryUseVerdict.Use;
        bait.BeforeUse = null;
        bait.AfterUse = () => { throw new InvalidOperationException("official callback"); };
        finish(bait, action.characterController, false);
        Eq(1, bait.Count, "效果已成功，官方后置回调出错仍扣一件");

        var food = new Item { TypeID = BestiaryItemIds.RawMeat, Count = 1 };
        finish(food, action.characterController, false);
        Eq(1, food.Used, "普通物品沿用官方使用路线");
        Eq(0, food.Count, "普通食物沿用官方扣件");
    }

    private static Action<Item, object, bool> BuildItemUseFinish(bool matchOfficialCall)
    {
        var method = new DynamicMethod("ConsumeAfterItemUse", typeof(void),
            new[] { typeof(Item), typeof(object), typeof(bool) }, typeof(Program), true);
        ILGenerator il = method.GetILGenerator();
        var source = new List<CodeInstruction>();
        if (matchOfficialCall)
        {
            source.Add(new CodeInstruction(OpCodes.Ldarg_0));
            source.Add(new CodeInstruction(OpCodes.Ldarg_1));
            source.Add(new CodeInstruction(OpCodes.Ldarg_2));
            source.Add(new CodeInstruction(OpCodes.Callvirt, typeof(Item).GetMethod(nameof(Item.Use))));
        }
        source.Add(new CodeInstruction(OpCodes.Ldarg_0));
        source.Add(new CodeInstruction(OpCodes.Callvirt, typeof(Item).GetMethod(nameof(Item.Debit))));
        source.Add(new CodeInstruction(OpCodes.Ret));

        foreach (CodeInstruction instruction in BackMountainFruitUseFinishPatch.Transpiler(source, il))
        {
            foreach (Label label in instruction.labels) il.MarkLabel(label);
            if (instruction.operand is MethodInfo) il.Emit(instruction.opcode, (MethodInfo)instruction.operand);
            else if (instruction.operand is Label) il.Emit(instruction.opcode, (Label)instruction.operand);
            else il.Emit(instruction.opcode);
        }
        return (Action<Item, object, bool>)method.CreateDelegate(typeof(Action<Item, object, bool>));
    }
}
