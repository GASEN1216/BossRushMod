// ============================================================================
// StormLord.cs - 岚君：登场、盘旋、选招、断招摔地、纸月亮、收场
// ============================================================================
// 设计稿 docs/design/bestiary/岚君-风暴龙-2026-12-22.md。一只藏起来的官方角色管血条和伤害（Boss），龙的样子和动作全在 StormLordBody。
// 自己是一个独立物体，不挂在那只角色下面：角色倒下被官方收走以后，龙还要盘旋着飞上天。
// 没有场地：平时绕着主角飞（Cruise），主角走到哪它跟到哪；躲进屋里它就在外面等，等久了自己飞走。
// 出招的一方每帧只说「头在哪」：顺着路线（Fly）、悬在一处（Hover）、朝一处拐过去（Steer）；什么都不说就接着盘旋。
//   所有路线都从这会儿的位置和朝向接着画（Route），招和招之间不跳、不停。
// 断招：背脊、额眼、爪子三处金光，各攒满 3000 就整条摔在地上躺六秒，那时打头多疼一半；游龙时咬到自己也摔。
//   点亮纸月亮，它放下一切飞过去，愣三秒，每场一次。
// ============================================================================

using System;
using System.Collections;
using Duckov.Utilities;
using Saves;
using UnityEngine;

namespace BossRush
{
    internal sealed class StormLord : MonoBehaviour
    {
        /// <summary>雨、墨青、月白：岚君自己的一套颜色，金只留给「打这里」。</summary>
        internal static readonly StormInk Ink = new StormInk(new Color(0.46f, 0.66f, 0.74f), BossSignatureFx.MoonWhite, new Color(0.3f, 0.34f, 0.37f), BestiaryFxTex.WaterSplash, BestiaryFxStyle.Dust);

        internal CharacterMainControl Boss;
        internal StormLordBody Body;
        internal StormLordArena Arena;
        internal StormLordSound Sound;
        private LevelManager level;
        private int saveSlot;
        private Action<StormLord, Vector3> breakDrop, reward;
        private CharacterRandomPreset ownedPreset;

        internal float Dt;
        internal Vector3 PlayerVelocity { get; private set; }
        internal int Phase { get; private set; }
        internal bool Fighting { get; private set; }
        internal bool FirstKill { get; private set; }

        private IEnumerator routine;
        private StormLordMove current;
        private StormLordSpot spot;
        private BossSignatureTell tell;
        private readonly BossMoveBag[] bags = { new BossMoveBag(StormLordChain.Bag(0)), new BossMoveBag(StormLordChain.Bag(1)), new BossMoveBag(StormLordChain.Bag(2)) };
        // 身子已经去出下一招、地上和天上那一半还没演完的几招
        private readonly System.Collections.Generic.List<StormLordMove> echoes = new System.Collections.Generic.List<StormLordMove>(3);
        private bool quiet;
        /// <summary>这会儿在演的是身子已经走开的那一半。</summary>
        internal bool Quiet { get { return quiet; } }
        private readonly float[] dealt = new float[3];
        private int casts, lastMove = -1, lastUltimate = -1;
        private float ultimateAt, hidSince = -1f, roofNext, downUntil, looseAt;
        private bool falling, dying, leaving, slain, paid, stared, snapped, listening;

        /// <summary>读数（实机验收读回）。</summary>
        internal readonly int[] Uses = new int[StormLordRules.Casts];
        internal int Breaks, Tangles, Stares, Hits;
        /// <summary>玩家最后一下打在哪一处，打死后掉哪件看它。身上烧着、中着毒那种不算，认前面真打中的那一下。</summary>
        internal StormLordPart LastPart = StormLordPart.None;
        internal string State = "";

        internal static StormLord Active { get; private set; }

        /// <summary>
        /// 接过已装好的身体与场景资源。正式登场才接管镜头、天气和血条。
        /// breakDrop 每断一招叫一次，reward 打赢时叫一次，给的都是东西落在哪。
        /// </summary>
        internal static StormLord Begin(CharacterMainControl boss, CharacterRandomPreset preset, Action<StormLord, Vector3> breakDrop, Action<StormLord, Vector3> reward, StormLordStandby standby)
        {
            if (Active != null) throw new InvalidOperationException("stormlord_already_here");
            var go = new GameObject("BossRush_StormLord");
            StormLord lord = go.AddComponent<StormLord>();
            try
            {
                lord.Boss = boss;
                lord.level = LevelManager.Instance;
                lord.saveSlot = SavesSystem.CurrentSlot;
                lord.breakDrop = breakDrop;
                lord.reward = reward;
                lord.Body = standby.Body;
                standby.Body = null;
                lord.Body.Floor = lord.Floor;
                lord.lastPlayer = lord.Focus = lord.PlayerAt;
                lord.Axes();
                lord.Arena = standby.Arena;
                standby.Arena = null;
                lord.Sound = new StormLordSound(lord);
                lord.Arena.Open(lord);
                boss.Health.OnHurtEvent.AddListener(lord.Struck);
                boss.Health.OnDeadEvent.AddListener(lord.OnBossDead);
                lord.listening = true;
                lord.Place(lord.PlayerAt + lord.Up * 48f + Vector3.up * 30f, (-lord.Up * 2f + Vector3.down).normalized);
                lord.Body.SetHits(false);
                lord.startedFrame = Time.frameCount;
                lord.routine = lord.Enter();
                lord.ownedPreset = preset;
                standby.Shell = null;
                Active = lord;
                lord.Sound.Begin();
                return lord;
            }
            catch
            {
                lord.ownedPreset = null;
                Destroy(go);
                throw;
            }
        }

        // ---------------- 每帧 ----------------

        internal Vector3 PlayerAt
        {
            get
            {
                CharacterMainControl player = CharacterMainControl.Main;
                return player != null ? player.transform.position : Focus;
            }
        }

