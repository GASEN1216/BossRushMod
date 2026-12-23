// ============================================================================
// BestiaryHitFeel.cs - 百兽志打击感的统一入口（计划 6.14，P2 包；表现那一半在 Bestiary/Fx/BestiaryHitFx.cs）
// ============================================================================
// 各包只调 Play：给场合、档位、位置、方向、材质、攻击者、被打者（自制身体再给身体），
//   这里按 6.14 的两张表把受击闪、受击抖动、命中粒子、局部顿帧、击退与硬直、震屏、声音、地面留痕配齐。
//   每个场合用哪几种手段写死在 SceneMeans，和 Assets/Data/BestiaryFxManifest.json 的 hitFeel 同序同义（守卫逐条比对）。
// 分工：碰角色的两样（局部顿帧、击退）在这里做；粒子、声音、震屏、留痕交给特效库 BestiaryHitFx（特效库不碰角色，守卫 G）。
// 不许：写全局时间（顿帧只把攻击者和被打者两只的 Animator 停一下）、拉近镜头、慢动作。
//   Animator 取官方动画控制组件的公开字段（它和 CharacterModel 挂在同一个物体上，官方自己就是 GetComponent<CharacterModel>()），不做子层级查找。
// 合并：同一个目标 0.05 秒内的粒子与声音合成一次；震屏 0.15 秒内只取最强的一下，不叠加。
// 每帧：BestiaryRuntimeModule.OnUpdate 调 Frame，没有顿帧 / 推力在跑时只判两个计数；
//   Clear 在出图与模块销毁时把停住的 Animator 与推力全部还原。
// 玩家受击的画面效果交给官方 PlayerHurtVisual（玩家在设置里关了就不出），这里不另加；伤害数字照官方。
// 官方角色模型的受击闪官方已有（HurtVisual）；自制身体（巢穴主、群飞、风痕）不是官方模型，经 IBestiaryHitBody 自己闪、自己抖。
// ============================================================================

using System;
using UnityEngine;

namespace BossRush
{
    /// <summary>6.14 的三档力度。</summary>
    internal enum BestiaryHitTier { Light = 0, Medium, Heavy }

    /// <summary>命中粒子与声音按材质分。</summary>
    internal enum BestiaryHitMaterial { Flesh = 0, Metal, Mud, Ice, Electric }

    /// <summary>6.14「哪里要」那张表的 16 个场合，顺序与登记表 hitFeel 一致。</summary>
    internal enum BestiaryHitScene
    {
        PlayerHitsMinion = 0, HeadshotKill, BreakInterrupt, KillEliteRare, KillLairBoss, SplitExplodeDeath,
        MinionHitsPlayer, HeavyHitsPlayer, StatusOnPlayer, BiomeWeapons, MeleePitchfork, ConsumableEffect,
        SignatureMoves, WorldNodes, CodexStamp, MonsterVsMonster,
    }

    /// <summary>自制身体（不是官方角色模型）接受击闪、受击抖动与硬直。</summary>
    internal interface IBestiaryHitBody
    {
        void Flash(BestiaryHitTier tier);
        void Shake(Vector3 direction, BestiaryHitTier tier);
        void Stagger(float seconds);
    }

    internal static class BestiaryHitFeel
    {
        // ---------------- 手段（6.14 第一张表的九种） ----------------

        internal const int MeanFlash = 1, MeanBodyShake = 2, MeanParticles = 4, MeanHitStop = 8, MeanKnock = 16,
            MeanCameraShake = 32, MeanSound = 64, MeanGroundMark = 128, MeanDamageNumber = 256;

        /// <summary>与 SceneMeans 的位一一对应的中文名（登记表 means 用这些字）。</summary>
        internal static readonly string[] MeanNames = { "受击闪", "受击抖动", "命中粒子", "局部顿帧", "击退与硬直", "震屏", "声音", "地面留痕", "伤害数字" };

