// ============================================================================
// BestiaryFishing.cs - 钓鱼改写的唯一执行处（P9，计划 6.10；判据在 BestiaryFishingRules，前缀在 BestiaryFishingPatches）
// ============================================================================
// owner：BestiaryRuntimeModule（唯一 owner）。本类不是 MonoBehaviour、没有静态状态，模块每帧调 Frame、出图调 Close、销毁调 Shutdown。
// 三档（BestiaryFishingRules.Decide）：
//   1. 冠菌蚓 + 农场镇钓点 FishingPoint_7 → 冠军之影（前提：岚潮外溢、征程里打赢过一次、场上没有钓出来的那只；不满足 → 空竿 Fizzle）
//   2. 赤月夜 + 普通鱼饵，1/3 → 本群系赤月夜家族（P8 合并前调用方恒传 false / null，这一档走不到）
//   3. 其余：官方原样（BeforeOfficialSpawn 返回 true，不记任何状态）
// 一竿的流程（第 1、2 档）：落钩（官方 SpawnFish 被跳过）→ 等鱼（官方照常：浮漂、涟漪、咬钩前的水花与声音）
//   → 玩家收竿：官方收竿，这一竿作废，不扣饵
//   → 到了咬钩时刻：借官方收竿收掉钓鱼动作（不会弹「Error:Spawn fish failed」），动作结束、操作交还后再在水边刷
//   → 刷成功才扣 1 个饵（BaitToConsume；扣法照官方 FishingRod.UseBait：可堆叠减 1，不可堆叠销毁）；
//     空竿、刷失败一律不扣，提示一句见闻（BestiaryLocalization.EventFishingNothing「水面翻了一下，又平静了。」）。
// 改写的两档都不写官方 RequireHasFished（那是钓成功那条分支的事）。
// ============================================================================

