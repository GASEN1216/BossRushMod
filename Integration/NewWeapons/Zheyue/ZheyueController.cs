// ============================================================================
// ZheyueController.cs - 折月：画折痕、收剑、飞回去、碎开
// ============================================================================
// 常驻一个物体；没拿折月、也没有正在碎的折痕时，每帧看一眼就返回（AGENTS §4.12）。
// 左键由 ZheyueAttackPatch 从官方挥砍起手接进来；右键读官方瞄准键，拿着折月时不进瞄准。
// 折痕归这里管：九道封顶、十秒散掉、换手死亡切图全散。已经重劈下去的那一碎不受换手影响，剑是出手那刻的剑。
// ============================================================================

using System;
using System.Collections.Generic;
using System.Reflection;
using ECM2;
using UnityEngine;

namespace BossRush
{
    internal sealed class ZheyueController : MonoBehaviour
    {
        internal static ZheyueController Instance { get; private set; }

        private readonly List<ZheyueFold> folds = new List<ZheyueFold>(ZheyueRules.MaxFolds + 1);
        private readonly ZheyueFoldFx[] marks = new ZheyueFoldFx[ZheyueRules.MaxFolds + 1];
        private readonly List<ZheyueFold> plan = new List<ZheyueFold>(ZheyueRules.MaxFolds), far = new List<ZheyueFold>(ZheyueRules.MaxFolds);
        private ZheyueRideAction ride;
        private ZheyueDragonFx dragon;
        private ZheyueScreenFx screen;
        private Transform stage;
        private DuckovItemAgent held;
        private bool wasHolding;
        private float foldsUntil;
        private readonly List<BossRushStatModifierRecord> sense = new List<BossRushStatModifierRecord>(1);
        private float rideUntil;
        private static bool taught;

        // ---- 突进 ----
        private readonly HashSet<int> dashStruck = new HashSet<int>();
        private ZheyueFold dash;
        private CharacterMovement dashMover;
        private CharacterMainControl dashPlayer;
        private ZheyueEdge dashEdge;
        private Vector3 dashPut, dashDir;
        private float dashTime, dashFor, dashK;

        // ---- 碎 ----
        private readonly List<ZheyueFoldFx> breaking = new List<ZheyueFoldFx>(ZheyueRules.MaxFolds);
        private readonly List<DamageReceiver> breakOn = new List<DamageReceiver>(32);
        private readonly HashSet<int> breakStruck = new HashSet<int>();
        private ZheyueEdge breakEdge;
        private DamageReceiver breakVictim;
        private Vector3 breakAt;
        private float breakClock = -1f;
        private bool breakDrawn;

        /// <summary>给实测和 F3 读的：现在几道折痕、在不在飞、碎裂还剩多久。</summary>
        internal int FoldCount { get { return folds.Count; } }
        internal bool Riding { get { return ride != null && ride.Running; } }
        internal bool Dashing { get { return dash != null; } }
        internal bool Breaking { get { return breakClock >= 0f; } }

        // ====================================================================
        // 生命周期
        // ====================================================================

        internal static void EnsureCreated()
        {
            if (Instance != null) return;
            GameObject go = new GameObject("BossRush_Zheyue");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<ZheyueController>();
        }

        internal static void DestroyInstance()
        {
            ZheyueController it = Instance;
            Instance = null;
            if (it == null) return;
            it.Scatter(true);
            Destroy(it.gameObject);
        }

        private void Awake()
        {
            ride = gameObject.AddComponent<ZheyueRideAction>();
        }

        private void OnDestroy()
        {
            Scatter(true);
            if (Instance == this) Instance = null;
        }

        internal void OnSceneChanged()
        {
            Scatter(true);
            aim = null;
            nextResolve = 0f;
        }

        /// <summary>特效都挂在这一个台子上：切图、死亡时一把收走。</summary>
        private Transform Stage()
        {
            if (stage == null)
            {
                stage = new GameObject("Zheyue_Stage").transform;
                stage.SetParent(transform, false);
            }
            return stage;
        }

