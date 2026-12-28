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
        private bool liftRequested;
        private float nextRings;
        private int fallbackSeconds = -1;
        private string blockedExit;
        private float blockedAt = -10f;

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
            Add("ferry", 8, () => MoonwatchExitRules.Ferry(run.FerryReady, run.CanStartFerry, current?.Id == "ferry", run.FloodPhase, MoonwatchSession.Funds));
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

        // G 层换层落点和撤离圈共用一个井口。只有选择撤离选项后才开始读秒。
        internal void RequestLift()
        {
            if (!disposed && !completed && Available("lift")) liftRequested = true;
        }

        internal void CancelLift()
        {
            liftRequested = false;
            if (current == null || current.Id != "lift") return;
            HideCountdown();
            current = null;
            held = -1f;
        }

        internal Transform CrankAnchor
        {
            get { return liftRequested && current != null && current.Id == "lift" && held < 20 ? current.Anchor : null; }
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
            {
                if (exit.Id == "lift" && !liftRequested) continue;
                if (Vector3.Distance(position, exit.Anchor.position) < exit.Radius && SafeOpen(exit)) { inside = exit; break; }
            }
            if (inside == null || inside.Id != "lift") liftRequested = false;
            if (inside == null)
            {
                if (current != null)
                {
                    if (current.Id == "ferry" && (!session.CanStartFerry || session.FloodPhase == "peak"))
                        session.Announce(L10n.T("洪峰下来了！渡船撤缆避水，改走坝顶或桥上！",
                            "Flood crest incoming! The ferry pulled off — cross by the crest or the bridges!"), false);
                    else if (current.Id == "bus" && !session.Bus)
                        session.Announce(L10n.T("大巴开走了！改走东山隧道！",
                            "The coach has left! Head for the East Hill Tunnel!"), false);
                    HideCountdown();
                }
                current = null;
                held = -1f;
                SetFallback(-1);
                NotifyBlockedExit(position);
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
            held += Math.Max(0f, advance);
            bool shown = current.Countdown != null && current.Countdown.Show(held);
            SetFallback(shown ? -1 : Mathf.CeilToInt(Mathf.Max(0f, current.Hold - held)));
            if (held < current.Hold) return false;

            if (advance <= 0f || !SafeOpen(current)) return false;
            if (current.Id == "ferry" && !BossRushMoneyTransfer.TryDebit(3000L, true, true, "Moonwatch"))
            {
                // 读条读满却没扣上船钱时原先什么都不说，人站在圈里看倒计时从头再来。
                session.Announce(L10n.T("船家没收到船钱，又把缆绳系了回去。", "The boatman never got his fare — he ties the line back up."), false);
                HideCountdown();
                current = null;
                held = 0f;
                return false;
            }
            completed = true;
            exitId = current.Id;
            return true;
        }

        private void NotifyBlockedExit(Vector3 position)
        {
            foreach (Exit exit in exits)
            {
                if (Vector3.Distance(position, exit.Anchor.position) >= exit.Radius || SafeOpen(exit)) continue;
                string msg = null;
                switch (exit.Id)
                {
                    case "basket":
                        msg = L10n.T(string.Format("吊篮钢索绷紧了，身上太沉（当前 {0:0.0} kg，限 20 kg）。", CharacterMainControl.Main.CharacterItem.TotalWeight),
                            string.Format("Gondola cables are straining — carrying too much ({0:0.0} kg / 20 kg max).", CharacterMainControl.Main.CharacterItem.TotalWeight));
                        break;
                    case "gallery":
                        msg = L10n.T("窄口卡包，先把背包丢在地上再钻。", "Too narrow for a pack — drop your backpack on the ground first.");
                        break;
                    case "ferry":
                        if (!session.CanStartFerry || session.FloodPhase == "peak")
                            msg = L10n.T("上游拉警笛了，船家正往高处收缆，这会儿不开船！",
                                "Spillway siren's wailing — the boatman is hauling lines to high ground. No crossing now!");
                        else if (!session.FerryReady)
                            msg = L10n.T("渡船还在对岸，先摇响码头铜铃叫船。", "The ferry is still on the far bank — ring the dock bell first.");
                        else if (MoonwatchSession.Funds < 3000L)
                            msg = L10n.T("凑不够三千船钱，船家没解缆。", "Short of the 3,000 fare — the boatman leaves the line tied.");
                        break;
                    case "lift":
                        if (session.Region == "G" && !session.CanLift)
                            msg = L10n.T("电梯井没电。先去东岸开关站合闸，或者插上电梯摇把。",
                                "No power in the shaft. Close the breaker at the east switchyard, or fit a lift crank.");
                        break;
                }
                if (msg != null && (blockedExit != exit.Id || Time.unscaledTime - blockedAt >= 6f))
                {
                    blockedExit = exit.Id;
                    blockedAt = Time.unscaledTime;
                    session.Announce(msg, false);
                }
                return;
            }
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
