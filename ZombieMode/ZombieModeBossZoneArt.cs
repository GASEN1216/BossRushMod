// ============================================================================
// ZombieModeBossZoneArt.cs - 丧尸 Boss 招式的地面表现（手绘痕迹 + 实物碎石 / 毒菇）
// ============================================================================
// 换掉 Boss 招式脚下的通用圆盘。判定、半径、时间仍在各 runtime；这里只跟着地面圈的位置与读条走，
// 圈淡出或被清掉时自己收尾。边线始终画在真实半径上。一种招式一层主体，不堆粒子。
// ============================================================================

using System;
using UnityEngine;

namespace BossRush
{
    internal enum ZombieModeBossGround
    {
        /// <summary>巨坦震地：碎石发颤、地面发烫，落拳时炸开。</summary>
        Slam,
        /// <summary>追猎扑杀：脚下血色刷痕，落点三道爪痕。</summary>
        Lunge,
        /// <summary>腐蚀地面：毒沼从中心漫开，长出毒菇。</summary>
        Rot,
        /// <summary>毒径：一块块黏渍。</summary>
        Trail,
        /// <summary>死亡毒云。</summary>
        Cloud
    }

    internal sealed class ZombieModeBossZoneArt : MonoBehaviour
    {
        private static readonly Color Soot = new Color(0.13f, 0.09f, 0.07f, 1f);
        private static readonly Color Blood = new Color(0.40f, 0.09f, 0.06f, 1f);
        private static readonly Color CloudBog = new Color(0.95f, 0.78f, 0.95f, 1f);
        private static readonly Color BogRim = new Color(0.20f, 0.22f, 0.09f, 1f);
        private static readonly Color CloudRim = new Color(0.27f, 0.14f, 0.27f, 1f);
        private static readonly Color BogGlow = new Color(0.62f, 0.66f, 0.18f, 1f);
        private static readonly Color CloudGlow = new Color(0.60f, 0.34f, 0.58f, 1f);
        private static readonly Color Spore = new Color(0.58f, 0.60f, 0.38f, 1f);
        private static readonly Color DustColor = new Color(0.62f, 0.53f, 0.42f, 1f);
        private static readonly float[] CrackReach = { 0.45f, 0.75f, 1f };
        private const float ScarRadius = 2.56f * 0.95f;  // 自己画的地面贴图：512 像素、每单位 100 像素，图形占半幅的 0.95
        private const float BogSpill = 1.05f;         // 毒沼 / 黏渍的外沿凹凸不平，放大一点，凹处也盖到真实半径附近
        private const float BlotFill = 0.54f;         // 墨团 / 泼溅图里实际有墨的半径，占半幅的比例

        private Transform zone;
        private ZombieModeBossGround kind;
        private float radius;
        private float age;
        private float progress;
        private bool ended;
        private bool bloomed;
        private SpriteRenderer stain;
        private SpriteRenderer slick;
        private float stainRadius;
        private float slickRadius;
        private SpriteRenderer rim;
        private SpriteRenderer edge;
        private SpriteRenderer[] cracks = new SpriteRenderer[0];
        private SpriteRenderer[] glow = new SpriteRenderer[0];
        private ZombieModeBossDebris pebbles;
        private GameObject[] sprouts = new GameObject[0];

        /// <summary>给地面圈换上 Boss 招式的画法，原来的通用圆盘隐藏。画不出来就留着圆盘：预警不能消失。</summary>
        internal static void Dress(GameObject zone, ZombieModeBossGround kind, float radius)
        {
            ZombieModeZoneVisualFx disk = zone != null ? zone.GetComponent<ZombieModeZoneVisualFx>() : null;
            if (disk == null) return;
            GameObject root = new GameObject("ZombieMode_BossZoneArt_" + kind);
            try
            {
                root.transform.position = zone.transform.position;
                ZombieModeBossZoneArt art = root.AddComponent<ZombieModeBossZoneArt>();
                art.zone = zone.transform;
                art.kind = kind;
                art.radius = radius;
                art.Build();
                disk.UseArt(art);
            }
            catch (Exception e)
            {
                ModBehaviour.CriticalLog("zombie-boss-ground-" + kind, "[ZombieMode] Boss ground art failed: " + kind + " " + e.Message);
                Destroy(root);
            }
        }

