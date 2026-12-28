// ============================================================================
// BestiaryWeaponTraits.cs - 9 把群系武器的特性运行时（PC3；数值与纯判据在 BestiaryItemCatalogTraits.cs）
// ============================================================================
// 只认主角：伤害的 fromCharacter 是主角、fromWeaponItemID 落在百兽志武器段，才按那把的特性处理；怪、NPC、别的玩家伤害一概不碰。
// 入口两个，都不新开订阅、不新开补丁：
//   Apply：受击前缀 ModeHFriendlyFireReceiverPatch（DamageReceiver.Hurt）的第五个消费者。热路径：不分配、不写日志、不调 Hurt。
//     只就地改这一下的伤害信息（流血几率、点燃、穿甲、标记增伤），其余（减速、钉住、拉近、连锁、溅射、触电、打击感）记进定长队列，
//     下一帧在 Frame 里结算。主角近战命中也经队列转给 OnMeleeHit 做套装击退。
//   Frame：BestiaryRuntimeModule.OnUpdate 每帧一行。先看主角手里拿的是不是百兽志武器（引用没变就只比一次），
//     手里不是、也没有标记 / 减速 / 推动 / 待处理在跑时到这里就返回（§4.12：关着时每帧 O(1)）。
// 开火与挥砍不订阅官方静态事件（计划 13.4 新的全局订阅只许 AIMainBrain.OnSoundSpawned）：枪看弹匣数变少、近战看官方攻击动作
//   CA_Attack.Running 的上升沿，只在手里是百兽志武器时看。
// 拉近与击退经官方 SetForceMoveVelocity（官方 Movement 每帧用一次就清掉，所以在推动的那几帧里每帧写；到点写一次零速收住）。
//   Boss（认法只有 IsBoss 一份：官方 isBoss（三种跟班除外）、地图版 Boss、标记为假的那几位、巢穴主）不吃拉近 / 钉住 / 击退，减速减半；巢穴主的身体本来就由 BestiaryLairs 每帧推着走，这里不碰。
// 减速与钉住挂在被打者的 WalkSpeed / RunSpeed 上（PercentageMultiply，钉住是 −1），经 RuntimeStatModifierTracker 记账，到点、
//   目标倒下、换图、模块卸载都摘掉。合并照习性层的 BestiaryAbilityRules.MergeSlow（取更强的比例与更晚的截止）。
// 岚染那一档电走官方「触电」状态（Health.AddBuff → CharacterMainControl.AddBuff，官方按 buffResist 拦），不借百兽志招式结算
//   （BestiaryAbility 的落雷会被 PC1 的避雷桩认成雷）。连锁与溅射的伤害是主角打出的效果伤害（isFromBuffOrEffect，不再触发特性）。
// 打击感与特效只调 BestiaryHitFeel.PlayWeapon 与特效库（Bestiary/Fx/）。
// ============================================================================

using System;
using System.Collections.Generic;
using Duckov.Utilities;
using ItemStatsSystem.Stats;
using UnityEngine;

namespace BossRush
{
    internal static partial class BestiaryWeaponTraits
    {
        private const string ModifierContext = "Bestiary weapon trait";
        private const int PendingSlots = 32, SlowSlots = 12, MarkSlots = 16, ShoveSlots = 24, RecentSlots = 16, ShockSlots = 16, OverlapSlots = 32;
        /// <summary>打中后这么久内倒下算这把武器的击杀（秒）。</summary>
        private const float KillWindow = 0.6f;
        /// <summary>开火反馈之间至少隔这么久（秒）：钉枪一秒 8 发也只出 8 次小枪口烟，不会糊成一团。</summary>
        private const float FireFeelGap = 0.1f;
        private const string StatWalk = "WalkSpeed", StatRun = "RunSpeed";

        private struct Pending
        {
            internal CharacterMainControl Victim;
            internal Health Health;
            internal Vector3 Point;
            internal float Damage;
            internal int Weapon;
            internal int Trait;
            internal bool Storm, Ignited, Knock;
        }

        private sealed class Slowed
        {
            internal CharacterMainControl Who;
            /// <summary>现在挂着的比例（1 = 钉住）。</summary>
            internal float Applied;
            internal float SlowAmount, SlowUntil, Stack, StackUntil, RootUntil, RootCoolUntil;
            internal readonly List<BossRushStatModifierRecord> Records = new List<BossRushStatModifierRecord>(2);
        }

        private struct Mark
        {
            internal Health Health;
            internal float Until;
            internal int Weapon;
            internal UnityEngine.Events.UnityAction<DamageInfo> Listener;
            internal bool Killed;
            internal Vector3 Point;
        }
        private struct Shove { internal CharacterMainControl Who; internal Vector3 Velocity; internal float Until; }
        private struct Recent { internal Health Health; internal CharacterMainControl Victim; internal int Biome; internal Vector3 Point; internal float At; }
        private struct Shock { internal Health Health; internal float At; }

