// ============================================================================
// MoonsquallSet.cs - 月岚盔 + 月岚甲：胸口那轮月亮，隔一阵满一次；满的时候挨打，月光把身边的人和子弹推开
// ============================================================================
// 只推开，不减伤：八级、生命、承伤都写在两件本身上。穿没穿齐由套装管理器（SetBonusManager）按装备槽变化告诉这里。
// 没穿齐时不订阅、不更新；脱下、死亡、切图立刻收掉。
// ============================================================================

using System;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    internal sealed class MoonsquallSet
    {
        private readonly List<StormArmsTarget> near = new List<StormArmsTarget>(24);
        private CharacterMainControl who;
        private GameObject root;
        private SpriteRenderer disc, halo;
        /// <summary>月岚甲胸口那块圆牌离护甲挂点多远（实机量的）：略偏右，贴着牌面往前一点。</summary>
        private static readonly Vector3 Plate = new Vector3(0.061f, 0.035f, 0.33f);
        private float full;
        private bool listening;

        /// <summary>给实测读的：穿齐没有、月亮几成满、推开过几回。</summary>
        internal bool Worn { get { return who != null; } }
        internal float Moon { get { return Mathf.Clamp01(full); } }
        internal int Bursts;

        internal void Refresh(CharacterMainControl character, bool worn)
        {
            if (!worn || character == null) { Clear(); return; }
            if (who == character) return;
            Clear();
            who = character;
            full = 0f;
            Listen(true);
        }

        internal void Clear()
        {
            Listen(false);
            who = null;
            if (root != null) UnityEngine.Object.Destroy(root);
            root = null;
            disc = halo = null;
        }

        private void Listen(bool on)
        {
            if (listening == on) return;
            listening = on;
            if (on) Health.OnHurt += OnHurt;
            else Health.OnHurt -= OnHurt;
        }

        internal void Frame(float dt)
        {
            if (ReferenceEquals(who, null)) return;
            if (who == null || who.Health == null || who.Health.IsDead) { Clear(); return; }
            LevelManager level = LevelManager.Instance;
            bool raid = level != null && !level.IsBaseLevel;
            bool was = full >= 1f;
            if (raid) full = Mathf.Min(1f, full + dt / StormArmsRules.MoonFull);
            if (raid && !was && full >= 1f) BossSignatureFx.Sound(BossRushInkSkin.SfxBellDing, who.transform.position);
            Glow(raid);
        }

        private void Glow(bool raid)
        {
            if (!raid) { if (root != null) root.SetActive(false); return; }
            if (root == null)
            {
                root = new GameObject("BossRush_MoonsquallMoon");
                Sprite soft = BossRushFxKit.GetSoftCircleSprite();
                halo = BossSignatureFx.Board(root.transform, "Halo", soft, BossRushFxBlend.Additive, BossRushFxKit.GainSoft);
                disc = BossSignatureFx.Board(root.transform, "Disc", soft, BossRushFxBlend.Additive, BossRushFxKit.GainBright);
            }
            if (!root.activeSelf) root.SetActive(true);
            bool bright = full >= 1f;
            float breath = bright ? 0.85f + 0.15f * Mathf.Sin(Time.time * 2.2f) : 0.35f * full;
            Quaternion view = BossSignatureFx.ViewRotation();
            Transform chest = who.characterModel != null ? who.characterModel.ArmorSocket : null;
            root.transform.position = chest != null ? chest.TransformPoint(Plate) : who.transform.position + Vector3.up * 0.5f;
            BossSignatureFx.Face(halo, view, 0.8f, 0.8f, BossSignatureFx.MoonWhite, 0.55f * breath);
            // 月亮从一弯长到满
            BossSignatureFx.Face(disc, view, 0.34f * Mathf.Lerp(0.25f, 1f, full), 0.34f, BossSignatureFx.MoonWhite, 1.2f * breath);
        }

        private void OnHurt(Health hurt, DamageInfo info)
        {
            if (who == null || !ReferenceEquals(hurt, who.Health) || full < 1f || info.isFromBuffOrEffect || info.finalDamage <= 0f || hurt.IsDead) return;
            try { Burst(); }
            catch (Exception e) { ModBehaviour.DevLog("[StormArms] [WARNING] 月岚套: " + e.Message); }
        }

        private void Burst()
        {
            full = 0f;
            Bursts++;
            Vector3 at = who.transform.position;
            StormArmsCombat.Around(who, at, StormArmsRules.MoonBurst, near);
            for (int i = 0; i < near.Count; i++)
            {
                Vector3 away = StormArmsCombat.Flat(near[i].At - at);
                float d = away.magnitude;
                if (d > StormArmsRules.MoonBurst || StormArmsCombat.Walled(at, near[i].Middle)) continue;
                StormArmsCombat.Shove(near[i], (d > 0.1f ? away / d : StormFx.AnyDir()) * StormArmsRules.MoonPush * Mathf.Lerp(1f, 0.5f, d / StormArmsRules.MoonBurst), StormArmsRules.MoonThrow);
            }
            StormArmsCombat.Blow(who, at, StormArmsRules.MoonBurst, who.CurrentAimDirection, 180f, null);
            CoopBulletBlow.Ask(CoopBulletBlow.Moon, Vector3.forward);
            BossFxBrushWave.Launch(at, StormArmsRules.MoonBurst, BossSignatureFx.MoonWhite, 0.8f);
            BossRushFxKit.PlayBurst(at + Vector3.up, BossRushFxKit.Glint(BossSignatureFx.MoonWhite, 4f, 0.2f));
            BossSignatureFx.Sound(BossRushInkSkin.SfxBellHum, at);
            DragonKingFxShared.Shake(at, 0.3f);
        }
    }
}