        private SpriteRenderer Paint(string layer, BestiaryFxTex tex, BossRushFxBlend blend, float gain, int order, out float spriteRadius)
        {
            SpriteRenderer renderer = BestiaryFxAtlas.Flat(transform, layer, tex, blend, gain, out spriteRadius);
            if (renderer == null) throw new InvalidOperationException("texture missing: " + tex);
            renderer.sortingOrder = order;
            renderer.transform.localPosition = Vector3.up * (0.04f + 0.012f * order);
            ArenaTrialsFx.Spin(renderer, UnityEngine.Random.Range(0f, 360f));
            return renderer;
        }

        /// <summary>自己画的地面痕迹（tools/zombie_boss_ground_art.py）；裂缝与边线的真实半径都是半幅的 0.95。</summary>
        private SpriteRenderer Scar(string layer, string file, BossRushFxBlend blend, float gain, int order, float reach, float turn)
        {
            Sprite sprite = ModSprites.Get(ZombieModeBossGear.Folder + file + ".png");
            SpriteRenderer renderer = ArenaTrialsFx.FlatSprite(transform, layer, sprite, blend, gain);
            if (renderer == null) throw new InvalidOperationException("texture missing: " + file);
            renderer.sortingOrder = order;
            renderer.transform.localPosition = Vector3.up * (0.04f + 0.012f * order);
            ArenaTrialsFx.SetRadius(renderer, reach, ScarRadius);
            ArenaTrialsFx.Spin(renderer, turn);
            return renderer;
        }

        private void Build()
        {
            float turned = UnityEngine.Random.value * 360f;
            if (kind == ZombieModeBossGround.Rot || kind == ZombieModeBossGround.Trail || kind == ZombieModeBossGround.Cloud)
            {
                stain = Scar("Bog", kind == ZombieModeBossGround.Trail ? "ground_slime" : "ground_bog", BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 0, radius, turned);
                if (kind != ZombieModeBossGround.Trail)
                {
                    // 毒沼是慢慢漫开的，边线从第一帧就在真实半径上。
                    Border(turned);
                    Mist(kind == ZombieModeBossGround.Cloud);
                }
                Update();
                return;
            }
            stain = Paint("Stain", BestiaryFxTex.InkBlot, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 0, out stainRadius);
            stainRadius *= BlotFill;
            Border(turned);
            if (kind == ZombieModeBossGround.Slam)
            {
                // 地皮分三回裂开：先中间，再到边。缝里透一点火光。
                cracks = new SpriteRenderer[CrackReach.Length];
                glow = new SpriteRenderer[CrackReach.Length];
                for (int i = 0; i < cracks.Length; i++)
                {
                    float turn = UnityEngine.Random.value * 360f;
                    cracks[i] = Scar("Crack", "ground_crack", BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 3 + i, radius * CrackReach[i], turn);
                    glow[i] = Scar("Ember", "ground_ember", BossRushFxBlend.Additive, BossRushFxKit.GainBright, 6 + i, radius * CrackReach[i], turn);
                }
                pebbles = ZombieModeBossDebris.Lay("chunk_rock", transform.position, 26, radius * 0.15f, radius * 0.92f, 2.1f);
                Update();
                return;
            }
            slick = Paint("Slick", BestiaryFxTex.InkSplatter, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 1, out slickRadius);
            slickRadius *= BlotFill;
            Update();
        }

        /// <summary>真实半径上的边线：一圈深色，再叠一圈暗光，夜里也看得清。</summary>
        private void Border(float turned)
        {
            rim = Scar("Rim", "ground_rim", BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 2, radius, turned);
            edge = Scar("Edge", "ground_rim", BossRushFxBlend.Additive, BossRushFxKit.GainBright, 9, radius, 0f);
            edge.transform.localRotation = rim.transform.localRotation;
        }

