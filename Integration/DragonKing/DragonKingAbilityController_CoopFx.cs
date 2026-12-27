// ============================================================================
// DragonKingAbilityController_CoopFx.cs - 焚天龙皇的招式投影给联机队友（只有画面，不判伤）
// ============================================================================
// 棱彩弹、永恒彩虹、以太长矛、太阳舞落点圈与光束、冲刺岩浆的伤害都由房主判，队友那台机器上原本什么都没有。
// 房主放招时调一次下面的 CoopShow*，由 BossRushCoopFxRuntimeModule 的白名单转发；房主自己调用时不画（他已经有真的那一份）。
// 对端按同样的时长和轨迹自己走完：弹体照「离龙皇最近的活人」追，碰到人就收；龙皇倒下、转阶段、护崽、换图、断线时一起收掉。
// 这里没有任何伤害结算：岩浆和光束用的是对象池里的同一份特效，它们的伤害组件没有初始化，客机上也没有结算权。
// ============================================================================

using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace BossRush
{
    public partial class DragonKingAbilityController
    {
        private static CoopFxStage coopFxStage;
        private static bool coopFxPreparing;

        private static bool CoopReplaying { get { return BossRushCoopFxRuntimeModule.Replaying && BossRushCoop.IsClient; } }

        // ---------------- 投影入口：房主调用时只负责被转发 ----------------

        /// <summary>龙皇开打前让队友的机器先备好特效包，分帧做，不等第一招才卡一下。</summary>
        internal static void CoopShowPrepare()
        {
            if (CoopReplaying) PrepareCoopFx().Forget();
        }

        /// <summary>棱彩弹：身边一圈弹，先往外飘，再一起追人。</summary>
        internal static void CoopShowBolts(CharacterMainControl boss, CharacterMainControl target, bool duel, Vector3 center)
        {
            if (!CoopReplaying) return;
            CoopFxStage stage = OpenCoopFxStage();
            for (int i = 0; i < DragonKingConfig.PrismaticBoltCount; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, i * 360f / DragonKingConfig.PrismaticBoltCount, 0f) * Vector3.forward;
                stage.AddBolt(boss, target, duel, center + dir + Vector3.up * DragonKingConfig.PlayerTargetHeightOffset, dir,
                    DragonKingConfig.PrismaticBoltDelay, DragonKingConfig.PrismaticBoltTrackingDuration);
            }
        }

        /// <summary>棱彩弹 2：原地转着圈一发一发往外甩。</summary>
        internal static void CoopShowSpiral(CharacterMainControl boss, CharacterMainControl target, bool duel, Vector3 center)
        {
            if (CoopReplaying) OpenCoopFxStage().AddSpiral(boss, target, duel, center + Vector3.up * DragonKingConfig.BossChestHeightOffset);
        }

        /// <summary>孩儿护我：一颗追人的棱彩弹。</summary>
        internal static void CoopShowBolt(CharacterMainControl boss, CharacterMainControl target, bool duel, Vector3 from, Vector3 direction)
        {
            if (CoopReplaying) OpenCoopFxStage().AddBolt(boss, target, duel, from, direction, 0f, DragonKingConfig.PrismaticBoltTrackingDuration);
        }

        /// <summary>永恒彩虹：一圈星绕着龙皇散开再收回来。</summary>
        internal static void CoopShowRainbow(CharacterMainControl boss, Vector3 center)
        {
            if (CoopReplaying) OpenCoopFxStage().AddRainbow(boss, center);
        }

        /// <summary>以太长矛：一条贴地预警，charge 秒后两头各射一根。</summary>
        internal static void CoopShowLance(CharacterMainControl boss, CharacterMainControl target, bool duel, Vector3 center, float rotation, float charge)
        {
            if (CoopReplaying) OpenCoopFxStage().AddLine(boss, target, duel, center, rotation, charge, 0.08f, 1f, true, true);
        }

        /// <summary>以太长矛 2：一波预警同时画出来，再从同一头齐射。落点公式与 ExecuteEtherealLance2 共用 ScreenLancePoint。</summary>
        internal static void CoopShowLanceFan(CharacterMainControl boss, CharacterMainControl target, bool duel, Vector3 center, Vector3 forward, bool front)
        {
            if (!CoopReplaying) return;
            CoopFxStage stage = OpenCoopFxStage();
            int count = DragonKingConfig.ScreenLancePerWave;
            for (int i = 0; i < count; i++)
                stage.AddLine(boss, target, duel, ScreenLancePoint(center, forward, i), i * 5f, 0.5f, 0.3f, 10f / count, front, !front);
        }

        /// <summary>太阳舞的落点圈。</summary>
        internal static void CoopShowSunWarning(CharacterMainControl boss, Vector3 at, float seconds)
        {
            if (CoopReplaying && seconds > 0f) OpenCoopFxStage().AddTimed(boss, CreateWarningCircle(at, seconds), Mathf.Min(seconds, 10f), true);
        }

        /// <summary>太阳舞的光束组。</summary>
        internal static void CoopShowSunBeam(CharacterMainControl boss, Vector3 at)
        {
            if (CoopReplaying) OpenCoopFxStage().AddTimed(boss, DragonKingAssetManager.AcquireSharedEffect(DragonKingConfig.SunBeamGroupPrefab, at, Quaternion.identity), DragonKingConfig.SunDanceDuration, false);
        }

        /// <summary>冲刺留在地上的一块岩浆。</summary>
        internal static void CoopShowLava(CharacterMainControl boss, Vector3 at, Quaternion rotation)
        {
            if (CoopReplaying) OpenCoopFxStage().AddTimed(boss, DragonKingAssetManager.AcquireSharedEffect(DragonKingConfig.DashTrailPrefab, at, rotation), DragonKingConfig.LavaDuration, false);
        }

        /// <summary>房主那边把这只龙皇的招全收了（转阶段、护崽、全员倒下）：队友这边一起收。</summary>
        internal static void CoopShowClear(CharacterMainControl boss)
        {
            if (CoopReplaying && coopFxStage != null) coopFxStage.Clear(boss);
        }

        // ---------------- 对端 ----------------

        private static async UniTaskVoid PrepareCoopFx()
        {
            if (coopFxPreparing || DragonKingAssetManager.LoadFailedThisScene) return;
            coopFxPreparing = true;
            try { await DragonKingAssetManager.PrepareForHeldWeapon(ModBehaviour.GetModPath(), CoopFxNotNeeded); }
            catch (Exception e) { ModBehaviour.DevLog("[DragonKing] 队友端特效预备失败: " + e.Message); }
            finally { coopFxPreparing = false; }
        }

        private static bool CoopFxNotNeeded() { return !BossRushCoop.IsClient; }

        private static CoopFxStage OpenCoopFxStage()
        {
            if (coopFxStage != null) return coopFxStage;
            // 中途加入的人没收到开打那一次预备，第一招来时补上；包没好之前弹体先用后备光团顶着，预警线和圈不靠包。
            if (!DragonKingAssetManager.IsLoaded) PrepareCoopFx().Forget();
            coopFxStage = new GameObject("DragonKing_CoopFx").AddComponent<CoopFxStage>();
            return coopFxStage;
        }

        /// <summary>对端的舞台：一个物体推进这只（几只）龙皇投影过来的全部招式，空了就不做事，换图或断线时自毁。</summary>
        private sealed class CoopFxStage : MonoBehaviour
        {
            private struct Shot
            {
                public GameObject Go;
                public Rigidbody Body;
                public CharacterMainControl Boss, Target;
                public bool Duel, Lance, Cruising;
                public Vector3 Velocity;
                public float StartsAt, TrackSeconds, Left;
            }
            private struct Line
            {
                public GameObject Go;
                public CharacterMainControl Boss, Target;
                public bool Duel, Front, Back;
                public float FiresAt;
            }
            private struct Spiral
            {
                public CharacterMainControl Boss, Target;
                public bool Duel;
                public Vector3 Center;
                public float StartedAt;
                public int Emitted;
            }
            private struct Rainbow
            {
                public CharacterMainControl Boss;
                public GameObject[] Stars;
                public Vector3 Center;
                public float StartedAt;
            }
            private struct Timed
            {
                public GameObject Go;
                public CharacterMainControl Boss;
                public float Until;
                public bool Circle;
            }

            /// <summary>同时在场的弹体上限；正常一只龙皇最多三十来根，超出就不再画。</summary>
            private const int MostShots = 256;
            private const float LanceSpeed = 40f, LanceSpawnDistance = 30f, LanceReach = 2f, LineLength = 50f;

            private readonly List<Shot> shots = new List<Shot>(64);
            private readonly List<Line> lines = new List<Line>(32);
            private readonly List<Spiral> spirals = new List<Spiral>(2);
            private readonly List<Rainbow> rainbows = new List<Rainbow>(2);
            private readonly List<Timed> timed = new List<Timed>(32);
            private readonly Action<GameObject> returnLine = ReturnWarningLine;
            private int scene;

            private void Awake() { scene = BossRushCoop.SceneGeneration; }

            internal void AddBolt(CharacterMainControl boss, CharacterMainControl target, bool duel, Vector3 at, Vector3 dir, float hold, float track)
            {
                if (shots.Count >= MostShots || dir.sqrMagnitude < 0.0001f) return;
                dir = dir.normalized;
                GameObject go = DragonKingAssetManager.AcquireSharedEffect(DragonKingConfig.PrismaticBoltPrefab, at, Quaternion.LookRotation(dir));
                if (go == null) return;
                go.transform.localScale = Vector3.one * DragonKingConfig.PrismaticBoltScale;
                Shot shot = new Shot { Go = go, Body = go.GetComponent<Rigidbody>(), Boss = boss, Target = target, Duel = duel,
                    Velocity = dir * DragonKingConfig.PrismaticBoltSpeed, StartsAt = Time.time + hold, TrackSeconds = track };
                if (shot.Body != null) shot.Body.velocity = shot.Velocity;
                shots.Add(shot);
            }

            internal void AddSpiral(CharacterMainControl boss, CharacterMainControl target, bool duel, Vector3 center)
            {
                spirals.Add(new Spiral { Boss = boss, Target = target, Duel = duel, Center = center, StartedAt = Time.time });
            }

            internal void AddRainbow(CharacterMainControl boss, Vector3 center)
            {
                GameObject[] stars = new GameObject[DragonKingConfig.RainbowStarCount];
                for (int i = 0; i < stars.Length; i++)
                    stars[i] = DragonKingAssetManager.AcquireSharedEffect(DragonKingConfig.RainbowStarPrefab, center + Vector3.up * DragonKingConfig.PlayerTargetHeightOffset, Quaternion.identity);
                rainbows.Add(new Rainbow { Boss = boss, Stars = stars, Center = center, StartedAt = Time.time });
            }

            internal void AddLine(CharacterMainControl boss, CharacterMainControl target, bool duel, Vector3 center, float rotation, float charge, float appear, float band, bool front, bool back)
            {
                GameObject go = CreateHorizontalWarningLine(center, LineLength, rotation, charge, appear, band);
                if (go == null) return;
                lines.Add(new Line { Go = go, Boss = boss, Target = target, Duel = duel, Front = front, Back = back, FiresAt = Time.time + Mathf.Clamp(charge, 0f, 10f) });
            }

            internal void AddTimed(CharacterMainControl boss, GameObject go, float seconds, bool circle)
            {
                if (go != null) timed.Add(new Timed { Go = go, Boss = boss, Until = Time.time + seconds, Circle = circle });
            }

            /// <summary>收掉这只龙皇的招；认不出是哪只（传空）就全收。</summary>
            internal void Clear(CharacterMainControl boss)
            {
                bool all = boss == null;
                for (int i = shots.Count - 1; i >= 0; i--)
                    if (all || shots[i].Boss == boss) { DragonKingAssetManager.ReleaseEffect(shots[i].Go); shots.RemoveAt(i); }
                for (int i = lines.Count - 1; i >= 0; i--)
                    if (all || lines[i].Boss == boss) { ReturnWarningLine(lines[i].Go); lines.RemoveAt(i); }
                for (int i = spirals.Count - 1; i >= 0; i--)
                    if (all || spirals[i].Boss == boss) spirals.RemoveAt(i);
                for (int i = rainbows.Count - 1; i >= 0; i--)
                    if (all || rainbows[i].Boss == boss) { ReleaseStars(rainbows[i]); rainbows.RemoveAt(i); }
                for (int i = timed.Count - 1; i >= 0; i--)
                    if (all || timed[i].Boss == boss) { ReleaseTimed(timed[i]); timed.RemoveAt(i); }
            }

            private void Update()
            {
                if (!BossRushCoop.IsClient || BossRushCoop.SceneGeneration != scene)
                {
                    Clear(null);
                    Destroy(gameObject);
                    return;
                }
                TickSpirals();
                TickRainbows();
                TickLines();
                TickShots();
                for (int i = timed.Count - 1; i >= 0; i--)
                {
                    if (timed[i].Go != null && Time.time < timed[i].Until && !Gone(timed[i].Boss)) continue;
                    ReleaseTimed(timed[i]);
                    timed.RemoveAt(i);
                }
            }

            private void TickSpirals()
            {
                int total = Mathf.RoundToInt(DragonKingConfig.SpiralFireDuration / DragonKingConfig.SpiralFireInterval);
                for (int i = spirals.Count - 1; i >= 0; i--)
                {
                    Spiral spiral = spirals[i];
                    if (Gone(spiral.Boss)) { spirals.RemoveAt(i); continue; }
                    while (spiral.Emitted < total && Time.time >= spiral.StartedAt + spiral.Emitted * DragonKingConfig.SpiralFireInterval)
                    {
                        Vector3 dir = Quaternion.Euler(0f, spiral.Emitted * DragonKingConfig.SpiralAngleIncrement, 0f) * Vector3.forward;
                        AddBolt(spiral.Boss, spiral.Target, spiral.Duel, spiral.Center, dir, 0f, DragonKingConfig.PrismaticBolt2TrackingDuration);
                        spiral.Emitted++;
                    }
                    if (spiral.Emitted >= total) spirals.RemoveAt(i);
                    else spirals[i] = spiral;
                }
            }

            private void TickRainbows()
            {
                for (int i = rainbows.Count - 1; i >= 0; i--)
                {
                    Rainbow rainbow = rainbows[i];
                    float elapsed = Time.time - rainbow.StartedAt, half = DragonKingConfig.RainbowDuration * 0.5f;
                    if (elapsed >= DragonKingConfig.RainbowDuration || Gone(rainbow.Boss)) { ReleaseStars(rainbow); rainbows.RemoveAt(i); continue; }
                    Vector3 center = rainbow.Boss != null ? rainbow.Boss.transform.position : rainbow.Center;
                    float radius = DragonKingConfig.RainbowMaxRadius * (elapsed < half ? elapsed / half : 1f - (elapsed - half) / half);
                    for (int s = 0; s < rainbow.Stars.Length; s++)
                    {
                        if (rainbow.Stars[s] == null) continue;
                        float angle = (s * 360f / rainbow.Stars.Length + DragonKingConfig.RainbowRotationSpeed * elapsed) * Mathf.Deg2Rad;
                        rainbow.Stars[s].transform.position = center + new Vector3(Mathf.Cos(angle) * radius, 1f, Mathf.Sin(angle) * radius);
                    }
                }
            }

            private void TickLines()
            {
                for (int i = lines.Count - 1; i >= 0; i--)
                {
                    Line line = lines[i];
                    bool gone = line.Go == null || Gone(line.Boss);
                    if (!gone && Time.time < line.FiresAt) continue;
                    lines.RemoveAt(i);
                    if (gone) { ReturnWarningLine(line.Go); continue; }
                    Vector3 at = line.Go.transform.position, forward = line.Go.transform.rotation * Vector3.forward;
                    if (line.Back) AddLance(line, at, forward);
                    if (line.Front) AddLance(line, at, -forward);
                    DragonKingLanceWarning warning = line.Go.GetComponent<DragonKingLanceWarning>();
                    if (warning != null && line.Go.activeInHierarchy) warning.Flash(returnLine);
                    else ReturnWarningLine(line.Go);
                }
            }

            private void AddLance(Line line, Vector3 through, Vector3 dir)
            {
                if (shots.Count >= MostShots) return;
                GameObject go = DragonKingAssetManager.AcquireSharedEffect(DragonKingConfig.EtherealLancePrefab, through - dir * LanceSpawnDistance, Quaternion.LookRotation(dir));
                if (go == null) return;
                ActivateLanceBlade(go);
                shots.Add(new Shot { Go = go, Boss = line.Boss, Target = line.Target, Duel = line.Duel, Lance = true, Velocity = dir * LanceSpeed, Left = LanceSpawnDistance * 2f });
            }

            private void TickShots()
            {
                for (int i = shots.Count - 1; i >= 0; i--)
                {
                    Shot shot = shots[i];
                    if (shot.Go != null && shot.Go.activeInHierarchy && !Gone(shot.Boss) && (shot.Lance ? FlyLance(ref shot) : FlyBolt(ref shot)))
                    {
                        shots[i] = shot;
                        continue;
                    }
                    DragonKingAssetManager.ReleaseEffect(shot.Go);
                    shots.RemoveAt(i);
                }
            }

            private static bool FlyLance(ref Shot shot)
            {
                Vector3 step = shot.Velocity * Time.deltaTime;
                shot.Go.transform.position += step;
                shot.Left -= step.magnitude;
                return shot.Left > 0f && !Touches(shot, LanceReach);
            }

            /// <summary>与 UpdateTrackingProjectiles 同一套追踪：先按追踪强度拐向目标，追够时间后保持直飞。</summary>
            private static bool FlyBolt(ref Shot shot)
            {
                float age = Time.time - shot.StartsAt;
                if (age < 0f) return true;
                if (age >= DragonKingConfig.PrismaticBoltLifetime || Touches(shot, DragonKingConfig.ProjectileHitRadius)) return false;
                if (age < shot.TrackSeconds)
                {
                    CharacterMainControl target = shot.Duel ? shot.Target
                        : BossRushCoop.GetCombatTarget(shot.Boss != null ? shot.Boss.transform.position : shot.Go.transform.position);
                    if (target != null)
                    {
                        Vector3 aim = target.transform.position + Vector3.up * DragonKingConfig.PlayerTargetHeightOffset;
                        shot.Velocity = Vector3.Lerp(shot.Velocity, (aim - shot.Go.transform.position).normalized * DragonKingConfig.PrismaticBoltSpeed,
                            DragonKingConfig.PrismaticBoltTrackingStrength * Time.deltaTime * 5f);
                    }
                }
                else if (!shot.Cruising)
                {
                    shot.Cruising = true;
                    if (shot.Velocity.sqrMagnitude > 0.01f) shot.Velocity = shot.Velocity.normalized * DragonKingConfig.PrismaticBoltSpeed;
                }
                if (shot.Body != null) shot.Body.velocity = shot.Velocity;
                else shot.Go.transform.position += shot.Velocity * Time.deltaTime;
                if (shot.Velocity.sqrMagnitude > 0.01f) shot.Go.transform.rotation = Quaternion.LookRotation(shot.Velocity);
                return true;
            }

            /// <summary>只决定画面上什么时候收弹，扣血以房主为准。</summary>
            private static bool Touches(Shot shot, float reach)
            {
                Vector3 at = shot.Go.transform.position;
                if (shot.Duel) return Near(shot.Target, at, reach);
                IReadOnlyList<BossRushCoopPlayer> players = BossRushCoop.Players;
                for (int i = 0; i < players.Count; i++)
                    if (players[i].IsAlive && Near(players[i].Character, at, reach)) return true;
                return false;
            }

            private static bool Near(CharacterMainControl who, Vector3 at, float reach)
            {
                return who != null && !BossSkillDamageRules.IsDodging(who)
                    && (who.transform.position + Vector3.up * DragonKingConfig.PlayerTargetHeightOffset - at).sqrMagnitude < reach * reach;
            }

            /// <summary>放招时认得出的那只龙皇已经倒下或被收走。一开始就认不出（离得太远没有复刻）不算。</summary>
            private static bool Gone(CharacterMainControl boss)
            {
                return !ReferenceEquals(boss, null) && (boss == null || (boss.Health != null && boss.Health.IsDead));
            }

            private static void ReleaseStars(Rainbow rainbow)
            {
                foreach (GameObject star in rainbow.Stars) DragonKingAssetManager.ReleaseEffect(star);
            }

            private static void ReleaseTimed(Timed entry)
            {
                if (entry.Circle) ReturnWarningCircle(entry.Go);
                else DragonKingAssetManager.ReleaseEffect(entry.Go);
            }

            /// <summary>舞台随场景一起没了：池里取出来的特效可能还在常驻场景里，直接销毁，不再碰正在拆的池。</summary>
            private void OnDestroy()
            {
                if (ReferenceEquals(coopFxStage, this)) coopFxStage = null;
                foreach (Shot shot in shots) Discard(shot.Go);
                foreach (Line line in lines) Discard(line.Go);
                foreach (Timed entry in timed) Discard(entry.Go);
                foreach (Rainbow rainbow in rainbows)
                    foreach (GameObject star in rainbow.Stars) Discard(star);
            }

            private static void Discard(GameObject go) { if (go != null) Destroy(go); }
        }
    }
}
