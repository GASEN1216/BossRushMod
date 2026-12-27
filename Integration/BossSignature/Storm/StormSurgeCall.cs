// ============================================================================
// StormSurgeCall.cs - 这一趟该不该把岚使请出来；望月川里那道风柱
// ============================================================================
// 由岚潮野外层（StormSurgeField）每秒问一次。岚使：清干净一处岚眼以后出来，一趟一次，地图上插一枚图钉，带一句听来的动静。
// 岚君：三只岚使都打倒过、它还没被打赢过，望月川的水面上立着一道风柱，走近了它才睁眼。没打赢，下一趟风柱还在。
// 打赢它之前，不管在哪张图，隔几分钟有它的影子从脚边掠过去（StormLordShadow）。
// ============================================================================

using System;
using Cysharp.Threading.Tasks;
using Duckov.UI;
using Duckov.Utilities;
using UnityEngine;

namespace BossRush
{
    internal sealed class StormSurgeCall : IDisposable
    {
        /// <summary>站在它的场子里就先不放它出来：不当着你的面凭空冒出来。</summary>
        private const float Away = 26f;

        private readonly BestiaryRaid raid;
        private readonly StormEnvoyDen den;
        private readonly bool lordHere;
        private StormEnvoy envoy;
        private StormLordGate gate;
        private StormLordShadow shadow;
        private bool came, landed, disposed, noShadow;
        private int pin;
        private string told = "none";

        internal StormSurgeCall(BestiaryRaid raid)
        {
            this.raid = raid;
            den = StormEnvoyHost.DenIn(raid.Biome.Id);
            lordHere = string.Equals(raid.Biome.Id, StormEnvoyHost.LordBiome, StringComparison.Ordinal);
        }

        /// <summary>每秒一次，只在岚潮后。eyeCleared 是这一趟清干净过一处岚眼没有。</summary>
        internal void Tick(CharacterMainControl player, bool eyeCleared)
        {
            if (disposed) return;
            if (pin != 0 && landed && envoy == null && gate == null) { raid.Pins.Remove(pin); pin = 0; }
            // 联机房间里不请岚使、不立风柱：它们的身体、招式演出和判定都只在这台机器上（BossSignatureStrike.Available）。
            bool solo = BossSignatureStrike.Available;
            if (!solo && landed) Dismiss();
            if (den != null)
            {
                if (StormEnvoyRules.Due(true, den.Kind, eyeCleared, came))
                {
                    if (!solo) Hush();
                    else if (StormBossActor.Flat(player.transform.position - den.At).magnitude > Away) Call(player);
                }
            }
            else if (solo && lordHere && !came && StormEnvoyRules.LordDue(true, StormEnvoyHost.Beaten())) Raise(player);
            Overhead(player);
        }

        private void Overhead(CharacterMainControl player)
        {
            if (noShadow) return;
            if (!StormEnvoyRules.ShadowDue(true, StormEnvoyHost.Beaten())) { noShadow = true; Clear(); return; }
            float now = Time.time;
            try
            {
                if (shadow == null) shadow = StormLordShadow.Open(now);
                shadow.Tick(player, StormLord.Active == null && !BestiaryRaid.Indoor(), now);
            }
            catch (Exception e) { noShadow = true; Clear(); Debug.LogError("[StormLord] 影子画不出来: " + e.Message); }
        }

        private void Clear()
        {
            if (shadow != null) UnityEngine.Object.Destroy(shadow.gameObject);
            shadow = null;
        }

        private void Call(CharacterMainControl player)
        {
            came = true;
            told = "called";
            Bring(player.gameObject.scene.buildIndex).Forget();
        }

        /// <summary>联机房间里它本该来的那一刻：不来，说一声，一趟只说一次，省得清完岚眼干等。</summary>
        private void Hush()
        {
            came = true;
            told = "coop";
            NotificationText.Push(L10n.T("岚使不进联机房间。想会它，退出房间后单人再来清一处岚眼。",
                "The storm envoy stays away from co-op rooms. Leave the room and clear a storm eye solo to meet it."));
        }