        /// <summary>Boss 出场时先把它招式要用的贴图读进来，第一次出手不卡。</summary>
        internal static void Preload(ZombieModeBossKind boss)
        {
            if (boss == ZombieModeBossKind.Splitter || boss == ZombieModeBossKind.Shielder) return;
            string[] files = boss == ZombieModeBossKind.Titan ? new[] { "ground_rim", "ground_crack", "ground_ember" }
                : boss == ZombieModeBossKind.Hunter ? new[] { "ground_rim" } : new[] { "ground_rim", "ground_bog", "ground_slime" };
            foreach (string file in files) ModSprites.Get(ZombieModeBossGear.Folder + file + ".png");
        }

        /// <summary>沼面上飘的孢雾；死亡毒云是同一种雾，浓得多、高得多。</summary>
        private void Mist(bool cloud)
        {
            BestiaryFxEmitSpec mist = BestiaryAbilityFx.Spec(BossRushParticleShape.Wisp, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft,
                BestiaryAbilityFx.A(Spore, cloud ? 0.46f : 0.16f), BestiaryAbilityFx.A(Spore, cloud ? 0.60f : 0.24f));
            mist.Tex = BestiaryFxTex.MistPuff;
            mist.FadeIn = 0.35f;
            mist.Area = radius * 0.7f;
            mist.Height = cloud ? 0.7f : 0.35f;
            mist.Rate = cloud ? 10f : 3f;
            mist.SizeMin = radius * 0.4f;
            mist.SizeMax = radius * 0.75f;
            mist.Life = 2.4f;
            mist.Rise = cloud ? 0.35f : 0.15f;
            mist.Drift = 0.2f;
            mist.Spin = 14f;
            mist.GrowFrom = 0.7f;
            mist.GrowTo = 1.2f;
            BestiaryAbilityFx.Emitter(transform, "Mist", mist);
        }

        internal void SetCountdown(float value) { progress = Mathf.Clamp01(value); }

        /// <summary>预警兑现的那一下。伤害已经由 runtime 结算，这里只管力量感。</summary>
        internal static void Strike(GameObject zone, Vector3 at, Vector3 forward)
        {
            ZombieModeZoneVisualFx disk;
            if (zone == null || !zone.TryGetComponent(out disk) || disk.Art == null) return;
            try { disk.Art.Strike(at, forward); }
            catch (Exception e) { ModBehaviour.CriticalLog("zombie-boss-strike", "[ZombieMode] Boss strike art failed: " + e.Message); }
        }

        private void Strike(Vector3 at, Vector3 forward)
        {
            CharacterMainControl main = CharacterMainControl.Main;
            Vector3 listener = main != null ? main.transform.position : at;
            if (kind == ZombieModeBossGround.Slam)
            {
                BestiaryHitFx.Sound(BestiaryHitTier.Heavy, at);
                BestiaryHitFx.Shake(BestiaryHitTier.Heavy, at, Vector3.down, listener, Time.unscaledTime);
                if (pebbles != null) pebbles.Throw(0.1f, 9.5f);
                pebbles = null;
                DustWall(at, radius);
            }
            else if (kind == ZombieModeBossGround.Lunge)
            {
                BestiaryHitFx.Sound(BestiaryHitTier.Medium, at);
                BestiaryHitFx.Shake(BestiaryHitTier.Medium, at, forward, listener, Time.unscaledTime);
                ClawMarks(at, forward, radius);
                ZombieModeBossGear.Debris("chunk_rock", at, 0.1f, 8, 0.8f, 5f, 0.6f);
            }
        }