        private int startedFrame;
        private void Update()
        {
            if (Time.frameCount == startedFrame) return;
            Dt = Time.deltaTime;
            if (Dt <= 0f) return;
            if (level == null || LevelManager.Instance != level) { Destroy(gameObject); return; }
            Watch();
            if (!dying && !leaving)
            {
                bool lost = Boss == null || Boss.Health == null;
                if (slain || !lost && Boss.Health.IsDead) Die();
                else if (lost || RoofExpired) Leave();   // 收走或在屋檐下等久了：飞走，不发掉落
                else if (!BossSignatureStrike.Available)
                {
                    // 打到一半开了联机房间：它的招在联机里全落空，不当不还手的靶子，飞走，不发掉落（独立联机版）
                    Leave();
                    Duckov.UI.NotificationText.Push(L10n.T("岚君不进联机房间，它飞走了。退出房间后单人再来。",
                        "The Storm Lord stays away from co-op rooms and flies off. Leave the room and come back solo."));
                }
            }
            moved = held = lookSet = wingSet = clawSet[0] = clawSet[1] = false;
            Body.Spine.Bank = Body.Spine.Wave = 1f;
            Body.Shade = StormLordBody.QuietShade;
            bool more = false;
            try
            {
                Echoes();
                more = routine != null && routine.MoveNext();
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[StormLord] [WARNING] 出招出错 " + State + ": " + e);
                Drop();
                falling = false;
                downUntil = 0f;
            }
            if (!more && !Next())
            {
                if (dying) Pay();
                Destroy(gameObject);
                return;
            }
            Settle();
            Body.Step(Time.time, Dt);
            if (startedFrame >= 0)
            {
                Body.Root.gameObject.SetActive(true);
                startedFrame = -1;
            }
            Arena.Step(Time.time, Dt);
            // 线没断是牵线那段，断的那一刻先静下来，它一挣脱再换成断线那段
            Sound.Tune(dying || leaving ? null : !snapped ? BossBgmKeys.StormLord : Time.time < looseAt ? null : BossBgmKeys.StormLordLoose);
            Sound.Step(Dt);
        }

        private void FixedUpdate() { if (Body != null) Body.Fix(PlayerAt); }

        private void LateUpdate() { if (Arena != null) Arena.Late(); }

        internal float Life { get { return Boss != null && Boss.Health != null && Boss.Health.MaxHealth > 0f ? Boss.Health.CurrentHealth / Boss.Health.MaxHealth : 0f; } }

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
            Focus = (Focus - at).sqrMagnitude > 900f ? at : Vector3.SmoothDamp(Focus, at, ref focusVelocity, 0.35f, 40f, Dt);
            Axes();
            if (Time.time >= roofNext)
            {
                roofNext = Time.time + 0.25f;
                int roof = GameplayDataSettings.Layers.wallLayerMask.value | GameplayDataSettings.Layers.groundLayerMask.value;
                bool under = Physics.Raycast(at + Vector3.up * 1.7f, Vector3.up, 12f, roof, QueryTriggerInteraction.Ignore);
                if (!under) hidSince = -1f;
                else if (hidSince < 0f) hidSince = Time.time;
            }
            if (Fighting) Phase = Mathf.Max(Phase, StormLordRules.Phase(Life));
            if (ultimateAt <= 0f && Fighting && StormLordRules.Ultimate(Life, lastUltimate) >= 0) ultimateAt = Time.time + BossSignatureRules.UltimateFirstDelay;
        }

        /// <summary>主角躲在屋檐底下：打不着，它在外面等。</summary>
        internal bool Hidden { get { return hidSince >= 0f && Time.time - hidSince > StormLordRules.HideSeconds; } }
        private bool RoofExpired { get { return Fighting && hidSince >= 0f && Time.time - hidSince > StormLordRules.LeaveSeconds; } }

        /// <summary>画面朝上、朝右各是地面上的哪个方向：它总在画面里你看得见的那一侧转。</summary>
        internal Vector3 Up { get; private set; }
        internal Vector3 Side { get; private set; }
        /// <summary>慢一拍跟着主角的那个点。</summary>
        internal Vector3 Focus { get; private set; }
        private Vector3 lastPlayer, focusVelocity;

        private void Axes()
        {
            Vector3 up = StormBossActor.Flat(BossSignatureFx.ViewRotation() * Vector3.forward);
            Up = up.sqrMagnitude > 1e-3f ? up.normalized : Vector3.forward;
            Side = StormFx.Side(Up);
        }

        /// <summary>这一点的地面。主角在屋里时不从屋顶上面往下找。</summary>
        internal Vector3 Floor(Vector3 at)
        {
            float feet = PlayerAt.y;
            RaycastHit hit;
            at.y = feet + (hidSince >= 0f ? 1.5f : 7f);
            if (Physics.Raycast(at, Vector3.down, out hit, 34f, GameplayDataSettings.Layers.groundLayerMask, QueryTriggerInteraction.Ignore)) return hit.point;
            at.y = feet;
            return at;
        }

        private readonly RaycastHit[] ahead = new RaycastHit[12];

        /// <summary>前面 far 米里有没有实墙：它自己的身子、甩下来的大件不算。</summary>
        internal bool Wall(Vector3 from, Vector3 dir, float far) { return Room(from, dir, far) < far; }

        /// <summary>从 from 往 dir 走 far 米，走到几米处撞上实墙（撞不上就是 far）。</summary>
        internal float Room(Vector3 from, Vector3 dir, float far)
        {
            int n = Physics.RaycastNonAlloc(from, dir, ahead, far, GameplayDataSettings.Layers.wallLayerMask, QueryTriggerInteraction.Ignore);
            float room = far;
            for (int i = 0; i < n; i++)
            {
                Transform t = ahead[i].collider.transform;
                if (!t.IsChildOf(Body.Root) && !Arena.Owns(t)) room = Mathf.Min(room, ahead[i].distance);
            }
            return room;
        }

        /// <summary>这一段演完了接什么。返回假就是整场结束，把自己收掉。</summary>
        private bool Next()
        {
            if (dying || leaving) return false;
            routine = Fight();
            return true;
        }

        // ---------------- 飞 ----------------

        private Vector3 jointWant, jointVelocity, lookWant, lastJoint;
        private float jointEase, lookEase, speed, loop = 1.2f, lap, lapAngle, lapTurn, trickAt, rollLeft;
        private bool moved, held, lookSet, wingSet;
        private readonly bool[] clawSet = new bool[2];

        /// <summary>头正往哪飞、飞多快。</summary>
        internal Vector3 Heading { get; private set; }
        internal float Speed { get { return speed; } }

        /// <summary>在另一处重新出现，朝 heading 飞着。</summary>
        internal void Place(Vector3 at, Vector3 heading)
        {
            Heading = heading.normalized;
            Body.Place(at, Heading);
            lastJoint = at;
            jointVelocity = Vector3.zero;
            rollLeft = 0f;
            Body.Spine.Roll = 0f;
        }

        /// <summary>从这会儿的位置和朝向接着画一条路线，依次经过 via。</summary>
        internal StormLordPath Route(params Vector3[] via)
        {
            var p = new Vector3[via.Length + 2];
            p[0] = Body.Joint;
            p[1] = Body.Joint + Heading * Mathf.Clamp(speed * 0.28f, 2f, 6f);
            for (int i = 0; i < via.Length; i++) p[i + 2] = via[i];
            return new StormLordPath(p);
        }

