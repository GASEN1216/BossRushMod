using System;
using Duckov.Utilities;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// 沙老大两招的真家伙（判定、伤害、时长全在 <see cref="TidegateSandBoss"/>，这里只画）：
    /// - 滩上「绞钩扫滩」：船钩拴在铁链上，在头顶抡两圈多，越抡越快、越抡越低，最后贴着沙子犁完整整一圈，正好落在判定那一刻；
    /// - 船边「松闸放锤」：一颗老铁砣从天上吊下来，晃着停在人头顶，闸一松砸进地里，埋上半秒再慢慢吊走。
    /// 船钩和铁链借沉锚身上的那几件，铁砣是收集品「老铁砣」的模型放大；进图时读好（<see cref="Preload"/>），打起来不读盘。
    /// 全图只有他一个，建一次反复用；没出招时整件停用，连粒子都不走（根 AGENTS.md §4.12）。逐帧只改位置和颜色，不分配。
    /// </summary>
    internal sealed class TidegateSandRig : MonoBehaviour
    {
        private enum Phase { Idle, Windup, After }

        /// <summary>链节网格一节多长、船钩从根到尖多长（原尺寸，米）。</summary>
        private const float LinkMesh = 1.943f, HookMesh = 2.655f;
        private const float HookSize = .42f, HookThick = .27f, HookStep = .5f;
        private const float WeightSize = 2.5f, WeightRing = 1.30f, WeightThick = .5f, WeightStep = 1.3f;
        private const int HookLinks = 6, WeightLinks = 11, TrailPoints = 24, FurrowPoints = 49;
        /// <summary>抡到几成开始贴着地犁；钩根最远多远：钩尖再往外 1.12 米，不出 3.6 米的预警圈。</summary>
        internal const float Plough = .87f, HookReach = 2.35f, HookLong = HookMesh * HookSize;
        /// <summary>开始犁地时已经转了几度、收尾一共几度（中间整整一圈多一点）；沟离中心多远。</summary>
        private const float PloughTurn = 818f, EndTurn = 1182f, RakeRadius = HookReach + HookLong * .72f;
        /// <summary>铁砣从多高吊下来（画面外）、停在多高、砸下来几秒。</summary>
        internal const float Sky = 15f, Hang = 5.6f, Fall = .42f;
        /// <summary>拖尾每隔多少秒取一个点：转得最快时相邻两点差十几度，看不出折角。</summary>
        private const float TrailStep = .007f;
        private const float HandHeight = 1.72f, PullAt = .42f, PullSeconds = .4f, RestSeconds = .75f, LiftSeconds = 1.4f, FurrowSeconds = 2.8f;
        private const string WeightFile = CollectibleShowcaseModels.ModelFolder + "wh_antique_weight" + BestiaryBodyAssets.PartExtension;
        /// <summary>铁链、绞盘、铁钩犁沙：整条的真实录音（tools/gen_map_sfx.py）。挥动和砸地用官方音效。</summary>
        private const string RattleSound = "Tidegate/sand_chain_rattle.wav", RakeSound = "Tidegate/sand_hook_rake.wav", PullSound = "Tidegate/sand_chain_pull.wav",
            LowerSound = "Tidegate/sand_winch_lower.wav", ReleaseSound = "Tidegate/sand_winch_release.wav";
        private const string SwingCue = "SFX/Combat/Melee/attack_metal_heavy", BreakCue = "SFX/Combat/Hit/hit_solid_break", IronCue = "SFX/Combat/Hit/hit_mech_crit";
        private static readonly Color Plank = new Color(.50f, .37f, .24f, 1f), DeckDust = new Color(.40f, .35f, .29f, 1f), Furrow = new Color(.17f, .12f, .08f, 1f);
        private static readonly StormInk Sand = new StormInk(new Color(.62f, .50f, .34f), BossSignatureFx.GoldWhite, new Color(.44f, .36f, .26f), BestiaryFxTex.MudSplash, BestiaryFxStyle.Mud);

        private readonly Transform[] links = new Transform[HookLinks];
        /// <summary>犁沟那一圈每 10 度一处的地面高度，起手时量一次。</summary>
        private readonly float[] floor = new float[36];
        private CharacterMainControl boss;
        private TidegateTide tide;
        private Transform body, hookRoot, hook, weightRoot;
        private Quaternion rest;
        private StormArmsParts parts;
        private bool weightLeased;
        private LineRenderer trailInk, trailGild, furrow;
        private SpriteRenderer shade, dent;
        private ParticleSystem sandDust, clods, deckDust, chips;
        private Phase phase;
        private Vector3 mark, hand, hookAt, sway;
        private float startedAt, windup, turn, way, sky, hang, fromReach, fromHeight, lean, nextPuff, dentRadius, height, heldTurn, raked, swung;
        private Renderer[] irons;
        private bool flats, struck, wet, planks, cued, pulled, veiled;

        /// <summary>
        /// 进图读条时调（调用方已占着 <see cref="BestiaryBodyAssets.Hold"/> 的租约）：在地底下建一整套、两招各走一遍就销毁，
        /// 模型、材质和代码编译都落在读条里，他头一回出招那一帧不再现做。建不成（<see cref="Create"/> 自己记警告）只是看不见钩和锤，两招照打。
        /// </summary>
        internal static void Preload()
        {
            TidegateSandRig rig = null;
            try
            {
                rig = Create(null, null, null);
                if (rig == null) return;
                rig.Rehearse(true);
                rig.Rehearse(false);
            }
            catch (Exception e) { ModBehaviour.DevLog(TidegateRaidScene.LogTag + " 沙老大的钩和锤没预热成：" + e.Message); }
            finally { if (rig != null) Destroy(rig.gameObject); }
        }

        /// <summary>空走一招：起手、快落下、落下、收回各一帧。声音在地底五百米，听不见；震屏自己按距离免掉。</summary>
        private void Rehearse(bool onFlats)
        {
            Begin(onFlats, Vector3.down * 500f, 2f);
            Step(1.9f, .02f);
            Strike();
            Step(.1f, .02f);
            Hide();
        }

        internal static TidegateSandRig Create(Transform root, CharacterMainControl boss, TidegateTide tide)
        {
            var go = new GameObject("TidegateSandRig");
            if (root != null) go.transform.SetParent(root, false);
            var rig = go.AddComponent<TidegateSandRig>();
            rig.boss = boss;
            rig.tide = tide;
            rig.body = boss != null && boss.characterModel != null ? boss.characterModel.transform : null;
            if (rig.body != null) rig.rest = rig.body.localRotation;
            try { rig.Build(); return rig; }
            catch (Exception e)
            {
                Debug.LogWarning(TidegateRaidScene.LogTag + " 沙老大的钩和锤画不出来（两招照打）：" + e.Message);
                Destroy(go);
                return null;
            }
        }

        private static StormArmsParts Borrow() { return new StormArmsParts(StormEnvoyKind.Anchor, "hull", "chain", "hook"); }

        private void Build()
        {
            parts = Borrow();
            GameObject template = BestiaryBodyAssets.AcquireFile(WeightFile);
            weightLeased = true;
            hookRoot = Group("Hook");
            for (int i = 0; i < HookLinks; i++) links[i] = parts.Put(hookRoot, 0, "Link" + i);
            hook = parts.Put(hookRoot, 1, "Iron");
            hook.localScale = Vector3.one * HookSize;
            irons = hookRoot.GetComponentsInChildren<Renderer>(true);

            weightRoot = Group("Weight");
            GameObject iron = Instantiate(template, weightRoot, false);
            MeshFilter mesh = iron.GetComponentInChildren<MeshFilter>(true);
            if (mesh == null || mesh.sharedMesh == null) throw new InvalidOperationException("铁砣没有网格");
            Bounds size = mesh.sharedMesh.bounds;
            iron.transform.localScale = Vector3.one * WeightSize;
            iron.transform.localPosition = new Vector3(-size.center.x, -size.min.y, -size.center.z) * WeightSize;
            foreach (MeshRenderer part in iron.GetComponentsInChildren<MeshRenderer>(true)) StormFx.Shadow(part);
            // 吊链一直通到画面外：跟铁砣是一整件，动的时候只挪一个物体。
            for (int i = 0; i < WeightLinks; i++)
            {
                Transform link = parts.Put(weightRoot, 0, "Link" + i);
                link.localPosition = Vector3.up * (WeightRing + WeightStep * (i + 1));
                link.localRotation = Quaternion.Euler(0f, i % 2 == 0 ? 0f : 90f, 0f);
                link.localScale = new Vector3(WeightThick, WeightStep / LinkMesh, WeightThick);
            }

            trailInk = StormFx.Brush(transform, "TrailInk", BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, .5f, 5);
            trailGild = StormFx.Brush(transform, "TrailGild", BossRushFxBlend.Additive, BossRushFxKit.GainBright, .15f, 6);
            furrow = StormFx.Brush(transform, "Furrow", BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, .46f, 1);
            foreach (LineRenderer line in new[] { trailInk, trailGild }) if (line != null) line.positionCount = TrailPoints;
            if (furrow != null) furrow.positionCount = FurrowPoints;
            shade = BossSignatureFx.Wash(transform, 1f);
            dent = BossSignatureFx.Flat(transform, "Dent", BestiaryFxTex.InkSplatter, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 1f, .01f, out dentRadius);
            sandDust = StormFx.Dust(transform, Sand, 80);
            clods = StormFx.Splash(transform, Sand, 120);
            deckDust = StormFx.Puffs(transform, "DeckDust", DeckDust, .55f, 1.8f, 40, 0);
            chips = Chips(transform);
            Hide();
        }

        private Transform Group(string title)
        {
            Transform t = new GameObject(title).transform;
            t.SetParent(transform, false);
            return t;
        }

        /// <summary>崩起来的木片：打着转、落得快。</summary>
        private static ParticleSystem Chips(Transform root)
        {
            Material shard = BossRushFxKit.GetShapeMaterial(BossRushParticleShape.Shard, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft);
            ParticleSystem ps = shard != null ? BossRushFxKit.CreateEmitter("Chips", root, Vector3.zero, shard, 70, true) : null;
            if (ps == null) return null;
            BossSignatureFx.Tint(ps, Plank, Plank, BossSignatureFx.A(Plank, 0f), 0f);
            BossSignatureFx.Turn(ps, 460f);
            ParticleSystem.MainModule main = ps.main;
            main.gravityModifier = 1.9f;
            ps.Play(true);
            return StormFx.Vary(ps, .5f);
        }

        // ---------------- 起手、兑现、收回（TidegateSandBoss 调） ----------------

        internal void Begin(bool onFlats, Vector3 at, float windupSeconds)
        {
            Hide();
            flats = onFlats;
            mark = at;
            windup = Mathf.Max(.5f, windupSeconds);
            startedAt = Time.time;
            phase = Phase.Windup;
            struck = cued = pulled = false;
            lean = nextPuff = raked = swung = 0f;
            turn = UnityEngine.Random.Range(0f, 360f);
            way = UnityEngine.Random.value < .5f ? -1f : 1f;
            wet = tide != null && tide.WaterLevelAt(at) > at.y + .06f;
            gameObject.SetActive(true);
            Wake(sandDust);
            Wake(clods);
            Wake(deckDust);
            Wake(chips);
            if (flats)
            {
                Survey();
                hookRoot.gameObject.SetActive(true);
                Show(trailInk, true);
                Show(trailGild, true);
                EnemyStrikeMark.Sound(RattleSound, at, 3f);
            }
            else
            {
                Measure();
                weightRoot.gameObject.SetActive(true);
                if (shade != null) shade.enabled = true;
                EnemyStrikeMark.Sound(LowerSound, at, 3f);
            }
            Step(0f, 0f);
        }

        /// <summary>兑现那一刻：伤害由调用方结算。</summary>
        internal void Strike()
        {
            if (phase != Phase.Windup) return;
            struck = true;
            if (flats)
            {
                StormFx.Ring(sandDust, mark, 3f, 16, 2.6f, 1.1f, 1.2f, 1f);
                StormFx.Ring(clods, mark, 3f, 26, 1.5f, 4.4f, .22f, .8f);
                if (wet) BestiaryAbilityFx.Splash(hookAt, BestiaryFxStyle.Water);
                DragonKingFxShared.Shake(mark, .5f);
                EnemyStrikeMark.Cue(BreakCue, mark, .6f);
            }
            else
            {
                height = 0f;
                Vector3 any = StormFx.AnyDir(), low = mark + Vector3.up * .15f;
                StormFx.Ring(planks ? deckDust : sandDust, mark, .7f, 16, 3.8f, .9f, 1.15f, .9f);
                if (planks) StormFx.Throw(chips, low, any, 180f, 34, 1.4f, 4.8f, 2.6f, 6.4f, .12f, .34f, .5f, 1f);
                else StormFx.Throw(clods, low, any, 180f, 34, 1.4f, 4.8f, 2.6f, 6.4f, .12f, .30f, .5f, .95f);
                if (wet) BestiaryAbilityFx.Splash(mark, BestiaryFxStyle.Water);
                if (dent != null)
                {
                    dent.enabled = true;
                    dent.transform.position = mark + Vector3.up * (ArenaTrialsFx.GroundLift + .01f);
                    ArenaTrialsFx.SetRadius(dent, 1.7f, dentRadius);
                    ArenaTrialsFx.Spin(dent, UnityEngine.Random.Range(0f, 360f));
                }
                DragonKingFxShared.Shake(mark, 1f);
                EnemyStrikeMark.Cue(IronCue, mark);
                EnemyStrikeMark.Cue(BreakCue, mark, .7f);
            }
            Settle();
        }

        /// <summary>没打出来（涨潮、离阵、倒下）：钩子落地拖回去，铁砣吊回天上。</summary>
        internal void Withdraw() { if (phase == Phase.Windup) Settle(); }

        private void Settle()
        {
            phase = Phase.After;
            startedAt = Time.time;
            fromHeight = height;
            nextPuff = 0f;
        }

        private void Hide()
        {
            phase = Phase.Idle;
            Veil(false);
            if (hookRoot != null) hookRoot.gameObject.SetActive(false);
            if (weightRoot != null) weightRoot.gameObject.SetActive(false);
            Show(trailInk, false);
            Show(trailGild, false);
            Show(furrow, false);
            if (shade != null) shade.enabled = false;
            if (dent != null) dent.enabled = false;
            if (body != null) body.localRotation = rest;
            gameObject.SetActive(false);
        }

        private static void Show(LineRenderer line, bool on) { if (line != null) line.enabled = on; }

        /// <summary>官方把看不见的敌人整个藏起来：他手里的铁链、钩子和钩子身后那一笔跟着收，不悬在半空。地上的圈、犁出来的沟、从天上吊下来的铁砣照画。</summary>
        private void Veil(bool on)
        {
            if (veiled == on) return;
            veiled = on;
            foreach (Renderer iron in irons) if (iron != null) iron.enabled = !on;
            Show(trailInk, !on);
            Show(trailGild, !on);
        }

        private static void Wake(ParticleSystem ps) { if (ps != null) ps.Play(true); }

        // ---------------- 逐帧 ----------------

        private void Update()
        {
            try { Step(Time.time - startedAt, Time.deltaTime); }
            catch (Exception e)
            {
                Debug.LogWarning(TidegateRaidScene.LogTag + " 沙老大招式演出中断：" + e.Message);
                Hide();
            }
        }

        private void Step(float t, float dt)
        {
            if (flats) Veil(Alive && boss.Hidden);
            if (phase == Phase.Windup)
            {
                if (flats) Whirl(Mathf.Clamp01(t / windup), t, dt);
                else Lower(Mathf.Min(t, windup), dt);
                return;
            }
            if (flats) Reel(t, dt);
            else Hoist(t, dt);
        }

        private bool Alive { get { return boss != null && boss.Health != null && !boss.Health.IsDead; } }

        /// <summary>举过头顶的那只手；人倒下以后链子落地。</summary>
        private Vector3 Hand(float dt)
        {
            if (Alive) hand = boss.transform.position + Vector3.up * HandHeight;
            else hand.y = Mathf.MoveTowards(hand.y, mark.y + .1f, dt * 4f);
            return hand;
        }

        /// <summary>抡钩：进度 k（0→1）时钩根离中心多远、多高、一共转了几度。前半在头顶转，过了 <see cref="Plough"/> 贴着地转完一整圈。</summary>
        internal static void Swing(float k, out float reach, out float up, out float turned)
        {
            if (k <= Plough)
            {
                float u = k / Plough;
                turned = 418f * u + 400f * u * u;
                reach = u < .17f ? Mathf.Lerp(.45f, 1f, BossSignatureFx.Smooth(u / .17f)) : Mathf.Lerp(1f, HookReach, BossSignatureFx.Smooth((u - .17f) / .83f));
                up = u < .17f ? Mathf.Lerp(.9f, 2.2f, BossSignatureFx.Smooth(u / .17f)) : Mathf.Lerp(2.4f, .34f, BossSignatureFx.Smooth((u - .7f) / .3f)) - .2f * (1f - BossSignatureFx.Smooth((u - .17f) / .3f));
                return;
            }
            float v = Mathf.Clamp01((k - Plough) / (1f - Plough));
            turned = PloughTurn + 182f * v + 182f * v * v;
            reach = HookReach;
            up = Mathf.Lerp(.34f, .2f, v);
        }

        private void Whirl(float k, float t, float dt)
        {
            float reach, up, turned;
            Swing(k, out reach, out up, out turned);
            float angle = turn + way * turned;
            Vector3 dir = StormFx.Dir(angle), from = Hand(dt);
            hookAt = mark + dir * reach;
            // 越抡越低，低到底就贴着沙面的起伏走。
            hookAt.y = up + Mathf.Lerp(mark.y, FloorAt(angle), BossSignatureFx.Smooth((k / Plough - .7f) / .3f));
            Chain(from, hookAt, .03f);
            // 往反方向坠着身子：钩子越快，身子压得越低。
            Tilt(-dir, Mathf.Lerp(3f, 12f, k) * BossSignatureFx.Smooth(k * 5f));
            Trail(k, Mathf.Lerp(.10f, .62f, k * k));
            // 每甩过半圈一声风，从钩子那头响过来，越抡越急越响；贴地以后换成犁沙。
            for (; k <= Plough && swung < turned; swung += 180f) EnemyStrikeMark.Cue(SwingCue, hookAt, Mathf.Lerp(.35f, 1f, k));
            if (!cued && k > Plough) { cued = true; EnemyStrikeMark.Sound(RakeSound, mark, 1.5f); }
            fromReach = reach;
            height = hookAt.y - mark.y;
            heldTurn = turned;
            if (k > Plough) Rake(turned - PloughTurn);
        }

        /// <summary>贴地犁过 <paramref name="cut"/> 度：沟一路画过去，每 12 度翻起一把沙，和帧率无关。</summary>
        private void Rake(float cut)
        {
            if (furrow != null)
            {
                furrow.enabled = true;
                for (int i = 0; i < FurrowPoints; i++) furrow.SetPosition(i, OnRing(turn + way * (PloughTurn + cut * i / (FurrowPoints - 1f)), ArenaTrialsFx.GroundLift));
                ArenaTrialsFx.Tint(furrow, Furrow, .72f);
            }
            for (; raked < cut; raked += 12f)
            {
                float angle = turn + way * (PloughTurn + raked);
                Vector3 spoke = StormFx.Dir(angle), side = Vector3.Cross(Vector3.up, spoke) * way, p = OnRing(angle, .1f);
                StormFx.Lay(sandDust, p + Vector3.up * .15f, spoke * StormFx.Rnd(1f, 3f) + side * 2.4f + Vector3.up * StormFx.Rnd(.5f, 1.5f), StormFx.Rnd(.6f, 1.05f), StormFx.Rnd(.5f, .9f));
                for (int i = 0; i < 2; i++)
                    StormFx.Lay(clods, p, spoke * StormFx.Rnd(.8f, 2.6f) + side * StormFx.Rnd(1.5f, 4f) + Vector3.up * StormFx.Rnd(2.2f, 4.2f), StormFx.Rnd(.1f, .24f), StormFx.Rnd(.45f, .75f));
            }
        }

        private void Survey()
        {
            for (int i = 0; i < floor.Length; i++)
            {
                RaycastHit hit;
                Vector3 p = mark + StormFx.Dir(i * 10f) * RakeRadius;
                floor[i] = Physics.Raycast(p + Vector3.up * 1.2f, Vector3.down, out hit, 2.4f, GameplayDataSettings.Layers.groundLayerMask, QueryTriggerInteraction.Ignore) ? hit.point.y : mark.y;
            }
        }

        private float FloorAt(float degrees)
        {
            float a = Mathf.Repeat(degrees, 360f) / 10f;
            int i = Mathf.Min(floor.Length - 1, (int)a);
            return Mathf.Lerp(floor[i], floor[(i + 1) % floor.Length], a - i);
        }

        private Vector3 OnRing(float degrees, float lift)
        {
            Vector3 p = mark + StormFx.Dir(degrees) * RakeRadius;
            p.y = FloorAt(degrees) + lift;
            return p;
        }

        /// <summary>落定之后：钩子嵌在沙里，链子一松一紧，拖回手里；沟慢慢平掉。</summary>
        private void Reel(float t, float dt)
        {
            Vector3 dir = StormFx.Dir(turn + way * (struck ? EndTurn : heldTurn)), from = Hand(dt);
            float pull = Alive ? BossSignatureFx.EaseIn((t - PullAt) / PullSeconds) : 0f;
            float slack = BossSignatureFx.Smooth(t / .12f) * (1f - BossSignatureFx.Smooth((t - PullAt + .08f) / .1f));
            bool gone = Alive ? t >= PullAt + PullSeconds : t >= 1.9f;
            if (hookRoot.gameObject.activeSelf)
            {
                if (gone) hookRoot.gameObject.SetActive(false);
                else
                {
                    // 被打断时钩子是从半空掉下来的。人倒了没人拖：躺一会儿沉进沙里。
                    float low = FloorAt(turn + way * (struck ? EndTurn : heldTurn)) - mark.y + .14f;
                    float up = Mathf.Lerp(fromHeight, low, BossSignatureFx.EaseIn(t / .24f)) + pull * .8f - (Alive ? 0f : Mathf.Max(0f, t - 1.2f) * .6f);
                    hookAt = mark + Vector3.up * up + dir * Mathf.Lerp(fromReach, .2f, pull);
                    Chain(from, hookAt, .30f * slack);
                    if (pull > 0f && !pulled) { pulled = true; EnemyStrikeMark.Sound(PullSound, mark, 1.2f); }
                    if (pull > 0f && t >= nextPuff)
                    {
                        nextPuff = t + .05f;
                        StormFx.Lay(sandDust, hookAt + dir * HookLong * .7f + Vector3.up * .2f, -dir * 1.5f + Vector3.up * .8f, StormFx.Rnd(.5f, .85f), .55f);
                    }
                }
            }
            Trail(1f, .62f * (1f - Mathf.Clamp01(t / .16f)) * (struck ? 1f : 0f));
            Tilt(-dir, 12f * (1f - BossSignatureFx.Smooth(t / .45f)));
            if (furrow != null && furrow.enabled) ArenaTrialsFx.Tint(furrow, Furrow, .72f * (1f - BossSignatureFx.Smooth((t - .7f) / (FurrowSeconds - .7f))));
            if (gone && (t >= FurrowSeconds || !struck)) Hide();
        }

        // ---------------- 吊锤 ----------------

        /// <summary>头顶有顶棚就从棚下放，不穿顶；离他近又一般高的算砸在船板上。</summary>
        private void Measure()
        {
            RaycastHit hit;
            sky = Sky;
            if (Physics.Raycast(mark + Vector3.up * .5f, Vector3.up, out hit, Sky + 2f, GameplayDataSettings.Layers.wallLayerMask | GameplayDataSettings.Layers.groundLayerMask, QueryTriggerInteraction.Ignore))
                sky = Mathf.Max(2.4f, hit.distance - 1.4f);
            hang = Mathf.Min(Hang, sky * .75f);
            Vector3 to = boss != null ? boss.transform.position - mark : Vector3.zero;
            planks = Mathf.Abs(to.y) < .8f && to.x * to.x + to.z * to.z < 7f * 7f;
        }

        /// <summary>吊锤：第 t 秒离地多高。先慢慢放到头顶，临松闸前打一下滑，最后 <see cref="Fall"/> 秒砸到底，落地正好是 <paramref name="seconds"/>。</summary>
        internal static float DropHeight(float t, float seconds, float top, float stay)
        {
            float loose = seconds - Fall;
            if (t >= loose)
            {
                float u = Mathf.Clamp01((t - loose) / Fall);
                return (stay - .18f) * (1f - u * u);
            }
            float down = 1f - Mathf.Clamp01(t / (loose * .7f));
            return Mathf.Lerp(stay, top, down * down) - .18f * BossSignatureFx.Smooth((t - loose + .24f) / .07f);
        }

        private void Lower(float t, float dt)
        {
            float loose = windup - Fall;
            height = DropHeight(t, windup, sky, hang);
            // 吊着的时候晃，越放越稳；砸下来那一段收回正中。
            float calm = t < loose ? 1f : 1f - Mathf.Clamp01((t - loose) / Fall), swing = .55f * Mathf.Exp(-t * .9f) * calm;
            sway = new Vector3(Mathf.Sin(t * 3.1f + turn) * swing, 0f, Mathf.Cos(t * 2.6f + turn) * swing * .6f);
            PlaceWeight(sway.x * 6f, 0f);
            Shade(height);
            if (t > .5f && t < loose && t >= nextPuff)
            {
                nextPuff = t + .13f;
                StormFx.Lay(chips, weightRoot.position + StormFx.AnyDir() * .5f + Vector3.up * .3f, Vector3.down * .6f, StormFx.Rnd(.05f, .1f), .8f);
            }
            if (!cued && t >= loose) { cued = true; EnemyStrikeMark.Sound(ReleaseSound, boss != null ? boss.transform.position : mark, 1.2f); }
            // 扳着闸往后坐，松手那一下往前一送。
            lean = t < loose ? -9f * BossSignatureFx.Smooth(t / .6f) : Mathf.Lerp(-9f, 13f, Mathf.Clamp01((t - loose) / .1f));
            Nod(lean);
        }

        private void Hoist(float t, float dt)
        {
            bool up = !struck || t >= RestSeconds;
            float u = Mathf.Clamp01((struck ? t - RestSeconds : t) / LiftSeconds);
            if (weightRoot.gameObject.activeSelf)
            {
                if (u >= 1f) weightRoot.gameObject.SetActive(false);
                else
                {
                    height = up ? Mathf.Lerp(struck ? -.07f : fromHeight, sky, u * u) : -.07f;
                    // 砸下去歪在坑里，晃两下停住；起吊时才摆正。
                    float shiver = struck ? 5f * (1f - BossSignatureFx.Smooth(u * 4f)) + 2.4f * Mathf.Exp(-t * 9f) * Mathf.Sin(t * 46f) : 0f;
                    PlaceWeight(shiver, 0f);
                }
            }
            Shade(height);
            Nod(lean * (1f - BossSignatureFx.Smooth(t / .45f)));
            if (dent != null && dent.enabled) ArenaTrialsFx.Tint(dent, BossSignatureFx.Ink, .58f * (1f - BossSignatureFx.Smooth((t - 1f) / 2f)));
            if (u >= 1f && (!struck || t >= 3f)) Hide();
        }

        private void PlaceWeight(float roll, float pitch)
        {
            weightRoot.SetPositionAndRotation(mark + sway + Vector3.up * height, Quaternion.Euler(pitch, turn, roll));
        }

        /// <summary>地上的影子：越低越小越实，一眼看得出砸在哪。</summary>
        private void Shade(float up)
        {
            if (shade == null) return;
            float near = 1f - Mathf.Clamp01(up / Sky);
            shade.transform.position = mark + Vector3.up * (ArenaTrialsFx.GroundLift + .015f);
            ArenaTrialsFx.SetRadius(shade, Mathf.Lerp(1.7f, .85f, near * near), ArenaTrialsFx.SoftRadius);
            ArenaTrialsFx.Tint(shade, BossSignatureFx.Ink, Mathf.Lerp(.05f, .62f, near * near) * (weightRoot.gameObject.activeSelf ? 1f : 0f));
        }

        // ---------------- 摆件 ----------------

        /// <summary>从钩子往手里一节一节摆，近手那一节按剩下的长度缩短。</summary>
        private void Chain(Vector3 from, Vector3 to, float sag)
        {
            Vector3 line = to - from;
            float length = line.magnitude;
            if (length < .05f) return;
            Vector3 dir = line / length, side = Vector3.Cross(Vector3.up, dir).normalized, next = to;
            if (side.sqrMagnitude < .5f) side = Vector3.right;
            int shown = Mathf.Min(HookLinks, Mathf.CeilToInt(length / HookStep));
            for (int i = 0; i < HookLinks; i++)
            {
                bool on = i < shown;
                if (links[i].gameObject.activeSelf != on) links[i].gameObject.SetActive(on);
                if (!on) continue;
                float at = i == shown - 1 ? 0f : length - HookStep * (i + 1);
                Vector3 p = from + dir * at + Vector3.down * (sag * Mathf.Sin(at / length * Mathf.PI)), leg = next - p;
                float run = leg.magnitude;
                if (run > .001f)
                {
                    links[i].SetPositionAndRotation(p, Quaternion.LookRotation(Vector3.Cross(side, leg), -leg));
                    links[i].localScale = new Vector3(HookThick, run / LinkMesh, HookThick);
                }
                next = p;
            }
            // 钩身顺着链子往外甩平；贴地那一圈钩尖朝下咬进沙里。
            Vector3 outward = new Vector3(dir.x, dir.y * .35f, dir.z);
            hook.SetPositionAndRotation(to, Quaternion.LookRotation(Vector3.Cross(side, outward), -outward));
        }

        /// <summary>钩子身后那一笔：沿着它刚走过的路往回取点。</summary>
        private void Trail(float k, float level)
        {
            if (trailInk == null && trailGild == null) return;
            for (int i = 0; i < TrailPoints; i++)
            {
                float reach, up, turned;
                Swing(Mathf.Max(0f, k - i * TrailStep / windup), out reach, out up, out turned);
                Vector3 p = mark + Vector3.up * (up + .04f) + StormFx.Dir(turn + way * turned) * (reach + HookLong * .66f);
                if (trailInk != null) trailInk.SetPosition(i, p);
                if (trailGild != null) trailGild.SetPosition(i, p + Vector3.up * .02f);
            }
            if (trailInk != null) ArenaTrialsFx.Tint(trailInk, BossSignatureFx.Ink, level * .7f);
            if (trailGild != null) ArenaTrialsFx.Tint(trailGild, BossSignatureFx.Gold, level);
        }

        private void Tilt(Vector3 toward, float degrees)
        {
            if (body == null) return;
            Vector3 axis = Vector3.Cross(Vector3.up, toward);
            if (body.parent != null) axis = body.parent.InverseTransformDirection(axis);
            body.localRotation = Quaternion.AngleAxis(degrees, axis) * rest;
        }

        private void Nod(float degrees) { if (body != null) body.localRotation = rest * Quaternion.Euler(degrees, 0f, 0f); }

        private void OnDestroy()
        {
            if (body != null) body.localRotation = rest;
            if (parts != null) parts.Dispose();
            parts = null;
            if (weightLeased) BestiaryBodyAssets.Release();
            weightLeased = false;
        }
    }
}