        private static readonly object Source = new object();
        private static readonly Pending[] pending = new Pending[PendingSlots];
        private static readonly Slowed[] slows = NewSlows();
        private static readonly Mark[] marks = new Mark[MarkSlots];
        private static readonly Shove[] shoves = new Shove[ShoveSlots];
        private static readonly Recent[] recents = new Recent[RecentSlots];
        private static readonly Shock[] shocks = new Shock[ShockSlots];
        private static readonly Collider[] overlap = new Collider[OverlapSlots];
        /// <summary>连锁这一串 / 溅射这一下挑中的（溅射最多 8 只）。</summary>
        private static readonly DamageReceiver[] picked = new DamageReceiver[8];
        private static int pendingCount, slowCount, markCount, shoveCount, recentCount, shockNext;

        private static CharacterMainControl lastMain;
        private static DuckovItemAgent heldAgent;
        private static ItemAgent_Gun heldGun;
        private static int heldTypeId, heldTrait = -1, heldMeleeTypeId, lastBullets;
        private static bool lastSwing;
        private static float lastFireFeelAt = float.NegativeInfinity;

        /// <summary>读数（F3 与全自动验收读回，不进存档）：每种特性生效次数、钉住 / 触电 / 连锁 / 溅射 / 标记增伤次数、开火 / 命中 / 击杀反馈次数。</summary>
        internal static readonly int[] TraitProcs = new int[BestiaryItemCatalog.TraitCount];
        internal static int Pins, StormShocks, ChainHits, BurstHits, MarkedHits, Pulls, FireFeels, HitFeels, KillFeels;

        /// <summary>手里那把百兽志武器的特性（-1 不是）。</summary>
        internal static int HeldTrait { get { return heldTrait; } }
        /// <summary>现在挂着的减速 / 推动 / 标记格数（全自动收尾核「都放掉了」）。</summary>
        internal static int ActiveSlows { get { return slowCount; } }
        internal static int ActiveShoves { get { return shoveCount; } }
        internal static int ActiveMarks { get { return markCount; } }

        /// <summary>官方弹丸保存了发射武器的 TypeID；命中时换过手持也要保留特性。</summary>
        internal static bool ShouldApply(int weaponTypeId)
        {
            return markCount > 0 || BestiaryGearSetEffects.HitSet >= 0 || BestiaryItemCatalog.TraitOf(weaponTypeId) >= 0;
        }

#if BOSSRUSH_DEV
        /// <summary>全自动验收用：几率一律判中（点燃、岚染触电）；验收段结束与模块卸载时复位。几率本身由夹具 TraitTests 核。</summary>
        internal static bool DevForceRolls;
#endif

        private static float Roll()
        {
#if BOSSRUSH_DEV
            if (DevForceRolls) return 0f;
#endif
            return UnityEngine.Random.value;
        }

        private static Slowed[] NewSlows()
        {
            var a = new Slowed[SlowSlots];
            for (int i = 0; i < a.Length; i++) a[i] = new Slowed();
            return a;
        }

        // ---------------- 受击前缀（热路径：不分配、不写日志、不调 Hurt） ----------------

        internal static void Apply(DamageReceiver receiver, ref DamageInfo info)
        {
            if (ReferenceEquals(receiver, null) || !(info.damageValue > 0f) || info.isFromBuffOrEffect) return;
            try
            {
                CharacterMainControl from = info.fromCharacter;
                CharacterMainControl main = CharacterMainControl.Main;
                if (from == null || main == null) return;
                if (!ReferenceEquals(from, main)) return;
                Health health = receiver.health;
                CharacterMainControl victim = health != null ? health.TryGetCharacter() : null;
                if (victim == null || ReferenceEquals(victim, main)) return;
                if (markCount > 0 && Marked(health, Time.time))
                {
                    info.damageValue = BestiaryItemCatalog.MarkedDamage(info.damageValue, true);
                    MarkedHits++;
                }
                int weapon = info.fromWeaponItemID;
                bool knock = weapon != 0 && weapon == heldMeleeTypeId && BestiaryGearSetEffects.KnockArmed;
                int trait = BestiaryItemCatalog.TraitOf(weapon);
                if (trait < 0 && !knock) return;
                bool ignited = false;
                switch (trait)
                {
                    case BestiaryItemCatalog.TraitBleed:
                        if (info.bleedChance < BestiaryItemCatalog.BleedChancePerPellet) info.bleedChance = BestiaryItemCatalog.BleedChancePerPellet;
                        TraitProcs[trait]++;
                        break;
                    case BestiaryItemCatalog.TraitIgnite:
                        if (info.buff == null && Roll() < BestiaryItemCatalog.IgniteChance)
                        {
                            info.buff = GameplayDataSettings.Buffs.Burn;
                            info.buffChance = 1f;
                            ignited = info.buff != null;
                            if (ignited) TraitProcs[trait]++;
                        }
                        break;
                    case BestiaryItemCatalog.TraitPierce:
                        info.armorPiercing += BestiaryItemCatalog.PitchforkArmorPiercing;
                        TraitProcs[trait]++;
                        break;
                }
                if (pendingCount >= PendingSlots) return;
                pending[pendingCount++] = new Pending
                {
                    Victim = victim, Health = health, Point = info.damagePoint, Damage = info.damageValue, Weapon = weapon, Trait = trait,
                    Storm = trait >= 0 && BestiaryItemCatalog.IsStormGear(weapon), Ignited = ignited, Knock = knock,
                };
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(BestiaryItems.LogPrefix + "[WARNING] 武器特性判定失败，按原伤害: " + e.Message);
            }
        }