        /// <summary>登记表 hitFeel 的 id，与 BestiaryHitScene 同序。</summary>
        internal static readonly string[] SceneIds =
        {
            "player_hits_minion", "headshot_kill", "break_interrupt", "kill_elite_rare", "kill_lair_boss", "split_explode_death",
            "minion_hits_player", "heavy_hits_player", "status_on_player", "biome_weapons", "melee_pitchfork", "consumable_effect",
            "signature_moves", "world_nodes", "codex_stamp", "monster_vs_monster",
        };

        /// <summary>每个场合用哪几种手段（登记表 hitFeel.means，守卫逐条比对）。</summary>
        internal static readonly int[] SceneMeans =
        {
            MeanFlash | MeanBodyShake | MeanParticles | MeanSound,          // 玩家打中普通怪
            MeanSound | MeanFlash,                                          // 爆头击杀
            MeanParticles | MeanHitStop | MeanKnock | MeanSound,            // 打断与破防
            MeanParticles | MeanHitStop | MeanSound,                        // 打倒精英与稀有
            MeanHitStop | MeanCameraShake | MeanParticles | MeanSound,      // 打倒巢穴主与 Boss
            MeanParticles | MeanSound,                                      // 分裂、自爆、亡语
            MeanParticles | MeanSound,                                      // 怪的普通招式打中玩家
            MeanCameraShake | MeanKnock | MeanGroundMark | MeanSound,       // 头目重招打中玩家
            MeanParticles | MeanSound,                                      // 状态加到玩家身上
            MeanParticles | MeanSound | MeanFlash,                          // 群系武器
            MeanHitStop | MeanParticles | MeanSound,                        // 近战与草叉
            MeanParticles | MeanSound,                                      // 消耗品生效
            MeanParticles | MeanSound | MeanHitStop,                        // 招牌动作
            MeanCameraShake | MeanSound,                                    // 岚潮、兽潮、斥候这类节点
            MeanSound,                                                      // 页签点亮、旗帜落印、蓝图录入
            MeanParticles,                                                  // 怪打怪
        };

        // ---------------- 力度（6.14 第一张表） ----------------

        internal const float MergeSeconds = 0.05f;
        internal const float HitStopMedium = 0.05f, HitStopHeavy = 0.1f, StaggerMedium = 0.2f, StaggerHeavy = 0.35f;
        internal const float KnockSpeed = 7f, KnockSeconds = 0.12f;

        private const int RecentSlots = 16, StopSlots = 8, KnockSlots = 4;

        private struct Stop { internal Animator Animator; internal float Speed; internal float Until; }
        private struct Knock { internal CharacterMainControl Character; internal float Until; }

        private static readonly int[] recentTarget = new int[RecentSlots];
        private static readonly float[] recentAt = new float[RecentSlots];
        private static readonly Stop[] stops = new Stop[StopSlots];
        private static readonly Knock[] knocks = new Knock[KnockSlots];
        private static int recentNext, stopCount, knockCount;

        /// <summary>读数（F3 与全自动验收读回）：累计反馈次数、被合并的次数、最近一次停顿时长；震屏读数在 BestiaryHitFx。</summary>
        internal static int FeedbackCount, MergedCount;
        internal static float LastStopSeconds;

        // ---------------- 纯判据 ----------------

        internal static bool Uses(BestiaryHitScene scene, int mean)
        {
            int i = (int)scene;
            return i >= 0 && i < SceneMeans.Length && (SceneMeans[i] & mean) != 0;
        }

        /// <summary>6.14「怪的普通招式打中玩家」：这一下不到主角生命上限的一成给轻档，一成及以上给中档（重档留给巢穴主和 Boss 的重招）。</summary>
        internal const float PlayerHitMediumShare = 0.1f;

        internal static BestiaryHitTier PlayerHitTier(float damage, float maxHealth)
        {
            return maxHealth > 0f && damage >= maxHealth * PlayerHitMediumShare ? BestiaryHitTier.Medium : BestiaryHitTier.Light;
        }

        internal static float HitStopSeconds(BestiaryHitTier tier)
        {
            return tier == BestiaryHitTier.Heavy ? HitStopHeavy : tier == BestiaryHitTier.Medium ? HitStopMedium : 0f;
        }