        /// <summary>顺着路线飞到第 metres 米；offset 是整条路线跟着主角挪了多少。</summary>
        internal void Fly(StormLordPath path, float metres, Vector3 offset = default(Vector3)) { Carry(path.At(metres) + offset); }

        // 余招演的时候身子归下一招管，它再怎么喊都不算
        internal void Carry(Vector3 at) { if (quiet) return; Body.Joint = at; moved = true; }

        /// <summary>悬在一处（ease 是跟过去要几秒）。</summary>
        internal void Hover(Vector3 at, float ease) { if (quiet) return; jointWant = at; jointEase = ease; held = true; }
        internal void Look(Vector3 at, float ease = 0.16f) { if (quiet) return; lookWant = at; lookEase = ease; lookSet = true; }

        /// <summary>朝 want 拐过去：一秒最多拐 degrees 度，最快 limit。</summary>
        internal void Steer(Vector3 want, float limit, float degrees)
        {
            if (quiet) return;
            Vector3 d = want - Body.Joint;
            float far = d.magnitude;
            speed = Mathf.MoveTowards(speed, Mathf.Clamp(far * 1.25f + 5f, 6.5f, limit), Dt * 20f);
            if (far > 0.3f) Heading = Vector3.RotateTowards(Heading, d / far, degrees * Mathf.Deg2Rad * Dt, 0f).normalized;
            Carry(Body.Joint + Heading * (speed * Dt));
        }

        /// <summary>这几招自己管翅膀：张开几成、往后收几度、立起几度、拍多快多大。</summary>
        internal void Wings(float open, float sweep, float pitch, float rate, float size, float ease)
        {
            if (quiet) return;
            wingSet = true;
            float k = 1f - Mathf.Exp(-Dt / Mathf.Max(0.01f, ease));
            Body.WingOpen = Mathf.Lerp(Body.WingOpen, open, k);
            Body.WingSweep = Mathf.Lerp(Body.WingSweep, sweep, k);
            Body.WingPitch = Mathf.Lerp(Body.WingPitch, pitch, k);
            Body.FlapRate = Mathf.Lerp(Body.FlapRate, rate, k);
            Body.FlapSize = Mathf.Lerp(Body.FlapSize, size, k);
        }

        internal void Paw(int side, Vector3 at, float yaw, float pitch, float ease)
        {
            if (quiet) return;
            clawSet[side] = true;
            Body.ClawTucked[side] = false;
            Body.ClawOut[side] = 1f;
            float k = ease <= 0f ? 1f : 1f - Mathf.Exp(-Dt / ease);
            Body.ClawAt[side] = Vector3.Lerp(Body.ClawAt[side], at, k);
            Body.ClawYaw[side] = Mathf.LerpAngle(Body.ClawYaw[side], yaw, k);
            Body.ClawPitch[side] = Mathf.LerpAngle(Body.ClawPitch[side], pitch, k);
        }

        /// <summary>整条绕着自己翻一圈（正负是往哪边翻），头翻完尾巴才翻。</summary>
        internal void Barrel(float turns) { if (!quiet && Mathf.Abs(rollLeft) < 1f) rollLeft = 360f * turns; }

        /// <summary>
        /// 平时怎么飞：在画面上半边来回绕「8」字，隔一阵从你身后兜一整圈，隔一阵翻个身。离你 7–13 米、4–6.5 米高，枪都够得着。
        /// </summary>
        private void Cruise()
        {
            loop += Dt * 1.02f;
            Vector3 want;
            float high = 4.9f + 1.4f * Mathf.Sin(loop * 0.61f + 0.8f);
            if (lap > 0f)
            {
                lap -= Mathf.Abs(lapTurn) * Dt;
                lapAngle += lapTurn * Dt;
                want = Focus + StormFx.Dir(lapAngle) * 10.5f;
            }
            else want = Focus + Up * (7.8f + 3.1f * Mathf.Sin(loop * 2f)) + Side * (11.5f * Mathf.Sin(loop));
            want.y = Mathf.Max(Focus.y + high, Floor(Body.Joint + Heading * 3f).y + 3f);
            Steer(want, 14f, 165f);

            if (Time.time < trickAt || !Fighting && !leaving) return;
            trickAt = Time.time + StormFx.Rnd(3.5f, 6f);
            if (UnityEngine.Random.value < 0.45f)
            {
                Vector3 d = StormBossActor.Flat(Body.Joint - Focus), side = StormFx.Side(d.normalized);
                lapAngle = Quaternion.LookRotation(d.sqrMagnitude > 0.1f ? d : Up).eulerAngles.y;
                lapTurn = Vector3.Dot(side, Heading) >= 0f ? 72f : -72f;
                lapAngle += lapTurn * 0.5f;
                lap = 330f;
            }
            else Barrel(Vector3.Dot(Side, Heading) > 0f ? -1f : 1f);
        }

        private void Settle()
        {
            if (!moved)
            {
                if (held) Body.Joint = Vector3.SmoothDamp(Body.Joint, jointWant, ref jointVelocity, jointEase, 45f, Dt);
                else Cruise();
            }
            StormLordSpine spine = Body.Spine;
            spine.Hold = held;
            Vector3 step = Body.Joint - lastJoint;
            lastJoint = Body.Joint;
            float pace = step.magnitude / Dt;
            if (!held) jointVelocity = step / Dt;
            if (moved || held) speed = Mathf.Lerp(speed, pace, 1f - Mathf.Exp(-12f * Dt));
            if (!held && pace > 1.5f) Heading = step.normalized;
            Body.Speed = speed;

            float turn = Mathf.Sign(rollLeft) * Mathf.Min(Mathf.Abs(rollLeft), 400f * Dt);
            rollLeft -= turn;
            spine.Roll = Mathf.Repeat(spine.Roll + turn, 360f);

            Face(spine);
            Feather();
            Tuck();
            if (!solidSet) Body.SetSolid(false, false);
            solidSet = false;
        }