        private static bool Marked(Health health, float now)
        {
            for (int i = 0; i < markCount; i++)
                if (ReferenceEquals(marks[i].Health, health)) return now < marks[i].Until;
            return false;
        }

        // ---------------- 每帧 ----------------

        internal static void Frame(float now)
        {
            CharacterMainControl main = CharacterMainControl.Main;
            if (!ReferenceEquals(main, lastMain))
            {
                // 换图（官方每次进图重建主角）或主角没了：上一张图的标记、减速、推动、待处理全部作废。
                ClearRuntime();
                lastMain = main;
            }
            PollHeld(main, now);
            StormFrame(main, now);
            if (pendingCount == 0 && slowCount == 0 && shoveCount == 0 && recentCount == 0 && markCount == 0) return;
            try
            {
                for (int i = 0; i < pendingCount; i++)
                {
                    Pending p = pending[i];
                    pending[i] = default(Pending);
                    Process(p, main, now);
                }
                pendingCount = 0;
                FrameSlows(now);
                FrameShoves(now);
                FrameRecents(now, main);
                FrameMarks(now);
            }
            catch (Exception e)
            {
                pendingCount = 0;
                ModBehaviour.DevLog(BestiaryItems.LogPrefix + "[WARNING] 武器特性每帧处理失败: " + e.Message);
            }
        }

        private static void PollHeld(CharacterMainControl main, float now)
        {
            DuckovItemAgent agent = main != null ? main.CurrentHoldItemAgent : null;
            if (!ReferenceEquals(agent, heldAgent))
            {
                heldAgent = agent;
                heldGun = agent as ItemAgent_Gun;
                heldTypeId = agent != null && agent.Item != null ? agent.Item.TypeID : 0;
                heldMeleeTypeId = agent is ItemAgent_MeleeWeapon ? heldTypeId : 0;
                heldTrait = BestiaryItemCatalog.TraitOf(heldTypeId);
                lastBullets = heldGun != null ? heldGun.BulletCount : 0;
                lastSwing = false;
                StormSwitch(main, heldTypeId);
            }
            if (heldTrait < 0 || agent == null) return;
            try
            {
                bool fired = false;
                if (heldGun != null)
                {
                    int bullets = heldGun.BulletCount;
                    fired = bullets < lastBullets && !heldGun.IsReloading();
                    lastBullets = bullets;
                }
                else
                {
                    CA_Attack attack = main.attackAction;
                    bool swing = attack != null && attack.Running;
                    fired = swing && !lastSwing;
                    lastSwing = swing;
                }
                StormHeld(main, now, fired);
                if (!fired || now - lastFireFeelAt < FireFeelGap) return;
                lastFireFeelAt = now;
                Vector3 dir = main.CurrentAimDirection;
                Transform muzzle = heldGun != null ? heldGun.muzzle : null;
                Vector3 at = muzzle != null ? muzzle.position : main.transform.position + Vector3.up * BestiaryAbilityFx.BodyLift + dir * 0.6f;
                FireFeels++;
                BestiaryHitFeel.PlayWeapon(heldTrait, BestiaryHitFeel.WeaponFire, at, dir, main, null);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(BestiaryItems.LogPrefix + "[WARNING] 开火反馈失败: " + e.Message);
            }
        }

