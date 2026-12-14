using System;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class MoonwatchExtraction : IDisposable
    {
        internal const float RingWidth = 0.24f;
        private static readonly Color AlwaysColor = new Color(0.60f, 0.84f, 0.86f, 0.78f);
        private sealed class Exit
        {
            internal string Id;
            internal Transform Anchor;
            internal float Radius, Hold;
            internal Func<bool> Open;
            internal LineRenderer Ring;
            internal SkyIslandExtractionCountdown Countdown;
            internal bool RingVisible, Available;
        }

        private readonly List<Exit> exits = new List<Exit>();
        private readonly MoonwatchWorld world;
        private readonly MoonwatchSession session;
        private Exit current;
        private float held = -1f;
        private bool disposed, completed;
        private float nextRings;
        private int fallbackSeconds = -1;

        /// <summary>
        /// 撤离读秒的文字兜底：官方读条控件不在场（或反射字段对不上、`Show` 返回 false）时给 HUD 卡片的一行，
        /// 官方读条接管或不在撤离圈里时为 null（口径同天空岛 `SkyIslandSession.ShowExtraction`）。
        /// </summary>
        internal string HudFallback { get; private set; }


        internal MoonwatchExtraction(MoonwatchWorld world, MoonwatchSession run)
        {
            this.world = world;
            session = run;
            string origin = run.Spawn;
            Add("lift", 10, () => run.Region == "G" && run.CanLift);
            Add("east_tunnel", 10, () => true);
            Add("station_back", 10, () => MoonwatchExitRules.Paired(origin, "station_back"));
            Add("south_mouth", 10, () => MoonwatchExitRules.Paired(origin, "south_mouth"));
            Add("forest_road", 10, () => MoonwatchExitRules.Paired(origin, "forest_road"));
            Add("bus", 10, () => run.Bus);
            Add("cement_gate", 10, () => run.Truck);
            Add("gallery", 6, () => CharacterMainControl.Main.BackpackSlot().Content == null);
            Add("basket", 8, () => MoonwatchExitRules.Basket(CharacterMainControl.Main.CharacterItem.TotalWeight));
            Add("ferry", 8, () => MoonwatchExitRules.Ferry(run.FerryReady, run.CanStartFerry, current?.Id == "ferry", run.FloodPhase, Duckov.Economy.EconomyManager.Cash));
            ApplyRings();
        }

        private void Add(string id, float hold, Func<bool> open)
        {
            const float radius = 1.65f;
            var color = AlwaysColor;
            Transform anchor;
            if (!world.Exits.TryGetValue(id, out anchor)) throw new InvalidOperationException("缺少撤离点 " + id);
            var exit = new Exit { Id = id, Anchor = anchor, Radius = radius, Hold = hold, Open = open };
            try
            {
                Vector3 position = anchor.position;
                float ground;
                if (world.TryGroundAt(position, out ground)) position.y = ground;
                exit.Ring = SkyIslandGroundRing.Create(world.Root.transform, position + Vector3.up * SkyIslandGroundRing.GroundLift);
                exit.Ring.gameObject.name = "MoonwatchExtractionRing_" + id;
                SkyIslandGroundRing.SetShape(exit.Ring, radius, RingWidth, color);
                SpriteRenderer fill = SkyIslandGroundRing.AddFill(exit.Ring, radius, new Color(color.r, color.g, color.b, 0f));
                SkyIslandGroundRingPulse.Attach(exit.Ring, RingWidth, color, fill, 0.16f);
                exit.Ring.gameObject.SetActive(false);
            }
            catch (Exception e) { Debug.LogWarning(MoonwatchRaidScene.LogTag + " 撤离环创建失败 " + id + "：" + e.Message); }
            try { exit.Countdown = new SkyIslandExtractionCountdown(anchor, hold); }
            catch (Exception e) { Debug.LogWarning(MoonwatchRaidScene.LogTag + " 撤离读条接入失败 " + id + "：" + e.Message); }
            exits.Add(exit);
        }

        internal bool Available(string id)
        {
            foreach (Exit e in exits) if (e.Id == id) return SafeOpen(e);
            return false;
        }

        internal int OpenMask()
        {
            int result = 0;
            for (int i=0;i<exits.Count;i++) if (SafeOpen(exits[i])) result |= 1 << i;
            return result;
        }

        private void ApplyRings()
        {
            foreach (Exit exit in exits)
            {
                bool open = SafeOpen(exit);
                exit.Available = open;
                if (exit.Ring != null && exit.RingVisible != open) { exit.RingVisible = open; exit.Ring.gameObject.SetActive(open); }
            }
        }

        private static bool SafeOpen(Exit exit)
        {
            try { return exit.Open(); }
            catch (Exception) { return false; }
        }

        /// <param name="advance">本帧可推进的游戏时间秒数；官方界面打开时由会话传 0，读条冻结不清零。</param>
        /// <returns>读满了：<paramref name="exitId"/> 是撤离点 id。</returns>
        internal bool Tick(Vector3 position, float advance, out string exitId)
        {
            exitId = null;
            if (disposed || completed) return false;
            if (Time.unscaledTime >= nextRings) { nextRings = Time.unscaledTime + 0.5f; ApplyRings(); }
            Exit inside = null;
            foreach (Exit exit in exits)
                if (Vector3.Distance(position, exit.Anchor.position) < exit.Radius && SafeOpen(exit)) { inside = exit; break; }
            if (inside == null)
            {
                if (current != null) HideCountdown();
                current = null;
                held = -1f;
                SetFallback(-1);
                return false;
            }
            if (inside != current)
            {
                HideCountdown();
                current = inside;
                held = 0f;
                if (inside.Id == "lift")
                {
                    float seconds = session.Powered ? 10 : 30;
                    if (inside.Hold != seconds)
                    {
                        inside.Countdown?.Dispose();
                        inside.Countdown = null;
                        inside.Hold = seconds;
                        try { inside.Countdown = new SkyIslandExtractionCountdown(inside.Anchor, seconds); }
                        catch (Exception e) { ModBehaviour.DevLog("[Moonwatch] lift " + e); }
                    }
                }
            }
            if (current.Id == "lift" && held < 20) session.Crank(current.Anchor, advance);
            held += Math.Max(0f, advance);
            bool shown = current.Countdown != null && current.Countdown.Show(held);
            SetFallback(shown ? -1 : Mathf.CeilToInt(Mathf.Max(0f, current.Hold - held)));
            if (held < current.Hold) return false;

            if (advance <= 0f || !SafeOpen(current)) return false;
            if (current.Id == "ferry" && !BossRushMoneyTransfer.TryDebit(3000L, false, true, "Moonwatch"))
            {
                HideCountdown();
                current = null;
                held = 0f;
                return false;
            }
            completed = true;
            exitId = current.Id;
            return true;
        }

        private void SetFallback(int seconds)
        {
            if (seconds == fallbackSeconds) return;
            fallbackSeconds = seconds;
            HudFallback = seconds < 0 ? null : L10n.T("返回基地 · ", "Returning to base · ") + seconds + L10n.T(" 秒", "s");
        }

        internal void HideCountdown()
        {
            SetFallback(-1);
            if (current != null && current.Countdown != null)
            {
                try { current.Countdown.Hide(); }
                catch (Exception e) { Debug.LogWarning(MoonwatchRaidScene.LogTag + " 撤离读条收起失败：" + e.Message); }
            }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            HideCountdown();
            foreach (Exit exit in exits)
            {
                if (exit.Countdown != null)
                {
                    try { exit.Countdown.Dispose(); }
                    catch (Exception e) { Debug.LogWarning(MoonwatchRaidScene.LogTag + " 撤离读条释放失败：" + e.Message); }
                }
                if (exit.Ring != null) UnityEngine.Object.Destroy(exit.Ring.gameObject);
            }
            exits.Clear();
            current = null;
        }
    }
}