        // ---------------- 入口 ----------------

        /// <summary>
        /// 打中那一下。attacker / victim 可空（落点类、界面类）；body 只给自制身体。
        /// 主角是 victim 时击退作用在主角身上（只在「头目重招打中玩家」这类带击退的场合）。
        /// </summary>
        internal static void Play(BestiaryHitScene scene, BestiaryHitTier tier, Vector3 at, Vector3 direction, BestiaryHitMaterial material,
            CharacterMainControl attacker, CharacterMainControl victim, IBestiaryHitBody body)
        {
            try
            {
                float now = Time.time;
                FeedbackCount++;
                bool merged = Merged(victim != null ? victim.GetInstanceID() : 0, now);
                if (merged) MergedCount++;
                Vector3 dir = direction.sqrMagnitude > 1e-4f ? direction.normalized : Vector3.forward;
                if (body != null)
                {
                    if (Uses(scene, MeanFlash)) body.Flash(tier);
                    if (Uses(scene, MeanBodyShake) || Uses(scene, MeanKnock)) body.Shake(dir, tier);
                }
                if (!merged && Uses(scene, MeanParticles)) BestiaryHitFx.Particles(tier, at, material);
                if (!merged && Uses(scene, MeanSound)) BestiaryHitFx.Sound(tier, at);
                if (Uses(scene, MeanHitStop))
                {
                    float stop = HitStopSeconds(tier);
                    if (stop > 0f) { HitStop(attacker, stop, now); HitStop(victim, stop, now); LastStopSeconds = stop; }
                }
                if (Uses(scene, MeanKnock) && tier != BestiaryHitTier.Light)
                {
                    if (body != null) body.Stagger(tier == BestiaryHitTier.Heavy ? StaggerHeavy : StaggerMedium);
                    if (tier == BestiaryHitTier.Heavy && victim != null && victim == CharacterMainControl.Main) Push(victim, dir, now);
                }
                if (Uses(scene, MeanCameraShake))
                {
                    CharacterMainControl main = CharacterMainControl.Main;
                    BestiaryHitFx.Shake(tier, at, dir, main != null ? main.transform.position : at, now);
                }
                if (Uses(scene, MeanGroundMark) && tier == BestiaryHitTier.Heavy) BestiaryHitFx.Mark(at);
            }
            catch (Exception) { }
        }

        /// <summary>界面上的「一下」（页签点亮、旗帜落印、蓝图录入）：一声磬，不震不停。</summary>
        internal static void PlayUi()
        {
            try
            {
                FeedbackCount++;
                CharacterMainControl main = CharacterMainControl.Main;
                BestiaryHitFx.Chime(main != null ? main.transform.position : Vector3.zero);
            }
            catch (Exception) { }
        }

        /// <summary>大型怪落招落地（owner 2026-12-02「出招要有力量感」）：冲击环、闷响、向下震屏，巢穴主重档留裂痕；不顿帧、不推人（命中主角走 HeavyHitsPlayer）。</summary>
        internal static void PlayLanding(Vector3 at, float radius, BestiaryFxStyle style, bool heavy, float now)
        {
            try
            {
                FeedbackCount++;
                CharacterMainControl main = CharacterMainControl.Main;
                BestiaryHitFx.Landing(at, radius, style, heavy, main != null ? main.transform.position : at, now);
            }
            catch (Exception) { }
        }

        // ---------------- 群系武器（PC3）：9 把 × 开火 / 命中 / 击杀 ----------------
        // 和登记表 weaponFeel 同序同档（BestiaryGearTraitsGuard 逐条比对）。6.14：开火轻、命中轻、击杀中；
        // 单发重的（霰弹、草叉、鱼叉、狙、浮石）命中给中。草叉走「近战与草叉」场合（带局部顿帧），其余走「群系武器」场合。
        // 开火不碰角色：只在枪口出一小撮风格碎屑（特效库 WeaponMuzzle），枪声归官方。

        internal const int WeaponFire = 0, WeaponHit = 1, WeaponKill = 2;
        internal static readonly string[] WeaponOccasionIds = { "fire", "hit", "kill" };