        private static void Process(Pending p, CharacterMainControl main, float now)
        {
            CharacterMainControl victim = p.Victim;
            Health h = p.Health;
            if (victim == null || h == null || main == null) return;
            bool dead = h.IsDead;
            bool boss = IsBoss(victim);
            Vector3 from = main.transform.position;
            Vector3 to = victim.transform.position;
            Vector3 away = new Vector3(to.x - from.x, 0f, to.z - from.z);
            Vector3 dir = away.sqrMagnitude > 1e-4f ? away.normalized : main.CurrentAimDirection;
            if (p.Knock && !dead) BestiaryGearSetEffects.OnMeleeHit(victim, dir, boss, now);
            if (p.Trait < 0) return;
            switch (p.Trait)
            {
                case BestiaryItemCatalog.TraitPin:
                    if (!dead) PinHit(victim, boss, now, p.Point);
                    break;
                case BestiaryItemCatalog.TraitIgnite:
                    if (p.Ignited) BestiaryAbilityFx.HitPuff(p.Point, BestiaryFxStyle.Fire);
                    break;
                case BestiaryItemCatalog.TraitPull:
                    if (!dead && BestiaryItemCatalog.TakesControl(boss))
                    {
                        float travel = BestiaryItemCatalog.PullTravel(away.magnitude);
                        if (travel > 0.05f)
                        {
                            StartShove(victim, -dir * BestiaryItemCatalog.PullSpeed, now + travel / BestiaryItemCatalog.PullSpeed);
                            if (p.Storm && heldTypeId == p.Weapon && lineOwner == main)
                            {
                                hooked = victim;
                                pulledAt = now;
                                pullDistance = travel;
                            }
                            Pulls++;
                            TraitProcs[p.Trait]++;
                            Vector3 lift = Vector3.up * BestiaryAbilityFx.BodyLift;
                            BestiaryAbilityFx.Beam(from + lift, to + lift, BestiaryFxStyle.Water);
                        }
                    }
                    break;
                case BestiaryItemCatalog.TraitMark:
                    if (!dead && AddMark(h, now + BestiaryItemCatalog.MarkSeconds, p.Storm ? p.Weapon : 0)) BestiaryAbilityFx.HitPuff(p.Point, BestiaryFxStyle.Acid);
                    TraitProcs[p.Trait]++;
                    break;
                case BestiaryItemCatalog.TraitFrost:
                    if (!dead)
                    {
                        Slowed s = SlotFor(victim);
                        if (s != null)
                        {
                            MergeSlow(s, BestiaryItemCatalog.ScaledSlow(BestiaryItemCatalog.FrostSlow, boss), now + BestiaryItemCatalog.FrostSlowSeconds, now);
                            TraitProcs[p.Trait]++;
                        }
                    }
                    break;
                case BestiaryItemCatalog.TraitChain:
                    if (!p.Storm) Chain(p, main, now);
                    else
                    {
                        var gear = MoonwatchRuntimeModule.Gear;
                        var electric = GameplayDataSettings.Buffs.Electric;
                        bool wet = victim.BodyInWater || victim.HeadInWater || victim.Swimming || gear != null && gear.Soaked(victim);
                        if (StormWeaponRhythm.Conducts(wet, electric && victim.HasBuff(electric.ID)))
                        {
                            int before = ChainHits;
                            Chain(p, main, now);
                            if (ChainHits > before) StormMoveUses[p.Trait]++;
                        }
                    }
                    break;
                case BestiaryItemCatalog.TraitBurst:
                    Burst(p, main);
                    break;
            }
            if (p.Storm && !dead && BestiaryItemCatalog.StormShocks(Roll(), LastShockAt(h), now))
            {
                Duckov.Buffs.Buff electric = GameplayDataSettings.Buffs.Electric;
                if (electric != null)
                {
                    h.AddBuff(electric, main, p.Weapon);
                    NoteShock(h, now);
                    StormShocks++;
                    BestiaryAbilityFx.HitPuff(p.Point, BestiaryFxStyle.Lightning);
                }
            }
            // 这一下已经打倒了：命中反馈让给击杀（同一只 0.05 秒内的粒子与声音会被合并，先出命中就把击杀吞了）。
            if (!dead)
            {
                HitFeels++;
                BestiaryHitFeel.PlayWeapon(p.Trait, BestiaryHitFeel.WeaponHit, p.Point, dir, main, victim);
            }
            NoteRecent(h, victim, p.Trait, p.Point, now);
        }

        /// <summary>
        /// 玩家武器「认谁是 Boss」只有这一份（owner 2026-12-25 定统一）：官方首领标记（三种跟班除外，IsFlaggedMinion）、地图版 Boss、标记为假的那几位（IsUnflaggedBoss）、
        /// 巢穴主（家族 slot = lair）。百兽志武器的拉近 / 钉住 / 减速打折、套装击退、岚式武器的推拉直接问它；
        /// 断界戟、龙王枪奇点、望月川水枪和闸刀经 ImmuneToPlayerDisplacement 问它。调用方只有玩家武器这一类，掉落、图鉴、任务不读它。
        /// 不看血条的 Boss 图标：天空岛和望月川的普通守备借官方首领的身子刷出来，标记关了、图标还在，看图标会把小兵也算进来。
        /// </summary>
        internal static bool IsBoss(CharacterMainControl c)
        {
            if (c.characterPreset != null && c.characterPreset.isBoss && !IsFlaggedMinion(c.characterPreset.nameKey)) return true;
            if (BestiaryMapBossLoot.Owns(c)) return true;
            if (IsUnflaggedBoss(c.characterPreset)) return true;
            return IsLairLord(c);
        }

        /// <summary>巢穴主（家族 slot = lair）。它克隆官方熊预设，不带 Boss 标记也不带 Boss 图标，只能按家族认；星阙、折月的击退和龙王枪奇点的拽靠这个跳过它。</summary>
        internal static bool IsLairLord(CharacterMainControl c)
        {
            BestiaryMember m = c.GetComponent<BestiaryMember>();
            if (m == null || m.Ecology == null) return false;
            BestiaryFamily family = m.Ecology.FamilyOf(m);
            return family != null && family.Slot == BestiarySlot.Lair;
        }