        /// <summary>
        /// 单人把它请出来以后才开的房间：它的招在联机里全落空，留着只是一只不还手的靶子，这一趟请它回去，不发掉落。
        /// 已经倒下、正在收场的不动（Dying，或者血已经见底只差收场那一帧），该给的照给。
        /// </summary>
        private void Dismiss()
        {
            bool gone = false;
            if (envoy != null && !envoy.Dying && (envoy.Boss == null || envoy.Boss.Health == null || !envoy.Boss.Health.IsDead))
            {
                UnityEngine.Object.Destroy(envoy.gameObject);
                envoy = null;
                gone = true;
            }
            if (gone) Hush();
            if (gate == null) return;
            UnityEngine.Object.Destroy(gate.gameObject);
            gate = null;
            told = "coop";
            NotificationText.Push(L10n.T("水面上那道风散了。岚君不进联机房间，退出房间后单人再来。",
                "The column of wind on the water scatters. The Storm Lord stays away from co-op rooms; leave the room and come back solo."));
        }

        private async UniTaskVoid Bring(int scene)
        {
            envoy = await StormEnvoyHost.SpawnAsync(den, Ground(den.At), den.Yaw, () => !disposed && BossSignatureStrike.Available);
            landed = true;
            if (envoy == null)
            {
                // 正在请的那一小会儿开了房间：它不来了，照样说一声。
                if (!disposed && !BossSignatureStrike.Available) Hush();
                else told = "failed";
                return;
            }
            if (disposed) { UnityEngine.Object.Destroy(envoy.gameObject); return; }
            told = "here";
            pin = raid.Pins.PinAt(envoy.Home, scene, BestiaryLocalization.PinStormEnvoy, BestiaryPinStyle.Storm);
            NotificationText.Push(L10n.T(den.ClueCN, den.ClueEN));
            CharacterMainControl player = CharacterMainControl.Main;
            if (player != null) BossSignatureFx.Sound(BossRushInkSkin.SfxTempleBell, Vector3.MoveTowards(player.transform.position, envoy.Home, 9f));
        }

        private void Raise(CharacterMainControl player)
        {
            came = true;
            try
            {
                gate = StormLordGate.Open(() => !disposed && BossSignatureStrike.Available);
                landed = true;
                told = "gate";
                pin = raid.Pins.PinAt(StormLordGate.Foot, player.gameObject.scene.buildIndex, BestiaryLocalization.PinStormLord, BestiaryPinStyle.Storm);
                NotificationText.Push(L10n.T("坝那边的水面上立起了一道风。", "A column of wind is standing on the water by the dam."));
            }
            catch (Exception e) { told = "failed"; Debug.LogError("[StormLord] 风柱立不起来: " + e.Message); }
        }

        internal static Vector3 Ground(Vector3 at)
        {
            RaycastHit hit;
            return Physics.Raycast(at + Vector3.up * 5f, Vector3.down, out hit, 12f, GameplayDataSettings.Layers.groundLayerMask, QueryTriggerInteraction.Ignore) ? hit.point : at;
        }

