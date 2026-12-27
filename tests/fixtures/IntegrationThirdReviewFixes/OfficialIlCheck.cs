using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using BossRush;
using HarmonyLib;

namespace BossRush
{
    internal static class EclipseBloomAbilityController
    {
        internal static void ModifyCoopCoreDamage(Health health, ref DamageInfo info) { }
    }

    // 此进程只验证官方 DLL 的 IL 安装；盾片行为由 ResidualSunShield 专用夹具执行。
    internal static class ResidualSunShieldRuntime
    {
        internal static int Calls;
        internal static void ModifyFinalDamage(Health health, ref DamageInfo info) { Calls++; }
    }

    // 止语钟罩同一入口，IL 探针只需它可编译。
    internal static class SilenceBellRuntime
    {
        internal static void ModifyFinalDamage(Health health, ref DamageInfo info) { }
    }

    // 百兽志减伤的联机补算随生产文件一起编译，IL 探针只需它可编译。
    internal static class ReceiverDamageScaling { internal static bool IsArmed { get { return false; } } }
    internal sealed class BestiaryMember : UnityEngine.MonoBehaviour
    {
        internal static bool TeammateDirectHit(DamageInfo info) { return false; }
        internal float CoopGuardScale(DamageInfo info) { return 1f; }
    }

    // 减伤算法由 BestiaryRules 跑，这里只核它插得进正式游戏的 Hurt。
    internal static class BossKillPace
    {
        internal static float Shape(Health health, ref DamageInfo info, float damage, out bool paced) { paced = false; return damage; }
    }