        /// <summary>
        /// 官方给三种跟班也挂了首领标记：矮鸭的雇佣兵（60 血）、噗咙噗咙的噗咙（84）、落单的蝇蝇队员（85）。它们按小怪算（owner 2026-12-25 选）。
        /// 按名字键认：Mode E / F 克隆预设会改资源名，名字键不变；挂着标记又用这三个键的官方预设各只有一个。
        /// </summary>
        private static bool IsFlaggedMinion(string key)
        {
            return key == "Cname_Usec" || key == "Cname_StormBoss1_Child" || key == "Cname_Boss_Fly_Alone";
        }

        // 官方 156 个预设里，带 Boss 图标却没有首领标记的只有两个（2026-12-25 从游戏文件读的）。
        // 观测者（EnemyPreset_Snow_Raider）按名字键认：Mode E / F 会把预设克隆一份挂回去，资源名多出 (Clone)，名字键不变。
        // 另一个的名字键是空的，只能按预设资源名认；键空着的进不了 Mode E / F 的池子，遇不到克隆。
        private const string OfficialObserverKey = "Cname_RaiderIce";
        private const string OfficialLittleBossPreset = "EnemyPreset_LittleBoss";
        // 丧尸模式 Boss 展示预设的名字键前缀（ZombieModeBossVisuals.Initialize 里拼的那一个）；普通丧尸和精英没有展示预设。
        // 两边的字面量由 BossDisplacementImmunityGuard 对齐。
        private const string ZombieBossKeyPrefix = "BossRush_ZombieMode_Boss_";

        /// <summary>
        /// 首领标记可能是假的那几位 Boss：Mod 里的幽灵女巫、龙裔遗族、焚天龙皇、丧尸模式 Boss 和官方的观测者按各自的名字键认；
        /// 官方 LittleBoss 没有名字键，按预设资源名认。
        /// </summary>
        private static bool IsUnflaggedBoss(CharacterRandomPreset preset)
        {
            if (preset == null) return false;
            string key = preset.nameKey;
            // 键空着才读资源名：preset.name 每读一次就分配一个字符串，望月和锚链炮每帧对每个目标都问。
            if (string.IsNullOrEmpty(key)) return preset.name == OfficialLittleBossPreset;
            return key == OfficialObserverKey || key == PhantomWitchConfig.BossNameKey || key == DragonDescendantConfig.BOSS_NAME_KEY
                || key == DragonKingConfig.BossNameKey || key.StartsWith(ZombieBossKeyPrefix, StringComparison.Ordinal);
        }

        /// <summary>
        /// 玩家武器搬不动、也定不住的目标：Boss 和巢穴主（owner 2026-12-25 定）。断界戟的挑飞和拉扯、龙王枪奇点的拽、
        /// 望月川水枪的冲退和定住、闸刀的电击硬直都问这一个函数。名字叫 Displacement，定住和硬直也归它管，别处不要另写一份。
        /// 认谁是 Boss 只有 IsBoss 一份，这里只多一道空判断。伤害、灼烧不归它管；减速由各武器自己按 IsBoss 打折。
        /// </summary>
        internal static bool ImmuneToPlayerDisplacement(CharacterMainControl c)
        {
            return c != null && IsBoss(c);
        }

        // ---------------- 钉枪与冰霜狙：减速、钉住 ----------------

        private static void PinHit(CharacterMainControl victim, bool boss, float now, Vector3 point)
        {
            Slowed s = SlotFor(victim);
            if (s == null) return;
            s.Stack = BestiaryItemCatalog.PinStack(s.Stack, s.StackUntil, now);
            s.StackUntil = now + BestiaryItemCatalog.PinSlowSeconds;
            MergeSlow(s, BestiaryItemCatalog.ScaledSlow(s.Stack, boss), now + BestiaryItemCatalog.PinSlowSeconds, now);
            TraitProcs[BestiaryItemCatalog.TraitPin]++;
            if (!BestiaryItemCatalog.PinTriggers(s.Stack, boss, s.RootCoolUntil, now)) return;
            s.RootUntil = now + BestiaryItemCatalog.PinRootSeconds;
            s.RootCoolUntil = now + BestiaryItemCatalog.PinCooldownSeconds;
            s.Stack = 0f;
            Pins++;
            BestiaryAbilityFx.HitPuff(point, BestiaryFxStyle.Tape);
        }

        private static void MergeSlow(Slowed s, float amount, float until, float now)
        {
            float merged, mergedUntil;
            BestiaryAbilityRules.MergeSlow(s.SlowAmount, s.SlowUntil, now, amount, until, out merged, out mergedUntil);
            s.SlowAmount = merged;
            s.SlowUntil = mergedUntil;
        }

        private static Slowed SlotFor(CharacterMainControl who)
        {
            Slowed free = null;
            for (int i = 0; i < slows.Length; i++)
            {
                Slowed s = slows[i];
                if (ReferenceEquals(s.Who, who)) return s;
                if (free == null && ReferenceEquals(s.Who, null)) free = s;
            }
            if (free == null) return null;
            free.Who = who;
            free.Applied = 0f;
            free.SlowAmount = free.SlowUntil = free.Stack = free.StackUntil = free.RootUntil = free.RootCoolUntil = 0f;
            slowCount++;
            return free;
        }