        internal string Summary() { return den == null && !lordHere ? "" : " stormCall=" + told; }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            if (envoy != null && !envoy.Dying) UnityEngine.Object.Destroy(envoy.gameObject);
            if (gate != null) UnityEngine.Object.Destroy(gate.gameObject);
            Clear();
        }
    }

    /// <summary>望月川水面上那道风柱：远看是一根拧着的风，走近了里面睁开一双眼，风散开，岚君出来。</summary>
    internal sealed class StormLordGate : MonoBehaviour
    {
        /// <summary>风柱的脚：坝顶公路外侧的水面上。</summary>
        internal static readonly Vector3 Foot = new Vector3(90f, 8f, 161.5f);
        private const float Near = 11f, Seen = 70f, High = 34f, OpenSeconds = 2.3f;

        private StormGyre gyre;
        private SpriteRenderer foam, swirl;
        private float foamRadius, swirlRadius;
        private SpriteRenderer[] eyes;
        private ParticleSystem mist, core, spray;
        private Light glow;
        private Func<bool> isCurrent;
        private float spin, opening = -1f, debt, sprayDebt, coreDebt, boom;
        private bool called;

        /// <summary>风柱这会儿立着没有（立着就不用摇铃）。</summary>
        internal static bool Standing { get { return standing; } }
        private static bool standing;

        private void OnEnable() { standing = true; }
        private void OnDisable() { standing = false; }

        internal static StormLordGate Open(Func<bool> isCurrent)
        {
            var go = new GameObject("BossRush_StormLordGate");
            try
            {
                go.transform.position = Foot;
                StormLordGate gate = go.AddComponent<StormLordGate>();
                gate.isCurrent = isCurrent;
                gate.Build();
                return gate;
            }
            catch
            {
                Destroy(go);
                throw;
            }
        }

        private void Build()
        {
            gyre = new StormGyre(transform, High);
            swirl = BossSignatureFx.Flat(transform, "Swirl", BestiaryFxTex.GroundFogRing, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 5f, 0.06f, out swirlRadius);
            foam = BossSignatureFx.Flat(transform, "Foam", BestiaryFxTex.BrushRing, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 3f, 0.09f, out foamRadius);
            mist = StormFx.Puffs(transform, "Mist", new Color(0.5f, 0.57f, 0.6f), 0.5f, 2.2f, 120, 1);
            core = StormFx.Puffs(transform, "Core", Color.Lerp(StormLord.Ink.Dust, BossSignatureFx.Ink, 0.55f), 0.42f, 1.7f, 90, 1);
            spray = StormFx.Sparks(transform, StormLord.Ink.Hot, 160, 0.5f, 0.07f);
            glow = BossSignatureFx.Lamp(transform, new Vector3(0f, 5f, 0f), StormLord.Ink.Main, 18f);
            Sprite soft = BossRushFxKit.GetSoftCircleSprite();
            eyes = new SpriteRenderer[4];
            for (int i = 0; i < 4; i++) eyes[i] = BossSignatureFx.Board(transform, "Eye" + i, soft, BossRushFxBlend.Additive, i < 2 ? BossRushFxKit.GainSoft : BossRushFxKit.GainHot);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            CharacterMainControl player = CharacterMainControl.Main;
            if (dt <= 0f || player == null) return;
            float far = StormBossActor.Flat(player.transform.position - Foot).magnitude;
            if (opening < 0f && far > Seen) { Show(false); return; }
            Show(true);
            // 联机房间里不睁眼（进图以后才开房的情形；StormSurgeCall 下一秒会把这道风柱收掉）
            if (opening < 0f && far < Near && Mathf.Abs(player.transform.position.y - Foot.y) < 14f && StormLord.Active == null && BossSignatureStrike.Available) Wake();
            if (opening >= 0f)
            {
                opening += dt / OpenSeconds;
                boom -= dt;
                if (boom <= 0f) { boom = 0.5f; DragonKingFxShared.Shake(player.transform.position + Vector3.forward * 5f, 0.35f + 0.5f * opening); }
                if (opening >= 1f) { Burst(); return; }
            }
            Draw(dt);
        }

        private void OnDestroy() { if (gyre != null) gyre.Dispose(); }

        private bool shown = true;
        private void Show(bool on)
        {
            if (shown == on) return;
            shown = on;
            gyre.Show(on);
            if (swirl != null) swirl.enabled = on;
            if (foam != null) foam.enabled = on;
            if (glow != null) glow.enabled = on;
        }

        private void Wake()
        {
            opening = 0f;
            BossSignatureFx.Sound(BossRushInkSkin.SfxSoulRise, Foot);
            BossSignatureFx.Sound(BossRushInkSkin.SfxTempleBell, Foot);
            try { BestiaryFxInkBanner.Show(L10n.T("水面骤暗，云隙里睁开一只盯着岭上月亮的眼睛。", "The water darkens; an eye opens in the clouds, fixed on the moon above the ridge.")); }
            catch (Exception e) { ModBehaviour.DevLog("[StormLord] [WARNING] 风柱横幅失败: " + e.Message); }
            Call().Forget();
        }

        private async UniTaskVoid Call()
        {
            if (called) return;
            called = true;
            await StormLordHost.SpawnHereAsync(isCurrent);
        }

        private void Burst()
        {
            Vector3 eye = Foot + Vector3.up * 8f;
            BossRushFxKit.PlayBurst(eye, BossRushFxKit.Glint(BossSignatureFx.MoonWhite, 9f, 0.3f));
            BossFxBrushWave.Launch(Foot, 22f, StormLord.Ink.Main, 1.3f);
            BossSignatureFx.Sound(BossRushInkSkin.SfxWarDrum, Foot);
            Destroy(gameObject);
        }

        private static void Whirl(SpriteRenderer r, float visible, float radius, float degrees, Color color)
        {
            if (r == null) return;
            ArenaTrialsFx.SetRadius(r, radius, visible);
            r.transform.localRotation = Quaternion.Euler(90f, degrees, 0f);
            r.color = color;
        }

        private void Draw(float dt)
        {
            float k = Mathf.Clamp01(opening), tight = opening < 0f ? 1f : 1f - 0.45f * BossSignatureFx.Smooth(k), rush = opening < 0f ? 1f : 1f + 2.6f * k;
            spin += dt * 62f * rush;
            float now = Time.time, lean = 1.3f * Mathf.Sin(now * 0.4f);
            gyre.Step(spin, tight, lean, now, 0.85f + 0.15f * k);
            Whirl(swirl, swirlRadius, 5.6f * tight, spin * 0.8f, BossSignatureFx.A(StormLord.Ink.Dust, 0.6f));
            Whirl(foam, foamRadius, (3.1f + 0.35f * Mathf.Sin(now * 2.3f)) * tight, -spin * 0.5f, BossSignatureFx.A(StormLord.Ink.Hot, 0.55f));
            debt += dt * 26f * rush;
            while (debt >= 1f)
            {
                debt -= 1f;
                Vector3 d = StormFx.AnyDir();
                StormFx.Lay(mist, Foot + d * StormFx.Rnd(1.6f, 4.5f) + Vector3.up * 0.4f, StormFx.Side(d) * StormFx.Rnd(3f, 6f) + Vector3.up * StormFx.Rnd(0.3f, 1.8f), StormFx.Rnd(1.4f, 2.6f), StormFx.Rnd(0.8f, 1.4f));
            }
            // 柱子里头的雾：贴着往上卷，把笔触之间的空填实
            coreDebt += dt * 38f;
            while (coreDebt >= 1f)
            {
                coreDebt -= 1f;
                float h = High * 0.75f * Mathf.Pow(UnityEngine.Random.value, 1.3f), w = 1.2f + 5.4f * (h / High) * (h / High);
                Vector3 d = StormFx.AnyDir();
                StormFx.Lay(core, Foot + d * (w * StormFx.Rnd(0.2f, 0.8f) * tight) + Vector3.up * h, StormFx.Side(d) * (-w * 1.4f) + Vector3.up * StormFx.Rnd(3f, 6f), StormFx.Rnd(2.2f, 3.6f) * (0.7f + h / High), StormFx.Rnd(0.9f, 1.5f));
            }
            sprayDebt += dt * 60f * rush;
            while (sprayDebt >= 1f)
            {
                sprayDebt -= 1f;
                Vector3 d = StormFx.AnyDir();
                BossSignatureFx.Put(spray, Foot + d * StormFx.Rnd(1f, 3f) + Vector3.up * 0.2f, StormFx.Side(d) * 5f + Vector3.up * StormFx.Rnd(4f, 13f), StormFx.Rnd(0.04f, 0.09f), StormFx.Rnd(0.4f, 0.9f));
            }
            if (glow != null) glow.intensity = 1.6f + 2.4f * k + 0.7f * Mathf.PerlinNoise(now * 5f, 0f);

            // 里面那双眼：先是一条缝，然后整个睁开
            Quaternion view = BossSignatureFx.ViewRotation();
            float open = opening < 0f ? 0f : BossSignatureFx.Smooth((k - 0.18f) / 0.3f);
            Vector3 mid = Foot + Vector3.up * 7.5f + view * Vector3.back * 3f;
            for (int i = 0; i < 4; i++)
            {
                eyes[i].transform.position = mid + view * Vector3.right * ((i % 2 == 0 ? -1f : 1f) * 1.15f);
                bool core = i >= 2;
                BossSignatureFx.Face(eyes[i], view, core ? 1f : 3f, (core ? 0.5f : 1.8f) * Mathf.Max(0.06f, open), core ? BossSignatureFx.GoldWhite : BossSignatureFx.Gold, (core ? 1f : 0.5f) * open);
            }
        }
    }

    /// <summary>
    /// 一根拧着的风：一条条笔触贴着漏斗的外皮绕上去，下细上粗，自己转。笔触是贴在漏斗面上的带子，从哪边看都是一整笔。
    /// </summary>
    internal sealed class StormGyre
    {
        private const int Bands = 22, Points = 30;
        private readonly float high;
        private readonly GameObject[] go = new GameObject[Bands];
        private readonly Mesh[] mesh = new Mesh[Bands];
        private readonly Vector3[] verts = new Vector3[Points * 2];
        private readonly Color[] tint = new Color[Points * 2];
        private readonly float[] turn = new float[Bands], foot = new float[Bands], rise = new float[Bands], wide = new float[Bands], fast = new float[Bands], sweep = new float[Bands];

        internal StormGyre(Transform root, float high)
        {
            this.high = high;
            var uv = new Vector2[Points * 2];
            var tris = new int[(Points - 1) * 6];
            for (int n = 0; n < Points; n++)
            {
                float u = n / (Points - 1f);
                uv[n * 2] = new Vector2(u, 0f);
                uv[n * 2 + 1] = new Vector2(u, 1f);
                if (n == Points - 1) break;
                int t = n * 6, v = n * 2;
                tris[t] = v; tris[t + 1] = v + 1; tris[t + 2] = v + 2;
                tris[t + 3] = v + 2; tris[t + 4] = v + 1; tris[t + 5] = v + 3;
            }
            for (int i = 0; i < Bands; i++)
            {
                bool bright = i % 4 == 3;
                turn[i] = 137.5f * i;
                foot[i] = 1f + high * 0.72f * i / (Bands - 1f);
                rise[i] = StormFx.Rnd(6f, 10f);
                wide[i] = bright ? StormFx.Rnd(3f, 6f) : StormFx.Rnd(9f, 17f);   // 干笔只占贴图中间四分之一，看得见的宽约是它的四分之一
                fast[i] = bright ? 1.45f : StormFx.Rnd(0.85f, 1.15f);
                sweep[i] = StormFx.Rnd(250f, 340f);
                mesh[i] = new Mesh { name = "BossRush_StormGyre" };
                mesh[i].MarkDynamic();
                mesh[i].vertices = verts;
                mesh[i].uv = uv;
                mesh[i].triangles = tris;
                go[i] = new GameObject("Band" + i);
                go[i].transform.SetParent(root, false);
                go[i].AddComponent<MeshFilter>().sharedMesh = mesh[i];
                MeshRenderer r = go[i].AddComponent<MeshRenderer>();
                r.sharedMaterial = BestiaryFxAtlas.MaterialOf(BestiaryFxTex.BrushDryStroke, bright ? BossRushFxBlend.Additive : BossRushFxBlend.Alpha, BossRushFxKit.GainSoft);
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.sortingOrder = 2 + i % 5;
            }
        }

        internal void Show(bool on) { for (int i = 0; i < Bands; i++) go[i].SetActive(on); }

        internal void Step(float spin, float tight, float lean, float now, float alpha)
        {
            for (int i = 0; i < Bands; i++)
            {
                bool bright = i % 4 == 3;
                Color c = bright ? StormLord.Ink.Hot : i % 2 == 0 ? StormLord.Ink.Dust : Color.Lerp(StormLord.Ink.Main, BossSignatureFx.Ink, 0.45f);
                for (int n = 0; n < Points; n++)
                {
                    float s = n / (Points - 1f), h = foot[i] + rise[i] * s, k = Mathf.Clamp01(h / high);
                    float half = wide[i] * 0.5f * Mathf.Sqrt(Mathf.Sin(Mathf.PI * Mathf.Clamp(s, 0.02f, 0.98f)));
                    float a = (turn[i] + spin * fast[i] * (1.25f - 0.5f * k) - s * sweep[i]) * Mathf.Deg2Rad;
                    float r = (1.9f + 6.4f * k * k + 0.35f * Mathf.Sin(now * 1.9f + i)) * tight;
                    var side = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                    Vector3 core = new Vector3(lean * k * k * 3f, 0f, lean * k * 0.8f);
                    // 漏斗越往上越敞，带子上沿比下沿靠外
                    verts[n * 2] = core + side * (r - half * 0.12f) + Vector3.up * (h - half);
                    verts[n * 2 + 1] = core + side * (r + half * 0.12f) + Vector3.up * (h + half);
                    tint[n * 2] = tint[n * 2 + 1] = BossSignatureFx.A(c, alpha * (bright ? 0.4f : 0.85f) * Mathf.Clamp01((1.08f - k) / 0.45f));
                }
                mesh[i].vertices = verts;
                mesh[i].colors = tint;
                mesh[i].RecalculateBounds();
            }
        }

        internal void Dispose() { for (int i = 0; i < Bands; i++) if (mesh[i] != null) UnityEngine.Object.Destroy(mesh[i]); }
    }
}
