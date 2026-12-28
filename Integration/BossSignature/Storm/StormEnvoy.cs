// ============================================================================
// StormEnvoy.cs - 三只岚使共用的控制器：睡着等人、醒来、选招、断招、走远了歇着、倒下
// ============================================================================
// 设计稿 docs/design/bestiary/岚潮-岚阶与风眼-2026-12-22.md 第 5 节。一只藏起来的官方角色管血条和伤害（Boss），样子全在 StormEnvoyBody，
// 怎么走、怎么摆由各自的 StormEnvoyGait 管（沉锚一跳一跳、脱轨顺着自己的轨迹跑、长帆飞）。自己是独立物体，角色倒下被收走以后还要演完收场。
// 有一块自己的场子（Home）：你走进去它才醒，走远了它停手、也打不动，回来接着打。
// 断招：三个普通招各亮一处金光，攒满 400 就倒下三秒；自己图里的东西也能替你断一招（Struck by the place：Knock）。
// ============================================================================

using System;
using System.Collections;
using Saves;
using Duckov.Utilities;
using UnityEngine;

namespace BossRush
{
    /// <summary>身体怎么走、怎么摆。招式每帧说这一帧要怎样，Step 里一起摆好。</summary>
    internal abstract class StormEnvoyGait
    {
        protected StormEnvoy E;
        /// <summary>它这会儿在地面上哪一点。</summary>
        internal Vector3 At;

        internal void Bind(StormEnvoy envoy) { E = envoy; }

        internal abstract void Place(Vector3 at, float yaw);
        /// <summary>还没醒。</summary>
        internal abstract void Sleep();
        /// <summary>醒过来，k 从 0 到 1。</summary>
        internal abstract void Wake(float k);
        /// <summary>两招之间；home 为真是往自己场子中间回。</summary>
        internal abstract void Idle(bool home);
        /// <summary>被打断，t 秒了。</summary>
        internal abstract void Fall(float t);
        /// <summary>倒下，k 从 0 到 1。</summary>
        internal abstract void Die(float k);
        /// <summary>把手里的、飞出去的都收回来。</summary>
        internal virtual void Loose() { }
        internal abstract void Step();
        internal virtual void Dispose() { }
        /// <summary>前面那块地方是不是它自己的东西（量墙时跳过）。</summary>
        internal virtual bool Owns(Transform t) { return false; }

        /// <summary>第 move 招亮哪几颗受击球。</summary>
        internal abstract int[] Glow(int move);
        internal abstract bool CanCast(int move);
        internal abstract StormEnvoyMove Make(int move);

        internal static StormEnvoyGait Of(StormEnvoyKind kind)
        {
            switch (kind)
            {
                case StormEnvoyKind.Anchor: return new StormAnchorGait();
                case StormEnvoyKind.Derail: return new StormDerailGait();
                default: return new StormLongsailGait();
            }
        }
    }

    /// <summary>岚使的一招。时间线（Run）和画法（Draw）分开，规矩同 StormBossMove。</summary>
    internal abstract class StormEnvoyMove : StormMoveShow
    {
        protected StormEnvoy E;

        internal IEnumerator Begin(StormEnvoy envoy)
        {
            E = envoy;
            Open(envoy.PlayerAt, envoy, envoy.Boss);
            return Run();
        }

        protected abstract IEnumerator Run();

        /// <summary>主角再过 lead 秒会走到哪（地面上，收在它的场子里）。</summary>
        protected Vector3 Aim(float lead) { return E.Floor(E.Inside(E.PlayerAt + E.PlayerVelocity * lead, 7f)); }

        /// <summary>主角顺着从 from 起、朝 dir 的线走了几米、偏右几米。</summary>
        protected void Where(Vector3 from, Vector3 dir, out float along, out float across)
        {
            StormLordRules.Project(E.PlayerAt.x, E.PlayerAt.z, from.x, from.z, dir.x, dir.z, out along, out across);
        }

        protected float PlayerFrom(Vector3 at) { return StormBossActor.Flat(E.PlayerAt - at).magnitude; }
    }

    internal sealed class StormEnvoy : MonoBehaviour
    {
        internal CharacterMainControl Boss { get; private set; }
        internal StormEnvoyKind Kind { get; private set; }
        internal StormEnvoyBody Body { get; private set; }
        internal StormEnvoyGait Gait { get; private set; }
        internal StormInk Ink { get; private set; }
        internal Vector3 Home { get; private set; }