        /// <summary>全散。hard 连已经劈下去的那一碎也一起收掉（切图、死亡、Mod 卸载）。</summary>
        private void Scatter(bool hard)
        {
            EndDash(false);
            if (ride != null && ride.Running) ride.StopAction();
            for (int i = 0; i < folds.Count; i++) Fade(folds[i]);
            folds.Clear();
            held = null;
            wasHolding = false;
            rideUntil = 0f;
            Sense(null);
            ZheyueSound.Quiet(0.15f);
            if (!hard) return;
            ZheyueSound.Cut();
            breakClock = -1f;
            breaking.Clear();
            breakOn.Clear();
            breakVictim = null;
            Array.Clear(marks, 0, marks.Length);
            if (dragon != null) { dragon.Dispose(); dragon = null; }
            if (screen != null) { screen.Dispose(); screen = null; }
            if (stage != null)
            {
                stage.gameObject.SetActive(false);
                Destroy(stage.gameObject);
                stage = null;
            }
        }

        internal static void ResetStaticCaches() { taught = false; }

        // ====================================================================
        // 每帧
        // ====================================================================

        private void Update()
        {
            ZheyueSound.Tick();
            if (!wasHolding && breakClock < 0f && !ModBehaviour.CanRunGameplayRuntimeCached()) return;
            ZheyueCombat.Tick();
            CharacterMainControl player = CharacterMainControl.Main;
            bool alive = player != null && player.Health != null && !player.Health.IsDead;
            if (breakClock >= 0f)
            {
                if (alive) TickBreak(player, Time.deltaTime);
                else Scatter(true);
            }
            Sense(alive && (folds.Count > 0 || Riding || Breaking) ? player : null);
            bool holding = alive && NewWeaponEquipState.IsHolding(ZheyueConfig.TypeId);
            if (!holding || held != null && held != player.CurrentHoldItemAgent)
            {
                if (wasHolding) Scatter(!alive);
                if (!holding) return;
            }
            held = player.CurrentHoldItemAgent;
            if (!wasHolding)
            {
                wasHolding = true;
                Warm();
                if (!taught)
                {
                    taught = true;
                    Say(player, L10n.T("剑身往前一沉，像认得路", "The blade leans forward, as if it knows the way"));
                }
            }
            ZheyueHandVisual.Count(Riding ? 0 : folds.Count);
            CalmAim();
            if (dash != null) TickDash(Time.deltaTime);
            if (folds.Count > 0) TickFolds();
            // 冲到一半就按右键也算数：记一小会儿，冲完马上收剑
            if (Pressed()) rideUntil = Time.time + ZheyueConfig.RideBuffer;
            if (Time.time < rideUntil && TryRide(player)) rideUntil = 0f;
        }

        private void LateUpdate()
        {
            if (wasHolding) CalmAim();
        }

        /// <summary>
        /// 官方视野跟着准星走，人穿过敌人以后，敌人就在身后看不见了；飞的时候更是一半时间都看不见在砍谁。
        /// 地上还有折痕、在飞、在碎的时候，把身边一圈都看得清；折痕没了就收回。
        /// </summary>
        private void Sense(CharacterMainControl player)
        {
            if (player != null == sense.Count > 0) return;
            if (player == null) { RuntimeStatModifierTracker.RemoveAll(sense, "Zheyue"); return; }
            RuntimeStatModifierTracker.TryAdd(player, "SenseRange", ZheyueConfig.SenseMore, this, sense, "Zheyue", ItemStatsSystem.Stats.ModifierType.Add);
        }

        /// <summary>拿到手里才备料：龙影的网格、屏边的暗角。</summary>
        private void Warm()
        {
            ZheyueTextures.Warm();
            if (dragon == null) dragon = ZheyueDragonFx.Create(transform);
            if (screen == null) screen = ZheyueScreenFx.Create(transform);
        }