        /// <summary>头跟着脖子，眼睛总想看着你：最多偏开脖子八十度，不会拧断。</summary>
        private void Face(StormLordSpine spine)
        {
            Vector3 neck = spine.Turn[0] * Vector3.forward, want;
            Vector3 toPlayer = PlayerAt + Vector3.up * 0.8f - Body.Joint;
            if (lookSet) want = Vector3.RotateTowards(neck, (lookWant - Body.Joint).normalized, 80f * Mathf.Deg2Rad, 0f);
            else want = Vector3.RotateTowards(Heading, toPlayer.normalized, Mathf.Lerp(62f, 14f, Mathf.Clamp01((speed - 9f) / 14f)) * Mathf.Deg2Rad, 0f);
            if (want.sqrMagnitude < 1e-4f) return;
            Vector3 up = spine.Turn[0] * Vector3.up;
            if (Mathf.Abs(Vector3.Dot(up, want)) > 0.97f) up = spine.Turn[0] * Vector3.back;
            Quaternion turned = Quaternion.Slerp(Body.HeadTurn, Quaternion.LookRotation(want, up), 1f - Mathf.Exp(-Dt / Mathf.Max(0.02f, lookSet ? lookEase : 0.1f)));
            // 身子掉头比头快的那几下，头也只能跟着脖子走
            Vector3 ahead = turned * Vector3.forward;
            Body.HeadTurn = Quaternion.FromToRotation(ahead, Vector3.RotateTowards(neck, ahead, 82f * Mathf.Deg2Rad, 0f)) * turned;
        }

        /// <summary>翅膀自己会飞：慢了大开大合地扇，爬升扇得更急，冲起来整张往后收。</summary>
        private void Feather()
        {
            if (wingSet) return;
            float fast = Mathf.Clamp01((speed - 15f) / 16f), climb = Mathf.Clamp01(Heading.y * 1.6f);
            float size = Mathf.Lerp(Mathf.Lerp(24f, 11f, Mathf.Clamp01(speed / 12f)), 3f, fast);
            Wings(1f, 44f * fast * (1f - climb * 0.6f), 0f, Mathf.Lerp(Mathf.Lerp(0.8f, 0.6f, fast), 1.35f, climb), Mathf.Lerp(size, 24f, climb), 0.18f);
            wingSet = false;
        }

        /// <summary>不出爪的时候收在胸前。</summary>
        private void Tuck()
        {
            for (int side = 0; side < 2; side++)
            {
                if (clawSet[side]) continue;
                Body.ClawTucked[side] = true;
                Body.ClawOut[side] = Mathf.MoveTowards(Body.ClawOut[side], 0f, Dt * 2.4f);
                Body.ClawPlanted[side] = false;
            }
        }

        private bool solidSet;
        /// <summary>这一帧贴着地的身子挡路。</summary>
        internal void Solid(bool head, bool body) { if (quiet) return; solidSet = true; Body.SetSolid(head, body); }

        // ---------------- 登场 ----------------

        /// <summary>打着的时候天色压几成：再重就看不清地上的示警了。</summary>
        internal const float Gloom = 0.12f;

        /// <summary>天先暗下来，影子盖过来，它从画面外俯冲到你头顶，绕你身后兜一大圈，停在面前冲你吼。</summary>
        private IEnumerator Enter()
        {
            State = "enter";
            Vector3 p = PlayerAt, y = Vector3.up;
            float s = UnityEngine.Random.value < 0.5f ? 1f : -1f;
            var path = Route(p + Up * 22f + y * 12f, p + y * 6f, p - Up * 10.5f + Side * (3f * s) + y * 7f, p - Up * 7f + Side * (12.5f * s) + y * 8.5f, p + Up * 3.5f + Side * (15f * s) + y * 7.5f,
                p + Up * 9.5f + Side * (9f * s) + y * 5.6f, p + Up * 8f + Side * (1.5f * s) + y * 4.2f);
            Sound.Play(StormCue.Arrive, p + Up * 40f);
            var show = new StormLordSplash(this);
            const float hush = 0.8f, roar = 1.05f;
            float over = path.RunTo(3), flight = StormLordRules.EnterSeconds - roar;
            bool burst = false;
            for (float t = 0f; t < flight; t += Dt)
            {
                Arena.Pull(1f);
                Arena.Hush(1f);
                Arena.Dim(0.34f * Mathf.Clamp01(t / hush), PlayerAt, 0f);
                float k = Mathf.Clamp01((t - hush) / (flight - hush)), run = path.Total * (1f - Mathf.Pow(1f - k, 1.5f));
                Fly(path, run);
                if (t < hush && UnityEngine.Random.value < Dt * 14f) DragonKingFxShared.Shake(PlayerAt + StormFx.AnyDir() * 6f, 0.12f + 0.2f * t);
                if (!burst && run > over - 6f)
                {
                    burst = true;
                    show.Gust(Floor(p), 9f);
                    Sound.Follow(StormCue.Pass, () => Body.HeadAt);
                    DragonKingFxShared.Shake(PlayerAt + Up * 3f, 1f);
                    Barrel(s);
                }
                yield return null;
            }
            Vector3 post = path.End;
            Roar(1f);
            for (float t = 0f; t < roar; t += Dt)
            {
                Hover(post - Up * (1.1f * Mathf.Sin(Mathf.Clamp01(t / 0.5f) * Mathf.PI)), 0.12f);
                Look(PlayerAt + Vector3.up, 0.08f);
                Wings(1f, 0f, 0f, 1.5f, 30f, 0.1f);
                Arena.Pull(1f);
                Arena.Dim(0.3f * (1f - t / roar), PlayerAt, 0f);
                yield return null;
            }
            Body.SetHits(true);
            if (Boss != null && Boss.Health != null) Boss.Health.SetInvincible(false);
            Fighting = true;
        }

        /// <summary>七成血：牵着它的那根鸢线绷断，从此飞得更野。</summary>
        private IEnumerator Snap()
        {
            State = "snap";
            try { BestiaryFxInkBanner.Show(L10n.T("牵着云龙的那根鸢线绷断了，风势骤烈！", "The kite-line tethering the dragon snaps—the gale runs wild!")); }
            catch (Exception e) { ModBehaviour.DevLog("[StormLord] [WARNING] 断线横幅失败: " + e.Message); }
            StormLordSplash.Thread(this);
            Vector3 at = Body.Joint;
            looseAt = Time.time + 0.95f;
            for (float t = 0f; t < 0.95f; t += Dt)
            {
                // 线越绷越紧，头被往后拽
                Hover(at + Vector3.up * (1.8f * t) + Up * (1.7f * t) + Side * (Mathf.Sin(t * 34f) * 0.09f * t), 0.1f);
                Look(at + Vector3.up * 9f - Up * 5f, 0.2f);
                yield return null;
            }
            Roar(1f);
            Vector3 p = PlayerAt, y = Vector3.up;
            float s = Vector3.Dot(at - p, Side) >= 0f ? 1f : -1f;
            var path = Route(p + Up * 12f + Side * (9f * s) + y * 13f, p + Side * (14f * s) + y * 10f, p - Up * 10f + Side * (3f * s) + y * 8f, p - Up * 4f - Side * (13f * s) + y * 8f, p + Up * 8f - Side * (9f * s) + y * 5.5f);
            const float seconds = 3.3f;
            bool rolled = false;
            for (float t = 0f; t < seconds; t += Dt)
            {
                float k = t / seconds;
                Fly(path, path.Total * (k * (0.72f + 0.84f * k - 0.56f * k * k)), Focus - p);
                if (!rolled && k > 0.12f) { rolled = true; Barrel(2f * s); }
                Arena.Pull(1f);
                Arena.Dim(0.26f, PlayerAt, 0f);
                yield return null;
            }
        }