        private CharacterRandomPreset ownedPreset;
        private LevelManager level;
        private int saveSlot;
        private Action<StormEnvoy, Vector3> breakDrop;
        private Action<StormEnvoy, Vector3> reward;
        private IEnumerator routine;
        private StormEnvoyMove current;
        private StormEnvoySpot spot;
        private BossSignatureTell tell;
        private readonly BossMoveBag bag = new BossMoveBag(new[] { 0, 1, 2, 0, 1, 2 });
        private readonly float[] dealt = new float[StormEnvoyRules.Common];
        private int casts, lastMove = -1;
        private float ultimateAt, sparedUntil;
        private bool falling, dying, slain, paid, listening, ultimate;
        private Vector3 lastPlayer;
        private bool warmed;

        internal float Dt { get; private set; }
        internal Vector3 PlayerVelocity { get; private set; }
        /// <summary>醒着、没走远、没倒下：这时候才打得动它，图里的东西也才砸得着它。</summary>
        internal bool Fighting { get; private set; }
        // 竞技场默认安全距离不小于野外唤醒半径，点名出征时须直接开始入场。
        internal bool ArenaSummoned;
        internal string State = "";
        /// <summary>读数（实机验收读回）。</summary>
        internal readonly int[] Uses = new int[StormEnvoyRules.Casts];
        internal int Breaks, Knocks, Hits;
        internal bool Dying { get { return dying; } }
        internal bool FirstKill { get; private set; }

        internal static StormEnvoy Active { get; private set; }

        /// <summary>
        /// 把一只官方角色变成岚使，睡在 home 等人。模型缺一件就抛异常，由调用方收掉那只角色。
        /// breakDrop 每断一招叫一次，reward 打赢时叫一次，给的是东西落在哪。
        /// </summary>
        internal static StormEnvoy Begin(CharacterMainControl boss, CharacterRandomPreset preset, StormEnvoyKind kind, Vector3 home, float yaw, Action<StormEnvoy, Vector3> breakDrop, Action<StormEnvoy, Vector3> reward)
        {
            if (Active != null) throw new InvalidOperationException("storm_envoy_already_here");
            var go = new GameObject("BossRush_StormEnvoy");
            StormEnvoy e = go.AddComponent<StormEnvoy>();
            try
            {
                e.Boss = boss;
                e.Kind = kind;
                e.Home = home;
                e.Ink = InkOf(kind);
                e.level = LevelManager.Instance;
                e.saveSlot = SavesSystem.CurrentSlot;
                e.breakDrop = breakDrop;
                e.reward = reward;
                e.lastPlayer = e.PlayerAt;
                e.Body = StormEnvoyBody.Attach(boss, kind);
                e.Gait = StormEnvoyGait.Of(kind);
                e.Gait.Bind(e);
                if (boss.movementControl != null) boss.movementControl.enabled = false;
                boss.Health.SetInvincible(true);
                boss.Health.OnHurtEvent.AddListener(e.Struck);
                boss.Health.OnDeadEvent.AddListener(e.OnBossDead);
                e.listening = true;
                e.Gait.Place(home, yaw);
                e.Gait.Sleep();
                e.Gait.Step();
                e.Body.SetHits(false);
                e.Body.Step(Time.time, 0f);
                e.routine = e.Enter();
                e.ownedPreset = preset;
                Active = e;
                return e;
            }
            catch
            {
                e.ownedPreset = null;
                Destroy(go);
                throw;
            }
        }

        internal static StormInk InkOf(StormEnvoyKind kind)
        {
            switch (kind)
            {
                case StormEnvoyKind.Anchor: return new StormInk(new Color(0.36f, 0.6f, 0.64f), BossSignatureFx.MoonWhite, new Color(0.24f, 0.28f, 0.29f), BestiaryFxTex.WaterSplash, BestiaryFxStyle.Mud);
                case StormEnvoyKind.Derail: return new StormInk(BossSignatureFx.Ember, new Color(1f, 0.66f, 0.34f), new Color(0.17f, 0.15f, 0.15f), BestiaryFxTex.InkSplatter, BestiaryFxStyle.Fire);
                default: return new StormInk(new Color(0.66f, 0.7f, 0.68f), BossSignatureFx.MoonWhite, new Color(0.46f, 0.43f, 0.38f), BestiaryFxTex.MistPuff, BestiaryFxStyle.Dust);
            }
        }

