using System;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// 道钉工甩出去的那把大锤：网格照他手里那件抄一份（只抄网格与材质，不带脚本、碰撞和物品），打着旋贴地飞过去，锤头朝下斜插在尽头，等他来拔。
    /// 他倒下、走不过来或换图：在原地留几秒再沉下去。飞到哪儿、打没打中归 <see cref="LastShiftSpiker"/>，这里只管样子。
    /// 挂在站场世界根下，离图一起收走；插着等人的时候不跑 Update。
    /// </summary>
    internal sealed class LastShiftSledge : MonoBehaviour
    {
        /// <summary>官方大锤手持件（2026-12-25 离线量过）：握点在原点，锤柄沿 +Y、锤头在 +Y 那头，中点离握点 0.26 米，中点到锤头顶 0.47 米。</summary>
        private const float Middle = .26f, HeadEnd = .47f;
        /// <summary>贴地飞多高、一路转几圈、最后几成开始往下扎；扎进地里多深、锤柄往来路歪多少度。</summary>
        private const float Hover = .48f, Turns = 2.25f, Dive = .8f, Buried = .14f, Tilt = 27f;
        private const float StaySeconds = 4f, SinkSeconds = 1.4f, SinkMeters = 1.1f;

        private Vector3 from, spot, dir;
        private float height, abandonedAt, flown;

        /// <summary>锤头扎住的那一点（地面）。</summary>
        internal Vector3 Spot { get { return spot; } }

        /// <summary>照 <paramref name="held"/> 抄一把，从 <paramref name="start"/> 飞向 <paramref name="end"/>（两头都是地面点）。没有可抄的网格返回 null。</summary>
        internal static LastShiftSledge Throw(GameObject held, Transform parent, Vector3 start, Vector3 end)
        {
            if (held == null) return null;
            GameObject root = null;
            try
            {
                root = new GameObject("LastShiftSledge");
                root.transform.SetParent(parent, false);
                float scale = held.transform.lossyScale.y;
                int copied = 0;
                foreach (MeshRenderer part in held.GetComponentsInChildren<MeshRenderer>(false))
                {
                    MeshFilter filter = part.GetComponent<MeshFilter>();
                    if (filter == null || filter.sharedMesh == null || !part.enabled) continue;
                    Transform copy = new GameObject(part.name).transform;
                    copy.SetParent(root.transform, false);
                    // 相对手持件原点的摆位照抄，再整体挪半把锤：转起来绕着中点转。
                    copy.localPosition = (held.transform.InverseTransformPoint(part.transform.position) - Vector3.up * Middle) * scale;
                    copy.localRotation = Quaternion.Inverse(held.transform.rotation) * part.transform.rotation;
                    copy.localScale = part.transform.lossyScale;
                    copy.gameObject.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                    copy.gameObject.AddComponent<MeshRenderer>().sharedMaterials = part.sharedMaterials;
                    copied++;
                }
                if (copied == 0) { Destroy(root); return null; }
                var sledge = root.AddComponent<LastShiftSledge>();
                sledge.enabled = false;
                sledge.from = start;
                sledge.spot = end;
                Vector3 flat = end - start;
                flat.y = 0f;
                sledge.dir = flat.sqrMagnitude > .01f ? flat.normalized : Vector3.forward;
                sledge.height = HeadEnd * scale - Buried;
                sledge.Fly(0f);
                return sledge;
            }
            catch (Exception e)
            {
                if (root != null) Destroy(root);
                ModBehaviour.DevLog(LastShiftRaidScene.LogTag + " 飞出去的大锤没抄成（这一下只有道砟）：" + e.Message);
                return null;
            }
        }

        /// <summary>飞到几成：先横着打旋，最后一截立起来、锤头朝下扎进地里。</summary>
        internal void Fly(float k)
        {
            k = Mathf.Clamp01(k);
            flown = k;
            float dive = BossRushUI.SmoothStep(Mathf.Clamp01((k - Dive) / (1f - Dive)));
            Vector3 at = Vector3.Lerp(from, spot, k);
            at.y += Mathf.Lerp(Hover, height, dive);
            Quaternion spinning = Quaternion.AngleAxis(360f * Turns * Mathf.Min(k, Dive) / Dive, Vector3.up) * Quaternion.LookRotation(Vector3.up, dir);
            Quaternion planted = Quaternion.AngleAxis(-Tilt, Vector3.Cross(Vector3.up, dir)) * Quaternion.LookRotation(dir, Vector3.down);
            transform.SetPositionAndRotation(at, Quaternion.Slerp(spinning, planted, dive));
        }

        /// <summary>他拔走了。</summary>
        internal void Take() { Destroy(gameObject); }

        /// <summary>没人来拔了：还在半路就照原来的快慢飞完，扎住以后留几秒，慢慢沉下去。</summary>
        internal void Abandon()
        {
            if (enabled) return;
            abandonedAt = Time.time;
            enabled = true;
        }

        private void Update()
        {
            if (flown < 1f)
            {
                Fly(flown + Time.deltaTime / LastShiftSpiker.Flight);
                if (flown >= 1f) LastShiftSpiker.Land(spot);
                abandonedAt = Time.time;
                return;
            }
            float age = Time.time - abandonedAt - StaySeconds;
            if (age < 0f) return;
            transform.position += Vector3.down * (SinkMeters / SinkSeconds * Time.deltaTime);
            if (age >= SinkSeconds) Destroy(gameObject);
        }
    }
}
