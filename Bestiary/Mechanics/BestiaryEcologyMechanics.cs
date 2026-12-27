// ============================================================================
// BestiaryEcologyMechanics.cs - 机制库 A 档：按家族的走法 / 被动词条 id 分发，外加闻声而来、包抄、击杀方式
// ============================================================================
// 计划 6.9：每个家族 = 1 种走法 + 原有的专属招式 + 0–2 条被动词条。表在 Bestiary/BestiaryMechanicRules.cs，
//   判据在 BestiaryMechanicJudge.cs（夹具 BestiaryRules 执行），这里是 BestiaryEcology 的 partial：
//   登记时按 id 查好成员的走法与词条（BestiaryMechanicState，构造时建好的定长池子），每秒 Tick 做决定，
//   每帧经 Frame 只给 50 m 内要转向的成员、按 10 Hz 节流转向（BestiaryEcologyMechanicSteer.cs）。
// 接线（BestiaryEcology.cs / BestiaryEcologyAbilities*.cs 里各一行）：构造 → MechanicsOpen；OnSpawned → MechanicSpawned；
//   TickMember 招式之后 → TickMechanic；OnMemberHurt → MechanicStruck；OnMemberDead → MechanicKilled；MemberDown → MechanicDown；
//   Forget / Sweep → MechanicRelease；Dispose → MechanicsDispose；Frame → FrameMechanics；玩家挨打 → MechanicPlayerHit；
//   放招计数 Used → 施法瞬移数招；减伤倍率 GuardMultiplier → ShellMultiplier；扑击 FrameRush 读 m.RushAbility（冲锋借它）。
// 只改百兽志成员自己的官方东西：AI 字段一律经 AiOf(成员) 取的 ai 写；定身 / 入夜加成挂在成员自己的 CharacterItem 上，
//   各自一份记录、到点 / 注销 / 倒下 / 关闭摘掉；盲听只改克隆 preset 的视距与听力（BestiaryRaid 造怪时，随克隆销毁，不用还原）。
//   打到玩家的糊泥挂在玩家 CharacterItem 上、到点与关闭摘掉，吸附到点或翻滚甩掉。
// 伤害都借招式管线：落招先预警（StartStrike → BestiaryFxTelegraph）、区域（CreateArea）、扑击（StartRush）、吸附一跳（HitOne），
//   伤害和招式表同一条路（HitOne：玩家固定伤害吃护甲，怪按生命上限比例）。表现只调特效库 BestiaryAbilityFx / BestiaryFx*（计划 6.13），不震屏、不改时间。
// 分裂、下蛋、召唤要刷的幼体排进代刷队列（定长环），由 BestiaryRaid 每秒取一只、经同一个 Spawn 与 CanSpawnFollower（性能上限、存活上限、
//   在途、冻结照挡），不掉箱、不算掉落预算、不再分裂 / 下蛋 / 召唤（习性层不引用 BestiaryRaid，见 BestiaryEcologyGuard A4）。
// 闻声而来：只订一个官方静态事件 AIMainBrain.OnSoundSpawned（这一趟有拾荒类家族才订；私有布尔防重复；Dispose 退订——
//   出击关闭、模块 OnDestroy 都经 BestiaryRaid.Dispose 走到这里），回调只记下最近一声枪响（combatSound），O(1)；每秒 Tick 再判谁过去。
// 性能（§4.12）：每秒每个成员常数次判断（包抄、治疗各扫一遍成员，十来个）；稳态不分配（池子、队列、记录表在构造时建好）。
// 宿主防崩（§4.7）：分发整体在习性层 TickMember / 事件转发的 try/catch 里；声音回调自己 try/catch。
// P11（2026-12-01）补做三条，同样按 id 分发、同样借招式管线：
//   - 拟态（走法 mimic）：登记时换成潜伏招式 MimicLurk（借招式层的伏击：压感知、定住、模型沉到地下）、套上官方箱子（BestiaryMimics）；
//     走近（每帧判 MimicReveals）、挨打（招式层 AbilityHurt 的现身）时现形：箱子裂开、换回本家族的专属招式、扑向主角（扑击管线 MimicPounce）。
//     封箱胶带（CanTape / Tape）：身边 TapeRange 内最近的一只现形（不扑）并原地定住 TapeRootSeconds 秒（同蓄力定身的加成）。
//   - 骑乘（走法 mount）：登记时把坐骑排进代刷队列（BroodKind.Mount，本家族的手下家族，本体是骑手）；坐骑刷出来就骑上（BestiaryMounts），
//     骑着时骑手挨打吃 MountGuard（经 ShellMultiplier，同一个减伤登记），坐骑倒下 / 被收回 / 推开就落地步战（Frame 里每帧跟）；
//     坐骑没刷成每 MountRetry 秒再叫一次，骑过一次就不再叫。
//   - 偷东西（词条 thief）：贴到主角身边、冷却过了就从背包摸走一件（失物账 BestiaryLostItems，归这一趟、由构造方交进来），然后逃；
//     小偷倒下 / 被收回时那件落在原地（失物账标图钉）。撤离、切图、阵亡、出击关闭送回由失物账自己管。
//   - 吸附遮视野：吸附咬住主角时糊一片墨（特效库 BestiaryFxLatchVeil，挡 Chance 那么宽），松开当场撤掉。
// ============================================================================