        // ---------------- 每帧 ----------------

        internal Vector3 PlayerAt
        {
            get
            {
                CharacterMainControl player = CharacterMainControl.Main;
                return player != null ? player.transform.position : lastPlayer;
            }
        }

        internal float Life { get { return Boss != null && Boss.Health != null && Boss.Health.MaxHealth > 0f ? Boss.Health.CurrentHealth / Boss.Health.MaxHealth : 0f; } }

        private void Update()
        {
            Dt = Time.deltaTime;
            if (Dt <= 0f) return;
            if (level == null || LevelManager.Instance != level) { Destroy(gameObject); return; }
            Watch();
            if (!warmed && Kind == StormEnvoyKind.Longsail) warmed = BossSignatureFx.Warm();   // 火的序列帧分几帧备好，丢航标时才有火苗
            if (!dying)
            {
                bool lost = Boss == null || Boss.Health == null;
                if (slain || !lost && Boss.Health.IsDead) Fell();
                else if (lost) { Destroy(gameObject); return; }   // 不是被打死的，是别处把它收走了：不发掉落
            }
            bool more = false;
            try { more = routine != null && routine.MoveNext(); }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[StormEnvoy] [WARNING] 出招出错 " + State + ": " + e);
                Drop();
                falling = false;
            }
            if (!more)
            {
                if (dying) { Pay(); Destroy(gameObject); return; }
                routine = Fight();
            }
            Gait.Step();
            Body.Step(Time.time, Dt);
        }

        private void FixedUpdate() { if (Body != null) Body.Fix(PlayerAt); }

        private void Watch()
        {
            Vector3 at = PlayerAt;
            CharacterMainControl player = CharacterMainControl.Main;
            if (player != null && !player.Dashing)
            {
                Vector3 v = StormBossActor.Flat(at - lastPlayer) / Dt;
                PlayerVelocity = Vector3.Lerp(PlayerVelocity, Vector3.ClampMagnitude(v, 8f), Mathf.Clamp01(Dt * 9f));
            }
            lastPlayer = at;
            if (ultimateAt <= 0f && Fighting && Life <= StormEnvoyRules.UltimateLife) ultimateAt = Time.time + BossSignatureRules.UltimateFirstDelay;
        }

        /// <summary>画面朝上是地面上的哪个方向：它总爱待在你看得见的那一侧。</summary>
        internal Vector3 Up
        {
            get
            {
                Vector3 up = StormBossActor.Flat(BossSignatureFx.ViewRotation() * Vector3.forward);
                return up.sqrMagnitude > 1e-3f ? up.normalized : Vector3.forward;
            }
        }

        /// <summary>这一点的地面；够不着地面就用场子的高度。</summary>
        internal Vector3 Floor(Vector3 at)
        {
            RaycastHit hit;
            at.y = Home.y + 4f;
            if (Physics.Raycast(at, Vector3.down, out hit, 9f, GameplayDataSettings.Layers.groundLayerMask, QueryTriggerInteraction.Ignore)) return hit.point;
            at.y = Home.y;
            return at;
        }

        /// <summary>收进自己的场子里；margin 是还能往外伸几米。</summary>
        internal Vector3 Inside(Vector3 at, float margin = 0f)
        {
            Vector3 d = StormBossActor.Flat(at - Home);
            float max = StormEnvoyRules.Roam + margin;
            return d.sqrMagnitude <= max * max ? at : Home + d.normalized * max;
        }

        private readonly RaycastHit[] ahead = new RaycastHit[12];

        /// <summary>从 from 往 dir 走 far 米，走到几米处撞上实墙（撞不上就是 far）。它自己的身子不算。</summary>
        internal float Room(Vector3 from, Vector3 dir, float far)
        {
            int n = Physics.RaycastNonAlloc(from, dir, ahead, far, GameplayDataSettings.Layers.wallLayerMask, QueryTriggerInteraction.Ignore);
            float room = far;
            for (int i = 0; i < n; i++)
            {
                Transform t = ahead[i].collider.transform;
                if (!t.IsChildOf(Body.Root) && !Gait.Owns(t)) room = Mathf.Min(room, ahead[i].distance);
            }
            return room;
        }

        /// <summary>from 和主角之间隔着实墙（扔下来的车厢也算墙）。</summary>
        internal bool Walled(Vector3 from)
        {
            Vector3 chest = PlayerAt + Vector3.up * 1.1f, d = StormBossActor.Flat(from - PlayerAt);
            float far = d.magnitude;
            return far > 0.6f && Shield(chest, d / far, far - 0.4f);
        }