        internal void Roar(float strength)
        {
            Sound.Follow(strength > 0.85f ? StormCue.Roar : StormCue.Growl, () => Body.HeadAt);
            DragonKingFxShared.Shake(PlayerAt + Up * 5f, 0.7f * strength);
            Body.Bellow(0.5f + 0.7f * strength);
            StormLordBurst.Shock(this, Body.MouthAt, Vector3.up, 14f * strength + 4f, 0.8f, 0.08f, 0.5f);
        }

        // ---------------- 选招 ----------------

        private IEnumerator Fight()
        {
            if (stared)
            {
                stared = false;
                IEnumerator look = Startle();
                while (look.MoveNext()) yield return null;
            }
            if (Phase > 0 && !snapped)
            {
                snapped = true;
                IEnumerator loose = Snap();
                while (loose.MoveNext()) yield return null;
            }
            State = "watch";
            bool combo = casts > 0 && lastMove < StormLordRules.Common && UnityEngine.Random.value < StormLordRules.ComboChance(Phase);
            float wait = casts == 0 ? StormLordRules.FirstMove : combo ? 0.15f : StormLordRules.Gap(Phase);
            for (float t = 0f; t < wait; t += Dt) { Arena.Dim(Gloom, PlayerAt, 0f); yield return null; }
            CharacterMainControl player = CharacterMainControl.Main;
            while (player == null || player.Health.IsDead || Hidden) { player = CharacterMainControl.Main; yield return null; }
            int ultimate = StormLordRules.Ultimate(Life, lastUltimate);
            bool now = BossSignatureRules.UltimateReady(ultimate >= 0 && ultimateAt > 0f, true, true, Time.time, ultimateAt);
            IEnumerator run = Cast(now ? new[] { ultimate } : Pick());
            while (run.MoveNext()) yield return null;
        }

        /// <summary>下一组连着放哪几招。</summary>
        private int[] Pick()
        {
            int near = Arena.Near(StormLordRules.DebrisNear);
            if (casts < StormLordChain.Opening.Length) return StormLordChain.Fit(StormLordChain.Opening[casts], near);
            int[][] sets = StormLordChain.Sets(Phase);
            int[] set = sets[bags[Phase].Next(UnityEngine.Random.value)];
            for (int i = 0; i < 6 && !StormLordChain.Follows(set, lastMove); i++) set = sets[bags[Phase].Next(UnityEngine.Random.value)];
            return StormLordChain.Fit(set, near);
        }

        private static StormLordMove Make(int move)
        {
            switch ((StormLordCast)move)
            {
                case StormLordCast.Pass: return new StormLordPass();
                case StormLordCast.Throw: return new StormLordThrow();
                case StormLordCast.Rain: return new StormLordRain();
                case StormLordCast.Claw: return new StormLordClaw();
                case StormLordCast.Pearl: return new StormLordPearl();
                case StormLordCast.Whip: return new StormLordWhip();
                case StormLordCast.Chase: return new StormLordChase();
                case StormLordCast.Strings: return new StormLordStrings();
                case StormLordCast.Shade: return new StormLordShade();
                case StormLordCast.Sail: return new StormLordSail();
                case StormLordCast.Furrow: return new StormLordFurrow();
                case StormLordCast.Decoy: return new StormLordDecoy();
                case StormLordCast.Flood: return new StormLordFlood();
                case StormLordCast.Cyclone: return new StormLordCyclone();
                case StormLordCast.Nine: return new StormLordNine();
                default: return new StormLordEye();
            }
        }

        /// <summary>一组招连着放：前一招用不着身子了，下一招当帧就起手，剩下的那一半接着演。</summary>
        private IEnumerator Cast(params int[] set)
        {
            casts++;
            lap = 0f;
            StormLordMove before = null;
            bool ultimate = false;
            for (int i = 0; i < set.Length; i++)
            {
                int pick = set[i];
                StormLordMove move = Make(pick);
                ultimate = pick >= StormLordRules.Common;
                State = ((StormLordCast)pick).ToString();
                Uses[pick]++;
                lastMove = pick;
                if (ultimate) lastUltimate = pick;
                if (before != null) before.Next = move;
                move.Link(StormLordChain.Handoff(pick, i + 1 < set.Length ? set[i + 1] : -1, Phase));
                current = move;
                Light(StormLordRules.PartOf(pick));
                IEnumerator run = move.Begin(this);
                bool more;
                while ((more = run.MoveNext()) && !move.Free) yield return null;
                if (more) { move.Rest = run; echoes.Add(move); }
                before = move;
            }
            current = null;
            while (echoes.Count > 0) { Arena.Dim(Gloom, PlayerAt, 0f); yield return null; }
            if (ultimate) ultimateAt = Time.time + BossSignatureRules.UltimateInterval;
            // 招放完金光再亮一会儿，这段喘气也断得了
            float rest = ultimate ? StormLordRules.UltimateRest : StormLordRules.MoveRest;
            for (float t = 0f; t < rest; t += Dt) { Arena.Dim(Gloom, PlayerAt, 0f); yield return null; }
            if (spot != null) spot.End(0.3f);
            spot = null;
        }

        /// <summary>这一招亮在哪。同一处，或者下一招没有亮处，就接着亮原来那块：连着的几招里一直打得断。</summary>
        private void Light(StormLordPart part)
        {
            if (part == StormLordPart.None || spot != null && spot.Part == part) return;
            if (spot != null) spot.End(0.2f);
            spot = StormLordSpot.Begin(this, part, dealt[(int)part] / StormLordRules.BreakDamage);
        }

        /// <summary>让出了身子的那几招，把剩下的一半演完。</summary>
        private void Echoes()
        {
            quiet = true;
            try
            {
                for (int i = echoes.Count - 1; i >= 0; i--)
                    if (!echoes[i].Rest.MoveNext()) echoes.RemoveAt(i);
            }
            finally { quiet = false; }
        }

