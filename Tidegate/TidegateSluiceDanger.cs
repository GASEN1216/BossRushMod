using System;
using UnityEngine;

namespace BossRush
{
    /// <summary>大闸泻湖侧的吸水口。只读主角位置、给提示并报告逾期；死亡处理由会话的危险设施 owner 统一负责。</summary>
    internal sealed class TidegateSluiceDanger : IDisposable
    {
        private const float Radius = TidegateIntakeHold.Radius, Approach = 12f;
        private static readonly Color Idle = new Color(0.94f, 0.77f, 0.39f, 0.56f);
        private static readonly Color Current = new Color(1f, 0.46f, 0.13f, 0.93f);
        private static readonly Color Danger = new Color(1f, 0.17f, 0.12f, 1f);
        private readonly TidegateTide tide;
        private readonly Action<string, bool> announce;
        private readonly TidegateIntakeHold hold = new TidegateIntakeHold();
        private static readonly int IntakeId = Shader.PropertyToID("_TidegateIntake");
        private float bed, previousLake, pull, markY, sway;
        private int lastStyle;
        private Vector3 center;
        private GameObject marks;
        private LineRenderer boundary;
        // 平时围着吸口的是一圈拦污浮筒（作者工程 TidegateMovingParts.Intake，半径与 Radius 同一个数），贴水的圈只在泄水时亮。
        private Transform floats;
        // 圈外再兜一道拦污浮筒（同一份作者代码的 Boom）：闸房从镜头这边挡着圈心，水里的人先看见的是这一道。只作提示，没有碰撞，吸流范围不变。
        private Transform boomRig;
        private Transform[] boom = new Transform[0];
        private Vector3[] boomRest;   // 归位点，y 是那一处的泥面
        private float[] boomYaw;
        private const float BoomSight = 45f;
        private bool flowing, approached, heardFlow, inMarkedCore;

        internal TidegateSluiceDanger(TidegateWorld world, TidegateTide tide, Action<string, bool> announce)
        {
            this.tide = tide;
            this.announce = announce;
            if (world == null || tide == null || announce == null) return;
            try
            {
                Transform marker = world.Pois.Find(p => p != null && p.name == "POI_大闸");
                if (marker == null) throw new InvalidOperationException("找不到大闸地标");
                // 作者闸板在 Unity z=-17，坝顶从 -16 起。整圈留在泻湖；吸水时水面拧成漩涡（水面着色器读 _TidegateIntake）。
                center = marker.position + Vector3.forward * 0.2f;
                if (!world.InLagoon(center) || !world.TryGroundAt(center, out bed))
                    throw new InvalidOperationException("吸口未落在本图泻湖水床");
                previousLake = tide.LagoonLevel;
                marks = new GameObject("TidegateSluiceWarning");
                marks.transform.SetParent(world.Root.transform, false);
                markY = Math.Max(previousLake, bed) + 0.12f;
                marks.transform.position = new Vector3(center.x, markY, center.z);
                boundary = SkyIslandGroundRing.Create(marks.transform, Vector3.zero);
                if (boundary == null || !boundary.enabled) throw new InvalidOperationException("警戒圈无法绘制");
                floats = world.Root.transform.Find("Visual/VIS_Moving/IntakeFloats");
                SkyIslandGroundRing.SetShape(boundary, Radius, 0.15f, Quiet);
                if (floats != null) { Drift(previousLake, 0f); floats.gameObject.SetActive(true); }
                RigBoom(world);
            }
            catch (Exception e)
            {
                Dispose();
                Debug.LogWarning(TidegateRaidScene.LogTag + " 大闸吸口停用：" + e.Message);
            }
        }

