// ============================================================================
// ZombieModeHordeFx.cs - 尸团与组合技的表现：集结墨涡、落点墨痕、雪崩扇、合围墨线、碾痕、炸散 / 塌层的冲击
// ============================================================================
// 基调「压迫恐怖」（owner 2026-12-08）：褐灰、血锈、墨黑；用画师的手绘墨痕、符环、雾环、尘团（BestiaryFxAtlas），
//   不用霓虹光圈与平涂色圆片。声音只用战鼓、钟与官方打击声（BestiaryHitFx.Sound），震屏按轻 / 中 / 重三档（BestiaryHitFx.Shake）。
// 一次只演一件事：尸团的墨书只在开波墨书收完以后（ZombieModeHordeRuntime 排期保证）。
// 持续的表现（墨涡、合围墨线、雪崩扇）由各形态在自己的 Tick 里推（暂停时整局不 Tick，表现跟着停），退场一律 ArenaTrialsFx.Retire 淡出。
// 取不到贴图时那一层不画（BestiaryFxAtlas 的约定），不退回程序形状。
// ============================================================================

using UnityEngine;

namespace BossRush
{
    internal static class ZombieModeHordeFx
    {
        internal static readonly Color Blood = new Color(0.40f, 0.09f, 0.06f, 1f);
        internal static readonly Color Soot = new Color(0.13f, 0.09f, 0.07f, 1f);
        internal static readonly Color Dust = new Color(0.62f, 0.53f, 0.42f, 1f);
        internal static readonly Color Rust = new Color(0.55f, 0.24f, 0.12f, 1f);

        /// <summary>特效失败只记 Dev 日志：表现层出错不影响尸团判定与伤害（§4.7）。</summary>
        private static void Failed(string what, System.Exception e)
        {
            ModBehaviour.DevLog("[ZombieMode] 尸团特效失败 " + what + ": " + e.Message);
        }

        // ---------------- 声与震 ----------------

        internal static Vector3 Listener(Vector3 fallback)
        {
            CharacterMainControl main = CharacterMainControl.Main;
            return main != null ? main.transform.position : fallback;
        }

        internal static void Shake(BestiaryHitTier tier, Vector3 at, Vector3 dir)
        {
            try { BestiaryHitFx.Shake(tier, at, dir, Listener(at), Time.unscaledTime); }
            catch (System.Exception e) { Failed("Shake", e); }
        }

        internal static void Hit(BestiaryHitTier tier, Vector3 at)
        {
            try { BestiaryHitFx.Sound(tier, at); }
            catch (System.Exception e) { Failed("Hit", e); }
        }

        internal static void Drum(Vector3 at)
        {
            try { ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxWarDrum, at); }
            catch (System.Exception e) { Failed("Drum", e); }
        }

        /// <summary>组合技出手的一声：丧尸自己的官方叫声（受惊那一声，按它的嗓音），取不到就一记闷响。不冒字（owner：游玩里不要 AI 感）。</summary>
        internal static void Bark(CharacterMainControl c)
        {
            if (c == null) return;
            try
            {
                // 照官方 AudioObject.PostQuak 拼事件名（Char/Voice/vo_<嗓音>_<声>），经统一的官方音频入口播在它身上。
                string voice = "Char/Voice/vo_" + c.AudioVoiceType.ToString().ToLower() + "_surprise";
                object instance;
                System.Exception error;
                if (BossRushOfficialAudio.TryPost(voice, c.gameObject, out instance, out error) && instance != null) return;
                if (error != null) Failed("Bark", error);
            }
            catch (System.Exception e) { Failed("Bark", e); }
            Hit(BestiaryHitTier.Light, c.transform.position);
        }

        /// <summary>出手的一声加脚下墨晕（特殊丧尸、精英词条、带预警的出招共用）。</summary>
        internal static void Shout(CharacterMainControl c)
        {
            if (c == null) return;
            Bark(c);
            Cue(c.transform.position, 1.2f);
        }