        private static void FrameSlows(float now)
        {
            if (slowCount == 0) return;
            for (int i = 0; i < slows.Length; i++)
            {
                Slowed s = slows[i];
                if (ReferenceEquals(s.Who, null)) continue;
                CharacterMainControl who = s.Who;
                Health h = who != null ? who.Health : null;
                bool gone = who == null || h == null || h.IsDead;
                float want = gone ? 0f : now < s.RootUntil ? 1f : now < s.SlowUntil ? s.SlowAmount : 0f;
                if (Math.Abs(want - s.Applied) > 1e-4f)
                {
                    RuntimeStatModifierTracker.RemoveAll(s.Records, ModifierContext);
                    if (want > 0f)
                    {
                        RuntimeStatModifierTracker.TryAdd(who, StatWalk, -want, Source, s.Records, ModifierContext, ModifierType.PercentageMultiply);
                        RuntimeStatModifierTracker.TryAdd(who, StatRun, -want, Source, s.Records, ModifierContext, ModifierType.PercentageMultiply);
                    }
                    s.Applied = want;
                }
                // 叠层与冷却也过了才放掉这一格（冷却里还要记得「刚钉过」）。
                if (gone || (want <= 0f && now >= s.StackUntil && now >= s.RootCoolUntil)) Release(s);
            }
        }

        private static void Release(Slowed s)
        {
            RuntimeStatModifierTracker.RemoveAll(s.Records, ModifierContext);
            s.Who = null;
            s.Applied = 0f;
            slowCount--;
        }

        // ---------------- 鱼叉拉近与套装击退：官方强制移动 ----------------

        /// <summary>推 who 一段：until 之前每帧按 velocity 走（官方 SetForceMoveVelocity 用一次就清），到点写一次零速收住。</summary>
        internal static void StartShove(CharacterMainControl who, Vector3 velocity, float until)
        {
            if (who == null) return;
            velocity.y = 0f;
            for (int i = 0; i < shoveCount; i++)
            {
                if (!ReferenceEquals(shoves[i].Who, who)) continue;
                shoves[i].Velocity = velocity;
                shoves[i].Until = until;
                return;
            }
            if (shoveCount >= ShoveSlots) return;
            shoves[shoveCount++] = new Shove { Who = who, Velocity = velocity, Until = until };
        }

        private static void FrameShoves(float now)
        {
            for (int i = shoveCount - 1; i >= 0; i--)
            {
                CharacterMainControl who = shoves[i].Who;
                Health h = who != null ? who.Health : null;
                bool live = who != null && h != null && !h.IsDead && who.movementControl != null;
                if (live && now < shoves[i].Until)
                {
                    who.SetForceMoveVelocity(shoves[i].Velocity);
                    continue;
                }
                if (live) who.SetForceMoveVelocity(Vector3.zero);
                shoves[i] = shoves[--shoveCount];
                shoves[shoveCount] = default(Shove);
            }
        }

        // ---------------- 注射枪：标记 ----------------

        /// <summary>标上（或续上）；返回 true 表示是新标上的（出一次特效）。满了顶掉最早到期的那个。</summary>
        private static void Unmark(int i)
        {
            var m = marks[i];
            marks[i] = default(Mark);
            if (m.Health && m.Listener != null && m.Health.OnDeadEvent != null)
                m.Health.OnDeadEvent.RemoveListener(m.Listener);
        }

        private static void ArmMark(int index, Health h, int weapon)
        {
            if (weapon == 0 || marks[index].Listener != null || h.OnDeadEvent == null) return;
            marks[index].Weapon = weapon;
            marks[index].Listener = delegate(DamageInfo info)
            {
                if (!ReferenceEquals(info.fromCharacter, lastMain) || !lastMain) return;
                for (int i = 0; i < markCount; i++)
                {
                    if (!ReferenceEquals(marks[i].Health, h) || Time.time >= marks[i].Until) continue;
                    marks[i].Point = h.transform.position;
                    marks[i].Killed = true;
                    break;
                }
            };
            h.OnDeadEvent.AddListener(marks[index].Listener);
        }

        private static bool AddMark(Health h, float until, int weapon)
        {
            for (int i = 0; i < markCount; i++)
            {
                if (!ReferenceEquals(marks[i].Health, h)) continue;
                if (marks[i].Killed) return false;
                if (weapon != 0 || marks[i].Weapon == 0)
                {
                    if (until > marks[i].Until) marks[i].Until = until;
                    ArmMark(i, h, weapon);
                }
                return false;
            }
            int slot = markCount;
            if (markCount >= MarkSlots)
            {
                slot = 0;
                for (int i = 1; i < MarkSlots; i++) if (marks[i].Until < marks[slot].Until) slot = i;
            }
            else markCount++;
            Unmark(slot);
            marks[slot] = new Mark { Health = h, Until = until };
            ArmMark(slot, h, weapon);
            return true;
        }