        private void StopEchoes()
        {
            for (int i = 0; i < echoes.Count; i++) echoes[i].Stop();
            echoes.Clear();
        }

        /// <summary>把正在放的收掉。</summary>
        private void Drop()
        {
            StopEchoes();
            if (current != null) current.Stop();
            if (spot != null) spot.End(0.2f);
            if (tell != null) tell.End(0.1f);
            current = null;
            spot = null;
            tell = null;
            Body.Ghost = Body.Veil = false;
            Body.SetHits(true);
            for (int side = 0; side < 2; side++) Body.ClawPlanted[side] = false;
            GlowPaw = -1;
        }

        // ---------------- 打人 ----------------

        private float sparedUntil;

        /// <summary>挨了一下之后 StormLordRules.Spare 秒里别的普通招打不着：珠子和龙头同一刻到，也只疼一下。</summary>
        internal bool Hit(float damage, Vector3 from)
        {
            CharacterMainControl player = CharacterMainControl.Main;
            if (dying || leaving || Time.time < sparedUntil || player == null || player.Health == null) return false;
            Health health = player.Health;
            float pierce = StormLordRules.Pierce(damage, health.MaxHealth, health.BodyArmor, health.ElementFactor(ElementTypes.physics));
            if (!BossSignatureStrike.Heavy(Boss, damage, 1f, from, pierce)) return false;
            sparedUntil = Time.time + StormLordRules.Spare;
            Struck(player, from);
            return true;
        }

        /// <summary>风沟里一下一下的刮伤：不占上面那段间隔，免得替你挡掉下一下重的。</summary>
        internal bool Graze(float damage, Vector3 from)
        {
            float spared = sparedUntil;
            bool hit = Hit(damage, from);
            sparedUntil = spared;
            return hit;
        }

        internal bool Execute(Vector3 from)
        {
            CharacterMainControl player = CharacterMainControl.Main;
            if (dying || leaving || !BossSignatureStrike.Ultimate(Boss, BossSignatureRules.ExecuteShare, from)) return false;
            Struck(player, from);
            return true;
        }

        private void Struck(CharacterMainControl player, Vector3 from)
        {
            Hits++;
            if (player == null) return;
            Sound.Play(StormCue.Struck, player.transform.position + StormBossActor.Flat(from - player.transform.position).normalized);
            Vector3 feet = player.transform.position;
            BossSignatureFx.Hit(feet + Vector3.up, Ink.Hot);
            BestiaryHitFeel.Play(BestiaryHitScene.HeavyHitsPlayer, BestiaryHitTier.Heavy, feet, feet - from, BestiaryHitMaterial.Flesh, Boss, player, null);
        }

        internal void Glare(float seconds)
        {
            tell = BossSignatureTell.Begin(Boss, this, seconds);
            if (tell == null) return;
            foreach (Renderer r in tell.GetComponentsInChildren<Renderer>(true)) r.sortingOrder += StormLordDark.Order;   // 天全黑下来，那点朱砂还得看得见
        }

        // ---------------- 挨打与断招 ----------------

        /// <summary>从哪一点量：枪看弹着点，刀看人站在哪。reach 是刀够多远，用枪是 0。</summary>
        private static Vector3 Mark(DamageInfo info, out float reach)
        {
            ItemAgent_MeleeWeapon blade;
            bool slash = BestiaryLairAct.ByBlade(info, out blade);
            Vector3 at = slash ? info.fromCharacter.transform.position + Vector3.up : info.damagePoint;
            reach = slash ? Mathf.Max(blade.AttackRange, (at - info.damagePoint).magnitude) : 0f;   // 断界戟的连招比面板上够得远
            return at;
        }

        /// <summary>这一下打在哪一处。</summary>
        private StormLordPart PartHit(DamageInfo info)
        {
            float reach;
            Vector3 at = Mark(info, out reach);
            return StormLordRules.PartAt(Body.Gap(StormLordPart.Eye, 0, at), Mathf.Min(Body.Gap(StormLordPart.Claw, 0, at), Body.Gap(StormLordPart.Claw, 1, at)), Body.Gap(StormLordPart.Ridge, 0, at));
        }

        /// <summary>这一下算不算打在那一块上：枪看弹着点，刀看够不够得着。身上烧着、中着毒那种不算。</summary>
        private bool Lands(StormLordPart part, DamageInfo info)
        {
            if (info.toDamageReceiver == null || part == StormLordPart.Claw && GlowPaw < 0) return false;
            float reach;
            Vector3 at = Mark(info, out reach);
            return StormLordRules.Lands(Body.Gap(part, GlowPaw, at), Body.Gap(StormLordPart.None, 0, at), reach);
        }

        private void Struck(DamageInfo info)
        {
            CharacterMainControl from = info.fromCharacter;
            if (dying || leaving || from == null || !(info.finalDamage > 0f) || !ZombieModeDamageRuntime.IsPlayerSideAttack(from)) return;
            if (info.toDamageReceiver != null) LastPart = PartHit(info);
            Health health = Boss.Health;
            if (Time.time < downUntil)
            {
                if (Lands(StormLordPart.Eye, info))
                    ApplyPartDamage(health, BossKillPace.Raw(health, info), StormLordRules.EyeFactor);
                return;
            }
            if (spot == null || !Lands(spot.Part, info)) return;
            float raw = BossKillPace.Raw(health, info);
            if (!info.isFromBuffOrEffect) ApplyPartDamage(health, raw, StormLordRules.GlowFactor);
            int i = (int)spot.Part;
            dealt[i] += raw;
            spot.Feed(dealt[i] / StormLordRules.BreakDamage);
            if (dealt[i] < StormLordRules.BreakDamage || Boss.Health.IsDead) return;
            dealt[i] = 0f;
            spot.Shatter();
            spot = null;
            BestiaryHitFeel.Play(BestiaryHitScene.BreakInterrupt, BestiaryHitTier.Heavy, info.damagePoint, info.damagePoint - from.transform.position, BestiaryHitMaterial.Metal, from, Boss, Body);
            Topple();
            try { if (breakDrop != null) breakDrop(this, Floor(PlayerAt + Up * 1.8f)); }
            catch (Exception e) { Debug.LogError("[StormLord] 断招的东西没掉出来: " + e); }
        }

