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
            MoonwatchDevices.Bind(gauge, 2f, () => L10n.T("看水尺", "Read Gauge"),
                () => IsReady && region == "main" && !readGauge, () =>
                {
                    readGauge = true;
                    Status(L10n.T("水尺上的红漆刻度被水泡得发白，水线卡在「警戒」下面一拃。", "The red marks on the staff gauge are bleached by the water; the waterline sits a hand's width below \"Alert\"."), false);
                });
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
            hud.SetObjective(data.Delivered || firstJourney ? "" : found == 3 ? MoonwatchText.Line("ST-02") :
                string.Format(MoonwatchText.Line("ST-01"), found));
        }
    }
}
