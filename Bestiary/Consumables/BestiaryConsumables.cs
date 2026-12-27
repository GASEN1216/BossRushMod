// ============================================================================
// BestiaryConsumables.cs - 百兽志 12 种消耗品用掉以后的效果（PC1，名册 2.2；判据在 BestiaryConsumableRules.cs）
// ============================================================================
// owner：BestiaryRuntimeModule（唯一 owner，§4.15）。本类不是 MonoBehaviour、没有静态状态；模块每帧调 Frame、出击关闭调 Close、
//   销毁调 Close。所有效果只存这一趟的内存，不写存档（巢穴信物例外：它本来就是存档里的「待生效」，经 BestiaryLedger 写）。
//   出图、换关卡、主角倒下、模组卸载都整份撤掉：摘掉挂的修饰、撤掉放下的东西、清计时。
// 入口：BestiaryConsumableUsage（官方 UsageBehavior）判能用后调 Use；别的包的一行接点都经静态门面 BestiaryWards（没有状态，只转到这里）。
//
// 各件怎么生效（写入点都复用现成的，不加 Harmony、不订事件）：
//   潮苔膏  解除：习性层摘掉主角身上的糊泥与吸附（BestiaryEcologyWards.WardClear）。免疫：糊泥 ApplyMud、吸附开始处各一行问 BestiaryWards.Immune。
//           P11 合并进来的「吸附遮视野」开始处也要问同一个口子（交付说明第 7 节）。
//   中和剂  解除：摘官方中毒 buff（全部层）。免疫：主角 ElementFactor_Poison 乘 0（PercentageMultiply −1，官方毒伤与百兽志酸液 / 毒雾一并
//           为 0）；百兽志招式挂毒的两处（Hurt、AddBuff）一行问 BestiaryWards.BlocksBuff；每秒再扫一次官方中毒 buff（毒雾地带的官方来源）。
//   暖炉贴  解除：习性层摘掉主角身上的百兽志减速、摘官方寒冷 / 极寒 buff。免疫：ApplySlow 开头一行问 Immune；寒气 = 官方 ColdProtection
//           加 10（Add；官方寒冷等级夹在 −10..10，CharacterMainControl.UpdateCold 见保护够了自己摘寒冷）。
//   绝缘贴  主角 ElementFactor_Electricity 乘 0.5（雨天出击里再加 −0.2，让官方雨天 +0.2 之后也正好减半，BestiaryConsumableRules.InsulationModifiers）；
//           官方所有电伤（枪、雷、buff 跳伤、百兽志招式）都走 Health.Hurt 的元素系数，不另加受击前缀。每秒看一次天气变了没有。
//   浮石粉  轻身（2026-12-09）：主角负重上限 +20%（官方 MaxWeight，PercentageAdd），到离开这张图为止（Close 撤），同一趟再用不叠；
//           另有 10 秒慢落：每帧主角在空中、下落快过 2.5 米 / 秒就压到 2.5（官方 Movement.SetYVelocity）。
//           （官方与本模组都没有坠落伤害，原来写的「不受坠落伤害」等于没写，所以换成轻身。）
//   引雷桩  30 秒；百兽志落雷（落招 + 落在目标脚下 + 电）选落点那一处（CastStrike 的逐道落点）问 BestiaryWards.BoltPoint：
//           8 米内的改落到桩上；岚潮词条招雷也走 CastStrike。官方天气落雷不碰。落下那一刻中档打击感（6.14 consumable_effect）。
//   道钉夹  放在脚下，最多 3 个；每 0.1 秒看夹子上有没有敌对角色（本趟百兽志成员 + 官方角色清点），第一只踩上的移速乘 0（3 秒），
//           夹子收掉，中档打击感。Boss（BestiaryWeaponTraits.IsBoss）不触发，夹子留着。
//   蜂蜡烛 / 驱兽烟  60 秒；习性层每秒处理成员时问 RepelSource：夜行 / 幽灵家族在蜡烛 12 米内、野兽家族在主角 12 米内，就背着蜡烛 /
//           主角跑一段（BestiaryFleeCause.Ward，复用习性层的逃跑：压感知、清目标、发寻路，官方 AI 每 0.15 秒重寻路也压得住）。
//   草籽饵  60 秒；小动物运行时（P9）30 米内的围着饵站（BestiaryCritterRuntime.Gather）。玩家走近照样惊跑。
//   诱饵    BestiaryRaid.ApplyLure（同一个随机数改按 70% 判）。巢穴信物 BestiaryLedger.SetLairTokenPending(true)。
// 每帧成本：什么都没生效时一次布尔判断；有生效的时候浮石粉每帧一次速度比较，其余 10 Hz / 1 Hz。
// ============================================================================

using System;
using System.Collections.Generic;
using Duckov.Utilities;
using ItemStatsSystem.Stats;
using UnityEngine;