        private void TickFolds()
        {
            if (Riding) return;
            float left = foldsUntil - Time.time;
            if (left <= 0f)
            {
                for (int i = 0; i < folds.Count; i++) Fade(folds[i]);
                folds.Clear();
                ZheyueSound.Fade();
                return;
            }
            // 最后两秒一口一口地暗下去，来得及补一道或者收剑
            float dim = left < 2f ? 0.45f + 0.35f * Mathf.Cos(left * Mathf.PI * 3f) : 1f;
            for (int i = 0; i < folds.Count; i++) if (marks[folds[i].Slot] != null) marks[folds[i].Slot].Level(dim);
        }

        private void Fade(ZheyueFold fold)
        {
            if (fold.Slot < 0) return;
            ZheyueFoldFx mark = marks[fold.Slot];
            marks[fold.Slot] = null;
            fold.Slot = -1;
            if (mark != null) mark.Scatter();
        }

        // ====================================================================
        // 左键：突进、留折痕
        // ====================================================================

        /// <summary>官方挥砍起手时调用。接得住就返回 true，伤害由这边结。</summary>
        internal static bool TryDraw(CharacterMainControl player)
        {
            ZheyueController it = Instance;
            return it != null && it.Draw(player);
        }

        private bool Draw(CharacterMainControl player)
        {
            ZheyueEdge edge;
            // 骑着东西、被别的东西接管了移动时，就是一记普通挥砍
            if (Riding || dash != null || player.ridingVehicleType != 0 || !player.movementControl.MovementEnabled || !ZheyueEdge.Take(player, out edge)) return false;
            CharacterMovement mover = ZheyueGround.MoverOf(player);
            if (mover == null) return false;
            Vector3 to = player.GetCurrentAimPoint() - player.transform.position;
            to.y = 0f;
            Vector3 dir = to.magnitude > 0.35f ? to.normalized : player.CurrentAimDirection;
            dir.y = 0f;
            dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector3.forward;
            var fold = new ZheyueFold();
            ZheyueGround.Probe(player, dir, ZheyueRules.DashLength(to.magnitude, ZheyueConfig.DashMin, ZheyueConfig.DashMax), fold.Points);
            dash = fold;
            dashPlayer = player;
            dashMover = mover;
            dashEdge = edge;
            dashDir = dir;
            dashTime = dashK = 0f;
            dashFor = ZheyueConfig.DashBaseSeconds + ZheyueConfig.DashSecondsPerMeter * fold.Length;
            dashStruck.Clear();
            dashPut = player.transform.position;
            player.movementControl.ForceTurnTo(dir);
            ZheyueRideAction.Loose(player, mover, true);
            if (fold.Length >= ZheyueConfig.MinFoldLength)
            {
                fold.Slot = FreeSlot();
                marks[fold.Slot] = ZheyueFoldFx.Open(Stage(), fold.Points);
            }
            if (screen != null) screen.Glide(0.075f);
            ZheyueSound.Draw(Mathf.Min(folds.Count, ZheyueRules.MaxFolds - 1));
            ZheyueHandVisual.Surge(0.55f);
            ZheyueCombat.Shake(dir, ZheyueConfig.ShakeDash, false);
            return true;
        }

        private int FreeSlot()
        {
            for (int i = 0; i < marks.Length; i++)
            {
                bool used = false;
                for (int k = 0; k < folds.Count; k++) used |= folds[k].Slot == i;
                if (!used) return i;
            }
            return 0;
        }

        private void TickDash(float dt)
        {
            if (dt <= 0f) return;
            CharacterMainControl player = dashPlayer;
            if (player == null || (player.transform.position - dashPut).sqrMagnitude > 2.25f) { EndDash(false); return; }
            if (player.Dashing) { EndDash(true); return; }   // 半路翻滚：走了多少留多少
            dashTime += dt;
            float k = Mathf.Clamp01(dashTime / dashFor), eased = 1f - (1f - k) * (1f - k);
            Vector3 from = dash.Points.Count > 1 ? dash.At(dashK) : dash.Start, to = dash.Points.Count > 1 ? dash.At(eased) : dash.Start;
            // 剑尖比人快半步：贴着墙砍、停在它跟前砍，都够得着
            ZheyueCombat.Sweep(player, dashEdge, ZheyueCut.Dash, 1f, from, to + dashDir * 0.9f, ZheyueConfig.DashReach, dashStruck, null);
            dashK = eased;
            dashPut = to;
            ZheyueGround.Put(dashMover, to);
            player.movementControl.ForceTurnTo(dashDir);
            if (dash.Slot >= 0 && marks[dash.Slot] != null) marks[dash.Slot].Reveal(eased);
            if (k >= 1f) EndDash(true);
        }

