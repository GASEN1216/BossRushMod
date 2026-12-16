using System;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class MoonwatchSession
    {
        private static readonly int[] StoryBits = { 1, 2, 4, 16 };
        private static readonly string[] Descriptions = { "ST-04", "ST-06", "ST-07", "ST-09" };
        private readonly List<Transform> clues = new List<Transform>();
        private MoonwatchStory Story { get { return MoonwatchRuntimeModule.Story; } }

        private static string ClueName(int i)
        {
            switch (i)
            {
                case 0: return MoonwatchText.Line("ST-03");
                case 1: return MoonwatchText.Line("ST-05");
                case 2: return L10n.T("没剪的最后一卷", "Uncut Final Reel");
                default: return MoonwatchText.Line("ST-08");
            }
        }

        private bool readGauge;

        private void BindClues()
        {
            var gauge = root.transform.Find("Markers/Clue/water_gauge");
            if (!gauge)
            {
                // 5.2 隔离实测包没有水尺节点，只沿用旧交互点。
                gauge = new GameObject("StaffGauge").transform;
                gauge.SetParent(root.transform, false);
                gauge.position = root.transform.Find("Markers/POI/flood").position + new Vector3(-2, 0, -3);
            }
            var reader = MoonwatchDevices.Bind(gauge, 2f, () => L10n.T("看水尺", "Read Gauge"),
                () => IsReady && region == "main" && !readGauge, () =>
                {
                    readGauge = true;
                    Status(L10n.T("水尺上的红漆刻度被水泡得发白，水线卡在「警戒」下面一拃。", "The red marks on the staff gauge are bleached by the water; the waterline sits a hand's width below \"Alert\"."), false);
                });
            // 坝墙挡住零线。检视时放大原尺下端的一米，仍由局内 HUD 控制显隐与销毁。
            var face = gauge.Find("moonwatch_water_gauge");
            var paint = face ? face.GetComponent<Renderer>() : null;
            if (paint && paint.sharedMaterial && paint.sharedMaterial.HasProperty("_BaseMap") && hud?.OverlayRoot)
            {
                var texture = paint.sharedMaterial.GetTexture("_BaseMap");
                UnityEngine.UI.RawImage detail = null;
                reader.Operating = reading =>
                {
                    if (!reading)
                    {
                        if (detail) detail.gameObject.SetActive(false);
                        return;
                    }
                    if (!texture || !hud?.OverlayRoot) return;
                    if (!detail)
                    {
                        var anchor = new Vector2(.34f, .54f);
                        var image = ZombieModeUIHelper.CreateRect("MoonwatchGaugeDetail", hud.OverlayRoot,
                            anchor, anchor, Vector2.zero, new Vector2(72, 384), new Vector2(.5f, .5f));
                        detail = image.AddComponent<UnityEngine.UI.RawImage>();
                        detail.raycastTarget = false;
                        detail.texture = texture;
                        detail.uvRect = new Rect(0, 0, 1, .25f);
                    }
                    detail.gameObject.SetActive(true);
                };
            }
            // layout.js 的三处固定线索及队长办公室柜。只创建交互点，原物和碰撞均由场景提供。
            Vector3[] sites = { new Vector3(170, 4, 27), new Vector3(66, 4, 62),
                new Vector3(103, 4, 101), new Vector3(104, 4, 109.5f) };
            for (int i = 0; i < sites.Length; i++)
            {
                int index = i;
                Vector3 site = sites[i];
                float ground;
                if (!world.TryGroundAt(site, out ground)) throw new InvalidOperationException("线索地坪 " + i);
                Transform anchor = new GameObject("Clue" + i).transform;
                anchor.SetParent(root.transform, false);
                anchor.position = new Vector3(site.x, ground, site.z);
                clues.Add(anchor);
                MoonwatchDevices.Bind(anchor, 1, () => ClueName(index),
                    () => IsReady && region == "main" && Story.Visible(StoryBits[index]), () => ReadClue(index));
            }
            BindBlackboards();
        }

        private void BindBlackboards()
        {
            // 两块板是场景里的复用件（5.6），交互点就用导出标记，标记站在板前约 0.8 m。
            MoonwatchDevices.Bind(root, "Interact/attendance_board", 0f, () => L10n.T("看考勤板", "Read Attendance Board"),
                () => IsReady && region == "tunnel", () => Status(MoonwatchText.Line("BB-01"), false));
            MoonwatchDevices.Bind(root, "Interact/shift_board", 0f, () => L10n.T("看交接班黑板", "Read Shift Handover Board"),
                () => IsReady && region == "G", () => Status(MoonwatchText.Line(
                    InspectionUnit == "U1" ? "BB-02" : InspectionUnit == "U2" ? "BB-03" : "BB-04"), false));
        }

        private void ReadClue(int i)
        {
            if (!IsReady || region != "main" || !Story.Inspect(StoryBits[i], player)) return;
            Status(MoonwatchText.Line(Descriptions[i]), false);
            map?.Invalidate();
            RefreshObjective();
        }

        internal void MarkClues(Action<string, Vector3, string> pin)
        {
            if (MoonwatchRuntimeModule.Visits.First) return;
            for (int i = 0; i < 3; i++)
                if (Story.Visible(StoryBits[i])) pin(clues[i].name, clues[i].position, ClueName(i));
        }

        internal void RefreshObjective()
        {
            if (hud == null) return;
            var data = Story.Current;
            int found = MoonwatchStory.Count(data.Pages & 3) + (data.HasReel ? 1 : 0);
            bool heardHook = (data.Told & MoonwatchStoryData.OldFilm) != 0;
            hud.SetObjective(data.Delivered || firstJourney || (!heardHook && found == 0) ? "" : found == 3 ? MoonwatchText.Line("ST-02") :
                string.Format(MoonwatchText.Line("ST-01"), found));
        }
    }
}