namespace BossRush
{
    /// <summary>别的包一行接点用的静态门面：没有状态，全部转给模块的 BestiaryConsumableRuntime。</summary>
    internal static class BestiaryWards
    {
        /// <summary>who 现在免疫 ward（只有主角会有）。</summary>
        internal static bool Immune(CharacterMainControl who, BestiaryWard ward)
        {
            BestiaryRuntimeModule module = BestiaryRuntimeModule.Current;
            return module != null && who != null && module.Consumables.Immune(who, ward, Time.time);
        }

        /// <summary>百兽志招式要往 who 身上挂的 buff 被挡掉（中和剂挡毒）。</summary>
        internal static bool BlocksBuff(CharacterMainControl who, BestiaryAbilityBuff buff)
        {
            return buff == BestiaryAbilityBuff.Poison && Immune(who, BestiaryWard.Poison);
        }

        /// <summary>落雷这一道的落点：引雷桩 8 米内的改落到桩上。warn 是这一道还要多久落下（秒）。</summary>
        internal static Vector3 BoltPoint(BestiaryAbility a, Vector3 point, float warn)
        {
            BestiaryRuntimeModule module = BestiaryRuntimeModule.Current;
            return module != null ? module.Consumables.BoltPoint(a, point, Time.time, warn) : point;
        }
    }

    internal sealed class BestiaryConsumableRuntime
    {
        internal const string LogPrefix = "[Bestiary][Consumable] ";
        private const string ModifierContext = "Bestiary consumable";
        private const string StatPoison = "ElementFactor_Poison", StatElectric = "ElementFactor_Electricity", StatCold = "ColdProtection",
            StatWalk = "WalkSpeed", StatRun = "RunSpeed", StatMaxWeight = "MaxWeight";
        /// <summary>暖炉贴的寒冷保护：官方寒冷等级夹在 −10..10（TimeOfDayController.coldLevel），加 10 就压过最冷的天。</summary>
        private const float ColdShield = 10f;
        private const float ScanSeconds = 0.1f, SweepSeconds = 1f;
        private const int MaxRooted = 8, MaxBolts = 8;

        private sealed class Trap
        {
            internal Vector3 At;
            internal BestiaryFxField Fx;
            internal BestiaryDeployableProp Prop;
        }

        private sealed class Rooted
        {
            internal CharacterMainControl Who;
            internal float Until;
            internal readonly List<BossRushStatModifierRecord> Records = new List<BossRushStatModifierRecord>(2);
        }

        /// <summary>按 BestiaryConsumable 下标的截止时刻（0 = 没在生效）。</summary>
        private readonly float[] until = new float[(int)BestiaryConsumable.InsulatingPatch + 1];
        private readonly List<BossRushStatModifierRecord> poisonRecords = new List<BossRushStatModifierRecord>(1);
        private readonly List<BossRushStatModifierRecord> electricRecords = new List<BossRushStatModifierRecord>(2);
        private readonly List<BossRushStatModifierRecord> coldRecords = new List<BossRushStatModifierRecord>(1);
        /// <summary>浮石粉的轻身：负重上限修饰，到离图（Close）才撤。</summary>
        private readonly List<BossRushStatModifierRecord> weightRecords = new List<BossRushStatModifierRecord>(1);
        private readonly Trap[] traps = new Trap[BestiaryConsumableRules.TrapMax];
        private readonly List<StormArmsTarget> strays = new List<StormArmsTarget>();
        private readonly Rooted[] rooted = new Rooted[MaxRooted];
        private readonly float[] bolts = new float[MaxBolts];
        private BestiaryRaid raid;
        private CharacterMainControl owner;
        private Vector3 candleAt, stakeAt, baitAt;
        private BestiaryFxField candleFx, stakeFx, baitFx, smokeFx;
        private BestiaryDeployableProp candleProp;
        private bool busy, insulatedRain;
        private int trapsArmed, rootedCount, boltCount;
        private float nextScan, nextSweep;

        /// <summary>F3 读数：用掉几件、夹住几只、桩接了几道雷、蜡烛 / 烟赶了几次、扫掉几次官方中毒。</summary>
        internal int Uses, TrapsSprung, BoltsCaught, BoltsLanded, Repels, PoisonSwept;
        internal CharacterMainControl LastTrapped;

        internal BestiaryConsumableRuntime()
        {
            for (int i = 0; i < rooted.Length; i++) rooted[i] = new Rooted();
        }

        #region 判据读数

