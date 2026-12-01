// ============================================================================
// CharacterShellVisuals.cs - 把官方角色当受击壳时，藏起它自己的外形（照蚀日花冠 EclipseBloomBody.HideBaseRenderers）
// ============================================================================
// 自制身体（百兽志巢穴主等）挂在官方角色上：官方角色负责受击、血条、掉落与击杀记录，外形由自制身体画。
// 这里在身体装上前一次性收集壳自己的 Renderer 并关掉（粒子、线、拖尾不动，受击特效照官方）；
//   官方战争迷雾按图层显隐，不改 enabled，所以关掉后不会被迷雾重新打开。
// 只在装身体那一刻调一次，不在每帧调；壳还活着而身体被撤掉时 Restore 还原，死了的尸体外观交官方 owner。
// ============================================================================

using System;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    internal sealed class CharacterShellVisuals
    {
        private readonly List<Renderer> hidden = new List<Renderer>();
        private readonly List<bool> wasEnabled = new List<bool>();

        internal int Count { get { return hidden.Count; } }

        /// <summary>收集并关掉壳上现有的 Renderer（在挂自制身体之前调，身体自己的 Renderer 不会被收进来）。</summary>
        internal static CharacterShellVisuals Hide(CharacterMainControl shell)
        {
            var result = new CharacterShellVisuals();
            if (shell == null) return result;
            Renderer[] renderers = shell.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null || r is ParticleSystemRenderer || r is LineRenderer || r is TrailRenderer) continue;
                result.hidden.Add(r);
                result.wasEnabled.Add(r.enabled);
                r.enabled = false;
            }
            return result;
        }

        /// <summary>撤身体而壳还活着时还原；壳已倒下就不动（尸体交官方）。</summary>
        internal void Restore(CharacterMainControl shell)
        {
            if (shell != null && shell.Health != null && !shell.Health.IsDead)
                for (int i = 0; i < hidden.Count; i++) if (hidden[i] != null) hidden[i].enabled = wasEnabled[i];
            hidden.Clear();
            wasEnabled.Clear();
        }
    }
}