    // IL 接线探针不创建宠物，身份查询保持未上膛；防御行为由 ZombieBossCases 实跑。
    internal static class PetNestCompanionAgent
    {
        internal static bool IsCompanionHealth(Health health) { return false; }
    }
    // No gameplay objects are created: this process only validates the installed method's IL.
    public sealed class ModBehaviour
    {
        public static ModBehaviour Instance { get { return null; } }
        public void ApplyZombieModeEnemyDefense(Health health, ref DamageInfo info, ZombieModeEnemyRuntimeMarker marker) { }
        public bool IsZombieModeActive { get { return false; } }
        public int ZombieModeCurrentRunId { get { return 0; } }
        public bool TryGetZombieModeKnownEnemyMarker(CharacterMainControl target, out ZombieModeEnemyRuntimeMarker marker) { marker = null; return false; }
        public float AbsorbZombieModeBossFinalDamage(CharacterMainControl target, ZombieModeEnemyRuntimeMarker marker, float damage) { return 0; }
        public float ApplyZombieModeShielderAuraFinalDamageReduction(CharacterMainControl target, float damage) { return 0; }
        public bool HasSetBonusElementHealing { get { return false; } }
        public static void CriticalLog(string key, string message) { Console.WriteLine(key + ": " + message); }
        public static void DevLog(string message) { }
    }
}
namespace BossRush
{
    public sealed class ZombieModeEnemyRuntimeMarker
    {
        public int RunId;
        public bool IsBoss, DeathSettled, RemovedFromRuntime;
        public ZombieModeBossShieldRuntime AllyShield;
    }
    public sealed class ZombieModeBossShieldRuntime
    {
        public bool IsShieldActive() { return false; }
        public float AbsorbDamage(float damage) { return 0; }
    }
    public static class ZombieModeBossVisuals
    {
        public static void RestoreOfficialPreset(ZombieModeEnemyRuntimeMarker marker) { }
    }
}
internal static class OfficialIlCheck
{
    private static int Main(string[] args)
    {
        string managed = args[0];
        AppDomain.CurrentDomain.AssemblyResolve += (sender, request) =>
        {
            string path = Path.Combine(managed, new AssemblyName(request.Name).Name + ".dll");
            return File.Exists(path) ? Assembly.LoadFrom(path) : null;
        };
        try { return Check(); }
        catch (Exception e) { Console.Error.WriteLine(e); return 1; }
    }
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int Check()
    {
        MethodInfo hurt = typeof(Health).GetMethod("Hurt");
        ILGenerator generator;
        var instructions = PatchProcessor.GetOriginalInstructions(hurt, out generator);
        File.WriteAllLines("installed-game-hurt-il.txt", instructions.Select((c, i) => i + ": " + c));
        int factor, sum; string failure;
        if (!SetBonusDamageObservation.TryFindObservationPoint(instructions, out factor, out sum, out failure))
            throw new Exception("Installed official Health.Hurt did not match: " + failure);
        MethodInfo transpiler = typeof(SetBonusDamageObservation).GetMethod("Transpiler", BindingFlags.Static | BindingFlags.NonPublic);
        var transformed = ((System.Collections.Generic.IEnumerable<CodeInstruction>)transpiler.Invoke(null,
            new object[] { instructions })).ToList();
        if (!SetBonusDamageObservation.IsSupported || transformed.Count != instructions.Count + 5)
            throw new Exception("Official IL was not transformed exactly once");
        var defended = ZombieModeDamageRuntime.InjectBeforeHealthLoss(transformed).ToList();
        if (defended.Count != transformed.Count + 3)
            throw new Exception("Zombie defense must inject exactly once into installed official IL");
        var defenseFirst = ZombieModeDamageRuntime.InjectBeforeHealthLoss(instructions).ToList();
        int otherFactor, otherSum; string otherFailure;
        if (!SetBonusDamageObservation.TryFindObservationPoint(defenseFirst, out otherFactor, out otherSum, out otherFailure))
            throw new Exception("Zombie defense must coexist in either transpiler order: " + otherFailure);
        var paced = BossKillPacePatch.Inject(instructions, generator).ToList();
        if (paced.Count != instructions.Count + 8 || BossKillPacePatch.Inject(defended, generator).Count() != defended.Count + 8
            || !SetBonusDamageObservation.TryFindObservationPoint(paced, out otherFactor, out otherSum, out otherFailure)
            || ZombieModeDamageRuntime.InjectBeforeHealthLoss(paced).Count() != paced.Count + 3)
            throw new Exception("Boss kill pace must inject once into installed IL and coexist in either order: " + otherFailure);
        Console.WriteLine("PASS: installed official Health.Hurt boss kill pace before damage numbers");
        Console.WriteLine("PASS: installed official Health.Hurt zombie defense before health loss, both transpiler orders");
        File.WriteAllLines("installed-game-hurt-observed-il.txt", transformed.Select((c, i) => i + ": " + c));
        // 大额账户押注的宿主边界：Pay(Cost) 无视 cashAvailable，把现金加入首次预检。
        MethodInfo payCost = typeof(Duckov.Economy.EconomyManager).GetMethod("Pay",
            new[] { typeof(Duckov.Economy.Cost), typeof(bool), typeof(bool) });
        MethodInfo isEnough = typeof(Duckov.Economy.EconomyManager).GetMethod("IsEnough",
            new[] { typeof(Duckov.Economy.Cost), typeof(bool), typeof(bool) });
        var payIl = PatchProcessor.GetOriginalInstructions(payCost, (ILGenerator)null);
        var enoughIl = PatchProcessor.GetOriginalInstructions(isEnough, (ILGenerator)null);
        int enoughCall = payIl.FindIndex(c => Equals(c.operand, isEnough));
        if (enoughCall < 3 || payIl[enoughCall - 1].opcode != OpCodes.Ldc_I4_1
            || payIl[enoughCall - 2].opcode != OpCodes.Ldarg_1 || payIl[enoughCall - 3].opcode != OpCodes.Ldarg_0)
            throw new Exception("Installed Pay(Cost) precheck no longer passes cashAvailable=true");
        int firstAdd = enoughIl.FindIndex(c => c.opcode == OpCodes.Add);
        if (firstAdd < 0 || enoughIl.Any(c => c.opcode == OpCodes.Add_Ovf || c.opcode == OpCodes.Add_Ovf_Un)
            || !enoughIl.Take(firstAdd).Any(c => c.operand is MethodInfo && ((MethodInfo)c.operand).Name == "get_Cash")
            || !enoughIl.Take(firstAdd).Any(c => c.operand is MethodInfo && ((MethodInfo)c.operand).Name == "get_Money"))
            throw new Exception("Installed IsEnough account+cash overflow contract changed");
        File.WriteAllLines("installed-game-economy-il.txt", payIl.Select((c, i) => "Pay " + i + ": " + c)
            .Concat(enoughIl.Select((c, i) => "IsEnough " + i + ": " + c)));
        Console.WriteLine("PASS: installed Pay(Cost) hardcodes cash=true; IsEnough adds Money+Cash unchecked");
        Console.WriteLine("PASS: installed " + typeof(Health).Assembly.GetName().Name
            + " Health.Hurt original IL matched (factor=" + factor + ", sum=" + sum
            + ") and production transpiler inserted exactly one observer; metadata/IL only, no game objects instantiated.");
        return 0;
    }
}

namespace BossRush
{
    // 仅为离线 IL 合同提供单机玩家判定，不初始化真实游戏对象或联机服务。
    internal static class BossRushCoop
    {
        internal static bool IsPlayer(CharacterMainControl character) { return character != null && character.IsMainCharacter; }
    }
}
