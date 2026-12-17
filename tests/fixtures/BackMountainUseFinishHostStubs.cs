using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using ItemStatsSystem;

// 旧后山夹具只执行果实分支；百兽志完成点和 IL 由 BestiaryItems 夹具单独执行。
namespace BossRush
{
    internal static class BestiaryCheckedUsage
    {
        internal static bool Handles(int typeId) { return false; }
        internal static bool FinishItemUse(Item item, object user, bool inBaseLevel) { throw new NotSupportedException(); }
    }

    internal static class BestiaryConsumableRuntime
    {
        internal const string LogPrefix = "[Bestiary][Consumable] ";
    }
}

namespace HarmonyLib
{
    public sealed class HarmonyTranspiler : Attribute { }

    internal static class AccessTools
    {
        internal static MethodInfo Method(Type type, string name, Type[] types = null) { throw new NotSupportedException(); }
    }

    internal sealed class CodeInstruction
    {
        internal OpCode opcode;
        internal object operand;
        internal readonly List<object> blocks = new List<object>();
        internal readonly List<Label> labels = new List<Label>();

        internal CodeInstruction(OpCode opcode, object operand = null) { throw new NotSupportedException(); }
        internal bool Calls(MethodInfo method) { throw new NotSupportedException(); }
    }
}