using System;
using Duckov.Scenes;
using Duckov.UI;
using ItemStatsSystem;
using Saves;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRush
{
    internal sealed class BestiaryFishingRuntime
    {
        internal const string LogPrefix = "[Bestiary][Fishing] ";

        private sealed class Cast
        {
            internal Action_FishingV2 Action;
            internal BestiaryFishingTier Tier;
            internal Item Bait;
            internal string Family;
            internal Scene Scene;
            internal Vector3 Bobber;
            internal LevelManager Level;
            internal CharacterMainControl Player;
            internal int Slot;
            internal bool Bit;
            internal float BitAt;
        }

        private readonly BestiaryMapChampion champion = new BestiaryMapChampion();
        private ModBehaviour owner;
        /// <summary>改写过、还在等鱼 / 收竿的那一竿；官方原样的竿不记。</summary>
        private Cast cast;
        /// <summary>咬钩后正在异步刷的竿，留场后才决定是否扣饵。</summary>
        private Cast resolving;
        private readonly System.Random redMoonRandom = new System.Random();

        // ---- 读数（F3 读回；正式构建也有，几个整数） ----
        internal int Casts, Rewritten, Cancelled, Bites, Spawns, Fizzles, Failures, BaitConsumed;
        internal BestiaryFishingTier LastTier;
        internal string LastOutcome;

        internal BestiaryMapChampion Champion { get { return champion; } }
        internal bool Pending { get { return cast != null || resolving != null; } }

        internal void Attach(ModBehaviour host)
        {
            owner = host;
        }

        /// <summary>
        /// 落钩那一刻（官方 TransToWaiting 调 SpawnFish 之前）判档。返回 true = 第 3 档，官方 SpawnFish 照常、什么都不记；
        /// false = 第 1、2 档，跳过官方出鱼（官方也就不碰鱼饵），这一竿归这里。
        /// </summary>
        internal bool BeforeOfficialSpawn(Action_FishingV2 action, Item bait)
        {
            // 新落钩：上一竿（不管是不是改写的）都已结束。正在刷的那一竿不动（它的饵在刷完后结算）。
            cast = null;
            Casts++;
            stormCast = null;
            angler = null;
            if (owner && action && bait && StormSurgeState.AfterFlip)
            {
                stormCast = action;
                angler = CharacterMainControl.Main;
            }
            BestiaryRuntimeModule module = BestiaryRuntimeModule.Current;
            Scene? activeSubScene = MultiSceneCore.ActiveSubScene;
            if (owner == null || action == null || bait == null || module == null || !module.OfficialRaidNow()
                || (activeSubScene.HasValue && action.gameObject.scene.handle != activeSubScene.Value.handle))
            {
                LastTier = BestiaryFishingTier.Official;
                return true;
            }
            bool crownworm = bait.TypeID == BestiaryItemIds.CrowncapWorm;
            Vector3 at = action.transform.position;
            bool farmSpot = crownworm && BestiaryFishingRules.IsFarmSpot(action.gameObject.scene.name, at.x, at.z);
            bool championReady = farmSpot && resolving == null && !champion.Busy
                && BestiaryFishingRules.ChampionUnlocked(StormSurgeState.AfterFlip, BestiaryMapChampion.CampaignBeaten());
            // 赤月夜第 2 档（P8）：这一刻赤月夜在、本趟群系有赤月夜家族才进；本趟群系取当前出击（Mod 图按身份认的那一条）。
            BestiaryRaid raid = module.Raid;
            bool redMoon = raid != null && BestiaryRedMoon.Active;
            string redMoonFamily = redMoon ? BestiaryRedMoon.FamilyFor(raid.Biome.Id) : null;
            double roll = !crownworm && !string.IsNullOrEmpty(redMoonFamily) ? RollRedMoon() : 1.0;
            BestiaryFishingTier tier = BestiaryFishingRules.Decide(crownworm, farmSpot, championReady, redMoon, redMoonFamily, roll);
            LastTier = tier;
            if (!BestiaryFishingRules.SkipsOfficialSpawn(tier)) return true;
            stormCast = null;
            angler = null;
            cast = new Cast
            {
                Action = action, Tier = tier, Bait = bait, Family = redMoonFamily, Scene = action.gameObject.scene,
                Level = LevelManager.Instance, Player = CharacterMainControl.Main, Slot = SavesSystem.CurrentSlot,
                Bobber = action.targetPoint != null ? action.targetPoint.position : at,
            };
            Rewritten++;
            ModBehaviour.DevLog(LogPrefix + "这一竿改写 tier=" + tier + " bait=" + (bait != null ? bait.TypeID.ToString() : "-") + " spot=" + action.name);
            return false;
        }

        private double RollRedMoon()
        {
#if BOSSRUSH_DEV
            if (DevRedMoonRoll >= 0.0) return DevRedMoonRoll;
#endif
            // 赤月夜掷空时，官方的出鱼仍使用自己的随机序列。
            return redMoonRandom.NextDouble();
        }

        /// <summary>官方 OnUpdateAction 之前（每帧，只在钓鱼动作进行中）：只管改写过的那一竿，其余一次引用比较就返回。</summary>
        internal void BeforeOfficialUpdate(Action_FishingV2 action, ref bool catchInput, float stateTimer, float waitTime)
        {
            Cast c = cast;
            if (c == null || !ReferenceEquals(c.Action, action) || c.Bit) return;
            if (action.fishingState != Action_FishingV2.FishingStates.waiting) return;
            Step(c, ref catchInput, stateTimer, waitTime);
        }

        /// <summary>改写过的这一竿在等鱼时的一帧：玩家收竿 → 作废（不扣饵）；到了咬钩时刻 → 借官方收竿收掉动作，记下咬钩。</summary>
        private void Step(Cast c, ref bool catchInput, float stateTimer, float waitTime)
        {
            switch (BestiaryFishingRules.Waiting(catchInput, stateTimer, waitTime))
            {
                case BestiaryFishingStep.PlayerCancelled:
                    // 官方这一帧照常走收竿；判档作废，不扣饵。
                    cast = null;
                    Cancelled++;
                    LastOutcome = "cancelled";
                    return;
                case BestiaryFishingStep.Bite:
                    // 借官方收竿收掉动作：同一帧官方先看 catchInput，进 TransToCancleBack，走不到「Error:Spawn fish failed」。
                    catchInput = true;
                    c.Bit = true;
                    c.BitAt = Time.time;
                    Bites++;
                    return;
            }
        }

        /// <summary>每帧（BestiaryRuntimeModule.OnUpdate）：没有改写的竿、场上没有钓出来的冠军之影时 O(1) 返回。</summary>
        internal void Frame(float now)
        {
            champion.Frame();
            if (!ReferenceEquals(stormCast, null)) StormCatch();
            if (resolving != null && !IsCurrentCast(resolving)) resolving = null;
            Cast c = cast;
            if (c == null) return;
            if (!IsCurrentCast(c)) { cast = null; return; }
            bool running = c.Action != null && c.Action.Running;
            if (!c.Bit)
            {
                // 等鱼途中钓鱼动作被别的事打断（换手、挨打、被收掉）：这一竿作废，不扣饵。
                if (!running) { cast = null; Cancelled++; LastOutcome = "interrupted"; }
                return;
            }
            // 咬钩了：等官方收竿收完、操作交还（最多 ReelTimeout 秒），再刷。
            if (running && now - c.BitAt < BestiaryFishingRules.ReelTimeout) return;
            cast = null;
            Execute(c);
        }

        private void Execute(Cast c)
        {
            switch (c.Tier)
            {
                case BestiaryFishingTier.Champion:
                {
                    if (resolving != null || champion.Busy || !HasBait(c)) { Finish(c, false); return; }
                    resolving = c;
                    champion.Spawn(owner, c.Scene, c.Bobber, c.Player.transform.position, () => IsPending(c) && HasBait(c), ok => FinishPending(c, ok));
                    return;
                }
                case BestiaryFishingTier.RedMoon:
                {
                    // 经 BestiaryRaid 的钓鱼入口刷本群系赤月夜家族一只（同一个 Spawn、上限照旧）；没刷成不扣饵。
                    BestiaryRaid raid = RaidNow();
                    if (raid == null || resolving != null || !HasBait(c)) { Finish(c, false); return; }
                    resolving = c;
                    if (!raid.TrySpawnFished(c.Bobber, c.Player.transform.position, ok => FinishPending(c, ok), () => IsPending(c) && HasBait(c)))
                        FinishPending(c, false);
                    return;
                }
                default:
                    // Fizzle：前提不满足，水面翻一下，不扣饵。
                    Fizzles++;
                    LastOutcome = "fizzle";
                    Nothing(c.Bobber);
                    return;
            }
        }

        /// <summary>当前出击（模块唯一 owner 持有；没开出击为空）。</summary>
        private static BestiaryRaid RaidNow()
        {
            BestiaryRuntimeModule module = BestiaryRuntimeModule.Current;
            return module != null ? module.Raid : null;
        }

        private bool IsCurrentCast(Cast c)
        {
            if (owner == null || c.Level == null || LevelManager.Instance != c.Level || SavesSystem.CurrentSlot != c.Slot
                || c.Player == null || c.Player != CharacterMainControl.Main || c.Player.Health == null || c.Player.Health.IsDead
                || SceneLoader.IsSceneLoading || !c.Scene.IsValid() || !c.Scene.isLoaded) return false;
            MultiSceneCore core = MultiSceneCore.Instance;
            if (core != null && core.IsLoading) return false;
            Scene? subScene = MultiSceneCore.ActiveSubScene;
            return !subScene.HasValue || subScene.Value.handle == c.Scene.handle;
        }

        private bool IsPending(Cast c)
        {
            return ReferenceEquals(resolving, c) && IsCurrentCast(c);
        }

        private static bool HasBait(Cast c)
        {
            Item bait = c.Bait;
            // 钓点可以持有已从背包移交的原件，校验原件存活与剩余数量。
            return bait != null && !bait.IsBeingDestroyed && (!bait.Stackable || bait.StackCount > 0);
        }

        private void FinishPending(Cast c, bool spawned)
        {
            if (IsPending(c)) Finish(c, spawned);
            else if (ReferenceEquals(resolving, c)) resolving = null;
        }

        /// <summary>刷完：成功才扣饵（1 个），失败不扣、提示一句见闻。</summary>
        private void Finish(Cast c, bool spawned)
        {
            if (ReferenceEquals(resolving, c)) resolving = null;
            int consume = BestiaryFishingRules.BaitToConsume(c.Tier, c.Bit, spawned);
            if (spawned) { Spawns++; LastOutcome = "spawned:" + c.Tier; }
            else { Failures++; LastOutcome = "failed:" + c.Tier; Nothing(c.Bobber); }
            if (consume > 0) BaitConsumed += Consume(c.Bait, consume);
        }

        /// <summary>扣饵：照官方 FishingRod.UseBait（可堆叠减数量，减到 0 官方自己销毁；不可堆叠直接销毁）。返回实际扣了几个。</summary>
        private static int Consume(Item bait, int count)
        {
            if (bait == null || count <= 0) return 0;
            try
            {
                if (bait.Stackable)
                {
                    int n = Math.Min(count, bait.StackCount);
                    bait.StackCount = bait.StackCount - n;
                    return n;
                }
                bait.DestroyTree();
                return 1;
            }
            catch (Exception e)
            {
                Debug.LogWarning(LogPrefix + "扣饵失败: " + e.Message);
                return 0;
            }
        }

        // 官方钓获单独观察成功收竿。普通鱼、饵和冠军之影的结算都由各自原入口处理。
        private Action_FishingV2 stormCast;
        private CharacterMainControl angler;

        private void StormCatch()
        {
            Action_FishingV2 hook = stormCast;
            CharacterMainControl main = angler;
            if (!hook || !main || main != CharacterMainControl.Main || !main.Health || main.Health.IsDead
                || SceneLoader.IsSceneLoading || !hook.Running)
            {
                stormCast = null;
                angler = null;
                return;
            }
            switch (hook.fishingState)
            {
                case Action_FishingV2.FishingStates.waiting:
                case Action_FishingV2.FishingStates.ring: return;
            }
            // 先清再发，以免 successBack 动画数十帧重复给鱼。
            stormCast = null;
            angler = null;
            if (hook.fishingState != Action_FishingV2.FishingStates.successBack) return;
            Vector3 bobber = hook.targetPoint ? hook.targetPoint.position : hook.transform.position;
            if (!StormSurgeRuntime.InMovingEye(bobber)) return;
            Vector3 basket = main.transform.position + Vector3.up * .45f;
            if (BestiaryDrops.DropStack(BossRushItemIds.Stormscale, 1, basket) > 0)
                NotificationText.Push(L10n.T("风眼里还跟来一条岚鳞鱼，落在脚边。", "A Stormscale followed the hook. Look by your feet."));
        }

        private static void Nothing(Vector3 bobber)
        {
            BestiaryAbilityFx.FishingEmpty(bobber);
            try { NotificationText.Push(LocalizationHelper.GetLocalizedText(BestiaryLocalization.EventFishingNothing)); }
            catch (Exception e) { ModBehaviour.DevLog(LogPrefix + "提示失败: " + e.Message); }
        }

        /// <summary>出图 / 换关卡：放下这一竿（没咬钩的不扣饵）、放手钓出来的那只。</summary>
        internal void Close()
        {
            cast = null;
            stormCast = null;
            angler = null;
            resolving = null;
            champion.Close();
        }

        internal void Shutdown()
        {
            Close();
            owner = null;
        }

#if BOSSRUSH_DEV
        /// <summary>F3：钉住判档的掷点（0 = 赤月夜必进第 2 档）；小于 0 表示照常随机。会话收尾与模块销毁时复位。</summary>
        internal static double DevRedMoonRoll = -1.0;

        /// <summary>
        /// F3：替官方等鱼那一帧走一次（全自动没法真的抛竿等 3–9 秒）。playerCatch 为真 = 等鱼时收竿，为假 = 到了咬钩时刻；
        /// 判法与 BeforeOfficialUpdate 同一个 Step。没有改写过、还没咬钩的这一竿时返回 Keep。
        /// </summary>
        internal BestiaryFishingStep DevWait(bool playerCatch)
        {
            Cast c = cast;
            if (c == null || c.Bit) return BestiaryFishingStep.Keep;
            bool input = playerCatch;
            BestiaryFishingStep step = BestiaryFishingRules.Waiting(input, 1f, 1f);
            Step(c, ref input, 1f, 1f);
            return step;
        }

        internal string DevDescribe()
        {
            return "fishing casts=" + Casts + " rewritten=" + Rewritten + " cancelled=" + Cancelled + " bites=" + Bites + " spawns=" + Spawns
                + " fizzles=" + Fizzles + " failures=" + Failures + " bait=" + BaitConsumed + " last=" + LastTier + "/" + (LastOutcome ?? "-")
                + " | " + champion.DevDescribe();
        }
#endif
    }
}
