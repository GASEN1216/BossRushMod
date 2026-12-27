// ============================================================================
// BestiaryMember.cs - 挂在百兽志敌人身上的身份标记，同时持有它自己的克隆 preset 与习性状态
// ============================================================================
// 环带刷怪器造完怪后挂上：记住它是哪个家族。后续的行为调度、图鉴击杀分流和 F3 状态都从这里认人，不靠名字或 preset 文本匹配。
// 克隆 preset 要活到角色销毁：官方死亡掉落、经验与魂都还会读 characterPreset（同潮闸镇 TidegatePresetOwner）。
// 倒下的角色由官方 Health.DestroyOnDead 过一会儿销毁、收回的角色由百兽志销毁，两条路都经这里的 OnDestroy 销毁克隆。
// 组件本身不跑 Update（§4.12：没有每帧成本）。
// 习性层（BestiaryEcology）的状态放在这里：模式与截止时刻、逃跑前保存的官方感知、出生巡逻点、领队、认领的尸体。
// 挨打与倒下：订阅成员自己的官方 Health 实例事件 OnHurtEvent / OnDeadEvent（不是全局静态事件），转给登记它的 BestiaryEcology。
//   订阅幂等（已订阅直接返回），退订在 BestiaryEcology 的注销 / 倒下清点 / 关闭，以及这里的 OnDestroy；退订也幂等。
//   OnHurtEvent 的官方广播没有逐订阅者隔离（Patches/Combat/DeathBroadcastIsolationPatch.cs），转发方法自己吞掉异常，不拖垮排在后面的官方监听。
// 专属招式（BestiaryEcologyAbilities）的状态也放在这里。正面减伤 / 护盾登记的倍率委托缓存在字段里、只建一次；
//   登记由习性层在倒下 / 注销 / 关闭时撤销，这里的 OnDestroy 再撤一次兜底（ReceiverDamageScaling 撤销幂等）。
// ============================================================================

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace BossRush
{
#if BOSSRUSH_DEV
    internal struct BestiaryLeapFxReceipt
    {
        internal int Sequence, Takeoff, Landing;

        internal int Begin(bool emitted)
        {
            Sequence++;
            if (emitted) Takeoff = Sequence;
            return Sequence;
        }

        internal void Land(int sequence, bool emitted)
        {
            if (emitted && sequence == Sequence) Landing = sequence;
        }

        internal bool Complete(int expected)
        {
            return expected > 0 && Takeoff == expected && Landing == expected;
        }
    }
#endif

    internal sealed class BestiaryMember : MonoBehaviour
    {
        internal string FamilyId;
        internal CharacterMainControl Character;
        internal CharacterRandomPreset Preset;
        internal BestiaryLootDeath LootDeath;
        /// <summary>岚染 / 岚化变种（BestiaryRaid.Spawn 经 StormSurgeVariants 置位）：百兽志击杀合计进本体 id，另记一份岚染数与岚染的「第一次打倒」。</summary>
        internal bool Storm;
        /// <summary>招式按岚潮后的装备算几成（0–1，刷出那一刻的「岚潮强度」；风痕恒为 1，别的怪 0）。</summary>
        internal float StormMight;
        /// <summary>岚染词条（StormSurgeRules.Affixes 的下标，-1 表示没有）与它的冷却（游戏时间；0 表示还没起算）。只由 BestiaryEcology 的岚染词条分部读写。</summary>
        internal int StormAffix = -1;
        internal float StormAffixReadyAt;

        // ---- 习性状态（只由 BestiaryEcology 读写） ----
        /// <summary>登记它的习性层；没登记或已注销为 null。</summary>
        internal BestiaryEcology Ecology;
        internal int FamilyIndex = -1;
        internal BestiaryEcoMode Mode;
        internal BestiaryFleeCause FleeCause;
        /// <summary>逃跑 / 拾尸到这个时刻结束（游戏时间）。</summary>
        internal float ModeUntil;
        /// <summary>出生时的官方巡逻点：拾尸转完回这里。</summary>
        internal Vector3 Home;
        /// <summary>上一次见到的位置：官方销毁得比每秒一次的清点快，事件漏了时按它记尸体。</summary>
        internal Vector3 LastSeen;
        internal Vector3 Destination;
        internal Vector3 ThreatPosition;
        internal CharacterMainControl Threat;
        /// <summary>逃跑前的官方感知（视距、强制追玩家距离、听力），结束与关闭时原样写回。</summary>
        internal bool PerceptionSaved;
        internal float SavedSight, SavedForceTrace, SavedHearing;
        internal bool SkittishUsed, Called, Routed, Down;
        internal float LastHealth, HuntReadyAt;
        /// <summary>带它的精英（OnSpawned 给的）；逃跑时暂时脱队，跑完领队还活着就归队；溃散或领队被收回后为 null。</summary>
        internal BestiaryMember Leader;
        /// <summary>官方 leader / leaderAI 现在是习性层设的；Saved* 是设之前的原值。</summary>
        internal bool LeaderLinked, LeaderSaved;
        internal CharacterMainControl SavedLeader;
        internal AICharacterController SavedLeaderAI;
        /// <summary>正在认领的尸体（格号与序号，见 BestiaryCorpses）；LastCorpseSerial 是上一次去过的那具。</summary>
        internal int CorpseSlot = -1, CorpseSerial, LastCorpseSerial;
        /// <summary>拾荒叼着的那一叠在失物账的格号（BestiaryLostItems.Scoop 给的），-1 是没叼。只由 BestiaryEcology 读写。</summary>
        internal int CarrySlot = -1;
        /// <summary>主角或伙伴打中过它（击杀口径：打伤过的，最后被谁打倒都记账）；FirstPlayerHitAt 是第一下的游戏时间（RAID_CLOSE 的击杀秒数）。</summary>
        internal bool PlayerTouched;
        internal float FirstPlayerHitAt;
        /// <summary>联机房主：打中过它的各位玩家的 id（只由 CoopBestiaryKills 读写；单机恒为 null）。倒下时每人各记一只。</summary>
        internal List<string> Touchers;

        // ---- 专属招式状态（只由 BestiaryEcologyAbilities 读写） ----
        internal BestiaryAbility Ability;
        /// <summary>登记时的阵营：倒下后角色被销毁，亡语落招按它判敌我。</summary>
        internal Teams Team;
        internal float AbilityReadyAt, OnHitReadyAt, GuardFlashAt;
        internal bool FirstHurtUsed, Frenzied;
        /// <summary>伏击潜伏中；SunkModel 是沉到地下的官方模型根（现身升回 Vector3.zero 后清空）。</summary>
        internal bool Dormant, Rising;
        internal float RiseStart;
        internal Transform SunkModel;
        /// <summary>跟着它走的区域（光环 / 伏击痕迹）。</summary>
        internal BestiaryAbilityArea Aura;
        /// <summary>挂在它自己 CharacterItem 上的移速 / 伤害加成（负移速是蓄力定身）。</summary>
        internal List<BossRushStatModifierRecord> BoostRecords;
        internal bool Boosted;
        internal float BoostSpeed, BoostPower, BoostUntil;
        /// <summary>扑击：0 没在扑、1 蓄力、2 冲刺；冲刺期间贴身撞一次（RushHit）。</summary>
        internal int RushPhase;
        internal float RushPhaseUntil;
        internal CharacterMainControl RushTarget;
        internal bool RushHit;
        internal float ShieldUntil;
        internal BestiaryFxShield ShieldFx;
        /// <summary>闪现前隐身（招式 Vanish，2026-12-02）：到点按 VanishTarget 现身；0 = 没在隐身。</summary>
        internal float VanishUntil;
        internal CharacterMainControl VanishTarget;
        /// <summary>岚染贴身雾与细弧（PC2，StormSurgeVariants.OnCreated 挂上，倒下时 StormAffixDown 交还特效库）。</summary>
        internal BestiaryFxStormTaint StormFx;
        /// <summary>登记在 ReceiverDamageScaling 里的官方受击体（正面减伤 / 护盾）；没登记为 null。</summary>
        internal DamageReceiver GuardReceiver;

        // 巢穴主（P2）：自制身体与拴绳里的交战目标（BestiaryLairs 写，习性层 TargetOf 读；巢穴主的官方 AI 停了，没有 searchedEnemy）。
        internal IBestiaryHitBody Body;
        /// <summary>货堆长虫：这一下算不算数（同一刀碰到几节只算一次）；别的都是 null。</summary>
        internal System.Func<DamageInfo, float> LairCut;
        /// <summary>岚化巢穴主挨了一下（断招累计，StormBossPilot 挂上）；别的都是 null。</summary>
        internal System.Action<DamageInfo> StormStruck;
        internal CharacterMainControl LairTarget;
        /// <summary>培养舱下一次能从地里冒出来的时刻。</summary>
        internal float SurgeReadyAt;
        internal Vector3 LairCenter;
        internal float LairRadius;
        internal bool LairReturning;
        internal BestiaryMember LairLeader
        {
            get { return Leader != null && Leader.LairRadius > 0f && !Leader.Down && Leader.Alive ? Leader : null; }
        }

        // ---- 机制库状态（只由 Bestiary/Mechanics/BestiaryEcologyMechanics*.cs 读写） ----
        /// <summary>走法 / 被动词条的状态（池化：登记时取、注销 / 清点 / 关闭时还）；没有为 null。</summary>
        internal BestiaryMechanicState Mech;
        /// <summary>这一次扑击用的招式：冲锋走法借扑击管线时不是 Ability。FrameRush 读它，空了退回 Ability。</summary>
        internal BestiaryAbility RushAbility;

#if BOSSRUSH_DEV
        private readonly int[] devAbilityUses = new int[(int)BestiaryAbilityKind.Spill + 1];
        private readonly int[] devVisibleUses = new int[(int)BestiaryAbilityKind.Spill + 1];
        private readonly int[] devMechanicUses = new int[(int)BestiaryMechanic.Thief + 1];
        internal bool DevDeathObserved, DevDropEligible, DevDropRolled;
        internal int DevExpectedDropStacks, DevDroppedStacks;

        internal bool DevRecalledForDistance;
        internal int DevVisibleBlinkDepartures;
        internal BestiaryLeapFxReceipt DevLeapFx;
        internal bool DevFledOnSight, DevRoutedFollower, DevCalledToPlayer, DevHunted, DevScavenged;
        /// <summary>F3 测试台单刷的（DevSpawnFamily）：不按时段 / 天气换班，测试台白天也能看夜行家族。</summary>
        internal bool DevNoShift;
        internal int DevAbilityUses(BestiaryAbilityKind kind) { return devAbilityUses[(int)kind]; }
        internal int DevMechanicUses(BestiaryMechanic kind) { return devMechanicUses[(int)kind]; }
        internal int DevVisibleAbilityUses(BestiaryAbilityKind kind) { return devVisibleUses[(int)kind]; }
        internal void DevRecordAbility(BestiaryAbilityKind kind)
        {
            devAbilityUses[(int)kind]++;
            if (F3GameplayValidationRunner.BestiaryActingInView(Character)) devVisibleUses[(int)kind]++;
        }
        internal void DevRecordMechanic(BestiaryMechanic kind) { devMechanicUses[(int)kind]++; }
#endif

        private Health subscribedHealth;
        private UnityAction<DamageInfo> hurtHandler, deadHandler;
        private Func<DamageInfo, float> guardScaler;

        /// <summary>登记减伤用的倍率委托（只建一次）。</summary>
        internal Func<DamageInfo, float> GuardScaler
        {
            get
            {
                if (guardScaler == null) guardScaler = ScaleIncoming;
                return guardScaler;
            }
        }

        private float ScaleIncoming(DamageInfo info)
        {
            if (TeammateDirectHit(info)) return 1f; // 留给 Health 层（BestiaryCoopGuard）算，免得一下折两次
            BestiaryEcology owner = Ecology;
            return owner != null ? owner.GuardMultiplier(this, info) : 1f;
        }

        /// <summary>
        /// 联机房主：这一下是不是队友直接打出来的。联机模组替队友直调 Health.Hurt，不经受击体，减伤要在 Health 层补。
        /// 持续伤害与效果伤害不算：灼烧、中毒的每一跳本来就不吃正面减伤，也不该打断缩壳。单机与客机恒为假。
        /// </summary>
        internal static bool TeammateDirectHit(DamageInfo info)
        {
            return BossRushCoop.IsHost && !info.isFromBuffOrEffect && info.fromCharacter != null
                && !info.fromCharacter.IsMainCharacter && BossRushCoop.IsPlayer(info.fromCharacter);
        }

        /// <summary>队友那一下的减伤倍率；没登记减伤就是 1。只由 BestiaryCoopGuard 调，每一下一次（护盾闪光、打断缩壳都在里面）。</summary>
        internal float CoopGuardScale(DamageInfo info)
        {
            BestiaryEcology eco = Ecology;
            return eco != null && !ReferenceEquals(GuardReceiver, null) ? eco.GuardMultiplier(this, info) : 1f;
        }

        internal bool Alive
        {
            get { return Character != null && Character.Health != null && !Character.Health.IsDead; }
        }

        internal bool Subscribed { get { return !ReferenceEquals(subscribedHealth, null); } }

        /// <summary>订阅自己官方 Health 的挨打 / 倒下实例事件。幂等；拿不到事件返回 false（习性层退回每秒比较血量）。</summary>
        internal bool Subscribe()
        {
            if (Subscribed) return true;
            Health health = Character != null ? Character.Health : null;
            if (health == null || health.OnHurtEvent == null || health.OnDeadEvent == null) return false;
            if (hurtHandler == null) hurtHandler = OnOfficialHurt;
            if (deadHandler == null) deadHandler = OnOfficialDead;
            health.OnHurtEvent.AddListener(hurtHandler);
            health.OnDeadEvent.AddListener(deadHandler);
            subscribedHealth = health;
            return true;
        }

        /// <summary>退订（幂等）。Health 已被销毁时它的事件也不会再发，只清引用。</summary>
        internal void Unsubscribe()
        {
            Health health = subscribedHealth;
            subscribedHealth = null;
            if (health == null) return;
            try
            {
                if (health.OnHurtEvent != null) health.OnHurtEvent.RemoveListener(hurtHandler);
                if (health.OnDeadEvent != null) health.OnDeadEvent.RemoveListener(deadHandler);
            }
            catch (Exception) { /* 宿主防崩：官方对象半销毁时退订失败不影响任何东西 */ }
        }

        private void OnOfficialHurt(DamageInfo info)
        {
            BestiaryEcology owner = Ecology;
            if (owner != null) owner.OnMemberHurt(this, info);
        }

        private void OnOfficialDead(DamageInfo info)
        {
            BestiaryEcology owner = Ecology;
            if (owner != null) owner.OnMemberDead(this, info);
        }

        private void OnDestroy()
        {
            if (Preset != null) Destroy(Preset);
            Preset = null;
            Unsubscribe();
            DamageReceiver guard = GuardReceiver;
            GuardReceiver = null;
            if (!ReferenceEquals(guard, null)) ReceiverDamageScaling.Unregister(guard);
        }
    }
}
