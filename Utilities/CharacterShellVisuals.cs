// ============================================================================
// CharacterShellVisuals.cs - 把官方角色当受击壳时，藏起它自己的外形（照蚀日花冠 EclipseBloomBody.HideBaseRenderers）
// ============================================================================
// 自制身体（百兽志巢穴主等）挂在官方角色上：官方角色负责受击、血条、掉落与击杀记录，外形由自制身体画。
// 这里在身体装上前一次性收集壳自己的 Renderer 并关掉（粒子、线、拖尾不动，受击特效照官方）；
//   官方战争迷雾按图层显隐，不改 enabled，所以关掉后不会被迷雾重新打开。
// 只在装身体那一刻调一次，不在每帧调；壳还活着而身体被撤掉时 Restore 还原，死了的尸体外观交官方 owner。
// 判定也跟着外形走：官方爆头球挂在藏起来的模型头盔插槽下，会跟着看不见的头转，打看得见的头反而不算爆头；
//   MoveHead 把它挪到自制身体看得见的头上，FitCapsule 把受击胶囊挪到看得见的身体上；Restore / ReturnHitboxes 放回原处。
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

        private HeadCollider head;
        private Transform headHome;
        private Vector3 headHomePosition, headHomeScale;
        private Quaternion headHomeRotation;
        private CapsuleCollider capsule;
        private Vector3 capsuleCenter;
        private float capsuleRadius;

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

        /// <summary>
        /// 官方爆头球挪到 anchor 下，球心落在世界坐标 center、世界半径 radius（anchor 跟着看得见的头走）。
        /// 壳没有爆头球（模型没头盔插槽）就不动；可重复调，第一次记下原来的插槽与位置。
        /// </summary>
        internal void MoveHead(CharacterMainControl shell, Transform anchor, Vector3 center, float radius)
        {
            if (shell == null || anchor == null || radius <= 0f) return;
            if (head == null)
            {
                Transform socket = shell.characterModel != null ? shell.characterModel.HelmatSocket : null;
                head = socket != null ? socket.GetComponentInChildren<HeadCollider>(true) : null;
                if (head == null) return;
                headHome = head.transform.parent;
                headHomePosition = head.transform.localPosition;
                headHomeRotation = head.transform.localRotation;
                headHomeScale = head.transform.localScale;
            }
            SphereCollider sphere = head.GetComponentInChildren<SphereCollider>(true);
            if (sphere == null || sphere.radius <= 0f) return;
            Transform t = head.transform;
            t.SetParent(anchor, false);
            t.localRotation = Quaternion.identity;
            t.localScale = Vector3.one;
            float now = sphere.radius * MaxAxis(sphere.transform.lossyScale);
            if (now > 1e-5f) t.localScale = Vector3.one * (radius / now);
            t.position += center - sphere.transform.TransformPoint(sphere.center);
        }

        /// <summary>受击胶囊（壳的 mainDamageReceiver）水平挪到看得见的身体中心 center、世界半径 radius；高度不动。</summary>
        internal void FitCapsule(CharacterMainControl shell, Vector3 center, float radius)
        {
            if (shell == null || shell.mainDamageReceiver == null || radius <= 0f) return;
            if (capsule == null)
            {
                capsule = shell.mainDamageReceiver.GetComponent<CapsuleCollider>();
                if (capsule == null) return;
                capsuleCenter = capsule.center;
                capsuleRadius = capsule.radius;
            }
            Transform t = capsule.transform;
            Vector3 local = t.InverseTransformPoint(center);
            capsule.center = new Vector3(local.x, capsuleCenter.y, local.z);
            float scale = Mathf.Max(1e-4f, Mathf.Max(Mathf.Abs(t.lossyScale.x), Mathf.Abs(t.lossyScale.z)));
            capsule.radius = radius / scale;
        }

        /// <summary>爆头球放回原来的头盔插槽、胶囊还原（插槽已随尸体销毁就不管）。幂等。</summary>
        internal void ReturnHitboxes()
        {
            if (head != null && headHome != null)
            {
                Transform t = head.transform;
                t.SetParent(headHome, false);
                t.localPosition = headHomePosition;
                t.localRotation = headHomeRotation;
                t.localScale = headHomeScale;
            }
            head = null;
            headHome = null;
            if (capsule != null)
            {
                capsule.center = capsuleCenter;
                capsule.radius = capsuleRadius;
            }
            capsule = null;
        }

        private static float MaxAxis(Vector3 v) { return Mathf.Max(Mathf.Abs(v.x), Mathf.Max(Mathf.Abs(v.y), Mathf.Abs(v.z))); }

        /// <summary>撤身体而壳还活着时还原；壳已倒下就不动（尸体交官方）。判定（爆头球、胶囊）一律放回。</summary>
        internal void Restore(CharacterMainControl shell)
        {
            ReturnHitboxes();
            if (shell != null && shell.Health != null && !shell.Health.IsDead)
                for (int i = 0; i < hidden.Count; i++) if (hidden[i] != null) hidden[i].enabled = wasEnabled[i];
            hidden.Clear();
            wasEnabled.Clear();
        }
    }
}