        private void EndDash(bool keep)
        {
            ZheyueFold fold = dash;
            if (fold == null) return;
            dash = null;
            ZheyueRideAction.Loose(dashPlayer, dashMover, false);
            if (screen != null) screen.Glide(0f);
            if (fold.Slot < 0) return;
            if (!keep || fold.Length * dashK < ZheyueConfig.MinFoldLength) { Fade(fold); return; }
            if (dashK < 0.999f) Cut(fold, dashK);
            if (folds.Count >= ZheyueRules.MaxFolds)
            {
                Fade(folds[0]);
                folds.RemoveAt(0);
            }
            folds.Add(fold);
            foldsUntil = Time.time + ZheyueConfig.FoldSeconds;
            marks[fold.Slot].Settle(fold.Points, folds.Count);
            if (folds.Count == ZheyueRules.MinFolds || folds.Count == ZheyueRules.MaxFolds) ZheyueHandVisual.Surge(1f);
            if (folds.Count == ZheyueRules.MaxFolds) ZheyueSound.Full();
        }

        private static void Cut(ZheyueFold fold, float k)
        {
            Vector3 end = fold.At(k);
            float left = fold.Length * k;
            int n = 1;
            for (; n < fold.Points.Count; n++)
            {
                float leg = Vector3.Distance(fold.Points[n - 1], fold.Points[n]);
                if (left <= leg) break;
                left -= leg;
            }
            if (n < fold.Points.Count) fold.Points.RemoveRange(n, fold.Points.Count - n);
            fold.Points.Add(end);
        }

        // ====================================================================
        // 右键：飞回去
        // ====================================================================

        /// <summary>这一下右键有没有着落：飞起来了、剑抖了一下、或者现在根本不该理它，都算有。还在冲、还在滚就返回 false，稍后再试。</summary>
        private bool TryRide(CharacterMainControl player)
        {
            if (Riding || !Allowed()) return true;
            if (dash != null || player.Dashing) return false;
            CharacterActionBase busy = player.CurrentAction;
            if (busy != null && busy.Running && !(busy is CA_Attack)) return false;
            ZheyueEdge edge;
            if (!player.movementControl.MovementEnabled || player.ridingVehicleType != 0 || !ZheyueEdge.Take(player, out edge)) return false;
            ZheyueRules.Plan(folds, player.transform.position, ZheyueConfig.FirstLinkMax, ZheyueConfig.LinkMax, plan, far);
            if (!ZheyueRules.CanRide(plan.Count))
            {
                // 收不住：剑抖一下，不出招，折痕还在
                ZheyueHandVisual.Tremble();
                ZheyueSound.Refuse();
                return true;
            }
            bool full = folds.Count >= ZheyueRules.MaxFolds;
            if (busy != null && busy.Running && !busy.StopAction()) return false;
            if (!ride.Begin(this, player, plan, full, edge)) return false;
            for (int i = 0; i < far.Count; i++) { Fade(far[i]); folds.Remove(far[i]); }
            return true;
        }

        /// <summary>还骑得住吗：剑还在手上，没打开别的界面。</summary>
        internal bool StillRiding(CharacterMainControl player)
        {
            if (player != CharacterMainControl.Main || !NewWeaponEquipState.IsHolding(ZheyueConfig.TypeId)) return false;
            try { return Duckov.UI.View.ActiveView == null; }
            catch { return false; }
        }