        /// <summary>CanBeUsed / 说明行用：按当前状态填判据要的读数。</summary>
        internal BestiaryUseVerdict Verdict(BestiaryConsumable kind, CharacterMainControl user, float now)
        {
            CharacterMainControl main = CharacterMainControl.Main;
            var s = new BestiaryUseState { IsMain = main != null && user == main };
            if (kind == BestiaryConsumable.LairToken)
            {
                BestiarySaveData d = BestiaryLedger.Data;
                s.LedgerWritable = d != null && !BestiaryLedger.HasWriteBarrier && !BestiaryLedger.IsStoreFaulted;
                s.TokenPending = d != null && d.LairTokenPending;
                return BestiaryConsumableRules.Judge(kind, s);
            }
            BestiaryRuntimeModule module = BestiaryRuntimeModule.Current;
            BestiaryRaid current = module != null ? module.Raid : null;
            // 联机客机没有自己的出击状态（怪与事件都归房主）：人在出击里就说清楚是联机的缘故，不说「只能在出击里用」。
            if (current == null && module != null && BossRushCoop.IsClient && s.IsMain && kind != BestiaryConsumable.None && InRaidNow(module))
                return BestiaryUseVerdict.HostOnly;
            s.InRaid = current != null;
            if (current != null)
            {
                bool mine = ReferenceEquals(current, raid);
                switch (kind)
                {
                    case BestiaryConsumable.Lure:
                        s.Active = current.LureUsed;
                        s.RareOut = current.RareOut;
                        s.RareFamilies = current.RareFamilies;
                        break;
                    case BestiaryConsumable.SpikeTrap:
                        s.TrapsArmed = mine ? trapsArmed : 0;
                        break;
                    default:
                        s.Active = mine && BestiaryConsumableRules.Active(until[(int)kind], now);
                        break;
                }
            }
            return BestiaryConsumableRules.Judge(kind, s);
        }

        /// <summary>按出击判据看人在不在出击里（客机没有 Raid，只能这样问）。</summary>
        private static bool InRaidNow(BestiaryRuntimeModule module)
        {
            CharacterMainControl player;
            UnityEngine.SceneManagement.Scene scene;
            string modScene;
            return module.RaidNow(out player, out scene, out modScene);
        }

        /// <summary>主角这一刻免疫 ward：绑定的主角、这件还在计时。</summary>
        internal bool Immune(CharacterMainControl who, BestiaryWard ward, float now)
        {
            if (!busy || !ReferenceEquals(who, owner)) return false;
            if ((ward & (BestiaryWard.Mud | BestiaryWard.Latch)) != 0 && BestiaryConsumableRules.Active(until[(int)BestiaryConsumable.TideMossSalve], now)) return true;
            if ((ward & BestiaryWard.Poison) != 0 && BestiaryConsumableRules.Active(until[(int)BestiaryConsumable.Neutralizer], now)) return true;
            return (ward & (BestiaryWard.Slow | BestiaryWard.Cold)) != 0 && BestiaryConsumableRules.Active(until[(int)BestiaryConsumable.HeatPatch], now);
        }

        /// <summary>蜡烛或烟有一样在生效（习性层每秒先问这一句，都没有时一次判断就返回）。</summary>
        internal bool Repelling(float now)
        {
            return busy && (BestiaryConsumableRules.Active(until[(int)BestiaryConsumable.BeeswaxCandle], now)
                            || BestiaryConsumableRules.Active(until[(int)BestiaryConsumable.RepellentSmoke], now));
        }

        /// <summary>
        /// 这个家族在 pos 该不该被赶开、背着哪儿跑：蜡烛（夜行、幽灵，蜡烛 12 米内）优先，其次烟（野兽，主角 12 米内）。
        /// 烟的来处是主角本人（threat）；蜡烛没有威胁角色（threat 为 null），背着地上那一点（from）跑。
        /// </summary>
        internal bool RepelSource(BestiaryFamily family, Vector3 pos, float now, out Vector3 from, out CharacterMainControl threat)
        {
            from = pos;
            threat = null;
            if (BestiaryConsumableRules.Active(until[(int)BestiaryConsumable.BeeswaxCandle], now) && BestiaryConsumableRules.CandleRepels(family)
                && BestiaryConsumableRules.InsideRepel(pos.x - candleAt.x, pos.z - candleAt.z, BestiaryConsumableRules.CandleRadius))
            {
                from = candleAt;
                Repels++;
                return true;
            }
            if (owner != null && BestiaryConsumableRules.Active(until[(int)BestiaryConsumable.RepellentSmoke], now) && BestiaryConsumableRules.SmokeRepels(family))
            {
                Vector3 o = owner.transform.position;
                if (BestiaryConsumableRules.InsideRepel(pos.x - o.x, pos.z - o.z, BestiaryConsumableRules.SmokeRadius))
                {
                    from = o;
                    threat = owner;
                    Repels++;
                    return true;
                }
            }
            return false;
        }

        /// <summary>落雷落点（BestiaryWards.BoltPoint）：桩在、是落雷、落点在 8 米内就改落到桩上，并记下落下的时刻（到点放打击感）。</summary>
        internal Vector3 BoltPoint(BestiaryAbility a, Vector3 point, float now, float warn)
        {
            if (!busy || !BestiaryConsumableRules.Active(until[(int)BestiaryConsumable.LightningStake], now) || !BestiaryConsumableRules.IsBolt(a)
                || !BestiaryConsumableRules.StakeCatches(stakeAt.x, stakeAt.z, point.x, point.z))
                return point;
            if (boltCount < bolts.Length) bolts[boltCount++] = now + Mathf.Max(0.05f, warn);
            BoltsCaught++;
            if (stakeFx != null) stakeFx.Pulse();
            return stakeAt;
        }