        private static void FrameMarks(float now)
        {
            for (int i = markCount - 1; i >= 0; i--)
            {
                Health h = marks[i].Health;
                if (!marks[i].Killed && h != null && !h.IsDead && now < marks[i].Until) continue;
                Mark mark = marks[i];
                Unmark(i);
                marks[i] = marks[--markCount];
                marks[markCount] = default(Mark);
                if (mark.Killed && lastMain && lastMain.Health && !lastMain.Health.IsDead)
                {
                    MakeZone(mark.Weapon, mark.Point, BestiaryFxStyle.Acid, 2.6f, 3.6f, 14f, now);
                    StormMoveUses[BestiaryItemCatalog.TraitMark]++;
                }
            }
        }

        // ---------------- 电弧手枪：连锁；浮石投掷器：落点溅射 ----------------

        private static void Chain(Pending p, CharacterMainControl main, float now)
        {
            int count = 0;
            Vector3 at = p.Point;
            for (int jump = 0; jump < BestiaryItemCatalog.ChainJumps; jump++)
            {
                DamageReceiver next = Nearest(at, BestiaryItemCatalog.ChainRadius, main, p.Health, count);
                if (next == null) break;
                picked[count++] = next;
                CharacterMainControl c = next.health.TryGetCharacter();
                Vector3 to = c != null ? c.transform.position + Vector3.up * BestiaryAbilityFx.BodyLift : at;
                BestiaryAbilityFx.Beam(at, to, BestiaryFxStyle.Lightning);
                Hurt(next, main, BestiaryItemCatalog.ChainDamage(p.Damage, jump), to, at, p.Weapon, true);
                ChainHits++;
                at = to;
            }
            for (int i = 0; i < picked.Length; i++) picked[i] = null;
            if (count > 0) TraitProcs[BestiaryItemCatalog.TraitChain]++;
        }

        private static void Burst(Pending p, CharacterMainControl main)
        {
            BestiaryAbilityFx.Impact(p.Point, BestiaryFxStyle.Glass, BestiaryItemCatalog.BurstRadius);
            int n = Physics.OverlapSphereNonAlloc(p.Point, BestiaryItemCatalog.BurstRadius, overlap, GameplayDataSettings.Layers.damageReceiverLayerMask);
            int hits = 0;
            for (int i = 0; i < n && hits < picked.Length; i++)
            {
                DamageReceiver receiver = EnemyReceiver(overlap[i], main);
                if (receiver == null || ReferenceEquals(receiver.health, p.Health) || AlreadyPicked(receiver.health, hits)) continue;
                picked[hits++] = receiver;
            }
            for (int i = 0; i < n; i++) overlap[i] = null;
            // 先挑齐再结算：Hurt 可能让别的东西（官方掉落、亡语）动到碰撞体，挑的时候不夹着结算。
            for (int i = 0; i < hits; i++)
            {
                DamageReceiver receiver = picked[i];
                picked[i] = null;
                if (receiver == null || receiver.health == null || receiver.health.IsDead) continue;
                CharacterMainControl c = receiver.health.TryGetCharacter();
                Vector3 to = c != null ? c.transform.position + Vector3.up * BestiaryAbilityFx.BodyLift : p.Point;
                Hurt(receiver, main, BestiaryItemCatalog.BurstDamage(p.Damage), to, p.Point, p.Weapon, false);
                BurstHits++;
            }
            TraitProcs[BestiaryItemCatalog.TraitBurst]++;
        }

        private static bool AlreadyPicked(Health h, int hits)
        {
            for (int i = 0; i < hits; i++) if (picked[i] != null && ReferenceEquals(picked[i].health, h)) return true;
            return false;
        }

        /// <summary>at 周围 radius 内最近的、和主角敌对、活着、还没被这一串挑过的那只。</summary>
        private static DamageReceiver Nearest(Vector3 at, float radius, CharacterMainControl main, Health primary, int pickedCount)
        {
            int n = Physics.OverlapSphereNonAlloc(at, radius, overlap, GameplayDataSettings.Layers.damageReceiverLayerMask);
            DamageReceiver best = null;
            float bestD2 = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                Collider col = overlap[i];
                overlap[i] = null;
                DamageReceiver receiver = EnemyReceiver(col, main);
                if (receiver == null || ReferenceEquals(receiver.health, primary) || AlreadyPicked(receiver.health, pickedCount)) continue;
                float d2 = (col.transform.position - at).sqrMagnitude;
                if (d2 < bestD2) { bestD2 = d2; best = receiver; }
            }
            return best;
        }

        private static DamageReceiver EnemyReceiver(Collider col, CharacterMainControl main)
        {
            if (col == null) return null;
            DamageReceiver r = col.GetComponent<DamageReceiver>();
            Health h = r != null ? r.health : null;
            if (h == null || h.IsDead) return null;
            CharacterMainControl c = h.TryGetCharacter();
            if (c == null || ReferenceEquals(c, main) || !Team.IsEnemy(main.Team, c.Team)) return null;
            return r;
        }

