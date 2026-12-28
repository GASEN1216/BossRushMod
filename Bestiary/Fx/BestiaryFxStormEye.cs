using UnityEngine;

namespace BossRush
{
    // 使用同一套共享材质，螺旋与碎叶只生成一次。风眼消散时随父物件一起释放。
    internal sealed class BestiaryFxStormEye : MonoBehaviour
    {
        private Transform column;
        private LineRenderer ring, line;
        private SpriteRenderer kite;
        private Transform player;
        private bool tied, pinned;
        private float radius;
        private readonly Vector3[] rim = new Vector3[81], thread = new Vector3[5];
        private Vector3 goal;

        internal static BestiaryFxStormEye Create()
        {
            var v = new GameObject("StormEyeWind").AddComponent<BestiaryFxStormEye>();
            v.column = new GameObject("Draft").transform;
            v.column.SetParent(v.transform, false);
            var spiral = new Vector3[36];
            var blade = new Vector3[3];
            for (int j = 0; j < 5; j++)
            {
                var curl = BestiaryAbilityFx.ViewLine(v.column, "Spiral", 36);
                if (curl == null) continue;
                curl.useWorldSpace = false;
                curl.startWidth = 0.08f;
                curl.endWidth = 1.4f;
                curl.startColor = new Color(0.38f, 0.85f, 0.88f, 0.46f);
                curl.endColor = new Color(0.78f, 0.85f, 0.98f, 0.03f);
                for (int i = 0; i < 36; i++)
                {
                    float h = i / 35f, angle = j * 1.256637f + 10f * h;
                    float reach = 1.1f + h * h * 5.6f;
                    spiral[i] = new Vector3(Mathf.Cos(angle) * reach, 0.5f + h * 21f, Mathf.Sin(angle) * reach);
                }
                curl.SetPositions(spiral);
            }
            // 长短交错的叶片绕柱盘旋，外缘留出连续通透的射界。
            for (int i = 0; i < 16; i++)
            {
                var leaf = BestiaryAbilityFx.ViewLine(v.column, "Leaf", 3);
                if (leaf == null) continue;
                float a = i * 2.4f, d = 1.5f + (i % 5) * 0.56f;
                Vector3 at = new Vector3(d * Mathf.Cos(a), 0.6f + (i * 7 % 17) * 0.61f, d * Mathf.Sin(a));
                Vector3 dir = new Vector3(-Mathf.Sin(a), 0.32f, Mathf.Cos(a));
                leaf.useWorldSpace = false;
                leaf.startWidth = 0.17f;
                leaf.endWidth = 0.015f;
                leaf.startColor = new Color(0.82f, 0.66f, 0.29f, 0.69f);
                leaf.endColor = new Color(0.42f, 0.8f, 0.59f, 0.05f);
                blade[0] = at;
                blade[1] = at + dir * 0.3f + Vector3.up * 0.1f;
                blade[2] = at + dir * (0.61f + 0.11f * (i % 4));
                leaf.SetPositions(blade);
            }
            v.ring = BestiaryAbilityFx.ViewLine(v.transform, "Windward", 81);
            if (v.ring != null)
            {
                v.ring.startWidth = v.ring.endWidth = 0.28f;
                v.ring.useWorldSpace = false;
            }
            return v;
        }

        internal void Move(Vector3 center, float size, bool greater, bool tethered, bool anchored, Transform who)
        {
            goal = center;
            player = who;
            tied = tethered;
            pinned = anchored;
            if (radius == 0f || (goal - transform.position).sqrMagnitude > 900f) transform.position = goal;
            if (ring != null && !Mathf.Approximately(size, radius))
            {
                ring.startColor = ring.endColor = greater ? new Color(1f, 0.68f, 0.25f, 0.66f) : new Color(0.37f, 0.88f, 0.96f, 0.52f);
                for (int i = 0; i <= 80; i++)
                {
                    float a = i * Mathf.PI / 40f;
                    rim[i] = new Vector3(size * Mathf.Cos(a), 0.42f, size * Mathf.Sin(a));
                }
                ring.SetPositions(rim);
            }
            radius = size;
            if ((tied || pinned) && kite == null)
            {
                var sprite = ModItemIcons.ForType(BossRushItemIds.StormKite);
                if (sprite == null) return;
                kite = new GameObject("StormKite").AddComponent<SpriteRenderer>();
                kite.transform.SetParent(transform, false);
                kite.sprite = sprite;
                kite.transform.localScale = Vector3.one * (2.2f / Mathf.Max(0.1f, sprite.bounds.size.x));
                line = BestiaryAbilityFx.ViewLine(transform, "KiteLine", 5);
                if (line != null)
                {
                    line.startWidth = line.endWidth = 0.057f;
                    line.startColor = line.endColor = new Color(1f, 0.87f, 0.56f, 0.95f);
                }
            }
        }

        private void Update()
        {
            if (player == null || Time.deltaTime <= 0f) return;
            transform.position = Vector3.MoveTowards(transform.position, goal, Time.deltaTime * 28f);
            float phase = Time.time;
            column.localRotation = Quaternion.Euler(0f, phase * -86f, 0f);
            if (kite == null) return;
            Vector3 from = (tied ? player.position : transform.position) + Vector3.up * (tied ? 0.95f : 0.35f);
            Vector3 to = transform.position + new Vector3(1.65f + Mathf.Sin(phase) * 0.42f, 3.55f + Mathf.Cos(phase * 2f) * 0.22f, 0.4f);
            kite.transform.position = to;
            Camera camera = Camera.main;
            if (camera != null) kite.transform.rotation = camera.transform.rotation * Quaternion.Euler(0, 0, Mathf.Sin(phase * 2f) * 9f);
            if (line == null) return;
            for (int i = 0; i < 5; i++)
            {
                float t = i * 0.25f;
                thread[i] = Vector3.Lerp(from, to, t) + Vector3.down * (t * (1f - t));
            }
            line.SetPositions(thread);
        }
    }
}