        #endregion

        #region 用掉

        /// <summary>CanBeUsed 判过能用之后调：生效、给一个回应。返回 false 表示没生效（只在极少的异常里）。</summary>
        internal bool Use(BestiaryConsumable kind, CharacterMainControl main)
        {
            float now = Time.time;
            if (main == null) return false;
            if (kind == BestiaryConsumable.LairToken)
            {
                if (!BestiaryLedger.SetLairTokenPending(true)) return false;
                Uses++;
                BestiaryHitFeel.PlayUi();
                Notify(kind, true);
                return true;
            }
            BestiaryRuntimeModule module = BestiaryRuntimeModule.Current;
            BestiaryRaid current = module != null ? module.Raid : null;
            if (current == null) return false;
            if (!ReferenceEquals(current, raid) || !ReferenceEquals(main, owner)) Close();
            raid = current;
            owner = main;
            Vector3 at = main.transform.position;
            float seconds = BestiaryConsumableRules.SecondsOf(kind);
            if (seconds > 0f) until[(int)kind] = now + seconds;
            BestiaryEcology ecology = current.Ecology;
            switch (kind)
            {
                case BestiaryConsumable.Lure:
                    current.ApplyLure();
                    BestiaryAbilityFx.Puff(at, BestiaryFxStyle.Gold);
                    break;
                case BestiaryConsumable.TideMossSalve:
                    if (ecology != null) ecology.WardClear(main, BestiaryWard.Mud | BestiaryWard.Latch);
                    BestiaryAbilityFx.Splash(at, BestiaryFxStyle.Water);
                    break;
                case BestiaryConsumable.Neutralizer:
                    RemoveBuff(main, GameplayDataSettings.Buffs.Poison);
                    RuntimeStatModifierTracker.RemoveAll(poisonRecords, ModifierContext);
                    RuntimeStatModifierTracker.TryAdd(main, StatPoison, -1f, this, poisonRecords, ModifierContext, ModifierType.PercentageMultiply);
                    BestiaryAbilityFx.HitPuff(at + Vector3.up, BestiaryFxStyle.Acid);
                    break;
                case BestiaryConsumable.HeatPatch:
                    if (ecology != null) ecology.WardClear(main, BestiaryWard.Slow);
                    RemoveBuff(main, GameplayDataSettings.Buffs.Cold);
                    RemoveBuff(main, GameplayDataSettings.Buffs.SuperCold);
                    RuntimeStatModifierTracker.RemoveAll(coldRecords, ModifierContext);
                    RuntimeStatModifierTracker.TryAdd(main, StatCold, ColdShield, this, coldRecords, ModifierContext, ModifierType.Add);
                    BestiaryAbilityFx.FrenzyFlare(at, BestiaryFxStyle.Fire);
                    break;
                case BestiaryConsumable.InsulatingPatch:
                    ApplyInsulation(main, RainyRaid());
                    BestiaryAbilityFx.HitPuff(at + Vector3.up, BestiaryFxStyle.Glass);
                    break;
                case BestiaryConsumable.PumicePowder:
                    pumiceMovement = main.GetComponent<ECM2.CharacterMovement>();
                    if (weightRecords.Count == 0)
                        RuntimeStatModifierTracker.TryAdd(main, StatMaxWeight, BestiaryConsumableRules.PumiceWeightPercent, this, weightRecords, ModifierContext);
                    BestiaryAbilityFx.Puff(at, BestiaryFxStyle.Dust);
                    break;
                case BestiaryConsumable.RepellentSmoke:
                    Retire(ref smokeFx);
                    smokeFx = BestiaryFxField.Create(at, BestiaryConsumableRules.SmokeRadius, BestiaryFxStyle.Wind);
                    if (smokeFx != null) smokeFx.SetStrength(0.5f);
                    BestiaryAbilityFx.Puff(at, BestiaryFxStyle.Wind);
                    break;
                case BestiaryConsumable.BeeswaxCandle:
                    candleAt = at;
                    Retire(ref candleFx);
                    candleFx = BestiaryFxField.Create(at, BestiaryConsumableRules.CandleRadius, BestiaryFxStyle.Fire);
                    if (candleFx != null) candleFx.SetStrength(0.45f);
                    BestiaryDeployableProp.Remove(ref candleProp);
                    candleProp = BestiaryDeployableProp.Place(BestiaryDeployableProp.CandleId, at, PropYaw());
                    BestiaryAbilityFx.FrenzyFlare(at, BestiaryFxStyle.Fire);
                    break;
                case BestiaryConsumable.LightningStake:
                    stakeAt = at;
                    Retire(ref stakeFx);
                    stakeFx = BestiaryFxField.Create(at, BestiaryConsumableRules.StakeRadius, BestiaryFxStyle.Lightning);
                    if (stakeFx != null) stakeFx.SetStrength(0.5f);
                    BestiaryAbilityFx.Emerge(at, BestiaryFxStyle.Lightning);
                    break;
                case BestiaryConsumable.SeedBait:
                    baitAt = at;
                    Retire(ref baitFx);
                    baitFx = BestiaryFxField.Create(at, 1.2f, BestiaryFxStyle.Grain);
                    if (module.Critters != null) module.Critters.Gather(at, until[(int)kind]);
                    BestiaryAbilityFx.Puff(at, BestiaryFxStyle.Grain);
                    break;
                case BestiaryConsumable.SpikeTrap:
                    if (!PlaceTrap(at)) return false;
                    BestiaryAbilityFx.Puff(at, BestiaryFxStyle.Dust);
                    break;
                default:
                    return false;
            }
            Uses++;
            busy = true;
            nextSweep = now + SweepSeconds;
            Notify(kind, true);
            ModBehaviour.DevLog(LogPrefix + "USE " + kind + " at=" + at);
            return true;
        }