        internal void RideOpened(List<ZheyueFold> flown)
        {
            CharacterMainControl player = CharacterMainControl.Main;
            ZheyueSound.Sheath();
            ZheyueHandVisual.Surge(1f);
            if (screen != null) { screen.Dim(0.62f, ZheyueRules.SheathSeconds); screen.Glide(0.17f); }
            for (int i = 0; i < flown.Count; i++)
            {
                ZheyueFoldFx mark = marks[flown[i].Slot];
                if (mark != null) mark.Wake(ZheyueRules.SheathSeconds * 0.8f * i / Mathf.Max(1, flown.Count - 1));
            }
            if (dragon != null) dragon.Rise(player.transform.position, flown[0].Start - player.transform.position, ZheyueRules.SheathSeconds);
        }

        internal void RideMoved(Vector3 at, Vector3 dir, float clock, bool falling)
        {
            if (dragon != null) dragon.Steer(at, dir, falling);
        }

        internal void PassOpened(ZheyueFold fold, int index, int quick, bool last)
        {
            ZheyueHandVisual.Surge(last ? 1.6f : 0.8f);
            if (!last)
            {
                ZheyueSound.Quick(index);
                if (dragon != null) dragon.Slash(fold, ZheyueRules.TravelSeconds(index));
                return;
            }
            ZheyueSound.Heavy();
            if (dragon != null) { dragon.Swell(1.5f, 0.05f); dragon.Slash(fold, ZheyueRules.HeavyTravel); }
        }

        internal void PassClosed(ZheyueFold fold, int index, bool last, int hits)
        {
            Vector3 dir = (fold.End - fold.Start).normalized;
            ZheyueFoldFx mark = fold.Slot >= 0 ? marks[fold.Slot] : null;
            if (mark != null) mark.Burn();
            if (last)
            {
                ZheyueCombat.Stop(ZheyueConfig.HitStopHeavy);
                ZheyueCombat.Shake(dir, ZheyueConfig.ShakeHeavy, true);
                Vector3 at = ride.HeavyVictim != null ? ride.HeavyVictim.transform.position : fold.At(0.5f);
                ZheyueDragonFx.Cleave(Stage(), at, dir, hits > 0);
                return;
            }
            if (hits > 0) ZheyueCombat.Shake(dir, ZheyueConfig.ShakeQuick, false);
            // 前面的快刀都落完了、后面还有重劈：全场静下来
            if (!ride.Heavy || index != folds.Count - 2) return;
            ZheyueSound.Hold();
            if (screen != null) screen.Dim(0.86f, 0.18f);
            DamageReceiver target = ZheyueCombat.Toughest(ride.Landed, null);
            Vector3 glint = target != null && ZheyueCombat.Alive(target) ? target.transform.position : folds[folds.Count - 1].At(0.5f);
            if (dragon != null) dragon.Omen(target != null ? target.transform : null, glint, ZheyueRules.PauseSeconds);
        }

        /// <summary>飞完、跳下来、被打断都到这里：没飞的折痕当场散；重劈已经落下的，接着碎。</summary>
        internal void RideClosed(ZheyueRideAction from, bool finished)
        {
            if (screen != null) screen.Glide(0.1f, 0.5f);
            if (dragon != null) dragon.Leave();
            if (!from.HeavyDone)
            {
                if (screen != null) screen.Dim(0f, 0.3f);
                for (int i = 0; i < folds.Count; i++) Fade(folds[i]);
                folds.Clear();
                if (finished) ZheyueSound.Quiet(0.25f);
                else ZheyueSound.Fade();
                return;
            }
            breaking.Clear();
            for (int i = 0; i < folds.Count; i++)
            {
                if (marks[folds[i].Slot] != null) breaking.Add(marks[folds[i].Slot]);
                marks[folds[i].Slot] = null;
                folds[i].Slot = -1;
            }
            folds.Clear();
            breakOn.Clear();
            breakOn.AddRange(from.Landed);
            breakEdge = from.Edge;
            breakVictim = from.HeavyVictim;
            breakAt = from.HeavyAt;
            // 从重劈落下那一刻算起；人能动的那一截已经走掉了
            breakClock = finished ? ZheyueRules.HeavyRecovery : 0.1f;
            breakDrawn = false;
        }