        internal static void Bell(Vector3 at)
        {
            try { ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxBellShatter, at); }
            catch (System.Exception e) { Failed("Bell", e); }
        }

        // ---------------- 贴地手绘 ----------------

        /// <summary>贴地的一张手绘图：radius 是真实半径；返回 null 表示取不到图（这一层不画）。</summary>
        internal static SpriteRenderer Flat(Transform parent, string name, BestiaryFxTex tex, float radius, Color color, float alpha, BossRushFxBlend blend = BossRushFxBlend.Alpha)
        {
            float spriteRadius;
            SpriteRenderer sprite = BestiaryFxAtlas.Flat(parent, name, tex, blend, BossRushFxKit.GainSoft, out spriteRadius);
            if (sprite == null) return null;
            ArenaTrialsFx.SetRadius(sprite, radius, spriteRadius);
            ArenaTrialsFx.Tint(sprite, color, alpha);
            ArenaTrialsFx.Spin(sprite, Random.value * 360f);
            return sprite;
        }

        internal static GameObject Root(string name, Vector3 at)
        {
            GameObject root = new GameObject(name);
            root.transform.position = at + Vector3.up * 0.05f;
            return root;
        }

        /// <summary>一团往外推的尘浪（复用丧尸 Boss 的尘墙）。</summary>
        internal static void DustWall(Vector3 at, float reach)
        {
            try { ZombieModeBossZoneArt.DustWall(at, reach); }
            catch (System.Exception e) { Failed("DustWall", e); }
        }

        /// <summary>溅在地上的一滩血墨，两秒多渗掉。</summary>
        internal static void Splash(Vector3 at, float reach)
        {
            try { ZombieModeBossZoneArt.Splash(at, reach, Blood); }
            catch (System.Exception e) { Failed("Splash", e); }
        }

        /// <summary>碎肉 / 碎骨崩出去（实物碎块，ZombieModeBossGear）。</summary>
        internal static void Debris(string part, Vector3 at, int count, float area, float speed)
        {
            try { ZombieModeBossGear.Debris(part, at, 0.15f, count, area, speed, 0.7f); }
            catch (System.Exception e) { Failed("Debris", e); }
        }

        // ---------------- 一次性的冲击 ----------------

        /// <summary>尸团成型落定：骨头翻出地面、尘浪、战鼓，中档震屏。</summary>
        internal static void Formed(Vector3 at, float radius)
        {
            try { ZombieModeBossZoneArt.BoneCall(at, radius); }
            catch (System.Exception e) { Failed("Formed", e); }
            Shake(BestiaryHitTier.Medium, at, Vector3.down);
        }

        /// <summary>成型前被打散：钟碎一声、血墨泼开、尘浪。</summary>
        internal static void Scattered(Vector3 at, float radius)
        {
            Bell(at);
            Splash(at, radius);
            DustWall(at, radius * 0.8f);
            Shake(BestiaryHitTier.Medium, at, Vector3.up);
        }

        /// <summary>尸球炸散 / 尸山雪崩：重档的一下（冲击环、裂痕、闷响、向下震屏）加血墨、碎肉。</summary>
        internal static void Burst(Vector3 at, float radius)
        {
            try { BestiaryHitFx.Landing(at, radius, BestiaryFxStyle.Ink, true, Listener(at), Time.unscaledTime); }
            catch (System.Exception e) { Failed("Burst", e); }
            Splash(at, radius * 1.2f);
            DustWall(at, radius);
            Debris("chunk_flesh", at, 10, radius * 0.6f, 7f);
        }

        /// <summary>塌一层：中档落地冲击、碎骨、尘浪。</summary>
        internal static void Collapse(Vector3 at, float radius)
        {
            try { BestiaryHitFx.Landing(at, radius, BestiaryFxStyle.Ink, false, Listener(at), Time.unscaledTime); }
            catch (System.Exception e) { Failed("Collapse", e); }
            DustWall(at, radius);
            Debris("chunk_bone", at, 8, radius * 0.7f, 5f);
            Shake(BestiaryHitTier.Heavy, at, Vector3.down);
        }

        /// <summary>扔来的丧尸 / 扑来的冲刺者落地：中档冲击环、尘团。</summary>
        internal static void Impact(Vector3 at, float radius)
        {
            try { BestiaryHitFx.Landing(at, radius, BestiaryFxStyle.Dust, false, Listener(at), Time.unscaledTime); }
            catch (System.Exception e) { Failed("Impact", e); }
            DustWall(at, radius * 0.7f);
        }

        /// <summary>撞上主角：重档打击声 + 震屏朝撞来的方向。</summary>
        internal static void Crushed(Vector3 at, Vector3 dir)
        {
            Hit(BestiaryHitTier.Heavy, at);
            Shake(BestiaryHitTier.Heavy, at, dir);
            Splash(at, 1.2f);
        }

        /// <summary>盾被打碎：碎木崩开、中档打击。</summary>
        internal static void ShieldBroken(Vector3 at)
        {
            Hit(BestiaryHitTier.Medium, at);
            Debris("chunk_cloth", at, 5, 0.5f, 4f);
            Debris("chunk_rock", at, 4, 0.5f, 4f);
        }

        /// <summary>余烬一小撮（点燃的自爆者身上）。</summary>
        internal static void Embers(Vector3 at)
        {
            try
            {
                BossRushFxBurst sparks = BossRushFxKit.Sparks(BossRushInkColors.Ember, 6);
                BossRushFxKit.PlayBurst(at + Vector3.up * 0.9f, sparks);
            }
            catch (System.Exception e) { Failed("Embers", e); }
        }

        // ---------------- 有寿命的贴地图形 ----------------

        /// <summary>落点墨痕：一圈笔刷环 + 中间一团墨，seconds 后淡出。</summary>
        internal static GameObject LandingMark(Vector3 at, float radius, float seconds)
        {
            GameObject root = Root("ZombieMode_HordeLandingMark", at);
            Flat(root.transform, "Ring", BestiaryFxTex.BrushRing, radius, Blood, 0.85f);
            Flat(root.transform, "Blot", BestiaryFxTex.InkBlot, radius * 0.55f, Soot, 0.6f);
            ArenaTrialsFx.Retire(root, Mathf.Max(0.3f, seconds));
            return root;
        }

        /// <summary>出手的那一下：脚下一圈墨晕，0.6 秒淡出（代替头顶冒字）。</summary>
        internal static void Cue(Vector3 at, float radius)
        {
            GameObject root = Root("ZombieMode_HordeCue", at);
            Flat(root.transform, "Ring", BestiaryFxTex.BrushRing, radius, Blood, 0.7f);
            ArenaTrialsFx.Retire(root, 0.6f);
        }

        /// <summary>点着的自爆者跑过的焦痕：一团锈红，两秒淡出。</summary>
        internal static void Scorch(Vector3 at)
        {
            GameObject root = Root("ZombieMode_HordeScorch", at);
            Flat(root.transform, "Burn", BestiaryFxTex.InkBlot, 0.7f, Rust, 0.5f);
            ArenaTrialsFx.Retire(root, 2f);
        }

        /// <summary>点着的自爆者身上那团红光（挂在角色下，跟着走；熄灭时由调用方销毁）。</summary>
        internal static GameObject IgniteGlow(Transform parent)
        {
            if (parent == null) return null;
            try
            {
                GameObject go = new GameObject("ZombieMode_HordeIgniteGlow");
                go.transform.SetParent(parent, false);
                go.transform.localPosition = Vector3.up * 1f;
                Light light = go.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = new Color(1f, 0.32f, 0.12f, 1f);
                light.range = 3.5f;
                light.intensity = 3f;
                light.shadows = LightShadows.None;
                return go;
            }
            catch (System.Exception e)
            {
                Failed("IgniteGlow", e);
                return null;
            }
        }

        /// <summary>碾痕：一笔干墨，三秒淡出。</summary>
        internal static void Track(Vector3 at, Vector3 forward, float width)
        {
            GameObject root = Root("ZombieMode_HordeTrack", at);
            SpriteRenderer stroke = Flat(root.transform, "Stroke", BestiaryFxTex.InkSplatter, width, Blood, 0.55f);
            if (stroke != null && forward.sqrMagnitude > 0.01f)
            {
                stroke.transform.rotation = Quaternion.LookRotation(Vector3.down, Vector3.Cross(Vector3.up, forward)) * Quaternion.Euler(0f, 0f, Random.Range(-20f, 20f));
            }
            ArenaTrialsFx.Retire(root, 3f);
        }

        /// <summary>一笔贴地的线（瘟疫者喷毒点燃自爆者），seconds 后淡出。</summary>
        internal static void Streak(Vector3 from, Vector3 to, Color color, float seconds)
        {
            GameObject root = Root("ZombieMode_HordeStreak", from);
            LineRenderer line = ArenaTrialsFx.GroundLine(root.transform, "Line", BossRushFxBlend.Additive, BossRushFxKit.GainSoft, 0.35f, 4);
            if (line != null)
            {
                line.positionCount = 2;
                line.SetPosition(0, from + Vector3.up * 0.08f);
                line.SetPosition(1, to + Vector3.up * 0.08f);
                ArenaTrialsFx.Tint(line, color, 0.9f);
            }
            ArenaTrialsFx.Retire(root, seconds);
        }
    }

    /// <summary>一张贴地手绘图连同它的可见半径（缩放时要用）。</summary>
    internal struct ZombieModeHordeDecal
    {
        internal SpriteRenderer Sprite;
        internal float SpriteRadius;

        internal static ZombieModeHordeDecal Make(Transform parent, string name, BestiaryFxTex tex)
        {
            ZombieModeHordeDecal d;
            d.Sprite = BestiaryFxAtlas.Flat(parent, name, tex, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, out d.SpriteRadius);
            if (d.Sprite != null) ArenaTrialsFx.Spin(d.Sprite, Random.value * 360f);
            return d;
        }

        internal void Set(float radius, Color color, float alpha)
        {
            if (Sprite == null) return;
            ArenaTrialsFx.SetRadius(Sprite, radius, SpriteRadius);
            ArenaTrialsFx.Tint(Sprite, color, alpha);
        }

        internal void Turn(float degrees)
        {
            if (Sprite != null) ArenaTrialsFx.Spin(Sprite, degrees);
        }
    }

    /// <summary>集结墨涡：雾环 + 分段符环 + 中心墨团，随集结进度收拢加深；成型 / 打散 / 作罢时淡出。</summary>
    internal sealed class ZombieModeHordeVortex
    {
        private readonly GameObject root;
        private ZombieModeHordeDecal fog;
        private ZombieModeHordeDecal rune;
        private ZombieModeHordeDecal blot;
        private readonly float radius;
        private float nextPuff;
        private float nextRumble;

        internal ZombieModeHordeVortex(Vector3 at, float radius)
        {
            this.radius = Mathf.Max(1f, radius);
            root = ZombieModeHordeFx.Root("ZombieMode_HordeVortex", at);
            fog = ZombieModeHordeDecal.Make(root.transform, "Fog", BestiaryFxTex.GroundFogRing);
            rune = ZombieModeHordeDecal.Make(root.transform, "Rune", BestiaryFxTex.RuneRingSegments);
            blot = ZombieModeHordeDecal.Make(root.transform, "Blot", BestiaryFxTex.InkBlot);
            Tick(0f, 0f, 0f);
            ZombieModeHordeFx.Drum(at);
        }

        internal Vector3 Center { get { return root != null ? root.transform.position : Vector3.zero; } }
        internal GameObject Root { get { return root; } }

        /// <summary>progress 0..1：雾环由大收到小、符环越转越快、中心墨团长大；隔一会儿一团尘、一下轻震。</summary>
        internal void Tick(float progress, float dt, float now)
        {
            if (root == null) return;
            float p = Mathf.Clamp01(progress);
            float fade = Mathf.Clamp01(0.25f + p * 2.5f);
            fog.Set(radius * Mathf.Lerp(1.35f, 0.9f, p), ZombieModeHordeFx.Soot, 0.7f * fade);
            fog.Turn(dt * (20f + 60f * p));
            rune.Set(radius * Mathf.Lerp(1f, 0.55f, p), ZombieModeHordeFx.Blood, 0.8f * fade);
            rune.Turn(-dt * (40f + 200f * p));
            blot.Set(radius * Mathf.Lerp(0.15f, 0.5f, p), ZombieModeHordeFx.Soot, 0.85f * fade);
            if (dt <= 0f) return;
            Vector3 at = root.transform.position;
            if (now >= nextPuff)
            {
                nextPuff = now + 0.45f;
                Vector2 r = Random.insideUnitCircle * radius * 0.6f;
                ZombieModeHordeFx.DustWall(at + new Vector3(r.x, 0f, r.y), radius * 0.35f);
            }
            if (now >= nextRumble)
            {
                nextRumble = now + 0.7f;
                ZombieModeHordeFx.Shake(BestiaryHitTier.Light, at, Vector3.down);
            }
        }

        internal void Retire(float seconds)
        {
            if (root != null) ArenaTrialsFx.Retire(root, seconds);
        }
    }

    /// <summary>合围的墨线：围着主角的一圈笔刷环 + 一层雾环，从 14 米收到 3 米。</summary>
    internal sealed class ZombieModeHordeRing
    {
        private readonly GameObject root;
        private ZombieModeHordeDecal ring;
        private ZombieModeHordeDecal fog;

        internal ZombieModeHordeRing(Vector3 at, float radius)
        {
            root = ZombieModeHordeFx.Root("ZombieMode_HordeEncircle", at);
            ring = ZombieModeHordeDecal.Make(root.transform, "Ring", BestiaryFxTex.BrushRing);
            fog = ZombieModeHordeDecal.Make(root.transform, "Fog", BestiaryFxTex.GroundFogRing);
            Set(at, radius, 0f);
        }

        internal GameObject Root { get { return root; } }

        internal void Set(Vector3 at, float radius, float alpha01)
        {
            if (root == null) return;
            root.transform.position = at + Vector3.up * 0.06f;
            float a = Mathf.Clamp01(alpha01);
            ring.Set(radius, ZombieModeHordeFx.Blood, 0.85f * a);
            fog.Set(radius * 1.08f, ZombieModeHordeFx.Soot, 0.4f * a);
        }

        internal void Retire()
        {
            if (root != null) ArenaTrialsFx.Retire(root, 0.6f);
        }
    }

    /// <summary>雪崩扇：三笔干墨从尸山脚下朝主角扇开，预警期间由淡转浓。</summary>
    internal sealed class ZombieModeHordeFan
    {
        private readonly GameObject root;
        private readonly SpriteRenderer[] strokes = new SpriteRenderer[3];

        internal ZombieModeHordeFan(Vector3 at, Vector3 forward, float angle, float reach)
        {
            root = ZombieModeHordeFx.Root("ZombieMode_HordeAvalancheFan", at);
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
            forward.Normalize();
            for (int i = 0; i < strokes.Length; i++)
            {
                float yaw = (i - 1) * angle * 0.4f;
                Vector3 dir = Quaternion.Euler(0f, yaw, 0f) * forward;
                SpriteRenderer s = ZombieModeHordeFx.Flat(root.transform, "Stroke" + i, BestiaryFxTex.BrushDryStroke, reach * 0.5f, ZombieModeHordeFx.Blood, 0f);
                if (s == null) continue;
                s.transform.position = at + dir * reach * 0.5f + Vector3.up * (0.06f + 0.01f * i);
                // 贴地精灵法线朝下、本地 X 是笔触的长向：长向对齐 dir。
                s.transform.rotation = Quaternion.LookRotation(Vector3.down, Vector3.Cross(Vector3.up, dir));
                strokes[i] = s;
            }
        }

        internal void Set(float progress)
        {
            for (int i = 0; i < strokes.Length; i++)
            {
                if (strokes[i] != null) ArenaTrialsFx.Tint(strokes[i], ZombieModeHordeFx.Blood, Mathf.Lerp(0.2f, 0.9f, Mathf.Clamp01(progress)));
            }
        }

        internal void Retire()
        {
            if (root != null) ArenaTrialsFx.Retire(root, 0.5f);
        }
    }
}