        /// <summary>主角打出的效果伤害：照官方受击（护甲照算），标成效果伤害，不再触发特性；连锁带电。</summary>
        private static void Hurt(DamageReceiver receiver, CharacterMainControl main, float damage, Vector3 at, Vector3 from, int weapon, bool electric)
        {
            if (!(damage > 0f)) return;
            DamageInfo info = new DamageInfo(main);
            info.damageValue = damage;
            info.isFromBuffOrEffect = true;
            info.fromWeaponItemID = weapon;
            info.damagePoint = at;
            Vector3 normal = at - from;
            normal.y = 0f;
            info.damageNormal = normal.sqrMagnitude > 1e-4f ? normal.normalized : Vector3.forward;
            if (electric) info.AddElementFactor(ElementTypes.electricity, 1f);
            receiver.Hurt(info);
        }

        // ---------------- 岚染触电冷却、击杀反馈 ----------------

        private static float LastShockAt(Health h)
        {
            for (int i = 0; i < ShockSlots; i++) if (ReferenceEquals(shocks[i].Health, h)) return shocks[i].At;
            return float.NegativeInfinity;
        }

        private static void NoteShock(Health h, float now)
        {
            for (int i = 0; i < ShockSlots; i++)
                if (ReferenceEquals(shocks[i].Health, h)) { shocks[i].At = now; return; }
            shocks[shockNext] = new Shock { Health = h, At = now };
            shockNext = (shockNext + 1) % ShockSlots;
        }

        private static void NoteRecent(Health h, CharacterMainControl victim, int biome, Vector3 point, float now)
        {
            for (int i = 0; i < recentCount; i++)
            {
                if (!ReferenceEquals(recents[i].Health, h)) continue;
                recents[i].Biome = biome;
                recents[i].Point = point;
                recents[i].At = now;
                return;
            }
            if (recentCount >= RecentSlots) return;
            recents[recentCount++] = new Recent { Health = h, Victim = victim, Biome = biome, Point = point, At = now };
        }

        private static void FrameRecents(float now, CharacterMainControl main)
        {
            for (int i = recentCount - 1; i >= 0; i--)
            {
                Health h = recents[i].Health;
                bool killed = h != null && h.IsDead;
                if (!killed && h != null && now - recents[i].At < KillWindow) continue;
                if (killed && now - recents[i].At < KillWindow)
                {
                    KillFeels++;
                    CharacterMainControl victim = recents[i].Victim;
                    Vector3 dir = main != null && victim != null ? victim.transform.position - main.transform.position : Vector3.forward;
                    BestiaryHitFeel.PlayWeapon(recents[i].Biome, BestiaryHitFeel.WeaponKill, recents[i].Point, dir, main, victim);
                }
                recents[i] = recents[--recentCount];
                recents[recentCount] = default(Recent);
            }
        }

        // ---------------- 清理 ----------------

        /// <summary>换图 / 主角没了：摘掉所有减速，推动、标记、待处理、击杀记录全部清空。读数不清（全自动按差值读）。</summary>
        private static void ClearRuntime()
        {
            for (int i = 0; i < slows.Length; i++)
            {
                if (ReferenceEquals(slows[i].Who, null)) continue;
                RuntimeStatModifierTracker.RemoveAll(slows[i].Records, ModifierContext);
                slows[i].Who = null;
                slows[i].Applied = 0f;
            }
            slowCount = 0;
            for (int i = 0; i < shoveCount; i++)
            {
                CharacterMainControl who = shoves[i].Who;
                try { if (who != null && who.movementControl != null) who.SetForceMoveVelocity(Vector3.zero); }
                catch (Exception e) { ModBehaviour.DevLog(BestiaryItems.LogPrefix + "[WARNING] 收推动失败: " + e.Message); }
                shoves[i] = default(Shove);
            }
            shoveCount = 0;
            for (int i = 0; i < PendingSlots; i++) pending[i] = default(Pending);
            for (int i = 0; i < markCount; i++) Unmark(i);
            ClearStorm();
            for (int i = 0; i < RecentSlots; i++) recents[i] = default(Recent);
            for (int i = 0; i < ShockSlots; i++) shocks[i] = default(Shock);
            for (int i = 0; i < OverlapSlots; i++) overlap[i] = null;
            pendingCount = markCount = recentCount = shockNext = 0;
            heldAgent = null;
            heldGun = null;
            heldTypeId = heldMeleeTypeId = lastBullets = 0;
            heldTrait = -1;
            lastSwing = false;
        }

        /// <summary>BestiaryRuntimeModule.OnDestroy：模组卸载时全部还原。</summary>
        internal static void ResetStaticCaches()
        {
            ClearRuntime();
            lastMain = null;
            lastFireFeelAt = float.NegativeInfinity;
#if BOSSRUSH_DEV
            DevForceRolls = false;
#endif
        }
    }
}