        /// <summary>按「群系下标 × 3 + 场合」排：零号区、仓库区、末班编组站、农场镇、潮闸镇、J-Lab、37 号、风暴区、天空岛。</summary>
        internal static readonly BestiaryHitTier[] WeaponFeelTiers =
        {
            BestiaryHitTier.Light, BestiaryHitTier.Medium, BestiaryHitTier.Medium,   // 锈钉霰弹枪
            BestiaryHitTier.Light, BestiaryHitTier.Light, BestiaryHitTier.Medium,    // 钉枪
            BestiaryHitTier.Light, BestiaryHitTier.Light, BestiaryHitTier.Medium,    // 信号枪
            BestiaryHitTier.Light, BestiaryHitTier.Medium, BestiaryHitTier.Medium,   // 草叉
            BestiaryHitTier.Light, BestiaryHitTier.Medium, BestiaryHitTier.Medium,   // 鱼叉枪
            BestiaryHitTier.Light, BestiaryHitTier.Light, BestiaryHitTier.Medium,    // 注射枪
            BestiaryHitTier.Light, BestiaryHitTier.Medium, BestiaryHitTier.Medium,   // 冰霜狙
            BestiaryHitTier.Light, BestiaryHitTier.Light, BestiaryHitTier.Medium,    // 电弧手枪
            BestiaryHitTier.Light, BestiaryHitTier.Medium, BestiaryHitTier.Medium,   // 浮石投掷器
        };

        /// <summary>命中粒子按材质：锈钉与钉子是金属，鱼叉与浮石是泥水碎石，冰霜狙是冰，电弧是电，其余是血肉。</summary>
        internal static readonly BestiaryHitMaterial[] WeaponMaterials =
        {
            BestiaryHitMaterial.Metal, BestiaryHitMaterial.Metal, BestiaryHitMaterial.Flesh, BestiaryHitMaterial.Flesh, BestiaryHitMaterial.Mud,
            BestiaryHitMaterial.Flesh, BestiaryHitMaterial.Ice, BestiaryHitMaterial.Electric, BestiaryHitMaterial.Mud,
        };

        /// <summary>开火那一小撮的风格。</summary>
        internal static readonly BestiaryFxStyle[] WeaponMuzzleStyles =
        {
            BestiaryFxStyle.Dust, BestiaryFxStyle.Dust, BestiaryFxStyle.Flare, BestiaryFxStyle.Wind, BestiaryFxStyle.Water,
            BestiaryFxStyle.Acid, BestiaryFxStyle.Frost, BestiaryFxStyle.Lightning, BestiaryFxStyle.Glass,
        };

        internal static BestiaryHitTier WeaponTier(int biome, int occasion)
        {
            int i = biome * 3 + occasion;
            return biome >= 0 && occasion >= WeaponFire && occasion <= WeaponKill && i < WeaponFeelTiers.Length ? WeaponFeelTiers[i] : BestiaryHitTier.Light;
        }

        internal static BestiaryHitScene WeaponScene(int biome)
        {
            return biome == BestiaryItemCatalog.MeleeWeaponBiome ? BestiaryHitScene.MeleePitchfork : BestiaryHitScene.BiomeWeapons;
        }

        /// <summary>群系武器的一下（BestiaryWeaponTraits 调）：开火只出枪口那一小撮；命中与击杀按场合表走 Play。</summary>
        internal static void PlayWeapon(int biome, int occasion, Vector3 at, Vector3 direction, CharacterMainControl attacker, CharacterMainControl victim)
        {
            if (biome < 0 || biome >= WeaponMaterials.Length || occasion < WeaponFire || occasion > WeaponKill) return;
            if (occasion == WeaponFire)
            {
                FeedbackCount++;
                BestiaryAbilityFx.WeaponMuzzle(at, direction, WeaponMuzzleStyles[biome]);
                return;
            }
            Play(WeaponScene(biome), WeaponTier(biome, occasion), at, direction, WeaponMaterials[biome], attacker, victim, null);
        }