        /// <summary>主角这一侧 far 米里有没有东西替他挡着。</summary>
        internal bool Shield(Vector3 chest, Vector3 dir, float far)
        {
            int n = Physics.RaycastNonAlloc(chest, dir, ahead, far, GameplayDataSettings.Layers.wallLayerMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (!ahead[i].collider.transform.IsChildOf(Body.Root)) return true;
            return false;
        }

        /// <summary>穿过 center、两头各 half 米都没有墙的一条线：从 prefer 开始往两边找，都不行就挑最宽敞的。</summary>
        internal Vector3 Open(Vector3 center, Vector3 prefer, float half)
        {
            Vector3 best = prefer, chest = center + Vector3.up * 1.2f;
            float most = -1f;
            for (int i = 0; i < 9; i++)
            {
                Vector3 d = Quaternion.Euler(0f, 20f * ((i + 1) / 2) * (i % 2 == 0 ? 1f : -1f), 0f) * prefer;
                float room = Mathf.Min(Room(chest, d, half), Room(chest, -d, half));
                if (room > most + 0.5f) { most = room; best = d; }
                if (room >= half - 0.1f) break;
            }
            return best;
        }

        // ---------------- 一场 ----------------

        /// <summary>主角还在，也没走远。</summary>
        private bool Here
        {
            get
            {
                CharacterMainControl player = CharacterMainControl.Main;
                return player != null && !player.Health.IsDead && StormBossActor.Flat(player.transform.position - Home).sqrMagnitude < StormEnvoyRules.LeaveRange * StormEnvoyRules.LeaveRange;
            }
        }

        private IEnumerator Enter()
        {
            State = "sleep";
            Body.SetSolid(true);
            float near = StormEnvoyRules.WakeRange;
            while (!ArenaSummoned && (StormBossActor.Flat(PlayerAt - Home).sqrMagnitude > near * near || Mathf.Abs(PlayerAt.y - Home.y) > 6f))
            {
                Gait.Sleep();
                yield return null;
            }
            State = "wake";
            Body.SetSolid(false);
            BossSignatureFx.Sound(BossRushInkSkin.SfxWarDrum, Gait.At);
            bool roared = false;
            for (float t = 0f; t < StormEnvoyRules.WakeSeconds; t += Dt)
            {
                float k = t / StormEnvoyRules.WakeSeconds;
                Gait.Wake(k);
                Body.EyeLight = Mathf.Clamp01(k * 1.6f - 0.4f);
                if (!roared && k > 0.62f)
                {
                    roared = true;
                    Roar();
                    ShowWakeBanner();
                }
                yield return null;
            }
            Body.EyeLight = 1f;
            Open(true);
        }

        private void ShowWakeBanner()
        {
            string line;
            switch (Kind)
            {
                case StormEnvoyKind.Anchor:
                    line = L10n.T("铁链绷紧的声音从水下炸开——「沉锚」立起来了。", "Iron chains snap taut beneath the water—Sunken Anchor rises.");
                    break;
                case StormEnvoyKind.Derail:
                    line = L10n.T("一声不在时刻表上的汽笛撕破站台——「脱轨」冲出了断轨。", "An unscheduled whistle tears through the yard—Derailed surges off the dead track.");
                    break;
                default:
                    line = L10n.T("云头骤然压低，一面焦黑的旧帆迎风鼓满——「长帆」降临了。", "The clouds drop low as a scorched sail snaps full—Longsail descends.");
                    break;
            }
            try { BestiaryFxInkBanner.Show(line); }
            catch (Exception e) { ModBehaviour.DevLog("[StormEnvoy] [WARNING] 横幅失败: " + e.Message); }
        }

        private void Roar()
        {
            BossSignatureFx.Sound(BossRushInkSkin.SfxSoulRise, Gait.At);
            DragonKingFxShared.Shake(Vector3.Lerp(Gait.At, PlayerAt, 0.6f), 0.7f);
            BossFxBrushWave.Launch(Floor(Gait.At), 8f, Ink.Main, 0.9f);
        }

        /// <summary>打得动、打不动。</summary>
        private void Open(bool on)
        {
            Fighting = on;
            Body.SetHits(on);
            if (Boss != null && Boss.Health != null) Boss.Health.SetInvincible(!on);
        }

        private IEnumerator Fight()
        {
            State = "watch";
            if (!Here)
            {
                State = "rest";
                Open(false);
                while (!Here) { Gait.Idle(true); yield return null; }
                Open(true);
            }
            float wait = casts == 0 ? StormEnvoyRules.FirstMove : StormEnvoyRules.Gap(Life);
            for (float t = 0f; t < wait; t += Dt) { Gait.Idle(false); yield return null; }
            if (!Here) yield break;
            bool big = BossSignatureRules.UltimateReady(ultimateAt > 0f, true, true, Time.time, ultimateAt) && Gait.CanCast(StormEnvoyRules.Ultimate);
            IEnumerator run = Cast(big ? StormEnvoyRules.Ultimate : Pick());
            while (run.MoveNext()) yield return null;
        }

        private int Pick()
        {
            // 头三招按顺序各来一次，先把它会什么看全
            if (casts < StormEnvoyRules.Common && Gait.CanCast(casts)) return casts;
            for (int i = 0; i < 6; i++)
            {
                int move = bag.Next(UnityEngine.Random.value);
                if (move != lastMove && Gait.CanCast(move)) return move;
            }
            return lastMove == 0 ? 1 : 0;
        }

        private IEnumerator Cast(int pick)
        {
            StormEnvoyMove move = Gait.Make(pick);
            ultimate = pick == StormEnvoyRules.Ultimate;
            State = move.GetType().Name;
            Uses[pick]++;
            casts++;
            lastMove = pick;
            current = move;
            if (!ultimate) spot = StormEnvoySpot.Begin(this, Gait.Glow(pick), dealt[pick] / StormEnvoyRules.BreakDamage);
            IEnumerator run = move.Begin(this);
            while (run.MoveNext()) yield return null;
            current = null;
            if (ultimate) ultimateAt = Time.time + BossSignatureRules.UltimateInterval;
            // 招放完金光再亮一会儿，这段喘气也断得了
            float rest = ultimate ? BossSignatureRules.UltimateRest : StormEnvoyRules.MoveRest;
            for (float t = 0f; t < rest; t += Dt) { if (!ultimate) Gait.Idle(false); yield return null; }
            ultimate = false;
            if (spot != null) spot.End(0.3f);
            spot = null;
        }

        /// <summary>把正在放的收掉。</summary>
        private void Drop()
        {
            if (current != null) current.Stop();
            if (spot != null) spot.End(0.2f);
            if (tell != null) tell.End(0.1f);
            current = null;
            spot = null;
            tell = null;
            ultimate = false;
            Body.Veil = false;
            Body.SetHits(Fighting);
            Body.SetSolid(false);
            Gait.Loose();
        }

        // ---------------- 打人 ----------------

        /// <summary>普通招打中主角。挨了一下之后 Spare 秒里别的打不着。</summary>
        internal bool Hit(float damage, Vector3 from)
        {
            CharacterMainControl player = CharacterMainControl.Main;
            if (dying || Time.time < sparedUntil || !BossSignatureStrike.Heavy(Boss, damage, 1f, from)) return false;
            sparedUntil = Time.time + StormEnvoyRules.Spare;
            Landed(player, from, damage >= StormEnvoyRules.Damage ? BestiaryHitTier.Heavy : BestiaryHitTier.Medium);
            return true;
        }

        /// <summary>地上的火：一下一下的，不占上面那段间隔。</summary>
        internal void Scorch(float damage, Vector3 from)
        {
            CharacterMainControl player = CharacterMainControl.Main;
            if (!dying && BossSignatureStrike.Heavy(Boss, damage, 1f, from)) Landed(player, from, BestiaryHitTier.Light);
        }

        internal bool Punish(Vector3 from)
        {
            CharacterMainControl player = CharacterMainControl.Main;
            if (dying || !BossSignatureStrike.Ultimate(Boss, BossSignatureRules.PunishShare, from)) return false;
            sparedUntil = Time.time + StormEnvoyRules.Spare;
            Landed(player, from, BestiaryHitTier.Heavy);
            return true;
        }

        private void Landed(CharacterMainControl player, Vector3 from, BestiaryHitTier tier)
        {
            Hits++;
            if (player == null) return;
            Vector3 feet = player.transform.position;
            BossSignatureFx.Hit(feet + Vector3.up, Ink.Hot);
            BestiaryHitFeel.Play(BestiaryHitScene.HeavyHitsPlayer, tier, feet, feet - from, BestiaryHitMaterial.Flesh, Boss, player, null);
        }

        internal void Glare(float seconds) { tell = BossSignatureTell.Begin(Boss, this, seconds); }

        // ---------------- 挨打与断招 ----------------

        private void Struck(DamageInfo info)
        {
            CharacterMainControl from = info.fromCharacter;
            if (dying || from == null || !(info.finalDamage > 0f) || !ZombieModeDamageRuntime.IsPlayerSideAttack(from)) return;
            if (info.toDamageReceiver != null || !info.isFromBuffOrEffect) Body.Flash(BestiaryHitTier.Light); // 灼烧一秒跳好几下，跟着闪就成了一直闪
            if (spot == null || falling || lastMove < 0 || lastMove >= dealt.Length || !Lands(info)) return;
            dealt[lastMove] += BossKillPace.Raw(Boss.Health, info);
            spot.Feed(dealt[lastMove] / StormEnvoyRules.BreakDamage);
            if (dealt[lastMove] < StormEnvoyRules.BreakDamage || Boss.Health.IsDead) return;
            dealt[lastMove] = 0f;
            BestiaryHitFeel.Play(BestiaryHitScene.BreakInterrupt, BestiaryHitTier.Heavy, info.damagePoint, info.damagePoint - from.transform.position, BestiaryHitMaterial.Metal, from, Boss, Body);
            Topple();
        }

        /// <summary>这一下算不算打在亮着的那一块上：枪看弹着点，刀看够不够得着。身上烧着、中着毒那种不算。</summary>
        private bool Lands(DamageInfo info)
        {
            if (info.toDamageReceiver == null) return false;
            ItemAgent_MeleeWeapon blade;
            bool slash = BestiaryLairAct.ByBlade(info, out blade);
            Vector3 at = slash ? info.fromCharacter.transform.position + Vector3.up : info.damagePoint;
            float reach = slash ? Mathf.Max(blade.AttackRange, (at - info.damagePoint).magnitude) : 0f;
            return StormLordRules.Lands(Body.Gap(at, spot.Balls), Body.Gap(at, null), reach);
        }

        /// <summary>图里的东西砸着它了：吊机的落货、进站的车头、点亮的航标。必杀停不住。</summary>
        internal bool Knock()
        {
            if (!Fighting || falling || ultimate) return false;
            Knocks++;
            Topple();
            return true;
        }

        /// <summary>它自己一头撞上了：不看是不是必杀。</summary>
        internal void Crash()
        {
            if (!Fighting || falling) return;
            Knocks++;
            if (ultimate) ultimateAt = Time.time + BossSignatureRules.UltimateInterval;
            Topple();
        }

        private void Topple()
        {
            if (dying || falling) return;
            Breaks++;
            Vector3 at = Body.EyeAt;
            if (spot != null) spot.Shatter();
            else StormEnvoySpot.Burst(this, at);
            spot = null;
            Drop();
            falling = true;
            routine = Down();
            try { if (breakDrop != null) breakDrop(this, Floor(Vector3.Lerp(Gait.At, PlayerAt, 0.55f))); }
            catch (Exception e) { Debug.LogError("[StormEnvoy] 断招的东西没掉出来: " + e); }
        }

        private IEnumerator Down()
        {
            State = "down";
            Body.EyeLight = 0.15f;
            for (float t = 0f; t < StormEnvoyRules.DownSeconds; t += Dt)
            {
                Gait.Fall(t);
                yield return null;
            }
            Body.EyeLight = 1f;
            Body.SetSolid(false);
            falling = false;
        }

        // ---------------- 收场 ----------------

        private void OnBossDead(DamageInfo info) { ConfirmDeath(); }

        private void ConfirmDeath()
        {
            if (slain) return;
            slain = true;
            if (level != null && LevelManager.Instance == level)
                FirstKill = StormEnvoyHost.RecordDefeat(StormEnvoyHost.DenOf(Kind).Id, saveSlot);
        }

        private void Fell()
        {
            dying = true;
            ConfirmDeath();
            Fighting = false;
            Drop();
            falling = false;
            Body.LetGo();
            routine = End();
        }

        private IEnumerator End()
        {
            State = "death";
            BossSignatureFx.Sound(BossRushInkSkin.SfxTempleBell, Gait.At);
            for (float t = 0f; t < StormEnvoyRules.DeathSeconds; t += Dt)
            {
                float k = t / StormEnvoyRules.DeathSeconds;
                Body.EyeLight = Mathf.Clamp01(0.6f - k * 2f) * (0.4f + 0.6f * Mathf.PerlinNoise(Time.time * 14f, 0f));
                Gait.Die(k);
                yield return null;
            }
            StormEnvoySpot.Scatter(this, Gait.At);
        }

        /// <summary>掉落只发一次。收场演到一半出了岔子，收掉之前也要补上。</summary>
        private void Pay()
        {
            if (paid) return;
            paid = true;
            try { if (reward != null) reward(this, Floor(Vector3.Lerp(Gait.At, PlayerAt, 0.35f))); }
            catch (Exception e) { Debug.LogError("[StormEnvoy] 掉落没发出来: " + e); }
        }

        private void OnDestroy()
        {
            if (Active == this) Active = null;
            if (listening && Boss != null && Boss.Health != null)
            {
                Boss.Health.OnHurtEvent?.RemoveListener(Struck);
                Boss.Health.OnDeadEvent?.RemoveListener(OnBossDead);
            }
            listening = false;
            routine = null;
            if (current != null) current.Stop();
            if (spot != null) spot.End(0.1f);
            if (Gait != null) Gait.Dispose();
            if (Body != null) Body.Dispose();
            if (!dying && Boss != null) Destroy(Boss.gameObject);
            if (ownedPreset != null) Destroy(ownedPreset);
        }

#if BOSSRUSH_DEV
        /// <summary>实机逐招验收：点名放一招。</summary>
        internal void DevCast(int move)
        {
            if (dying) return;
            Drop();
            falling = false;
            Body.EyeLight = 1f;
            Open(true);
            routine = Cast(move);
        }

        internal string DevDescribe()
        {
            return Kind + " state=" + State + " hp=" + (Boss != null && Boss.Health != null ? Boss.Health.CurrentHealth.ToString("0") : "-") + " uses=" + string.Join("/", Array.ConvertAll(Uses, u => u.ToString()))
                + " breaks=" + Breaks + " knocks=" + Knocks + " hits=" + Hits + " dealt=" + string.Join("/", Array.ConvertAll(dealt, d => d.ToString("0"))) + " at=" + (Gait != null ? Gait.At.ToString("F1") : "-") + " fighting=" + Fighting;
        }
#endif
    }