        private static void ApplyPartDamage(Health health, float raw, float factor)
        {
            float life = health.CurrentHealth;
            // 基础伤害已过进度表。额外伤害只能用这次命中剩下的三成额度。
            float extra = Mathf.Min(raw * (factor - 1f), health.MaxHealth * BossKillPaceRules.HitShare - raw);
            if (!(life > 1f) || !(extra > 0f)) return;
            health.SetHealth(Mathf.Max(1f, life - BossKillPace.Extra(health, extra)));
        }

        /// <summary>整条摔在地上。</summary>
        internal void Topple()
        {
            if (dying || leaving || falling) return;
            Breaks++;
            Drop();
            routine = Down();
        }

        /// <summary>游龙时咬到自己的身子。</summary>
        internal void Tangle()
        {
            Tangles++;
            Sound.Play(StormCue.Break, Body.MouthAt);
            StormLordBurst.Glint(Body.MouthAt, BossSignatureFx.GoldWhite, 4.6f, 0.24f);
            BossRushFxKit.PlayBurst(Body.MouthAt, BossRushFxKit.Sparks(BossSignatureFx.Gold, 40));
            Topple();
        }

        /// <summary>纸月亮亮了：它放下一切飞过去。打不断的招等它放完再说。</summary>
        internal void Stare()
        {
            stared = true;
            if (Fighting && !falling && (current == null || current.Breakable)) { Drop(); routine = Fight(); }
        }

        /// <summary>双爪时先按住的那只爪子，金光亮在它上面；还没按下就是 −1。</summary>
        internal int GlowPaw = -1;

        /// <summary>身子往哪边搭：挑一个没有墙挡着的方向，从画面上看是斜着横过去的。</summary>
        private Vector3 LieAlong(Vector3 head)
        {
            float mirror = UnityEngine.Random.value < 0.5f ? 1f : -1f;
            Vector3 best = Vector3.zero;
            float far = -1f;
            for (int i = 0; i < 6; i++)
            {
                Vector3 d = Quaternion.Euler(0f, (58f + 16f * (i / 2)) * (i % 2 == 0 ? mirror : -mirror), 0f) * Up, from = head + Vector3.up * 1.2f;
                float clear = Room(from, d, 26f);
                if (clear > far + 1f) { far = clear; best = d; }
            }
            return best;
        }

        private IEnumerator Down()
        {
            State = "down";
            falling = true;
            Body.SetHits(true);
            downUntil = Time.time + StormLordRules.DownSeconds;
            const float rear = 0.5f, fall = 0.42f, lag = 0.007f;
            Vector3 from = Body.Joint, lie = Floor(PlayerAt + Up * 5.4f), along = LieAlong(lie), across = StormFx.Side(along);
            var show = new StormLordSplash(this);
            StormLordSpine spine = Body.Spine;
            var ground = new Vector3[StormLordSpine.Nodes];
            var start = new Vector3[StormLordSpine.Nodes];
            for (int i = 0; i < ground.Length; i++)
            {
                float s = i * StormLordSpine.Spacing;
                Vector3 p = lie + along * (s * 0.9f) + across * (Mathf.Sin(s * 0.36f) * 1.8f * Mathf.Clamp01(s / 5f));
                ground[i] = Floor(p) + Vector3.up * Mathf.Lerp(1.15f, 0.4f, Mathf.Clamp01((s - 14f) / 14f));
            }
            bool caught = false;
            int thuds = 0;
            float flight = StormLordRules.DownSeconds - StormLordRules.DownRise;
            for (float t = 0f; t < flight; t += Dt)
            {
                spine.Bank = 0f;
                spine.Wave = 0f;
                Wings(0.92f, 16f, 0f, t < rear + fall ? 2.2f : 0.25f, t < rear + fall ? 26f : 2f, 0.12f);
                if (t < rear)
                {
                    // 先被打得往上一挺
                    Hover(from + Vector3.up * (2.6f * BossSignatureFx.EaseOut(t / rear)), 0.06f);
                    Look(from + Vector3.up * 12f, 0.08f);
                    yield return null;
                    continue;
                }
                if (!caught) { caught = true; for (int i = 0; i < start.Length; i++) start[i] = spine.At[i]; }
                for (int i = 0; i < ground.Length; i++)
                {
                    float k = BossSignatureFx.EaseIn((t - rear - i * lag) / fall);
                    Vector3 p = Vector3.Lerp(start[i], ground[i], k);
                    if (k >= 1f) p.y += Mathf.Sin(t * 2.4f - i * 0.35f) * 0.06f;   // 躺着喘
                    spine.Mold(i, p, 1f);
                    if (i == 0) Carry(p);
                }
                bool landed = t >= rear + fall;
                Look(Body.Joint - along * 6f + Vector3.up * (landed ? -0.3f : -3f), 0.07f);
                for (int side = 0; side < 2; side++)
                    if (landed) Paw(side, Floor(ground[3] + across * (side == 0 ? -3.4f : 3.4f)) + Vector3.up * 0.05f, Quaternion.LookRotation(-along).eulerAngles.y + (side == 0 ? 24f : -24f), 0f, 0.06f);
                if (landed) Solid(true, true);
                // 头先砸下去，身子一截截跟着落
                if (thuds < 3 && t >= rear + fall + thuds * 0.075f)
                {
                    Vector3 at = Floor(ground[thuds * 8]);
                    if (thuds == 0) show.Crash(at);
                    else { StormFx.Thud(at, 5.5f, BossSignatureFx.Gold, 0.5f, null); Sound.Play(StormCue.Stomp, at); }
                    DragonKingFxShared.Shake(PlayerAt + Up * 3f, thuds == 0 ? 1.1f : 0.45f);
                    thuds++;
                }
                yield return null;
            }
            // 撑起来，重新上天
            Heading = (Vector3.up * 0.4f - along).normalized;
            speed = 4f;
            Vector3 p0 = Body.Joint, y = Vector3.up;
            var rise = Route(p0 - along * 7f + y * 4.5f, PlayerAt + Up * 10f + y * 8f);
            for (float t = 0f; t < StormLordRules.DownRise; t += Dt)
            {
                float k = t / StormLordRules.DownRise;
                Fly(rise, rise.Total * k * k * 0.8f);
                yield return null;
            }
            falling = false;
        }