        /// <summary>每帧：到点的顿帧恢复 Animator 速度，到点的推力归零。</summary>
        internal static void Frame(float now)
        {
            if (stopCount == 0 && knockCount == 0) return;
            for (int i = stopCount - 1; i >= 0; i--)
            {
                if (stops[i].Animator != null && now < stops[i].Until) continue;
                Resume(i);
            }
            for (int i = knockCount - 1; i >= 0; i--)
            {
                if (knocks[i].Character != null && now < knocks[i].Until) continue;
                EndPush(i);
            }
        }

        /// <summary>出图与模块销毁：停住的全部恢复，推力全部归零，合并表清空。</summary>
        internal static void Clear()
        {
            for (int i = stopCount - 1; i >= 0; i--) Resume(i);
            for (int i = knockCount - 1; i >= 0; i--) EndPush(i);
            for (int i = 0; i < RecentSlots; i++) { recentTarget[i] = 0; recentAt[i] = 0f; }
            recentNext = 0;
            BestiaryHitFx.Clear();
        }

        // ---------------- 碰角色的两样 ----------------

        private static bool Merged(int target, float now)
        {
            if (target == 0) return false;
            for (int i = 0; i < RecentSlots; i++)
                if (recentTarget[i] == target && now - recentAt[i] < MergeSeconds) return true;
            recentTarget[recentNext] = target;
            recentAt[recentNext] = now;
            recentNext = (recentNext + 1) % RecentSlots;
            return false;
        }

        /// <summary>官方角色的 Animator：动画控制组件与 CharacterModel 同一物体，取它的公开字段。</summary>
        private static Animator AnimatorOf(CharacterMainControl c)
        {
            if (c == null || c.characterModel == null) return null;
            CharacterAnimationControl_MagicBlend blend = c.characterModel.GetComponent<CharacterAnimationControl_MagicBlend>();
            if (blend != null && blend.animator != null) return blend.animator;
            CharacterAnimationControl basic = c.characterModel.GetComponent<CharacterAnimationControl>();
            return basic != null ? basic.animator : null;
        }

        /// <summary>只把挨打的那个定住一会儿（折月的快刀：怪顿一下，玩家不顿）。</summary>
        internal static void Freeze(CharacterMainControl victim, float seconds) { HitStop(victim, seconds, Time.time); }

        private static void HitStop(CharacterMainControl c, float seconds, float now)
        {
            Animator animator = AnimatorOf(c);
            if (animator == null) return;
            for (int i = 0; i < stopCount; i++)
            {
                if (stops[i].Animator != animator) continue;
                if (now + seconds > stops[i].Until) stops[i].Until = now + seconds;
                return;
            }
            if (stopCount >= StopSlots) return;
            stops[stopCount++] = new Stop { Animator = animator, Speed = animator.speed, Until = now + seconds };
            animator.speed = 0f;
        }

        private static void Resume(int i)
        {
            if (stops[i].Animator != null) stops[i].Animator.speed = stops[i].Speed;
            stops[i] = stops[--stopCount];
            stops[stopCount] = default(Stop);
        }

        private static void Push(CharacterMainControl c, Vector3 dir, float now)
        {
            Vector3 flat = new Vector3(dir.x, 0f, dir.z);
            if (flat.sqrMagnitude < 1e-4f) return;
            for (int i = 0; i < knockCount; i++)
                if (knocks[i].Character == c) { knocks[i].Until = now + KnockSeconds; c.SetForceMoveVelocity(flat.normalized * KnockSpeed); return; }
            if (knockCount >= KnockSlots) return;
            knocks[knockCount++] = new Knock { Character = c, Until = now + KnockSeconds };
            c.SetForceMoveVelocity(flat.normalized * KnockSpeed);
        }

        private static void EndPush(int i)
        {
            CharacterMainControl c = knocks[i].Character;
            if (c != null && c.movementControl != null) c.SetForceMoveVelocity(Vector3.zero);
            knocks[i] = knocks[--knockCount];
            knocks[knockCount] = default(Knock);
        }
    }
}