    /// <summary>
    /// 断招的金光：亮在这一招出力的那一块上，那一块动到哪它跟到哪。攒得越满越白，打满就碎开。
    /// </summary>
    internal sealed class StormEnvoySpot : BossSignatureStage
    {
        private StormEnvoy envoy;
        internal int[] Balls { get; private set; }
        private SpriteRenderer halo, core, star, streak;
        private ParticleSystem motes;
        private Light lamp;
        private float filled, pulse, debt;

        internal static StormEnvoySpot Begin(StormEnvoy envoy, int[] balls, float filled)
        {
            try
            {
                StormEnvoySpot spot = Open<StormEnvoySpot>("StormEnvoySpot", envoy.Body.BallAt(balls), envoy, envoy.Boss);
                spot.envoy = envoy;
                spot.Balls = balls;
                spot.filled = filled;
                spot.SafetySeconds = 14f;
                Sprite soft = BossRushFxKit.GetSoftCircleSprite();
                spot.halo = BossSignatureFx.Board(spot.transform, "Halo", soft, BossRushFxBlend.Additive, BossRushFxKit.GainSoft);
                spot.core = BossSignatureFx.Board(spot.transform, "Core", soft, BossRushFxBlend.Additive, BossRushFxKit.GainHot);
                spot.star = BossSignatureFx.Board(spot.transform, "Star", BossRushFxKit.GetShapeSprite(BossRushParticleShape.Star), BossRushFxBlend.Additive, BossRushFxKit.GainBright);
                spot.streak = BossSignatureFx.Board(spot.transform, "Streak", soft, BossRushFxBlend.Additive, BossRushFxKit.GainHot);
                spot.motes = StormFx.Sparks(spot.transform, BossSignatureFx.Gold, 60, -0.12f, 0.03f);
                spot.lamp = BossSignatureFx.Lamp(spot.transform, Vector3.zero, BossSignatureFx.Gold, 7f);
                return spot;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[StormEnvoy] [WARNING] 断招金光: " + e.Message);
                return null;
            }
        }