        internal bool Tick(Vector3 playerPosition, float delta)
        {
            if (marks == null || boundary == null || !boundary.enabled || !marks.activeInHierarchy) { hold.Step(false, 0f); return false; }
            float lake = tide.LagoonLevel, before = previousLake;
            previousLake = lake;
            if (!(delta > 0f)) return false;
            bool active = TidegateIntakeHold.Flowing(tide.SluiceOpen, before, lake, tide.Level, bed, delta, flowing);
            if (active != flowing)
            {
                flowing = active;
                if (!flowing) heardFlow = false;
            }
            float dx = playerPosition.x - center.x, dz = playerPosition.z - center.z;
            float range = dx * dx + dz * dz;
            // 只在水中；人在坝面、岸上或桥上从警戒线投影经过不会被吸走。
            bool core = TidegateIntakeHold.InCore(active, range, playerPosition.y, lake, bed);
            if (range > (Approach + 3f) * (Approach + 3f)) approached = heardFlow = false;
            if (core && !inMarkedCore)
            {
                announce(L10n.T("吸水口！快横向游出漩涡，稍有迟疑就会被卷进闸底。", "Intake! Swim sideways out of the whirlpool before the undertow drags you under."), true);
                PlayAlarm();
                approached = heardFlow = true;
            }
            else if (range <= Approach * Approach && (!approached || (active && !heardFlow)))
            {
                if (active)
                {
                    announce(L10n.T("大闸正在泄水，前方暗流翻涌处是致命吸水口，沿两侧绕行！", "The sluice is discharging! That swirling water ahead is a lethal intake. Go around it!"), true);
                    PlayAlarm();
                    heardFlow = true;
                }
                else announce(floats != null
                    ? L10n.T("浮筒围着大闸的吸水口。泻湖放水时，圈里的暗流能要命。", "Those floats ring the sluice intake. When the lagoon drains, the current inside is deadly.")
                    : L10n.T("大闸警戒线：泻湖放水时，这个圈里会形成致命吸流。", "Sluice warning: when the lagoon drains, the current inside this ring is deadly."), false);
                approached = true;
            }
            // 第一次在工作中的吸口旁至少能看 2.5 秒水纹与横游提示，才开始 4 秒连续暴露。
            inMarkedCore = core;
            bool training = hold.Teach(active && range <= Approach * Approach, delta);
            bool fatal = hold.Step(core && !training, delta);
            DrawIntake(lake, delta, range, core, active);
            return fatal;
        }

        // 浮筒与水面同高，倒下后不再推进卷入计时、预警与伤害。
        internal void TickFloats(Vector3 at, float delta)
        {
            if (marks == null || boundary == null || !boundary.enabled || !marks.activeInHierarchy || !(delta > 0f)) return;
            float lake = tide.LagoonLevel;
            flowing = TidegateIntakeHold.Flowing(tide.SluiceOpen, previousLake, lake, tide.Level, bed, delta, flowing);
            previousLake = lake;
            float dx = at.x - center.x, dz = at.z - center.z;
            DrawIntake(lake, delta, dx * dx + dz * dz, false, flowing);
        }

        private void DrawIntake(float lake, float delta, float range, bool core, bool active)
        {
            float y = Math.Max(lake, bed) + 0.12f;
            if (Math.Abs(markY - y) > 0.01f)
            {
                markY = y;
                marks.transform.position = new Vector3(center.x, y, center.z);
            }
            int style = core ? 2 : active ? 1 : 0;
            if (core || style != lastStyle)
            {
                lastStyle = style;
                SkyIslandGroundRing.SetShape(boundary, Radius, core ? 0.18f + 0.18f * Mathf.Clamp01(hold.Held / TidegateIntakeHold.WarningSeconds) : 0.15f,
                    core ? Danger : active ? Current : Quiet);
            }
            float want = active ? 1f : 0f;
            if (pull != want || active)
            {
                pull = Mathf.MoveTowards(pull, want, delta / (active ? 1.2f : 2f));
                Shader.SetGlobalVector(IntakeId, new Vector4(center.x, lake, center.z, pull));
            }
            Drift(lake, delta);
            if (range < BoomSight * BoomSight) DriftBoom(lake);
        }

