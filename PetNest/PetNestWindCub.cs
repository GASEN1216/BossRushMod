// 岚使血脉只借原模型分件，碰撞与战斗全由随行幼体接管。不生成首领、触发战斗或登记击杀。
using System;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    internal sealed class PetNestWindCub : MonoBehaviour
    {
        private StormEnvoyKind kind;
        private Transform skin;
        private Transform[] parts;
        private CharacterMainControl actor;
        private CharacterShellVisuals hidden;
        private int leases;
        private float enter, check;
        private bool inside;

        internal static StormEnvoyKind Kind(string lineage)
        {
            for (int i = 0; i < StormEnvoyRules.Count; i++)
            {
                StormEnvoyKind k = (StormEnvoyKind)i;
                if (lineage == StormEnvoyHost.DenOf(k).NameKey) return k;
            }
            return StormEnvoyKind.None;
        }

        internal static void Register(Dictionary<string, PetNestLineageInfo> entries)
        {
            for (int i = 0; i < StormEnvoyRules.Count; i++)
            {
                var den = StormEnvoyHost.DenOf((StormEnvoyKind)i);
                entries[den.NameKey] = new PetNestLineageInfo
                {
                    LineageKey = den.NameKey,
                    DisplayName = L10n.T(den.NameCN, den.NameEN),
                    Element = i == 0 ? ElementTypes.ghost : i == 1 ? ElementTypes.fire : ElementTypes.space,
                    ModelScale = PetNestTuning.DefaultCubModelScale, IsBeast = true
                };
            }
        }

        // 角色在穿戴完毕时还没激活。加载失败也要立即归还已经取得的模型租约。
        internal void Bind(CharacterMainControl owner, StormEnvoyKind which)
        {
            actor = owner;
            kind = which;
            try
            {
                StormEnvoyRig rig = StormEnvoyRig.Of(kind);
                // 幼崽只挂一节小车厢，车头、煤斗和车厢分别沿纵向排布。
                int n = kind == StormEnvoyKind.Derail ? 3 : rig.Files.Length;
                parts = new Transform[n];
                var materials = new Material[n];
                hidden = CharacterShellVisuals.Hide(actor);
                skin = new GameObject("PetNest_WindCub").transform;
                skin.SetParent(transform, false);
                skin.localScale = Vector3.one * (kind == StormEnvoyKind.Anchor ? .17f : .15f);
                for (int i = 0; i < n; i++)
                {
                    var template = BestiaryBodyAssets.AcquireFile(StormEnvoyBody.Folder + StormEnvoyRules.Ids[(int)kind] + "/" + rig.Files[i] + ".brcm");
                    leases++;
                    Transform part = parts[i] = new GameObject(rig.Files[i]).transform;
                    part.SetParent(rig.Parent[i] < 0 ? skin : parts[rig.Parent[i]], false);
                    part.localPosition = rig.At[i];
                    if (kind == StormEnvoyKind.Derail) part.localPosition = Vector3.forward * (i == 0 ? 2.2f : i == 1 ? 1f : -3.1f);
                    part.gameObject.AddComponent<MeshFilter>().sharedMesh = template.GetComponentInChildren<MeshFilter>(true).sharedMesh;
                    var mat = materials[i] = rig.Skin[i] == i
                        ? template.GetComponentInChildren<MeshRenderer>(true).sharedMaterial : materials[rig.Skin[i]];
                    var renderer = part.gameObject.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial = mat;
                    StormFx.Shadow(renderer);
                }
                ModEntityFogVisibility.Attach(skin.gameObject, actor.transform);
                Pose(0f, 0f);
            }
            catch
            {
                Release();
                throw;
            }
        }

        private void LateUpdate()
        {
            if (skin == null || !actor) return;
            float now = Time.time;
            if (now >= check)
            {
                check = now + .22f;
                bool next = StormSurgeRuntime.InMovingEye(transform.position);
                if (next && !inside)
                {
                    enter = now;
                    if (kind == StormEnvoyKind.Anchor)
                        BestiaryAbilityFx.Splash(transform.position, BestiaryFxStyle.Water);
                }
                inside = next;
            }
            float age = now - enter;
            float beat = inside && age < 2.6f ? Mathf.Sin(Mathf.PI * age / 2.6f) : 0f;
            Pose(now, beat);
        }

        private void Pose(float now, float beat)
        {
            float roll = Mathf.Sin(now * 3.6f);
            switch (kind)
            {
                case StormEnvoyKind.Anchor:
                    skin.localPosition = Vector3.up * (.025f * roll - beat * .18f);
                    skin.localRotation = Quaternion.Euler(beat * 24f, 0f, roll * 3f);
                    parts[2].localRotation = Quaternion.Euler(roll * 9f, 0f, -beat * 16f);
                    parts[4].localRotation = Quaternion.Euler(-roll * 11f, 0f, beat * 13f);
                    break;
                case StormEnvoyKind.Derail:
                    // 小车厢先向前溜，车头随后赶上。整个表演受跟随角色约束。
                    Vector3 chase = Quaternion.Euler(0f, now * 185f, 0f) * Vector3.forward * beat;
                    skin.localPosition = chase * .35f;
                    parts[0].localRotation = Quaternion.Euler(roll * 2f, 0f, 0f);
                    parts[2].localPosition = Vector3.back * (3.1f + beat * 1.25f)
                        + Vector3.right * (roll * .3f + beat * Mathf.Sin(now * 7f) * 1.2f);
                    parts[2].localRotation = Quaternion.Euler(0f, roll * (4f + beat * 12f), 0f);
                    break;
                default:
                    skin.localPosition = Vector3.up * (.47f + beat * .52f + roll * .04f);
                    skin.localRotation = Quaternion.Euler(-12f * beat, 0f, roll * 5f);
                    float flap = -12f + roll * 11f + beat * 38f;
                    parts[2].localRotation = Quaternion.Euler(0f, 0f, flap);
                    parts[3].localRotation = Quaternion.Euler(0f, 0f, -flap);
                    break;
            }
        }

        private void OnDisable() { inside = false; check = 0f; }
        private void OnDestroy() { Release(); }
        internal void Release()
        {
            try
            {
                if (skin != null) Destroy(skin.gameObject);
                skin = null;
                if (hidden != null && actor != null) hidden.Restore(actor);
            }
            catch (Exception e) { ModBehaviour.DevLog("[PetNest] 幼崽收场失败 " + e.Message); }
            finally
            {
                hidden = null;
                for (; leases > 0; leases--) BestiaryBodyAssets.Release();
            }
        }
    }
}