        // ====================================================================
        // 碎
        // ====================================================================

        private const float DrawIn = 0.44f;

        private void TickBreak(CharacterMainControl player, float dt)
        {
            breakClock += dt;
            if (breakVictim != null && ZheyueCombat.Alive(breakVictim)) breakAt = breakVictim.transform.position;
            float left = ZheyueRules.ShatterDelay - breakClock;
            if (!breakDrawn && left <= DrawIn)
            {
                breakDrawn = true;
                ZheyueSound.DrawIn();
            }
            if (breakDrawn) for (int i = 0; i < breaking.Count; i++) if (breaking[i] != null) breaking[i].Gather(breakAt, 1f - Mathf.Clamp01(left / DrawIn));
            if (left > 0f) return;
            breakClock = -1f;
            ZheyueCombat.Shatter(player, breakEdge, breakAt, breakOn, breakStruck);
            ZheyueCombat.Stop(ZheyueConfig.HitStopShatter);
            ZheyueCombat.Shake((breakAt - player.transform.position).normalized, ZheyueConfig.ShakeShatter, true);
            ZheyueSound.Shatter();
            ZheyueFoldFx.Shatter(Stage(), breakAt, breaking);
            if (screen != null) screen.Dim(0f, 0.55f);
            breaking.Clear();
            breakOn.Clear();
            breakVictim = null;
        }

        // ====================================================================
        // 右键怎么读
        // ====================================================================

        private object aim;
        private Func<bool> aimPressed;
        private float nextResolve;

        /// <summary>这一帧按下了官方的瞄准键（跟着玩家的改键走）。编译清单没有输入系统的引用，按名字取一次。</summary>
        private bool Pressed()
        {
            if (aim == null && Time.unscaledTime >= nextResolve)
            {
                nextResolve = Time.unscaledTime + 1f;
                try
                {
                    CharacterInputControl control = CharacterInputControl.Instance;
                    FieldInfo field = typeof(CharacterInputControl).GetField("inputActions", BindingFlags.NonPublic | BindingFlags.Instance);
                    object actions = control != null && field != null ? field.GetValue(control) : null;
                    FieldInfo ads = actions != null ? actions.GetType().GetField("ADS", BindingFlags.Public | BindingFlags.Instance) : null;
                    aim = ads != null ? ads.GetValue(actions) : null;
                    MethodInfo pressed = aim != null ? aim.GetType().GetMethod("WasPressedThisFrame", BindingFlags.Public | BindingFlags.Instance) : null;
                    // 只在这里绑成委托一次：拿着折月时每帧都要问，直接调不走反射、不装箱返回值。
                    aimPressed = pressed != null ? (Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>), aim, pressed) : null;
                    if (aimPressed == null) aim = null;
                }
                catch (Exception e)
                {
                    aim = null;
                    ModBehaviour.DevLog(ZheyueConfig.LogPrefix + "[WARNING] 取瞄准键: " + e.Message);
                }
            }
            if (aim == null) return Input.GetMouseButtonDown(1);
            try { return aimPressed(); }
            catch { aim = null; return false; }
        }

        /// <summary>拿着折月时右键不进官方瞄准。</summary>
        private static void CalmAim()
        {
            LevelManager level = LevelManager.Instance;
            if (level != null && level.InputManager != null) level.InputManager.SetAdsInput(false);
        }

        private static bool Allowed()
        {
            if (Time.timeScale <= 0f) return false;
            try { return InputManager.InputActived && Duckov.UI.View.ActiveView == null; }
            catch { return false; }
        }

        private static void Say(CharacterMainControl player, string text)
        {
            try { player.PopText(text); }
            catch { /* 气泡出不来就算了 */ }
        }

#if BOSSRUSH_DEV
        /// <summary>隔离副本里实测用：等于按一下右键。</summary>
        internal void DevRide() { if (!TryRide(CharacterMainControl.Main)) rideUntil = Time.time + ZheyueConfig.RideBuffer; }
#endif
    }
}