        private Color Quiet { get { return floats != null ? Color.clear : Idle; } }

        /// <summary>浮筒跟着泻湖水位升降，平时轻轻晃；开闸后被水拽着，晃得更急更歪。水放干就搁在泥上不动。</summary>
        private void Drift(float lake, float delta)
        {
            if (floats == null) return;
            sway += delta * (0.9f + 2.6f * pull);
            float swing = Mathf.Clamp01((lake - bed) / 0.3f) * (1f + 2.2f * pull);
            floats.SetPositionAndRotation(new Vector3(center.x, Math.Max(lake, bed) + Mathf.Sin(sway * 1.3f) * 0.014f * swing, center.z),
                Quaternion.Euler(Mathf.Sin(sway * 1.1f) * 0.8f * swing, Mathf.Sin(sway * 0.37f) * 3f * swing, Mathf.Cos(sway * 0.83f) * 0.8f * swing));
        }

        private void RigBoom(TidegateWorld world)
        {
            boomRig = world.Root.transform.Find("Visual/VIS_Moving/IntakeBoom");
            if (boomRig == null) return;
            boomRig.SetPositionAndRotation(new Vector3(center.x, 0f, center.z), Quaternion.identity);
            int count = boomRig.childCount;
            boomRest = new Vector3[count];
            boomYaw = new float[count];
            var rigged = new Transform[count];
            for (int i = 0; i < count; i++)
            {
                Transform one = rigged[i] = boomRig.GetChild(i);
                Vector3 at = one.position;
                float mud;
                boomRest[i] = new Vector3(at.x, world.TryGroundAt(new Vector3(at.x, bed + 1f, at.z), out mud) ? mud : bed, at.z);
                boomYaw[i] = one.eulerAngles.y;
            }
            boom = rigged;
            DriftBoom(previousLake);
            boomRig.gameObject.SetActive(true);
        }

        /// <summary>浮筒线跟着水走：平时一只只轻轻起伏；开闸后中段被往吸口拽，绷着打颤。水放干就各自搁在泥上。</summary>
        private void DriftBoom(float lake)
        {
            for (int i = 0; i < boom.Length; i++)
            {
                Vector3 rest = boomRest[i];
                float afloat = Mathf.Clamp01((lake - rest.y) / 0.3f), taut = Mathf.Sin(Mathf.PI * (i + 0.5f) / boom.Length) * pull * afloat;
                rest.x += (center.x - rest.x) * taut * 0.10f + Mathf.Sin(sway * 2.1f + i * 0.9f) * taut * 0.05f;
                rest.z += (center.z - rest.z) * taut * 0.16f;
                rest.y = Math.Max(lake, rest.y) + Mathf.Sin(sway * 1.25f + i * 0.85f) * 0.022f * afloat * (1f + pull);
                boom[i].SetPositionAndRotation(rest, Quaternion.Euler(Mathf.Sin(sway + i * 1.3f) * 2f * afloat, boomYaw[i], Mathf.Sin(sway * 0.9f + i * 1.7f) * 5f * afloat * (1f + pull)));
            }
        }

        private void PlayAlarm()
        {
            SkyIslandBossSfx.Play(marks.transform, SkyIslandBossCue.Telegraph, marks.transform.position);
        }

        public void Dispose()
        {
            // 正常离图是场景先卸载，这时 marks 已经没了：水面的漩涡要不带条件清掉，否则下一趟闸关着也转。
            Shader.SetGlobalVector(IntakeId, Vector4.zero);
            if (marks != null) { marks.SetActive(false); UnityEngine.Object.Destroy(marks); }
            if (floats != null) floats.gameObject.SetActive(false);
            if (boomRig != null) boomRig.gameObject.SetActive(false);
            marks = null;
            boundary = null;
            floats = null;
            boomRig = null;
            boom = new Transform[0];
        }
    }
}