        /// <summary>一圈向外推的尘浪。</summary>
        internal static void DustWall(Vector3 at, float reach)
        {
            BossRushFxBurst dust = BestiaryFxShared.Puffs(BestiaryFxTex.MistPuff, DustColor, 0.5f, 18, reach * 1.1f, reach * 1.6f,
                reach * 0.34f, reach * 0.56f, 0.8f, 1.3f);
            dust.Radial = true;
            dust.ShapeRadius = reach * 0.25f;
            dust.ShellOnly = true;
            dust.Drag = 2.2f;
            dust.Spin = 40f;
            BossRushFxKit.PlayBurst(at + Vector3.up * reach * 0.09f, dust);
        }

        /// <summary>溅在地上的一滩（脓、血），两秒内渗掉。</summary>
        internal static void Splash(Vector3 at, float reach, Color color)
        {
            GameObject root = new GameObject("ZombieMode_BossSplash");
            root.transform.position = at;
            float spriteRadius;
            SpriteRenderer mark = BestiaryFxAtlas.Flat(root.transform, "Splash", BestiaryFxTex.InkSplatter, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, out spriteRadius);
            ArenaTrialsFx.SetRadius(mark, reach, spriteRadius * BlotFill);
            ArenaTrialsFx.Spin(mark, UnityEngine.Random.value * 360f);
            ArenaTrialsFx.Tint(mark, color, 0.85f);
            ArenaTrialsFx.Retire(root, 2.4f);
        }

        /// <summary>护盾统御发号令：光环范围里的地面翻出一片骨头。</summary>
        internal static void BoneCall(Vector3 at, float reach)
        {
            ZombieModeBossDebris bones = ZombieModeBossDebris.Lay("chunk_bone", at, 30, reach * 0.15f, reach * 0.95f, 2.6f);
            if (bones != null) bones.Throw(0f, 5.5f);
            DustWall(at, reach * 0.8f);
            ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxWarDrum, at);
        }

        private static void ClawMarks(Vector3 at, Vector3 forward, float reach)
        {
            GameObject root = new GameObject("ZombieMode_BossClawMarks");
            root.transform.position = at;
            for (int i = -1; i <= 1; i++)
            {
                float spriteRadius;
                SpriteRenderer mark = BestiaryFxAtlas.Flat(root.transform, "Claw", BestiaryFxTex.BrushDryStroke, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, out spriteRadius);
                if (mark == null) break;
                Vector3 side = Vector3.Cross(Vector3.up, forward);
                mark.transform.position = at + side * (i * reach * 0.24f) + Vector3.up * (0.06f + 0.01f * i);
                mark.transform.rotation = Quaternion.LookRotation(Vector3.down, Vector3.Cross(Vector3.up, forward)) * Quaternion.Euler(0f, 0f, 180f);
                Vector3 stroke = mark.sprite.bounds.size;
                mark.transform.localScale = new Vector3(reach * (i == 0 ? 1.9f : 1.5f) / stroke.x, reach * 0.5f / stroke.y, 1f);
                ArenaTrialsFx.Tint(mark, Blood, 0.85f);
            }
            ArenaTrialsFx.Retire(root, 1.5f);
        }

        internal void End()
        {
            if (ended) return;
            ended = true;
            if (pebbles != null) pebbles.Fade();
            pebbles = null;
            ArenaTrialsFx.Retire(gameObject, kind == ZombieModeBossGround.Slam ? 1.6f : 0.8f);
        }