        private bool PlaceTrap(Vector3 at)
        {
            for (int i = 0; i < traps.Length; i++)
            {
                if (traps[i] != null) continue;
                traps[i] = new Trap
                {
                    At = at,
                    Fx = BestiaryFxField.Create(at, BestiaryConsumableRules.TrapRadius, BestiaryFxStyle.Ink),
                    Prop = BestiaryDeployableProp.Place(BestiaryDeployableProp.TrapId, at, PropYaw())
                };
                trapsArmed++;
                return true;
            }
            return false;
        }

        private void ApplyInsulation(CharacterMainControl who, bool rainy)
        {
            RuntimeStatModifierTracker.RemoveAll(electricRecords, ModifierContext);
            float add, multiply;
            BestiaryConsumableRules.InsulationModifiers(rainy, out add, out multiply);
            if (add != 0f) RuntimeStatModifierTracker.TryAdd(who, StatElectric, add, this, electricRecords, ModifierContext, ModifierType.Add);
            RuntimeStatModifierTracker.TryAdd(who, StatElectric, multiply, this, electricRecords, ModifierContext, ModifierType.PercentageMultiply);
            insulatedRain = rainy;
        }

        /// <summary>出击图里正下雨（官方 Health.ElementFactor 在这时给电 +0.2，基地不加）。</summary>
        private static bool RainyRaid()
        {
            TimeOfDayController time = TimeOfDayController.Instance;
            LevelManager level = LevelManager.Instance;
            return time != null && level != null && !level.IsBaseLevel && time.CurrentWeather == Duckov.Weathers.Weather.Rainy;
        }

        private static void RemoveBuff(CharacterMainControl who, Duckov.Buffs.Buff buff)
        {
            if (who == null || buff == null || !who.HasBuff(buff.ID)) return;
            who.RemoveBuff(buff.ID, false);
        }

        #endregion

        #region 每帧