        internal void Feed(float share)
        {
            if (this == null) return;
            filled = Mathf.Clamp01(share);
            pulse = 1f;
        }

        internal void Shatter()
        {
            if (this == null) return;
            Burst(envoy, envoy.Body.BallAt(Balls));
            Landed = true;
            End(0.25f);
        }

        internal static void Burst(StormEnvoy envoy, Vector3 at)
        {
            StormLordBurst.Glint(at, BossSignatureFx.GoldWhite, 4.6f, 0.24f);
            BossRushFxKit.PlayBurst(at, BossRushFxKit.Sparks(BossSignatureFx.Gold, 40));
            BossFxBrushWave.Launch(envoy.Floor(envoy.Gait.At), 5.5f, BossSignatureFx.Gold, 0.8f);
            BossSignatureFx.Sound(BossRushInkSkin.SfxBellShatter, at);
            DragonKingFxShared.Shake(Vector3.Lerp(at, envoy.PlayerAt, 0.6f), 0.7f);
        }

        /// <summary>收场最后散成一阵风：岚从它身上脱开，往天上走。</summary>
        internal static void Scatter(StormEnvoy envoy, Vector3 at)
        {
            try
            {
                StormBossStage stage = StormBossStage.Create("StormEnvoyGone", at, envoy, envoy.Boss, 6f);
                stage.Land();
                ParticleSystem mist = StormFx.Puffs(stage.transform, "Mist", new Color(0.52f, 0.6f, 0.62f), 0.55f, 2.2f, 80, 1);
                ParticleSystem motes = StormFx.Sparks(stage.transform, BossSignatureFx.MoonWhite, 160, -0.35f, 0.05f);
                StormFx.Thud(at, 9f, envoy.Ink.Main, 0.6f, BossRushInkSkin.SfxChimeStone);
                StormFx.Ring(mist, at, 1.2f, 26, 4.5f, 2.2f, 2.4f, 1.6f);
                for (int i = 0; i < 90; i++)
                {
                    Vector3 d = StormFx.AnyDir();
                    BossSignatureFx.Put(motes, at + d * StormFx.Rnd(0.2f, 3f) + Vector3.up * StormFx.Rnd(0.2f, 3f), d * StormFx.Rnd(0.5f, 3f) + Vector3.up * StormFx.Rnd(2f, 7f), StormFx.Rnd(0.05f, 0.11f), StormFx.Rnd(0.9f, 1.9f));
                }
                float age = 0f;
                stage.Draw = dt => { age += dt; if (age > 2.4f) stage.End(0.4f); };
            }
            catch (Exception e) { ModBehaviour.DevLog("[StormEnvoy] [WARNING] 收场: " + e.Message); }
        }