using System;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    /// <summary>一个成员的机制状态（池化，登记时从池子里取、注销时还回去）。</summary>
    internal sealed class BestiaryMechanicState
    {
        internal BestiaryMember Owner;
        /// <summary>出生时的走法与现在的走法（半血 / 入夜变身会换）。没有运行时的走法记成 null（按步兵）。</summary>
        internal BestiaryGait BaseGait, Gait;
        internal BestiaryAffix Split, Explode, DeathField, HalfMorph, NightMorph, Shell, Egg, Heal, Summon, Latch, BoneCrack, Mud, Gnaw, Thief;
        /// <summary>它自己是代刷出来的哪一种（分裂 / 蛋 / 召唤）；Parent 是本体（召唤的本体一死就散）。</summary>
        internal BestiaryBroodKind Brood;
        internal BestiaryMember Parent;
        internal float GaitReadyAt, FuseReadyAt, EggReadyAt, SummonReadyAt, HealAt, GnawReadyAt, MoveAt, FlankReadyAt;
        internal int Casts, Sign;
        /// <summary>巢穴主裂出来的第几代（0 = 不是）。</summary>
        internal int Generation;
        /// <summary>炮台的出生朝向（扇面中心）。</summary>
        internal Vector3 Facing;
        internal bool Rooted, Morphed, NightOn, Leaping, Flanking, Hatched, HeadshotKill;
#if BOSSRUSH_DEV
        internal int DevLeapSequence;
#endif
        internal float LeapStart, LeapEnd, FlankUntil, HatchAt;
        internal Vector3 FlankPoint;
        internal DamageReceiver FlankTarget;
        internal int ShellHits;
        internal float ShellLastHit, ShellUntil, ShellReadyAt;
        internal BestiaryFxShield ShellFx;
        // P11：拟态还装着箱子没有、套的那只箱子；骑手骑着没有、骑过没有（坐骑倒下后不再叫）、坐骑 / 骑手互指、下次叫坐骑的时刻；
        //   小偷身上揣着失物账的哪一格（-1 为没有）、下次能偷的时刻。
        internal bool Disguised, Mounted, Rode;
        internal GameObject Box;
        internal BestiaryMember Steed, Rider;
        internal int Loot = -1;
        internal float StealReadyAt, MountCallAt;
        /// <summary>定身、入夜加成各自的官方修饰记录（摘的时候互不影响）。</summary>
        internal readonly List<BossRushStatModifierRecord> RootRecords = new List<BossRushStatModifierRecord>(2);
        internal readonly List<BossRushStatModifierRecord> NightRecords = new List<BossRushStatModifierRecord>(4);

        internal void Clear()
        {
            Owner = null;
            BaseGait = Gait = null;
            Split = Explode = DeathField = HalfMorph = NightMorph = Shell = Egg = Heal = Summon = Latch = BoneCrack = Mud = Gnaw = Thief = null;
            Brood = BestiaryBroodKind.None;
            Parent = null;
            GaitReadyAt = FuseReadyAt = EggReadyAt = SummonReadyAt = HealAt = GnawReadyAt = MoveAt = FlankReadyAt = 0f;
            Casts = Sign = Generation = 0;
            Rooted = Morphed = NightOn = Leaping = Flanking = Hatched = HeadshotKill = false;
            LeapStart = LeapEnd = FlankUntil = HatchAt = 0f;
            FlankTarget = null;
            ShellHits = 0;
            ShellLastHit = ShellUntil = ShellReadyAt = 0f;
            ShellFx = null;
            Disguised = Mounted = Rode = false;
            Box = null;
            Steed = Rider = null;
            Loot = -1;
            StealReadyAt = MountCallAt = 0f;
        }
    }

    internal sealed partial class BestiaryEcology
    {
        private const string StatMaxWeight = "MaxWeight";
        /// <summary>代刷请求放多久没刷出来就作罢（秒）。</summary>
        private const float BroodPatience = 6f;

        private readonly BestiaryMechanicState[] mechPool = NewPool<BestiaryMechanicState>(BestiaryCatalog.MaxAliveCap + 8);
        private readonly int[] mechUses = new int[(int)BestiaryMechanic.Thief + 1];

        private void RecordMechanicUse(BestiaryMember member, BestiaryMechanic mechanic)
        {
            mechUses[(int)mechanic]++;
#if BOSSRUSH_DEV
            if (!ReferenceEquals(member, null)) member.DevRecordMechanic(mechanic);
#endif
        }
        private readonly BestiaryBroodRequest[] broodQueue = new BestiaryBroodRequest[BestiaryMechanicJudge.BroodQueue];
        private readonly List<BossRushStatModifierRecord> mudRecords = new List<BossRushStatModifierRecord>(2);
        private int broodHead, broodCount, mechSalt;
        /// <summary>每帧要不要进 FrameMechanics（有要转向的成员、在跳的、缩着壳的、玩家身上挂着吸附 / 糊泥）。</summary>
        private bool mechFrame;
        private float steerAt;
        private int leaping;
        // 闻声而来：订阅状态与最近一声枪响。
        private bool hearing;
        private Action<AISound> soundHandler;
        private Vector3 soundAt;
        private float soundTime = float.NegativeInfinity;
        private Teams soundTeam;
        // 玩家身上的吸附 / 糊泥（同一时间各一份）。
        private BestiaryMember latchBy;
        private CharacterMainControl latchOn, mudOn;
        private float latchUntil, latchNext, mudUntil;
        // P11：失物账（归 BestiaryRaid，第一秒交进来；习性层不引用 raid）；还装着箱子的拟态、骑着的骑手只数（每帧重数）；
        //   用过几卷封箱胶带；吸附时糊在主角脸上的那片墨（特效库 BestiaryFxLatchVeil，同一时间一份）。
        internal BestiaryLostItems Lost;
        private int disguised, riding, tapes;
        private BestiaryFxLatchVeil latchVeil;
        /// <summary>骑手的坐骑没刷成时，隔多久再叫一次（秒）。</summary>
        private const float MountRetry = 10f;

        // ---------------- 构造与关闭 ----------------

        /// <summary>构造时调：这一趟有命中才生效的词条（吸附、骨折、糊泥、啃耐久）返回 true（要订阅玩家挨打）；有拾荒类家族就订一次枪声。</summary>
        private bool MechanicsOpen(IList<BestiaryFamily> list)
        {
            bool onHit = false, scavenger = false;
            for (int i = 0; i < list.Count; i++)
            {
                BestiaryFamily f = list[i];
                if (f.Has(BestiaryTrait.Scavenger)) scavenger = true;
                for (int k = 0; k < f.Affixes.Count; k++)
                {
                    string id = f.Affixes[k];
                    if (id == "latch" || id == "bone_crack" || id == "mud" || id == "armor_gnaw") onHit = true;
                }
            }
            if (scavenger) Listen();
            return onHit;
        }

        /// <summary>订一次官方枪声事件（幂等：私有布尔防重复，委托缓存在字段里）。</summary>
        private void Listen()
        {
            if (hearing) return;
            if (soundHandler == null) soundHandler = OnSound;
            AIMainBrain.OnSoundSpawned += soundHandler;
            hearing = true;
        }

        /// <summary>退订（幂等）。Dispose 调。</summary>
        private void Unlisten()
        {
            if (!hearing) return;
            hearing = false;
            try { AIMainBrain.OnSoundSpawned -= soundHandler; }
            catch (Exception) { /* 宿主防崩：官方静态事件退订不会失败，防万一 */ }
        }

        /// <summary>官方 AIMainBrain.MakeSound 广播：只记下最近一声枪响（不是这一趟、关着时 O(1) 返回）。</summary>
        private void OnSound(AISound sound)
        {
            try
            {
                if (disposed || sound.soundType != SoundTypes.combatSound) return;
                soundAt = sound.pos;
                soundTeam = sound.fromTeam;
                soundTime = Time.time;
            }
            catch (Exception e) { WarnOnce("枪声", e); }
        }

        /// <summary>Dispose 调：池子里每个状态摘掉定身 / 入夜加成、放下跳到一半的模型、收壳；摘掉玩家身上的糊泥、放开吸附；清队列；退订枪声。</summary>
        private void MechanicsDispose()
        {
            // 按池子还（不按 members）：登记前就标了代刷、却没登记成的那只也一并还回去。
            for (int i = 0; i < mechPool.Length; i++)
            {
                BestiaryMember m = mechPool[i].Owner;
                if (ReferenceEquals(m, null)) continue;
                try { MechanicRelease(m); }
                catch (Exception e) { WarnOnce("关闭机制", e); }
                if (!ReferenceEquals(mechPool[i].Owner, null)) mechPool[i].Clear();
            }
            ClearMud();
            latchBy = null;
            latchOn = null;
            CloseVeil();
            disguised = riding = 0;
            broodHead = broodCount = 0;
            for (int i = 0; i < broodQueue.Length; i++) broodQueue[i].Parent = null;
            mechFrame = false;
            leaping = 0;
            Unlisten();
        }

        // ---------------- 登记 / 注销 / 倒下 ----------------

        /// <summary>OnSpawned 调（招式登记之后）：按家族的 gait / affixes 查好状态；定身走法定住、炮台记出生朝向、要转向的打开每帧。</summary>
        private void MechanicSpawned(BestiaryMember m, float now)
        {
            BestiaryMechanicState st = m.Mech;
            if (st == null)
            {
                st = TakeState(m);
                if (st == null) return;
            }
            BestiaryFamily f = families[m.FamilyIndex];
            if (BestiaryMechanicJudge.Implemented(f.Gait)) st.BaseGait = BestiaryMechanicRules.FindGait(f.Gait);
            st.Gait = st.BaseGait;
            for (int k = 0; k < f.Affixes.Count; k++) AttachAffix(st, f.Affixes[k]);
            st.Sign = (m.GetInstanceID() & 1) == 0 ? 1 : -1;
            st.Facing = FacingOf(m.Character);
            st.GaitReadyAt = now + BestiaryAbilityRules.FirstReadySeconds;
            st.HealAt = now + 1f;
            if (st.Gait != null && st.Gait.Id == "blind_hearing") RecordMechanicUse(m, BestiaryMechanic.BlindHearing);
            if (st.Shell != null) RegisterGuard(m);
            if (st.Brood == BestiaryBroodKind.Egg) st.HatchAt = now + (st.Parent != null && st.Parent.Mech != null && st.Parent.Mech.Egg != null ? st.Parent.Mech.Egg.Warn : 10f);
            if (st.Gait != null && st.Gait.Id == "mimic") Disguise(m, st, now);
            if (st.Gait != null && st.Gait.Id == "mount" && BestiaryMechanicJudge.MayBreed(st.Brood)) CallSteed(m, st, now);
            if (st.Brood == BestiaryBroodKind.Mount) BindSteed(m, st);
            if (st.Gait != null && st.Gait.Id == "tether") BestiaryFxTetherLine.Attach(m.Character.transform, m.Home, st.Gait.RangeMax);
            if (st.Gait != null && st.Gait.Id == "turret") BestiaryFxTurretCone.Attach(m.Character.transform, st.Facing, st.Gait.Angle, st.Gait.RangeMax);
            if (f.Gait == "swarm") BestiaryFxSwarmMotes.Attach(m.Character.transform, abilityOf[m.FamilyIndex] != null && abilityOf[m.FamilyIndex].Style == BestiaryFxStyle.Gold);
            if (f.Gait == "phase") BestiaryFxPhaseVeil.Attach(m.Character.transform);
            if (IsUnhatchedEgg(m))
            {
                AICharacterController ai = AiOf(m);
                HoldEgg(ai);
                BestiaryFxEggPulse.Attach(m.Character.transform, st.HatchAt - now);
                mechFrame = true;
            }
            UpdateRoot(m, st);
            if (st.Gait != null && BestiaryMechanicJudge.Steers(st.Gait.Id)) mechFrame = true;
        }

        /// <summary>BestiaryRaid 造好代刷的幼体、OnSpawned 之前调：记下它是哪一种、本体是谁，并按幼体倍率缩小模型。</summary>
        internal void MarkBrood(BestiaryMember m, BestiaryBroodRequest r)
        {
            if (disposed || m == null) return;
            BestiaryMechanicState st = TakeState(m);
            if (st == null) return;
            st.Brood = r.Kind;
            st.Generation = r.Generation;
            st.Parent = r.Parent;
            CharacterMainControl c = m.Character;
            if (c != null && c.characterModel != null && r.Scale > 0f && r.Scale != 1f)
                c.characterModel.transform.localScale = c.characterModel.transform.localScale * r.Scale;
        }

        private BestiaryMechanicState TakeState(BestiaryMember m)
        {
            if (m.Mech != null) return m.Mech;
            for (int i = 0; i < mechPool.Length; i++)
            {
                BestiaryMechanicState st = mechPool[i];
                if (!ReferenceEquals(st.Owner, null)) continue;
                st.Clear();
                st.Owner = m;
                m.Mech = st;
                return st;
            }
            return null;
        }

        private static void AttachAffix(BestiaryMechanicState st, string id)
        {
            BestiaryAffix a = BestiaryMechanicRules.FindAffix(id);
            if (a == null) return;
            switch (id)
            {
                case "split": st.Split = a; break;
                case "explode": st.Explode = a; break;
                case "death_field": st.DeathField = a; break;
                case "half_morph": st.HalfMorph = a; break;
                case "night_morph": st.NightMorph = a; break;
                case "shell": st.Shell = a; break;
                case "egg": st.Egg = a; break;
                case "heal": st.Heal = a; break;
                case "summon": st.Summon = a; break;
                case "latch": st.Latch = a; break;
                case "bone_crack": st.BoneCrack = a; break;
                case "mud": st.Mud = a; break;
                case "armor_gnaw": st.Gnaw = a; break;
                case "thief": st.Thief = a; break;
            }
        }

        /// <summary>注销 / 出列 / 关闭：摘掉定身与入夜加成、放下模型、收壳、放开吸附，状态还回池子。幂等。</summary>
        private void MechanicRelease(BestiaryMember m)
        {
            BestiaryMechanicState st = m.Mech;
            if (st == null) return;
            m.Mech = null;
            BestiaryFxShared.Release(m.Character != null ? m.Character.transform : null);
            RuntimeStatModifierTracker.RemoveAll(st.RootRecords, ModifierContext);
            RuntimeStatModifierTracker.RemoveAll(st.NightRecords, ModifierContext);
            if (st.Leaping) Land(m, st);
            EndShell(st, false);
            ReleaseP11(m, st, false, m.LastSeen);
            if (ReferenceEquals(latchBy, m)) { latchBy = null; latchOn = null; CloseVeil(); }
            st.Clear();
        }

        /// <summary>OnMemberDead 调（MemberDown 之前）：爆头击杀记一笔、一小闪鎏金（6.14「爆头击杀」中档）。多掉的那份由掉落（BestiaryDrops.OnMemberDown 的 headshot）按 MaterialShares 给。</summary>
        private void MechanicKilled(BestiaryMember m, DamageInfo info)
        {
            BestiaryMechanicState st = m.Mech;
            bool fromPlayer = info.fromCharacter != null && ReferenceEquals(info.fromCharacter, player);
            if (!BestiaryMechanicJudge.HeadshotKill(info.crit, fromPlayer, info.isFromBuffOrEffect)) return;
            if (st != null) st.HeadshotKill = true;
            RecordMechanicUse(m, BestiaryMechanic.Headshot);
            CharacterMainControl c = m.Character;
            if (c != null) BestiaryAbilityFx.HitPuff(c.transform.position + Vector3.up * 1.4f, BestiaryFxStyle.Gold);
        }

        /// <summary>官方这一下伤害算不算爆头击杀（P1 的掉落前缀里调，与习性层记的同一判据）。</summary>
        internal static bool IsHeadshotKill(DamageInfo info, CharacterMainControl mainPlayer)
        {
            bool fromPlayer = info.fromCharacter != null && ReferenceEquals(info.fromCharacter, mainPlayer);
            return BestiaryMechanicJudge.HeadshotKill(info.crit, fromPlayer, info.isFromBuffOrEffect);
        }

        /// <summary>这只是不是分裂 / 蛋 / 召唤代刷出来的（P1 的掉落前缀里调：代刷的不掉材料）。倒下到下一次清点之前都读得到。</summary>
        internal static bool IsBrood(BestiaryMember m)
        {
            return m != null && m.Mech != null && m.Mech.Brood != BestiaryBroodKind.None;
        }

        /// <summary>召唤出来的、本体已倒下或不在了（BestiaryRaid 每秒据此收回：本体一死就散）。</summary>
        internal static bool Orphaned(BestiaryMember m)
        {
            BestiaryMechanicState st = m != null ? m.Mech : null;
            if (st == null || st.Brood != BestiaryBroodKind.Summon) return false;
            BestiaryMember parent = st.Parent;
            return ReferenceEquals(parent, null) || parent.Down || !parent.Alive;
        }

        /// <summary>MemberDown 调（招式倒下之后）：自爆、亡语留场、分裂；放下跳到一半的模型、收壳。</summary>
        private void MechanicDown(BestiaryMember m, Vector3 at, float now)
        {
            BestiaryMechanicState st = m.Mech;
            if (st == null) return;
            if (st.Leaping) Land(m, st);
            EndShell(st, true);
            if (st.Brood == BestiaryBroodKind.Egg && !st.Hatched) // 6.14「打碎蛋」
                BestiaryHitFeel.Play(BestiaryHitScene.BreakInterrupt, BestiaryHitTier.Medium, at + Vector3.up * 0.4f, Vector3.up, BestiaryHitMaterial.Flesh,
                    null, null, null);
            BestiaryFxShared.Release(m.Character != null ? m.Character.transform : null);
            RuntimeStatModifierTracker.RemoveAll(st.RootRecords, ModifierContext);
            RuntimeStatModifierTracker.RemoveAll(st.NightRecords, ModifierContext);
            st.Rooted = false;
            st.NightOn = false;
            ReleaseP11(m, st, true, at);
            if (st.Explode != null && StartStrike(m, BestiaryMechanicJudge.ExplodeStrike, at, BestiaryMechanicJudge.ExplodeStrike.Warn, now, true, null))
            {
                RecordMechanicUse(m, BestiaryMechanic.Explode);
                BestiaryFxFuseSwell.Launch(null, at, BestiaryMechanicJudge.ExplodeStrike.Warn);
            }
            if (st.DeathField != null
                && CreateArea(FieldFor(m.FamilyIndex), m.Team, null, MightOf(m), at, st.DeathField.Radius, null, now + st.DeathField.Duration, false, now) != null)
            {
                RecordMechanicUse(m, BestiaryMechanic.DeathField);
                BestiaryAbilityFx.AffixDeathField(at, st.DeathField.Radius, FieldFor(m.FamilyIndex).Style);
                BestiaryHitFeel.Play(BestiaryHitScene.SplitExplodeDeath, BestiaryHitTier.Medium, at + Vector3.up * 0.5f, Vector3.up, BestiaryHitMaterial.Flesh,
                    null, null, null); // 6.14「亡语」那一瞬
            }
            bool again = BestiaryMechanicJudge.SplitsAgain(st.Brood, st.Generation);
            if (st.Split != null && (again || BestiaryMechanicJudge.MayBreed(st.Brood)))
            {
                // 锈泥团打碎裂两代：第二代更小、更少；别的家族只裂一代。
                int generation = families[m.FamilyIndex].Slot == BestiarySlot.Lair ? st.Generation + 1 : 0;
                int n = generation > 0 ? st.Split.CountMin : BestiaryMechanicJudge.SplitCount(st.Split, seed, ++mechSalt);
                float scale = again ? st.Split.Scale * st.Split.Scale : st.Split.Scale, health = generation > 0 ? BestiaryLairRules.PieceHealth(generation) : st.Split.Threshold;
                int queued = 0;
                for (int k = 0; k < n; k++)
                    if (EnqueueBrood(BestiaryBroodKind.Split, m.FamilyIndex, at, null, scale, health, now, generation)) queued++;
                if (queued > 0)
                {
                    RecordMechanicUse(m, BestiaryMechanic.Split);
                    BestiaryAbilityFx.AffixSplit(at, abilityOf[m.FamilyIndex] != null ? abilityOf[m.FamilyIndex].Style : BestiaryFxStyle.Acid);
                    BestiaryHitFeel.Play(BestiaryHitScene.SplitExplodeDeath, BestiaryHitTier.Medium, at + Vector3.up * 0.5f, Vector3.up,
                        BestiaryHitMaterial.Flesh, null, null, null); // 6.14「分裂」裂开那一瞬
                }
            }
        }

        /// <summary>亡语留场的元素跟这个家族专属招式的元素走（灯摔碎起火、喷吐留毒、带电的留电）；物理的按火。</summary>
        private BestiaryAbility FieldFor(int familyIndex)
        {
            BestiaryAbility own = abilityOf[familyIndex];
            BestiaryAbilityElement e = own != null ? own.Element : BestiaryAbilityElement.Fire;
            if (e == BestiaryAbilityElement.Poison) return BestiaryMechanicJudge.PoisonField;
            if (e == BestiaryAbilityElement.Electric) return BestiaryMechanicJudge.ElectricField;
            return BestiaryMechanicJudge.FireField;
        }

        // ---------------- 每秒一次（TickMember 在招式之后调，成员醒着、没在潜伏时） ----------------

        private void TickMechanic(BestiaryMember m, AICharacterController ai, Vector3 pos, bool hasPlayer, Vector3 at, float now)
        {
            BestiaryMechanicState st = m.Mech;
            if (st == null) return;
            CharacterMainControl c = m.Character;
            if (player != null) BestiaryFxShared.Ear = player.transform;
            Health h = c.Health;
            if (st.HalfMorph != null && h != null && BestiaryMechanicJudge.MorphDue(st.HalfMorph, h.CurrentHealth, h.MaxHealth, st.Morphed)) Morph(m, st, st.HalfMorph, pos);
            if (st.NightMorph != null && AtNight != st.NightOn) NightTurn(m, st, AtNight, pos);
            if (st.Shell != null) RegisterGuard(m);
            UpdateRoot(m, st);
            if (st.Thief != null) TickThief(m, st, pos, hasPlayer, at, now);
            if (st.Gait != null && st.Gait.Id == "mount" && !st.Rode && now >= st.MountCallAt && BestiaryMechanicJudge.MayBreed(st.Brood)
                && CountBrood(m, BestiaryBroodKind.Mount) == 0)
                CallSteed(m, st, now);
            bool near = hasPlayer && HorizontalD2(pos, at) <= BestiaryAbilityRules.ActiveRadius * BestiaryAbilityRules.ActiveRadius;
            if (m.Mode == BestiaryEcoMode.Normal && !m.LeaderLinked) TryHeed(m, st, ai, pos, now);
            if (!near || m.Mode == BestiaryEcoMode.Flee) return;
            if (st.Gait != null && BestiaryMechanicJudge.Steers(st.Gait.Id)) mechFrame = true;
            bool engaged;
            CharacterMainControl target = TargetOf(m, ai, out engaged);
            if (st.Gait != null && !st.Flanking) TickGait(m, st, ai, pos, target, engaged, now);
            if (engaged) TickAffixes(m, st, pos, target, now);
            if (st.Heal != null && now >= st.HealAt) Mend(m, st, pos, now);
        }

        /// <summary>走法的决定：冲锋、高跳起手，施法瞬移闪走，狼群包抄。绕圈、拴桩、炮台的转向在 Frame。</summary>
        private void TickGait(BestiaryMember m, BestiaryMechanicState st, AICharacterController ai, Vector3 pos, CharacterMainControl target, bool engaged, float now)
        {
            BestiaryGait g = st.Gait;
            float d2 = target != null ? HorizontalD2(pos, target.transform.position) : float.MaxValue;
            bool busy = m.RushPhase != 0 || m.ShieldUntil > 0f || st.Leaping;
            if (g.Id == "blind_hearing") BestiaryAbilityFx.GaitBlindHearing(pos, engaged, m.GetInstanceID());
            switch (g.Id)
            {
                case "charge":
                    if (BestiaryFamilyFlanks(m) && engaged && TryFlank(m, st, ai, pos, target, now)) return;
                    if (BestiaryMechanicJudge.GaitStrikeReady(g, engaged, d2, st.GaitReadyAt, now, busy)
                        && StartRush(m, BestiaryMechanicJudge.ChargeRush, target, pos, target.transform.position, now))
                    {
                        st.GaitReadyAt = now + g.Cooldown;
                        RecordMechanicUse(m, BestiaryMechanic.Charge);
                        BestiaryFxChargeTrail.Launch(m.Character.transform, BestiaryMechanicJudge.ChargeRush.Warn, BestiaryMechanicJudge.ChargeRush.BoostSeconds);
                    }
                    break;
                case "leap":
                    if (BestiaryMechanicJudge.GaitStrikeReady(g, engaged, d2, st.GaitReadyAt, now, busy)) StartLeap(m, st, ai, target, now);
                    break;
                case "caster_blink":
                    if (BestiaryMechanicJudge.BlinkDue(g, st.Casts, engaged, st.GaitReadyAt, now) && Blink(m, ai, BestiaryMechanicJudge.GaitBlink, target, pos))
                    {
                        st.Casts = 0;
                        st.GaitReadyAt = now + g.Cooldown;
                        RecordMechanicUse(m, BestiaryMechanic.CasterBlink);
                        BestiaryAbilityFx.GaitCasterBlink(pos, m.Character.transform.position);
                    }
                    break;
            }
        }

        private bool BestiaryFamilyFlanks(BestiaryMember m)
        {
            BestiaryFamily f = families[m.FamilyIndex];
            return BestiaryMechanicJudge.Flanks(f.Gait, f.Has(BestiaryTrait.Hunter));
        }

        /// <summary>高跳：落点（目标脚下）先预警，同时加速冲过去、模型画一道弧（Frame 逐帧），到点在落点结算。</summary>
        private void StartLeap(BestiaryMember m, BestiaryMechanicState st, AICharacterController ai, CharacterMainControl target, float now)
        {
            BestiaryAbility a = BestiaryMechanicJudge.LeapSlam;
            Vector3 tp = target.transform.position;
            if (!StartStrike(m, a, tp, a.Warn, now, false, target)) return;
            PlayMemberLeapFx(m, st, false);
            ApplyBoost(m, BestiaryAbilityRules.MaxSpeed, 0f, now + a.Warn);
            ai.MoveToPos(tp);
            st.GaitReadyAt = now + a.Cooldown;
            if (ReferenceEquals(m.SunkModel, null))
            {
                st.Leaping = true;
                st.LeapStart = now;
                st.LeapEnd = now + a.Warn;
                leaping++;
                mechFrame = true;
            }
            RecordMechanicUse(m, BestiaryMechanic.Leap);
        }

        /// <summary>
        /// 包抄：同家族交上手、盯着同一个目标的成员里，离目标最近的那只正面咬，其余按名次绕到目标身后（左右交替错开）。
        /// 绕的期间清目标、巡逻点钉在包抄点（Frame 按 10 Hz 重压），到了或到点再盯回原目标。返回 true 表示这一秒在包抄。
        /// </summary>
        private bool TryFlank(BestiaryMember m, BestiaryMechanicState st, AICharacterController ai, Vector3 pos, CharacterMainControl target, float now)
        {
            if (now < st.FlankReadyAt || m.RushPhase != 0) return false;
            DamageReceiver r = target.mainDamageReceiver;
            if (r == null) return false;
            Vector3 tp = target.transform.position;
            float mine = HorizontalD2(pos, tp), radius2 = BestiaryMechanicJudge.FlankRadius * BestiaryMechanicJudge.FlankRadius;
            int rank = 0;
            for (int i = 0; i < members.Count; i++)
            {
                BestiaryMember o = members[i];
                if (ReferenceEquals(o, m) || o == null || o.Down || o.FamilyIndex != m.FamilyIndex || !o.Alive) continue;
                if (o.Mode == BestiaryEcoMode.Flee || !o.Character.gameObject.activeInHierarchy) continue;
                float d2 = HorizontalD2(o.Character.transform.position, tp);
                if (d2 <= radius2 && d2 < mine) rank++;
            }
            if (rank == 0 || mine > radius2) return false;
            Vector3 facing = FacingOf(target);
            float x, z;
            BestiaryMechanicJudge.FlankPoint(tp.x, tp.z, facing.x, facing.z, rank - 1, out x, out z);
            Vector3 point;
            if (!SpawnPositionHelper.TryResolveReachableFrom(new Vector3(x, tp.y, z), pos, 2f, 0f, out point)) return false;
            st.Flanking = true;
            st.FlankPoint = point;
            st.FlankTarget = r;
            st.FlankUntil = now + BestiaryMechanicJudge.FlankSeconds;
            st.FlankReadyAt = now + BestiaryMechanicJudge.FlankSeconds * 2f;
            ai.searchedEnemy = null;
            ai.noticed = false;
            ai.patrolPosition = point;
            ai.MoveToPos(point);
            m.Character.SetRunInput(true);
            mechFrame = true;
            RecordMechanicUse(m, BestiaryMechanic.Flank);
            return true;
        }

        /// <summary>交上手时的词条：贴身自爆、下蛋、召唤。</summary>
        private void TickAffixes(BestiaryMember m, BestiaryMechanicState st, Vector3 pos, CharacterMainControl target, float now)
        {
            if (st.Explode != null && now >= st.FuseReadyAt
                && HorizontalD2(pos, target.transform.position) <= BestiaryMechanicJudge.FuseRadius * BestiaryMechanicJudge.FuseRadius
                && StartStrike(m, BestiaryMechanicJudge.ExplodeStrike, pos, BestiaryMechanicJudge.ExplodeStrike.Warn, now, false, null))
            {
                st.FuseReadyAt = now + BestiaryMechanicJudge.FuseCooldown;
                RecordMechanicUse(m, BestiaryMechanic.Explode);
                BestiaryFxFuseSwell.Launch(m.Character.transform, pos, BestiaryMechanicJudge.ExplodeStrike.Warn);
            }
            if (!BestiaryMechanicJudge.MayBreed(st.Brood)) return;
            if (st.Egg != null && BestiaryMechanicJudge.EggDue(st.Egg, true, CountBrood(m, BestiaryBroodKind.Egg), st.EggReadyAt, now)
                && EnqueueBrood(BestiaryBroodKind.Egg, m.FamilyIndex, pos, m, BestiaryMechanicJudge.EggScale, BestiaryMechanicJudge.EggHealth, now))
            {
                st.EggReadyAt = now + st.Egg.Cooldown;
                RecordMechanicUse(m, BestiaryMechanic.Egg);
                BestiaryAbilityFx.Puff(pos, BestiaryFxStyle.Acid);
            }
            if (st.Summon != null
#if BOSSRUSH_DEV
                && (DevDeferSummon == null || !DevDeferSummon(m))
#endif
                && BestiaryMechanicJudge.SummonDue(st.Summon, true, CountBrood(m, BestiaryBroodKind.Summon), st.SummonReadyAt, now))
                CallBrood(m, st, pos, now);
        }

        /// <summary>召唤：叫出 CountMax 只（精英叫它的手下家族，没有手下家族的叫自己家族的小的），跟着它走；本体一死就散（BestiaryRaid 收回）。</summary>
        private void CallBrood(BestiaryMember m, BestiaryMechanicState st, Vector3 pos, float now)
        {
            int family = m.FamilyIndex;
            string pack = families[family].PackFamily;
            if (pack != null)
                for (int i = 0; i < families.Count; i++)
                    if (string.Equals(families[i].Id, pack, StringComparison.Ordinal)) { family = i; break; }
            int queued = 0;
            for (int k = 0; k < st.Summon.CountMax; k++)
                if (EnqueueBrood(BestiaryBroodKind.Summon, family, pos, m, 1f, 1f, now)) queued++;
            st.SummonReadyAt = now + st.Summon.Cooldown;
            if (queued == 0) return;
            RecordMechanicUse(m, BestiaryMechanic.Summon);
            BestiaryAbilityFx.AffixSummon(pos, true);
        }

        /// <summary>它叫出来 / 下的还活着几只（排在队列里还没刷的也算）。</summary>
        private int CountBrood(BestiaryMember parent, BestiaryBroodKind kind)
        {
            int n = 0;
            for (int i = 0; i < members.Count; i++)
            {
                BestiaryMember o = members[i];
                if (o == null || o.Down || o.Mech == null || o.Mech.Brood != kind || !ReferenceEquals(o.Mech.Parent, parent) || !o.Alive) continue;
                n++;
            }
            for (int k = 0; k < broodCount; k++)
            {
                BestiaryBroodRequest r = broodQueue[(broodHead + k) % broodQueue.Length];
                if (r.Kind == kind && ReferenceEquals(r.Parent, parent)) n++;
            }
            return n;
        }

        /// <summary>治疗：每 Tick 秒给半径里同阵营、受了伤的同伴回一口（不给自己）。</summary>
        private void Mend(BestiaryMember m, BestiaryMechanicState st, Vector3 pos, float now)
        {
            BestiaryAffix a = st.Heal;
            st.HealAt = now + a.Tick;
            float r2 = a.Radius * a.Radius;
            int healed = 0;
            for (int i = 0; i < members.Count; i++)
            {
                BestiaryMember o = members[i];
                if (ReferenceEquals(o, m) || o == null || o.Down || !o.Alive || o.Team != m.Team) continue;
                CharacterMainControl oc = o.Character;
                if (!oc.gameObject.activeInHierarchy || HorizontalD2(oc.transform.position, pos) > r2) continue;
                Health h = oc.Health;
                float amount = BestiaryMechanicJudge.HealAmount(a, h.CurrentHealth, h.MaxHealth);
                if (!(amount > 0f)) continue;
                h.AddHealth(amount);
                BestiaryAbilityFx.AffixHeal(pos, oc.transform.position);
                healed++;
            }
            if (healed == 0) return;
            RecordMechanicUse(m, BestiaryMechanic.Heal);
            BestiaryAbilityFx.Whistle(pos, a.Radius, BestiaryFxStyle.Aurora);
        }

        /// <summary>闻声而来：拾荒类听见最近一声枪响（不是自己阵营打的），往那边去转一会儿（借拾尸的计时，交上手就结束）。</summary>
        private void TryHeed(BestiaryMember m, BestiaryMechanicState st, AICharacterController ai, Vector3 pos, float now)
        {
            if (!hearing || soundTeam == m.Team) return;
            BestiaryFamily f = families[m.FamilyIndex];
            if (!BestiaryMechanicJudge.Heeds(f.Has(BestiaryTrait.Scavenger), m.Mode, ai.searchedEnemy != null, m.LeaderLinked,
                    HorizontalD2(pos, soundAt), now - soundTime))
                return;
            m.Mode = BestiaryEcoMode.Scavenge;
            m.ModeUntil = now + BestiaryMechanicJudge.HeedSeconds;
            ai.patrolPosition = soundAt;
            ai.MoveToPos(soundAt);
            RecordMechanicUse(m, BestiaryMechanic.Hear);
            ModBehaviour.DevLog(BestiaryData.LogPrefix + "机制：" + f.Id + " 闻声而来");
        }

        // ---------------- 变身、定身、孵化 ----------------

        /// <summary>半血变身：换成表里的走法（步兵变冲锋），身上一下；只变一次。</summary>
        private void Morph(BestiaryMember m, BestiaryMechanicState st, BestiaryAffix a, Vector3 pos)
        {
            st.Morphed = true;
            BestiaryGait g = BestiaryMechanicRules.FindGait(a.MorphGait);
            if (g != null) st.Gait = g;
            st.GaitReadyAt = 0f;
            BestiaryAbilityFx.FrenzyFlare(pos, BestiaryFxStyle.Slam);
            BestiaryAbilityFx.AffixHalfMorph(pos);
            RecordMechanicUse(m, BestiaryMechanic.HalfMorph);
        }

        /// <summary>入夜变身：天一黑挂上移速 / 伤害加成、换成夜行走法；天亮摘掉、换回来（半血变过的不换回）。</summary>
        private void NightTurn(BestiaryMember m, BestiaryMechanicState st, bool night, Vector3 pos)
        {
            st.NightOn = night;
            RuntimeStatModifierTracker.RemoveAll(st.NightRecords, ModifierContext);
            BestiaryAffix a = st.NightMorph;
            if (!night)
            {
                if (!st.Morphed) st.Gait = st.BaseGait;
                return;
            }
            CharacterMainControl c = m.Character;
            if (a.Speed > 0f)
            {
                RuntimeStatModifierTracker.TryAdd(c, StatWalk, a.Speed, this, st.NightRecords, ModifierContext);
                RuntimeStatModifierTracker.TryAdd(c, StatRun, a.Speed, this, st.NightRecords, ModifierContext);
            }
            if (a.Power > 0f)
            {
                RuntimeStatModifierTracker.TryAdd(c, StatGun, a.Power, this, st.NightRecords, ModifierContext);
                RuntimeStatModifierTracker.TryAdd(c, StatMelee, a.Power, this, st.NightRecords, ModifierContext);
            }
            BestiaryGait g = BestiaryMechanicRules.FindGait(a.MorphGait);
            if (g != null && !st.Morphed) st.Gait = g;
            BestiaryAbilityFx.AffixNightMorph(pos);
            RecordMechanicUse(m, BestiaryMechanic.NightMorph);
        }

        /// <summary>定身（拴桩、炮台、施法瞬移站桩、没孵出来的蛋）：该定没定就挂，不该定了就摘。逃跑中不定。</summary>
        private void UpdateRoot(BestiaryMember m, BestiaryMechanicState st)
        {
            bool egg = st.Brood == BestiaryBroodKind.Egg && !st.Hatched;
            bool want = egg || (st.Gait != null && BestiaryMechanicJudge.Rooted(st.Gait.Id, m.Mode == BestiaryEcoMode.Flee));
            if (want == st.Rooted) return;
            st.Rooted = want;
            RuntimeStatModifierTracker.RemoveAll(st.RootRecords, ModifierContext);
            if (!want) return;
            CharacterMainControl c = m.Character;
            RuntimeStatModifierTracker.TryAdd(c, StatWalk, -BestiaryMechanicJudge.Root, this, st.RootRecords, ModifierContext);
            RuntimeStatModifierTracker.TryAdd(c, StatRun, -BestiaryMechanicJudge.Root, this, st.RootRecords, ModifierContext);
        }

        private static bool IsUnhatchedEgg(BestiaryMember m)
        {
            return m.Mech != null && m.Mech.Brood == BestiaryBroodKind.Egg && !m.Mech.Hatched;
        }

        private static void HoldEgg(AICharacterController ai)
        {
            if (ai == null) return;
            ai.searchedEnemy = null;
            ai.noticed = false;
            if (ai.IsMoving()) ai.StopMove();
        }

        /// <summary>蛋到点孵化：不看玩家距离，解开定身、恢复家族行为。返回真表示仍是蛋。</summary>
        private bool TickEgg(BestiaryMember m, AICharacterController ai, Vector3 pos, float now)
        {
            BestiaryMechanicState st = m.Mech;
            if (now < st.HatchAt)
            {
                HoldEgg(ai);
                mechFrame = true;
                return true;
            }
            st.Hatched = true;
            CharacterMainControl c = m.Character;
            float scale = families[m.FamilyIndex].Scale;
            if (c.characterModel != null) c.characterModel.transform.localScale = Vector3.one * (scale > 0f ? scale : 1f);
            UpdateRoot(m, st);
            BestiaryFxEggPulse.Hatch(c.transform, pos);
            AbilitySpawned(m, now);
            return false;
        }

        // ---------------- 代刷队列（BestiaryRaid 每秒取一只） ----------------

        private bool EnqueueBrood(BestiaryBroodKind kind, int family, Vector3 at, BestiaryMember parent, float scale, float health, float now, int generation = 0)
        {
            if (broodCount >= broodQueue.Length) return false;
            int slot = (broodHead + broodCount) % broodQueue.Length;
            broodQueue[slot] = new BestiaryBroodRequest
            {
                Kind = kind, Family = family, At = at, Parent = parent, Scale = scale, Health = health, Generation = generation, Until = now + BroodPatience,
            };
            broodCount++;
            return true;
        }

        // 每秒先清过期队首，即使满额或其它事件占用这一秒，过期请求也会释放亲代引用与队列名额。
        private void ExpireBrood(float now)
        {
            while (broodCount > 0)
            {
                BestiaryBroodRequest r = broodQueue[broodHead];
                if (now <= r.Until && r.Family >= 0 && r.Family < families.Count) break;
                RemoveBroodHead();
            }
        }

        private void RemoveBroodHead()
        {
            broodQueue[broodHead] = default(BestiaryBroodRequest);
            broodHead = (broodHead + 1) % broodQueue.Length;
            broodCount--;
        }

        /// <summary>本秒生态清点后才调度代刷，此时队首仍新鲜。</summary>
        internal bool TakeBrood(out BestiaryBroodRequest r)
        {
            r = default(BestiaryBroodRequest);
            if (broodCount == 0) return false;
            r = broodQueue[broodHead];
            RemoveBroodHead();
            return true;
        }

        /// <summary>队列里还有没有要刷的（BestiaryRaid 判这一秒归不归代刷）。</summary>
        internal bool BroodPending { get { return broodCount > 0; } }

        // ---------------- P11 拟态 ----------------

        /// <summary>拟态登记：换成潜伏招式、沉下去、套上箱子。现形后换回本家族的专属招式（Reveal）。</summary>
        private void Disguise(BestiaryMember m, BestiaryMechanicState st, float now)
        {
            BestiaryAbility lurk = BestiaryMechanicJudge.MimicLurk;
            m.Ability = lurk;
            if (!m.Dormant) StartAmbush(m, lurk, now);
            st.Disguised = true;
            st.Box = BestiaryMimics.Disguise(m.Character, families[m.FamilyIndex].Id);
            if (m.StormFx != null) m.StormFx.Hold(true); // 岚染拟态：装着箱子时贴身雾先藏着（PC2 的特效在生成时就挂上了）
            disguised++;
            mechFrame = true;
        }

        /// <summary>现形（已经现身之后调）：箱子裂开、换回本家族的专属招式、中档打击感；pounce 为真时扑向主角。</summary>
        private void Reveal(BestiaryMember m, BestiaryMechanicState st, float now, bool pounce)
        {
            st.Disguised = false;
            if (m.StormFx != null) m.StormFx.Hold(false);
            CharacterMainControl c = m.Character;
            Vector3 pos = c.transform.position;
            GameObject box = st.Box;
            st.Box = null;
            BestiaryMimics.Crack(box, pos);
            m.Ability = abilityOf[m.FamilyIndex];
            m.AbilityReadyAt = now + BestiaryAbilityRules.FirstReadySeconds;
            RecordMechanicUse(m, BestiaryMechanic.Mimic);
            CharacterMainControl p = player;
            Vector3 toward = p != null ? p.transform.position - pos : Vector3.up;
            BestiaryHitFeel.Play(BestiaryHitScene.SignatureMoves, BestiaryHitTier.Medium, pos + Vector3.up * 0.6f, toward, BestiaryHitMaterial.Flesh, c, null, null);
            ModBehaviour.DevLog(BestiaryData.LogPrefix + "机制：" + families[m.FamilyIndex].Id + " 现形" + (pounce ? "扑人" : "（胶带）"));
            if (!pounce || p == null || p.Health == null || p.Health.IsDead || !Team.IsEnemy(m.Team, p.Team) || m.RushPhase != 0) return;
            StartRush(m, BestiaryMechanicJudge.MimicPounce, p, pos, p.transform.position, now);
        }

        /// <summary>封箱胶带能不能用（主角站在 at）：身边 TapeRange 内有一只还活着的拟态。</summary>
        internal bool CanTape(Vector3 at)
        {
            return !disposed && NearestMimic(at) != null;
        }

        /// <summary>封箱胶带：最近的那只拟态现形（不扑）、打断正在扑的、原地定住 TapeRootSeconds 秒、这段时间不放招。没有拟态返回 false。</summary>
        internal bool Tape(Vector3 at, float now)
        {
            if (disposed) return false;
            BestiaryMember m = NearestMimic(at);
            if (m == null) return false;
            BestiaryMechanicState st = m.Mech;
            if (m.Dormant) Emerge(m, BestiaryMechanicJudge.MimicLurk, null, now);
            if (st.Disguised) Reveal(m, st, now, false);
            m.RushPhase = 0;
            m.RushTarget = null;
            float until = now + BestiaryMechanicJudge.TapeRootSeconds;
            ApplyBoost(m, -BestiaryAbilityRules.RootSlow, 0f, until);
            if (m.AbilityReadyAt < until) m.AbilityReadyAt = until;
            tapes++;
            Vector3 pos = m.Character.transform.position;
            BestiaryAbilityFx.HitPuff(pos + Vector3.up * 0.8f, BestiaryFxStyle.Tape);
            BestiaryHitFeel.Play(BestiaryHitScene.ConsumableEffect, BestiaryHitTier.Medium, pos + Vector3.up * 0.8f, pos - at, BestiaryHitMaterial.Flesh,
                null, m.Character, null);
            return true;
        }

        /// <summary>离 at 最近、TapeRange 以内、还活着的拟态（装着的或已现形的都算）。</summary>
        private BestiaryMember NearestMimic(Vector3 at)
        {
            BestiaryMember best = null;
            float bestD2 = float.MaxValue;
            for (int i = 0; i < members.Count; i++)
            {
                BestiaryMember o = members[i];
                BestiaryMechanicState st = o != null && !o.Down ? o.Mech : null;
                if (st == null || st.BaseGait == null || st.BaseGait.Id != "mimic" || !o.Alive) continue;
                float d2 = HorizontalD2(o.Character.transform.position, at);
                if (!BestiaryMechanicJudge.TapeApplies(true, d2) || d2 >= bestD2) continue;
                best = o;
                bestD2 = d2;
            }
            return best;
        }

        // ---------------- P11 骑乘 ----------------

        /// <summary>叫坐骑：本家族的手下家族（农场主叫牧狼）排进代刷队列，本体是骑手；刷出来由 BindSteed 骑上。</summary>
        private void CallSteed(BestiaryMember m, BestiaryMechanicState st, float now)
        {
            st.MountCallAt = now + MountRetry;
            string pack = families[m.FamilyIndex].PackFamily;
            if (pack == null) return;
            for (int i = 0; i < families.Count; i++)
            {
                if (!string.Equals(families[i].Id, pack, StringComparison.Ordinal)) continue;
                EnqueueBrood(BestiaryBroodKind.Mount, i, m.Character.transform.position, m, 1f, 1f, now);
                return;
            }
        }

        /// <summary>坐骑刷出来（OnSpawned 里）：骑手还在、还没骑着就骑上；骑手已不在了它就是一只普通的狼。</summary>
        private void BindSteed(BestiaryMember steed, BestiaryMechanicState st)
        {
            BestiaryMember rider = st.Parent;
            BestiaryMechanicState rs = !ReferenceEquals(rider, null) ? rider.Mech : null;
            if (rs == null || rider.Ecology != this || rider.Down || !rider.Alive || rs.Mounted) return;
            if (!BestiaryMounts.Board(rider.Character, steed.Character)) return;
            rs.Steed = steed;
            rs.Mounted = true;
            rs.Rode = true;
            st.Rider = rider;
            RegisterGuard(rider);
            riding++;
            mechFrame = true;
            RecordMechanicUse(rider, BestiaryMechanic.Mount);
            BestiaryAbilityFx.GaitMount(steed.Character.transform.position, true);
            ModBehaviour.DevLog(BestiaryData.LogPrefix + "机制：" + families[rider.FamilyIndex].Id + " 骑上 " + families[steed.FamilyIndex].Id);
        }

        // ---------------- P11 偷东西 ----------------

        /// <summary>每秒：身上揣着的还在不在（失物账里已经结了就放下）；贴到主角身边、冷却过了就下手。</summary>
        private void TickThief(BestiaryMember m, BestiaryMechanicState st, Vector3 pos, bool hasPlayer, Vector3 at, float now)
        {
            bool holding = st.Loot >= 0 && Lost != null && Lost.Holding(st.Loot, m.Character);
            if (!holding) st.Loot = -1;
            CharacterMainControl p = player;
            // 只偷本机主角：房主倒下后「玩家」是队友的代理角色，从它的背包副本里摸会凭空多出一件真物品。
            if (Lost == null || !hasPlayer || p == null || !p.IsMainCharacter || m.Mode == BestiaryEcoMode.Flee) return;
            if (!BestiaryMechanicJudge.StealDue(st.Thief, holding, Team.IsEnemy(m.Team, p.Team), HorizontalD2(pos, at), st.StealReadyAt, now)) return;
            st.StealReadyAt = now + st.Thief.Cooldown;
            Pickpocket(m, st, p, pos, now);
        }

        /// <summary>摸走一件、记下格号、提示与中档打击感，然后逃。背包里没有能偷的返回 false。</summary>
        private bool Pickpocket(BestiaryMember m, BestiaryMechanicState st, CharacterMainControl p, Vector3 pos, float now)
        {
            int slot = Lost.Steal(p, m.Character, tier, seed, ++mechSalt);
            if (slot < 0) return false;
            st.Loot = slot;
            RecordMechanicUse(m, BestiaryMechanic.Thief);
            Vector3 at = p.transform.position;
            BestiaryFxThiefBundle.Steal(at + Vector3.up, m.Character.transform);
            BestiaryHitFeel.Play(BestiaryHitScene.StatusOnPlayer, BestiaryHitTier.Medium, at + Vector3.up, at - pos, BestiaryHitMaterial.Flesh, m.Character, p, null);
            StartFlee(m, BestiaryFleeCause.Spotted, p, now);
            return true;
        }

        /// <summary>
        /// 倒下（dying）/ 注销时：拟态的箱子裂开或悄悄收走；骑手落地；坐骑没了骑手落地（坐骑倒下时有打击感）；
        /// 小偷揣着的那件落在原地（倒下）或最后的位置（收回）。幂等。
        /// </summary>
        private void ReleaseP11(BestiaryMember m, BestiaryMechanicState st, bool dying, Vector3 at)
        {
            GameObject box = st.Box;
            st.Box = null;
            st.Disguised = false;
            if (box != null)
            {
                if (dying) BestiaryMimics.Crack(box, at);
                else BestiaryMimics.Remove(box);
            }
            if (st.Mounted) Dismount(m, st, false);
            BestiaryMember rider = st.Rider;
            st.Rider = null;
            if (!ReferenceEquals(rider, null) && rider.Mech != null && rider.Mech.Mounted && ReferenceEquals(rider.Mech.Steed, m)) Dismount(rider, rider.Mech, dying);
            if (st.Loot >= 0 && Lost != null)
            {
                CharacterMainControl c = m.Character;
                Lost.ThiefGone(st.Loot, c, c != null ? c.transform.position : at, dying);
            }
            st.Loot = -1;
        }

#if BOSSRUSH_DEV
        /// <summary>只读：这一趟某个机制生效过几次（全自动验收 assert:mech_ge 读）。</summary>
        internal int DevMechanicUses(BestiaryMechanic m)
        {
            int i = (int)m;
            return i > 0 && i < mechUses.Length ? mechUses[i] : 0;
        }

        /// <summary>
        /// 只读清理断言：池子里还被占着、但主人已不在这一趟登记里的状态数（倒下清点、收回、关闭都该还回去）；
        /// 玩家身上还挂着吸附 / 糊泥没有；枪声还订着没有；代刷队列里还剩几项。
        /// </summary>
        internal string DevMechanicResidue(out int states, out bool playerEffects, out bool listening)
        {
            states = 0;
            for (int i = 0; i < mechPool.Length; i++)
            {
                BestiaryMember owner = mechPool[i].Owner;
                if (!ReferenceEquals(owner, null) && (disposed || owner.Ecology != this)) states++;
            }
            playerEffects = !ReferenceEquals(latchBy, null) || mudRecords.Count > 0 || latchVeil != null;
            listening = hearing;
            return "stale_states=" + states + ",player_effects=" + playerEffects + ",listening=" + listening + ",brood_queue=" + broodCount;
        }

        // 真实召唤特效验收取景时留住首次召唤；执行器释放后仍走 TickAffixes 和通常的代刷队列。
        internal Func<BestiaryMember, bool> DevDeferSummon;

        internal bool DevSummonFull(BestiaryMember m)
        {
            return m != null && m.Alive && m.Mech != null && m.Mech.Summon != null
                && CountBrood(m, BestiaryBroodKind.Summon) >= m.Mech.Summon.CountMax;
        }

        /// <summary>
        /// F3 全自动验收 bestiary_trigger:&lt;机制&gt;：把这只的这条机制当场发起一次（走法清冷却并盯上主角、词条没有就挂上），只改这一趟的内存。
        /// 当场就该生效的（冲锋、高跳、闪走、变身、下蛋、召唤、治疗、命中词条、包抄、闻声、盲听）当场核计数涨没涨；
        /// 要过一会儿的（绕圈、拴桩、炮台走 10 Hz 转向，分裂、自爆、亡语等调用方打倒它，缩壳等调用方连打几下）只挂上。
        /// 返回 null 表示发起了，否则返回原因。
        /// </summary>
        internal string DevTrigger(BestiaryMechanic mech, BestiaryMember m, CharacterMainControl p)
        {
            if (disposed) return "ecology_closed";
            if (m == null || m.Ecology != this || m.Down || !m.Alive) return "member_not_registered";
            if (p == null || p.mainDamageReceiver == null) return "no_player";
            BestiaryMechanicState st = TakeState(m);
            if (st == null) return "state_pool_full";
            AICharacterController ai = AiOf(m);
            if (ai == null) return "no_ai";
            float now = Time.time;
            Vector3 pos = m.Character.transform.position;
            player = p;
            int before = m.DevMechanicUses(mech);
            bool immediate = true;
            switch (mech)
            {
                case BestiaryMechanic.Charge:
                case BestiaryMechanic.Leap:
                case BestiaryMechanic.CasterBlink:
                case BestiaryMechanic.Orbit:
                case BestiaryMechanic.Tether:
                case BestiaryMechanic.Turret:
                {
                    BestiaryGait g = BestiaryMechanicRules.FindGait(BestiaryMechanicJudge.IdOf(mech));
                    st.Gait = g;
                    st.GaitReadyAt = 0f;
                    if (mech == BestiaryMechanic.CasterBlink) st.Casts = g.Count;
                    ai.searchedEnemy = p.mainDamageReceiver;
                    ai.SetNoticedToTarget(p.mainDamageReceiver);
                    UpdateRoot(m, st);
                    if (BestiaryMechanicJudge.Steers(g.Id))
                    {
                        mechFrame = true;
                        steerAt = 0f;
                    }
                    if (mech == BestiaryMechanic.Charge || mech == BestiaryMechanic.Leap || mech == BestiaryMechanic.CasterBlink)
                        TickGait(m, st, ai, pos, p, true, now);
                    else immediate = false;
                    break;
                }
                case BestiaryMechanic.BlindHearing:
                {
                    BestiaryGait g = BestiaryMechanicRules.FindGait("blind_hearing");
                    if (st.BaseGait != g) return "family_not_blind_hearing";
                    if (ai.sightDistance > g.Sight + 0.01f) return "sight_not_cut=" + ai.sightDistance.ToString("0.0");
                    return null;
                }
                case BestiaryMechanic.HalfMorph:
                    if (st.HalfMorph == null) st.HalfMorph = BestiaryMechanicRules.FindAffix("half_morph");
                    Morph(m, st, st.HalfMorph, pos);
                    break;
                case BestiaryMechanic.NightMorph:
                    if (st.NightMorph == null) st.NightMorph = BestiaryMechanicRules.FindAffix("night_morph");
                    NightTurn(m, st, true, pos);
                    break;
                case BestiaryMechanic.Shell:
                    if (st.Shell == null) st.Shell = BestiaryMechanicRules.FindAffix("shell");
                    RegisterGuard(m);
                    st.ShellReadyAt = 0f;
                    st.ShellHits = 0;
                    immediate = false;
                    break;
                case BestiaryMechanic.Egg:
                    if (st.Egg == null) st.Egg = BestiaryMechanicRules.FindAffix("egg");
                    st.EggReadyAt = 0f;
                    TickAffixes(m, st, pos, p, now);
                    break;
                case BestiaryMechanic.Summon:
                    if (st.Summon == null) st.Summon = BestiaryMechanicRules.FindAffix("summon");
                    // 刷出后已经叫满、叫出来的还活着（2026-12-02 实机 uses_before=1、d=8.7）：生产规则本来就不再叫，不算没放。
                    if (m.DevMechanicUses(mech) > 0 && CountBrood(m, BestiaryBroodKind.Summon) >= st.Summon.CountMax) { immediate = false; break; }
                    st.SummonReadyAt = 0f;
                    TickAffixes(m, st, pos, p, now);
                    break;
                case BestiaryMechanic.Heal:
                    if (st.Heal == null) st.Heal = BestiaryMechanicRules.FindAffix("heal");
                    Mend(m, st, pos, now);
                    break;
                case BestiaryMechanic.Split:
                    if (st.Split == null) st.Split = BestiaryMechanicRules.FindAffix("split");
                    immediate = false;
                    break;
                case BestiaryMechanic.Explode:
                    if (st.Explode == null) st.Explode = BestiaryMechanicRules.FindAffix("explode");
                    immediate = false;
                    break;
                case BestiaryMechanic.DeathField:
                    if (st.DeathField == null) st.DeathField = BestiaryMechanicRules.FindAffix("death_field");
                    immediate = false;
                    break;
                case BestiaryMechanic.Latch:
                case BestiaryMechanic.BoneCrack:
                case BestiaryMechanic.Mud:
                case BestiaryMechanic.ArmorGnaw:
                {
                    BestiaryAffix a = BestiaryMechanicRules.FindAffix(BestiaryMechanicJudge.IdOf(mech));
                    if (mech == BestiaryMechanic.Latch) st.Latch = a;
                    else if (mech == BestiaryMechanic.BoneCrack) st.BoneCrack = a;
                    else if (mech == BestiaryMechanic.Mud) st.Mud = a;
                    else st.Gnaw = a;
                    st.GnawReadyAt = 0f;
                    if (mech == BestiaryMechanic.Latch && !ReferenceEquals(latchBy, null)) { latchBy = null; latchOn = null; CloseVeil(); }
                    if (mech == BestiaryMechanic.Mud) ClearMud();
                    ApplyHitAffixes(m, st, p, now, true);
                    break;
                }
                case BestiaryMechanic.Hear:
                    // 调用方先经官方 AIMainBrain.MakeSound 放一声枪响（走真实订阅）；这里清掉目标后照每秒 Tick 的同一个判据判一次。
                    if (!families[m.FamilyIndex].Has(BestiaryTrait.Scavenger)) return "family_not_scavenger";
                    if (!hearing) return "not_listening";
                    if (m.Mode != BestiaryEcoMode.Normal || m.LeaderLinked) return "member_busy_" + m.Mode;
                    ai.searchedEnemy = null;
                    TryHeed(m, st, ai, pos, now);
                    if (m.DevMechanicUses(mech) <= before) return "not_heeded_age=" + (now - soundTime).ToString("0.0");
                    return null;
                case BestiaryMechanic.Flank:
                    st.FlankReadyAt = 0f;
                    if (!TryFlank(m, st, ai, pos, p, now)) return "no_flank_rank_or_point";
                    break;
                case BestiaryMechanic.Mimic:
                    // 拟态：当场现形扑人（同走近现形的同一条路：现身 → Reveal）。
                    if (st.BaseGait == null || st.BaseGait.Id != "mimic") return "family_not_mimic";
                    if (!st.Disguised) return "not_disguised";
                    if (m.Dormant) Emerge(m, BestiaryMechanicJudge.MimicLurk, p, now);
                    Reveal(m, st, now, true);
                    break;
                case BestiaryMechanic.Mount:
                    // 骑乘：当场叫一次坐骑（排进代刷队列，刷出来才骑上；调用方等几秒再读 DevP11 的 mounted）。
                    if (st.BaseGait == null || st.BaseGait.Id != "mount") return "family_not_mount";
                    if (st.Mounted) return null;
                    if (!BestiaryMechanicJudge.MayBreed(st.Brood)) return "brood_cannot_ride";
                    st.Rode = false;
                    if (CountBrood(m, BestiaryBroodKind.Mount) == 0) CallSteed(m, st, now);
                    immediate = false;
                    break;
                case BestiaryMechanic.Thief:
                    // 偷东西：不看距离与冷却当场摸一件（真改主角背包，调用方只在测试存档上跑）。
                    if (st.Thief == null) st.Thief = BestiaryMechanicRules.FindAffix("thief");
                    if (Lost == null) return "no_lost_ledger";
                    if (st.Loot >= 0 && Lost.Holding(st.Loot, m.Character)) return "already_holding";
                    st.StealReadyAt = 0f;
                    if (!Pickpocket(m, st, p, pos, now)) return "nothing_stealable";
                    break;
                default:
                    return "not_triggerable";
            }
            if (immediate && m.DevMechanicUses(mech) <= before) return "not_fired_d=" + Mathf.Sqrt(HorizontalD2(pos, p.transform.position)).ToString("0.0");
            return null;
        }

        /// <summary>只读（全自动验收 / F3）：这只的 P11 状态与这一趟的拟态、骑乘、胶带、吸附遮挡、失物读数。</summary>
        internal string DevP11(BestiaryMember m)
        {
            BestiaryMechanicState st = m != null ? m.Mech : null;
            string own = st == null ? "state=none"
                : "disguised=" + st.Disguised + ",box=" + (st.Box != null) + ",dormant=" + m.Dormant + ",mounted=" + st.Mounted + ",rode=" + st.Rode
                  + ",steed=" + (!ReferenceEquals(st.Steed, null) && st.Steed.Alive) + ",rider=" + !ReferenceEquals(st.Rider, null) + ",loot=" + st.Loot
                  + ",rooted=" + (m.Boosted && m.BoostSpeed < 0f) + ",ability=" + (m.Ability != null ? m.Ability.Id : "none");
            return own + ",disguised_n=" + disguised + ",riding_n=" + riding + ",tapes=" + tapes
                + ",veil=" + (latchVeil != null ? latchVeil.Fraction.ToString("0.00") : "none") + ",lost={" + (Lost != null ? Lost.DevDescribe() : "none") + "}";
        }

        /// <summary>
        /// 只读清理断言（全自动验收 assert:p11_clean）：P11 留下的残留件数——没在吸附却还糊着的墨、现形后还挂着的箱子、
        /// 骑着却没有坐骑 / 坐骑已不在这一趟的骑手；习性层关了以后墨还在也算。
        /// </summary>
        internal string DevP11Residue(out int residue)
        {
            int boxes = 0, strays = 0;
            for (int i = 0; i < members.Count; i++)
            {
                BestiaryMember o = members[i];
                BestiaryMechanicState st = o != null ? o.Mech : null;
                if (st == null) continue;
                if (st.Box != null && !st.Disguised) boxes++;
                if (st.Mounted && (ReferenceEquals(st.Steed, null) || st.Steed.Ecology != this || st.Steed.Down)) strays++;
            }
            bool veil = latchVeil != null && (disposed || ReferenceEquals(latchBy, null));
            residue = boxes + strays + (veil ? 1 : 0);
            return "loose_boxes=" + boxes + ",stray_riders=" + strays + ",stray_veil=" + veil + ",tapes=" + tapes;
        }

        /// <summary>只读：主角脸上那片墨（没有为 null）。</summary>
        internal BestiaryFxLatchVeil DevVeil { get { return latchVeil; } }
        internal bool DevLatchFrom(BestiaryMember member, CharacterMainControl target)
        {
            return member != null && target != null && ReferenceEquals(latchBy, member) && ReferenceEquals(latchOn, target);
        }

        /// <summary>只读：这一趟用上过几卷封箱胶带。</summary>
        internal int DevTapes { get { return tapes; } }
#endif
    }
}