        /// <summary>每帧（BestiaryRuntimeModule.OnUpdate）。什么都没生效时一次布尔判断就返回。</summary>
        internal void Frame(BestiaryRaid current, float now)
        {
            if (!busy) return;
            try
            {
                if (!ReferenceEquals(current, raid) || owner == null || owner.Health == null || owner.Health.IsDead)
                {
                    Close();
                    return;
                }
                if (smokeFx != null) smokeFx.SetPosition(owner.transform.position);
                if (now >= nextScan)
                {
                    nextScan = now + ScanSeconds;
                    if (trapsArmed > 0) ScanTraps(now);
                    if (rootedCount > 0) ExpireRoots(now, false);
                    if (boltCount > 0) LandBolts(now);
                }
                if (now >= nextSweep)
                {
                    nextSweep = now + SweepSeconds;
                    Sweep(now);
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning(LogPrefix + "每帧处理出错，撤掉这一趟的消耗品效果：" + e.Message);
                Close();
            }
        }

        private ECM2.CharacterMovement pumiceMovement;
#if BOSSRUSH_DEV
        internal int DevPumiceClamps { get; private set; }
#endif

        // 官方 UpdateMovement 先累加重力再调用 Move；限制这次真实位移的入参，避免受脚本 Update 顺序影响。
        internal static void ClampPumiceFall(ECM2.CharacterMovement __instance, ref Vector3 newVelocity)
        {
            var module = BestiaryRuntimeModule.Current;
            var runtime = module == null ? null : module.Consumables;
            if (runtime == null || !ReferenceEquals(__instance, runtime.pumiceMovement)) return;
            var player = runtime.owner;
            float clamped;
            if (player != null && player == CharacterMainControl.Main && player.Health != null && !player.Health.IsDead
                && BestiaryConsumableRules.Active(runtime.until[(int)BestiaryConsumable.PumicePowder], Time.time)
                && BestiaryConsumableRules.ClampFall(__instance.isGrounded, newVelocity.y, out clamped))
            {
                newVelocity.y = clamped;
#if BOSSRUSH_DEV
                runtime.DevPumiceClamps++;
#endif
            }
        }

        /// <summary>每秒：到点的收掉；中和剂 / 暖炉贴生效中再扫一次官方 buff；绝缘贴看天气变了没有。</summary>
        private void Sweep(float now)
        {
            for (int k = 1; k < until.Length; k++)
            {
                if (until[k] > 0f && now >= until[k]) End((BestiaryConsumable)k);
            }
            if (BestiaryConsumableRules.Active(until[(int)BestiaryConsumable.Neutralizer], now))
            {
                Duckov.Buffs.Buff poison = GameplayDataSettings.Buffs.Poison;
                if (poison != null && owner.HasBuff(poison.ID)) { owner.RemoveBuff(poison.ID, false); PoisonSwept++; }
            }
            if (BestiaryConsumableRules.Active(until[(int)BestiaryConsumable.HeatPatch], now))
            {
                RemoveBuff(owner, GameplayDataSettings.Buffs.Cold);
                RemoveBuff(owner, GameplayDataSettings.Buffs.SuperCold);
            }
            if (BestiaryConsumableRules.Active(until[(int)BestiaryConsumable.InsulatingPatch], now))
            {
                bool rainy = RainyRaid();
                if (rainy != insulatedRain) ApplyInsulation(owner, rainy);
            }
            busy = AnyLive();
        }

        private bool AnyLive()
        {
            for (int k = 1; k < until.Length; k++) if (until[k] > 0f) return true;
            return trapsArmed > 0 || rootedCount > 0 || boltCount > 0;
        }

        /// <summary>一件到点：摘修饰、撤掉放下的东西、提示一句。</summary>
        private void End(BestiaryConsumable kind)
        {
            until[(int)kind] = 0f;
            switch (kind)
            {
                case BestiaryConsumable.PumicePowder: pumiceMovement = null; break;
                case BestiaryConsumable.Neutralizer: RuntimeStatModifierTracker.RemoveAll(poisonRecords, ModifierContext); break;
                case BestiaryConsumable.HeatPatch: RuntimeStatModifierTracker.RemoveAll(coldRecords, ModifierContext); break;
                case BestiaryConsumable.InsulatingPatch: RuntimeStatModifierTracker.RemoveAll(electricRecords, ModifierContext); break;
                case BestiaryConsumable.RepellentSmoke: Retire(ref smokeFx); break;
                case BestiaryConsumable.BeeswaxCandle: Retire(ref candleFx); BestiaryDeployableProp.Remove(ref candleProp); break;
                case BestiaryConsumable.LightningStake: Retire(ref stakeFx); break;
                case BestiaryConsumable.SeedBait: Retire(ref baitFx); break;
            }
            Notify(kind, false);
        }

        /// <summary>道钉夹：每个夹子找第一只踩上的敌对角色（本趟成员、官方清点，再补一次没进清点的）。</summary>
        private void ScanTraps(float now)
        {
            BestiaryRaid current = raid;
            if (current == null) return;
            BestiaryEcology ecology = current.Ecology;
            IList<CharacterMainControl> officials = current.OfficialCharacters;
            for (int t = 0; t < traps.Length; t++)
            {
                Trap trap = traps[t];
                if (trap == null) continue;
                CharacterMainControl victim = null;
                if (ecology != null)
                {
                    for (int i = 0; i < ecology.MemberCount && victim == null; i++)
                    {
                        BestiaryMember m = ecology.MemberAt(i);
                        if (m == null || m.Down || !m.Alive) continue;
                        if (Steps(trap, m.Character)) victim = m.Character;
                    }
                }
                if (officials != null)
                {
                    for (int i = 0; i < officials.Count && victim == null; i++)
                    {
                        if (Steps(trap, officials[i])) victim = officials[i];
                    }
                }
                // 险境的追猎者和侍从、玩家亡魂不进清点，踩上了也夹；首领照旧不触发（岚君、岚使、断风游猎都算）。
                if (victim == null)
                {
                    StormArmsCombat.Around(owner, trap.At, BestiaryConsumableRules.TrapRadius, strays);
                    for (int i = 0; i < strays.Count && victim == null; i++)
                    {
                        if (Steps(trap, strays[i].Who)) victim = strays[i].Who;
                    }
                    strays.Clear();
                }
                if (victim != null) Spring(t, victim, now);
            }
        }

        // 认 Boss 和玩家武器共用一份（owner 2026-12-25 选）。清点里几十号人每 0.1 秒看一遍，先量踩没踩上，再问它。
        private bool Steps(Trap trap, CharacterMainControl c)
        {
            if (c == null || ReferenceEquals(c, owner) || !c.gameObject.activeInHierarchy || IsRooted(c)) return false;
            Vector3 p = c.transform.position;
            if (!BestiaryConsumableRules.TrapCatches(p.x - trap.At.x, p.y - trap.At.y, p.z - trap.At.z)) return false;
            Health h = c.Health;
            return BestiaryConsumableRules.TrapTriggers(owner != null && Team.IsEnemy(owner.Team, c.Team), BestiaryWeaponTraits.IsBoss(c), h == null || h.IsDead);
        }

        private bool IsRooted(CharacterMainControl c)
        {
            if (rootedCount == 0) return false;
            for (int i = 0; i < rooted.Length; i++) if (ReferenceEquals(rooted[i].Who, c)) return true;
            return false;
        }

        /// <summary>夹住：移速乘 0（PercentageMultiply −1，压过别的加速）3 秒；夹子收掉；中档打击感。</summary>
        private void Spring(int index, CharacterMainControl victim, float now)
        {
            Trap trap = traps[index];
            traps[index] = null;
            trapsArmed--;
            if (trap.Fx != null) trap.Fx.Retire(0.4f);
            BestiaryDeployableProp.Remove(ref trap.Prop);
            Rooted slot = null;
            for (int i = 0; i < rooted.Length && slot == null; i++) if (ReferenceEquals(rooted[i].Who, null)) slot = rooted[i];
            if (slot != null)
            {
                RuntimeStatModifierTracker.TryAdd(victim, StatWalk, -1f, this, slot.Records, ModifierContext, ModifierType.PercentageMultiply);
                RuntimeStatModifierTracker.TryAdd(victim, StatRun, -1f, this, slot.Records, ModifierContext, ModifierType.PercentageMultiply);
                slot.Who = victim;
                slot.Until = now + BestiaryConsumableRules.TrapRootSeconds;
                rootedCount++;
            }
            TrapsSprung++;
            LastTrapped = victim;
            Vector3 at = victim.transform.position;
            BestiaryAbilityFx.Impact(trap.At, BestiaryFxStyle.Ink, 0.9f);
            BestiaryHitFeel.Play(BestiaryHitScene.ConsumableEffect, BestiaryHitTier.Medium, at + Vector3.up * 0.5f, Vector3.up, BestiaryHitMaterial.Metal,
                owner, victim, null);
            ModBehaviour.DevLog(LogPrefix + "TRAP sprung on " + victim.name);
        }

        private void ExpireRoots(float now, bool all)
        {
            int live = 0;
            for (int i = 0; i < rooted.Length; i++)
            {
                Rooted r = rooted[i];
                if (ReferenceEquals(r.Who, null)) continue;
                if (all || r.Who == null || now >= r.Until)
                {
                    RuntimeStatModifierTracker.RemoveAll(r.Records, ModifierContext);
                    r.Who = null;
                    r.Until = 0f;
                    continue;
                }
                live++;
            }
            rootedCount = live;
        }

        /// <summary>改落到桩上的雷到点落下：中档打击感 + 桩上的区域一亮。</summary>
        private void LandBolts(float now)
        {
            for (int i = boltCount - 1; i >= 0; i--)
            {
                if (now < bolts[i]) continue;
                bolts[i] = bolts[--boltCount];
                BoltsLanded++;
                if (stakeFx != null) stakeFx.Pulse();
                BestiaryHitFeel.Play(BestiaryHitScene.ConsumableEffect, BestiaryHitTier.Medium, stakeAt + Vector3.up, Vector3.up, BestiaryHitMaterial.Electric,
                    null, null, null);
            }
        }

        #endregion

        #region 撤掉

        /// <summary>出击关闭、换关卡、主角倒下、模组卸载：整份撤掉（幂等）。不提示。</summary>
        internal void Close()
        {
            try
            {
                for (int k = 0; k < until.Length; k++) until[k] = 0f;
                RuntimeStatModifierTracker.RemoveAll(poisonRecords, ModifierContext);
                RuntimeStatModifierTracker.RemoveAll(electricRecords, ModifierContext);
                RuntimeStatModifierTracker.RemoveAll(coldRecords, ModifierContext);
                RuntimeStatModifierTracker.RemoveAll(weightRecords, ModifierContext);
                ExpireRoots(0f, true);
                for (int i = 0; i < traps.Length; i++)
                {
                    if (traps[i] != null && traps[i].Fx != null) traps[i].Fx.Retire(0.3f);
                    if (traps[i] != null) BestiaryDeployableProp.Remove(ref traps[i].Prop);
                    traps[i] = null;
                }
                Retire(ref smokeFx);
                Retire(ref candleFx);
                BestiaryDeployableProp.Remove(ref candleProp);
                Retire(ref stakeFx);
                Retire(ref baitFx);
                BestiaryRuntimeModule module = BestiaryRuntimeModule.Current;
                if (module != null && module.Critters != null) module.Critters.Gather(baitAt, 0f);
            }
            catch (Exception e)
            {
                Debug.LogWarning(LogPrefix + "撤掉消耗品效果时出错：" + e.Message);
            }
            trapsArmed = rootedCount = boltCount = 0;
            busy = false;
            insulatedRain = false;
            raid = null;
            pumiceMovement = null;
            owner = null;
            LastTrapped = null;
        }

        /// <summary>摆在地上的模型朝主角面向（取不到就朝世界前方）。</summary>
        private float PropYaw()
        {
            return owner != null ? owner.transform.eulerAngles.y : 0f;
        }

        private static void Retire(ref BestiaryFxField fx)
        {
            if (fx != null) fx.Retire(0.6f);
            fx = null;
        }

        #endregion

        #region 提示

        /// <summary>用掉 / 到点各一句（玩家视角的见闻，不讲数值）。下标是 BestiaryConsumable。</summary>
        private static readonly string[] UseCN =
        {
            null, "草籽撒在地上了。", "道钉夹放好了。", "蜂蜡烛点着了，烟里一股焦蜜味。", "抹上了潮苔膏，身上滑溜溜的。", "中和剂起效了。",
            "暖炉贴发烫了。", "引雷桩插好了。", "身子轻飘飘的。", "诱饵的气味散开了。", "驱兽烟冒起了白烟。", "巢穴信物挂好了，下一趟巢穴主会在家。",
            "贴上了绝缘贴。",
        };
        private static readonly string[] UseEN =
        {
            null, "Seeds scattered on the ground.", "Spike trap set.", "The beeswax candle is lit and smoking.", "The salve leaves you slippery.",
            "The neutralizer kicks in.", "The heat patch warms up.", "Lightning stake planted.", "You feel light as a feather.",
            "The lure's scent drifts off.", "The repellent smoke billows.", "Lair token set: next raid, the lair lord will be home.",
            "Insulating patch on.",
        };
        private static readonly string[] EndCN =
        {
            null, "草籽被吃完了。", null, "蜂蜡烛烧完了。", "潮苔膏干了。", "中和剂的劲过了。", "暖炉贴凉了。", "引雷桩不导电了。",
            "身子沉回来了。", null, "驱兽烟散了。", null, "绝缘贴失效了。",
        };
        private static readonly string[] EndEN =
        {
            null, "The seeds are gone.", null, "The beeswax candle burned out.", "The salve has dried.", "The neutralizer wore off.",
            "The heat patch has cooled.", "The lightning stake has gone dead.", "Your weight comes back.", null, "The repellent smoke clears.",
            null, "The insulating patch wore off.",
        };

        private static void Notify(BestiaryConsumable kind, bool used)
        {
            int k = (int)kind;
            string cn = used ? UseCN[k] : EndCN[k];
            string en = used ? UseEN[k] : EndEN[k];
            if (cn == null) return;
            try { Duckov.UI.NotificationText.Push(L10n.T(cn, en)); }
            catch (Exception e) { ModBehaviour.DevLog(LogPrefix + "提示失败：" + e.Message); }
        }

        #endregion

#if BOSSRUSH_DEV
        /// <summary>F3 全自动：把某件的截止时刻拨到现在（下一次每秒处理就收掉；「到点以后又会中招」那一条）。</summary>
        internal void DevExpire(BestiaryConsumable kind)
        {
            int k = (int)kind;
            if (k > 0 && k < until.Length && until[k] > 0f) End(kind);
            busy = AnyLive();
        }

        internal bool DevActive(BestiaryConsumable kind)
        {
            int k = (int)kind;
            return k > 0 && k < until.Length && BestiaryConsumableRules.Active(until[k], Time.time);
        }

        internal int DevTrapsArmed { get { return trapsArmed; } }
        internal int DevRooted { get { return rootedCount; } }
        /// <summary>这一只此刻是不是被夹子定着（F3 pc1_trap_free 只看夹住的那一只）。</summary>
        internal bool DevIsRooted(CharacterMainControl c) { return IsRooted(c); }
        internal Vector3 DevStakeAt { get { return stakeAt; } }
        internal Vector3 DevCandleAt { get { return candleAt; } }
        internal Vector3 DevBaitAt { get { return baitAt; } }

        /// <summary>第 i 个夹子的位置（没放为 false）。</summary>
        internal bool DevTrapAt(int i, out Vector3 at)
        {
            at = Vector3.zero;
            if (i < 0 || i >= traps.Length || traps[i] == null) return false;
            at = traps[i].At;
            return true;
        }

        internal string DevDescribe()
        {
            return "busy=" + busy + ",uses=" + Uses + ",traps=" + trapsArmed + ",rooted=" + rootedCount + ",sprung=" + TrapsSprung
                + ",bolts_caught=" + BoltsCaught + ",bolts_landed=" + BoltsLanded + ",repels=" + Repels + ",poison_swept=" + PoisonSwept;
        }
#endif
    }
}