        private void Update()
        {
            if (ZombieModeBossGear.Paused) return;
            float dt = Time.unscaledDeltaTime;
            age += dt;
            if (ended || zone == null)
            {
                for (int i = 0; i < sprouts.Length; i++)
                    if (sprouts[i] != null) sprouts[i].transform.localScale *= Mathf.Max(0f, 1f - dt * 5f);
                End();
                return;
            }
            transform.position = zone.position;
            float appear = BossRushUI.SmoothStep(Mathf.Clamp01(age / 0.35f));
            switch (kind)
            {
                case ZombieModeBossGround.Slam:
                    ArenaTrialsFx.SetRadius(stain, radius * (0.75f + 0.35f * progress), stainRadius);
                    ArenaTrialsFx.Tint(stain, Soot, 0.40f * appear);
                    ArenaTrialsFx.Tint(rim, Soot, 0.92f * appear);
                    for (int i = 0; i < cracks.Length; i++)
                    {
                        float open = Mathf.Clamp01((progress - 0.28f * i) / 0.12f);
                        ArenaTrialsFx.Tint(cracks[i], Soot, 0.92f * open);
                        ArenaTrialsFx.Tint(glow[i], ArenaTrialsFx.EmberDeep, (0.20f + 0.75f * progress * progress) * open);
                    }
                    ArenaTrialsFx.Tint(edge, ArenaTrialsFx.EmberDeep, (0.06f + 0.26f * progress) * appear);
                    if (pebbles != null) pebbles.Stir(progress);
                    break;
                case ZombieModeBossGround.Lunge:
                    ArenaTrialsFx.SetRadius(stain, radius * (0.25f + 0.75f * progress), stainRadius);
                    ArenaTrialsFx.Tint(stain, Blood, 0.50f * appear);
                    ArenaTrialsFx.SetRadius(slick, radius * (0.35f + 0.65f * progress), slickRadius);
                    ArenaTrialsFx.Tint(slick, Blood, 0.55f * appear);
                    ArenaTrialsFx.Tint(rim, Blood, 0.92f * appear);
                    ArenaTrialsFx.Tint(edge, ArenaTrialsFx.EmberDeep, 0.18f * appear);
                    break;
                case ZombieModeBossGround.Rot:
                    ArenaTrialsFx.SetRadius(stain, radius * BogSpill * Mathf.Lerp(0.2f, 1f, BossRushUI.EaseOut(progress)), ScarRadius);
                    ArenaTrialsFx.Tint(stain, Color.white, 0.95f * appear);
                    ArenaTrialsFx.Tint(rim, BogRim, 0.92f * appear);
                    ArenaTrialsFx.Tint(edge, BogGlow, 0.24f * appear);
                    ArenaTrialsFx.Spin(stain, dt * 2.5f);
                    if (progress >= 0.9f && !bloomed) Bloom();
                    for (int i = 0; i < sprouts.Length; i++)
                    {
                        float grow = BossRushUI.SmoothStep(Mathf.Clamp01((age - 0.9f - i * 0.13f) / 0.5f));
                        sprouts[i].transform.localScale = Vector3.one * (grow * (1.05f + 0.35f * (i % 3)));
                    }
                    break;
                case ZombieModeBossGround.Trail:
                    ArenaTrialsFx.SetRadius(stain, radius * BogSpill * Mathf.Lerp(0.5f, 1f, appear), ScarRadius);
                    ArenaTrialsFx.Tint(stain, Color.white, 0.90f * appear);
                    break;
                default:
                    ArenaTrialsFx.SetRadius(stain, radius * BogSpill * Mathf.Lerp(0.3f, 1f, BossRushUI.EaseOut(Mathf.Clamp01(age / 0.45f))), ScarRadius);
                    ArenaTrialsFx.Tint(stain, CloudBog, 0.85f * appear);
                    ArenaTrialsFx.Tint(rim, CloudRim, 0.92f * appear);
                    ArenaTrialsFx.Tint(edge, CloudGlow, 0.24f * appear);
                    break;
            }
        }

        private void Bloom()
        {
            bloomed = true;
            sprouts = new GameObject[0];
            GameObject[] grown = new GameObject[6];
            float turn = UnityEngine.Random.value * 360f;
            for (int i = 0; i < grown.Length; i++)
            {
                grown[i] = ZombieModeBossGear.Copy("sprout", transform);
                Vector3 away = Quaternion.Euler(0f, turn + i * 60f + UnityEngine.Random.Range(-14f, 14f), 0f) * Vector3.forward;
                grown[i].transform.localPosition = away * radius * UnityEngine.Random.Range(0.48f, 0.86f);
                grown[i].transform.localRotation = Quaternion.Euler(0f, UnityEngine.Random.value * 360f, 0f);
                grown[i].transform.localScale = Vector3.zero;
            }
            sprouts = grown;
        }
    }
}