        private IEnumerator Startle()
        {
            State = "stare";
            Stares++;
            try { BestiaryFxInkBanner.Show(L10n.T("纸月亮亮了——那双风眼撇下一切，怔怔望向山腰。", "The paper moon lights up—the storm-eye drops everything to stare at the ridge.")); }
            catch (Exception e) { ModBehaviour.DevLog("[StormLord] [WARNING] 纸月亮横幅失败: " + e.Message); }
            Sound.Play(StormCue.Moon, Body.HeadAt);
            Vector3 moon = Arena.MoonPoint, beyond = StormBossActor.Flat(moon - PlayerAt);
            beyond = beyond.sqrMagnitude > 0.5f ? beyond.normalized : Up;
            Vector3 post = moon + beyond * 5.6f + Vector3.up * 0.5f;
            const float fly = 0.95f;
            StormLordPath way = Route(post + beyond * 7f + StormFx.Side(beyond) * 4f + Vector3.up * 3f, post);
            for (float t = 0f; t < fly; t += Dt)
            {
                Fly(way, way.Total * BossSignatureFx.EaseOut(t / fly));
                Look(moon, 0.1f);
                yield return null;
            }
            downUntil = Time.time + StormLordRules.StareSeconds;   // 额头正对着你：打头照样多疼一半
            for (float t = 0f; t < StormLordRules.StareSeconds; t += Dt)
            {
                Hover(post - beyond * (0.8f * Mathf.Clamp01(t)) + Vector3.up * (0.25f * Mathf.Sin(t * 1.7f)), 0.25f);
                Look(moon + Vector3.up * (Mathf.Sin(t * 2f) * 0.3f), 0.16f);
                yield return null;
            }
        }

        // ---------------- 收场 ----------------

        private void OnBossDead(DamageInfo info) { ConfirmDeath(); }

        private void ConfirmDeath()
        {
            if (slain) return;
            slain = true;
            if (level != null && LevelManager.Instance == level)
                FirstKill = StormEnvoyHost.RecordDefeat(StormEnvoyHost.LordId, saveSlot);
        }

        private void Die()
        {
            dying = true;
            ConfirmDeath();
            Fighting = false;
            Drop();
            falling = false;
            Body.LetGo();
            Body.EyeLight = 0f;
            routine = Ascend();
        }

        private void Leave()
        {
            leaving = true;
            Fighting = false;
            Drop();
            falling = false;
            Body.LetGo();
            if (Boss != null && Boss.Health != null) Boss.Health.SetInvincible(true);
            routine = Away();
        }

        /// <summary>打赢：盘旋着往天上飞，越飞越高、越盘越小，在高处散成一阵风；掉落在你跟前。</summary>
        private IEnumerator Ascend()
        {
            State = "death";
            var show = new StormLordSplash(this);
            Vector3 from = Body.Joint, c = PlayerAt + Up * 4.5f;
            Vector3 d = StormBossActor.Flat(from - c);
            float a = d.sqrMagnitude > 0.1f ? Quaternion.LookRotation(d).eulerAngles.y : 0f, spin = Vector3.Dot(StormFx.Side(d.normalized), Heading) >= 0f ? 58f : -58f;
            var via = new Vector3[15];
            for (int i = 0; i < via.Length; i++)
            {
                float k = i / (float)(via.Length - 1), high = Mathf.Lerp(Mathf.Max(3f, from.y - c.y), 19f, k * k);
                via[i] = c - Up * (high * 0.3f) + StormFx.Dir(a + spin * (i + 1)) * Mathf.Lerp(8f, 3.6f, k) + Vector3.up * high;
            }
            StormLordPath path = Route(via);
            Roar(1.15f);
            Sound.Play(StormCue.Rise, from);
            const float gone = 5f;
            bool scattered = false;
            show.Rise(Floor(PlayerAt + Up * 2.4f), gone);
            for (float t = 0f; t < StormLordRules.DeathSeconds; t += Dt)
            {
                float k = Mathf.Clamp01(t / gone);
                Fly(path, path.Total * (0.35f * k + 0.65f * k * k));
                Arena.Pull(t < gone ? 1f : 0f);
                Arena.Dim(Gloom * (1f - Mathf.Clamp01(t / 3f)), PlayerAt, 0f);
                if (t > gone - 0.7f) Body.Ghost = true;
                if (!scattered && t >= gone)
                {
                    scattered = true;
                    Body.Veil = true;
                    Sound.Play(StormCue.Scatter, Body.HeadAt);
                    StormLordSound.Won();
                }
                Arena.Scatter(t - gone);
                if (t >= gone + 0.3f) Pay();
                yield return null;
            }
        }

        /// <summary>掉落只发一次。收场演到一半出了岔子，收掉之前也要补上。</summary>
        private void Pay()
        {
            if (paid) return;
            paid = true;
            try { if (reward != null) reward(this, Floor(PlayerAt + Up * 2.2f)); }
            catch (Exception e) { Debug.LogError("[StormLord] 掉落没发出来: " + e); }
        }

        /// <summary>等不到人：扭头飞走，这一趟不再出来。</summary>
        private IEnumerator Away()
        {
            State = "leave";
            StormLordPath path = Route(Focus + Up * 16f + Vector3.up * 12f, Focus + Up * 48f + Side * 10f + Vector3.up * 34f, Focus + Up * 90f + Side * 24f + Vector3.up * 60f);
            const float seconds = 4.5f;
            for (float t = 0f; t < seconds; t += Dt)
            {
                float k = t / seconds;
                Fly(path, path.Total * (0.4f * k + 0.6f * k * k));
                Arena.Scatter(t - (seconds - 1.2f));
                yield return null;
            }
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
            StopEchoes();
            if (current != null) current.Stop();
            if (spot != null) spot.End(0.1f);
            if (Sound != null) Sound.Close();
            if (Arena != null) Arena.Close();
            if (Body != null) Body.Dispose();
            if (!dying && Boss != null) Destroy(Boss.gameObject);
            if (ownedPreset != null) Destroy(ownedPreset);
        }

#if BOSSRUSH_DEV
        /// <summary>实机逐招验收：点名放一招。</summary>
        internal void DevCast(params int[] set)
        {
            if (dying || leaving) return;
            Drop();
            falling = false;
            downUntil = 0f;
            routine = Cast(set);
        }

        internal string DevDescribe()
        {
            return "state=" + State + " hp=" + (Boss != null && Boss.Health != null ? Boss.Health.CurrentHealth.ToString("0") : "-") + " phase=" + Phase + " hidden=" + Hidden
                + " uses=" + string.Join("/", Array.ConvertAll(Uses, u => u.ToString())) + " breaks=" + Breaks + " tangles=" + Tangles + " stares=" + Stares + " hits=" + Hits
                + " dealt=" + string.Join("/", Array.ConvertAll(dealt, d => d.ToString("0"))) + " wrecks=" + Arena.Debris.Count + " joint=" + Body.Joint.ToString("F1") + " speed=" + speed.ToString("F1");
        }
#endif
    }
}