        protected override void Tick(float dt)
        {
            if (envoy == null || envoy.Body == null || !envoy.Body.Alive) { End(0.1f); return; }
            pulse = Mathf.MoveTowards(pulse, 0f, dt * 5f);
            Quaternion view = BossSignatureFx.ViewRotation();
            float size = envoy.Body.BallSize(Balls);
            Vector3 at = envoy.Body.BallAt(Balls) + view * Vector3.back * (size * 0.9f);
            transform.position = at;
            Color hot = Color.Lerp(BossSignatureFx.Gold, BossSignatureFx.GoldWhite, filled);
            float level = BossSignatureFx.Smooth(Age / 0.18f) * (0.82f + 0.18f * Mathf.Sin(Age * 6.5f)), wide = size * 2.3f * (1f + 0.4f * pulse);
            BossSignatureFx.Face(halo, view, wide, wide, BossSignatureFx.Gold, 0.4f * level);
            BossSignatureFx.Face(core, view, wide * 0.24f, wide * 0.24f, hot, level);
            BossSignatureFx.Face(star, view, size * 1.8f + pulse, size * 1.8f + pulse, hot, 0.8f * level);
            BossSignatureFx.Face(streak, view, size * 4f * (0.7f + 0.3f * filled), 0.1f, hot, 0.85f * level);
            if (lamp != null) lamp.intensity = (1.8f + 1.4f * filled + pulse) * level;
            debt += dt * 20f;
            while (debt >= 1f)
            {
                debt -= 1f;
                BossSignatureFx.Put(motes, at + UnityEngine.Random.insideUnitSphere * size, Vector3.up * StormFx.Rnd(0.5f, 1.6f), StormFx.Rnd(0.05f, 0.1f), StormFx.Rnd(0.4f, 0.8f));
            }
        }
    }
}
