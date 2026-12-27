using System;
using System.Collections.Generic;
using BossRush.Utils;
using ItemStatsSystem;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// 潮闸镇的机关：三处阀门（水厂泵房、镇区泵站、潮位站——潮位站的手轮被拆走了，在挖沙船船舱里）全开后大闸提起，
    /// 泻湖开始放水、低潮时沉没的储蓄所金库露出来，同时海堤那边来一队淘沙帮；灯塔点亮后 45 秒灯塔码头来船，附近的敌人被引过来。
    /// 状态只属于这一趟出击，不进存档。
    /// </summary>
    internal sealed partial class TidegateDevices : IDisposable
    {
        private const float ValveSeconds = 3f, LighthouseSeconds = 2f;
        private const float BoatDelay = 45f, LureRadius = 60f, RevealSeconds = 40f;
        /// <summary>光束转速（度 / 秒）：一圈约 12 秒，夜里远处也看得见在转。</summary>
        private const float BeamSpeed = 30f;
        /// <summary>灯头那盏灯进灯数组的半径（米）：灯头离地约 6.65 m，地上照亮约 13 m 一圈，和官方点光照到角色的范围相当。</summary>
        private const float BeaconRange = 16f;
        private static readonly Color BeaconColor = new Color(1f, 0.9f, 0.7f) * 1.8f;
        /// <summary>阀门 2（潮位站）的手轮被拆走了，要带着阀门手轮才拧得开。</summary>
        private const int TideGaugeValve = 2;
        // 海堤增援的落点（three.js 原型坐标 (82,20)(85,21)(79,22)，Unity z 取反）。
        private static readonly Vector3[] Reinforcements = { new Vector3(82f, 1f, -20f), new Vector3(85f, 1f, -21f), new Vector3(79f, 1f, -22f) };

        private readonly TidegateWorld world;
        private readonly TidegateTide tide;
        private readonly TidegateExtraction extraction;
        private readonly TidegateEnemies enemies;
        /// <summary>valid：这一趟的世界还在（联机时房主倒下、队友还活着也算），机关状态按它推进；localValid：本机玩家自己还能动手。单机两者相同。</summary>
        private readonly Func<bool> valid, localValid;
        private readonly Action<string, bool> announce;
        private readonly TidegateSounds sounds;
        private readonly List<GameObject> owned = new List<GameObject>();
        private readonly bool[] valves;
        private bool lighthouseLit, boatArrived, disposed, fittingHandwheel;
        private float boatAt = -1f, reinforceAt = -1f;
        private readonly TidegateDeviceInteractable[] valveHandles;
        private Transform beam;
        private Light beamLight;
        internal Action<int> RemoteUse;

        internal int ValveCount { get { return valves.Length; } }
        internal int OpenValves { get { int open = 0; foreach (bool v in valves) if (v) open++; return open; } }
        /// <summary>潮位站那一处阀门开了没有（没有这处阀门的旧包按「开了」算，不卡引导）。</summary>
        internal bool TideGaugeOpen { get { return valves.Length <= TideGaugeValve || valves[TideGaugeValve]; } }
        /// <summary>只剩潮位站那一处没开：它的手轮在挖沙船上，目标行和地图标记都按这个改口。</summary>
        internal bool OnlyTideGaugeLeft { get { return !TideGaugeOpen && OpenValves == ValveCount - 1; } }
        internal bool BeaconLit { get { return lighthouseLit; } }
        // 布景（TidegateStage）按下面几项摆阀轮、来船和光柱，自己不另算一份。
        internal bool ValveOpened(int index) { return index >= 0 && index < valves.Length && valves[index]; }
        internal bool ValveNeedsHandwheel(int index) { return index == TideGaugeValve; }
        /// <summary>有人正在拧这处阀门；<paramref name="progress"/> 是读条走了几成。</summary>
        internal bool ValveTurning(int index, out float progress)
        {
            progress = 0f;
            TidegateDeviceInteractable handle = index >= 0 && index < valveHandles.Length ? valveHandles[index] : null;
            if (handle == null || valves[index] || !handle.Interacting) return false;
            var bar = handle.GetProgress();
            if (bar.total > 0f) progress = Mathf.Clamp01(bar.current / bar.total);
            return bar.inProgress;
        }
        internal bool BoatArrived { get { return boatArrived; } }
        /// <summary>接应船还有几秒靠岸；没点灯时是 -1。</summary>
        internal float BoatSecondsLeft { get { return boatAt > 0f ? Mathf.Max(0f, boatAt - Time.time) : -1f; } }
        internal Transform Beam { get { return lighthouseLit ? beam : null; } }

        internal TidegateDevices(TidegateWorld world, TidegateTide tide, TidegateExtraction extraction, TidegateEnemies enemies,
            TidegateSounds sounds, Func<bool> valid, Func<bool> localValid, Action<string, bool> announce)
        {
            this.world = world;
            this.tide = tide;
            this.extraction = extraction;
            this.enemies = enemies;
            this.sounds = sounds;
            this.valid = valid;
            this.localValid = localValid;
            this.announce = announce;
            valves = new bool[world.Valves.Count];
            valveHandles = new TidegateDeviceInteractable[world.Valves.Count];
            for (int i = 0; i < world.Valves.Count; i++)
            {
                int index = i;
                valveHandles[i] = Add(world.Valves[i], "Valve" + i, new Vector3(0f, 0.4f, 0f), ValveSeconds,
                    delegate { return ValveLabel(index); },
                    delegate { return !valves[index]; }, delegate { UseDevice(index); },
                    index == TideGaugeValve ? BossRushItemIds.TidegateHandwheel : 0);
            }
            if (world.Lighthouse != null)
                Add(world.Lighthouse, "Lighthouse", new Vector3(0f, 0.4f, 0f), LighthouseSeconds,
                    delegate { return L10n.T("点灯叫船（会惊动守卫）", "Signal the boat (alerts guards)"); },
                    delegate { return !lighthouseLit; }, delegate { UseDevice(-1); });
            Transform ferry;
            if (extraction != null && world.Exits.TryGetValue("ferry", out ferry))
                Add(ferry, "FerryLine", new Vector3(0f, 0.4f, 0f), 0.5f,
                    delegate { return L10n.T("抓渡船缆绳（轻装登船）", "Catch the ferry line (light load)"); },
                    delegate { return extraction.FerryLineAvailable; }, CatchFerryLine);
        }

        private void CatchFerryLine()
        {
            CharacterMainControl player = CharacterMainControl.Main;
            if (disposed || player == null || !localValid()) return;
            string message;
            bool caught = extraction.TryCatchFerryLine(player.transform.position, out message);
            announce(message, !caught);
        }

        /// <summary>
        /// 阀门名只写地点；潮位站的手轮在原版需求行显示，空手不会开始 3 秒读条。
        /// </summary>
        private static string ValveLabel(int index)
        {
            return L10n.T("拧开阀门（", "Open the valve (") + ValveName(index) + L10n.T("）", ")");
        }

        /// <summary>还没拧开的阀门在哪（HUD 目标行用），按语言用顿号或逗号隔开。</summary>
        internal string RemainingValves()
        {
            var names = new List<string>(valves.Length);
            for (int i = 0; i < valves.Length; i++) if (!valves[i]) names.Add(ValveName(i));
            return string.Join(L10n.T("、", ", "), names.ToArray());
        }

        /// <summary>阀门 0 在水厂泵房、1 在镇区泵站、2 在潮位站（要手轮）；顺序与场景包标记 `GP_valve_<i>` 一致。</summary>
        internal static string ValveName(int index)
        {
            switch (index)
            {
                case 0: return L10n.T("第三水厂泵房", "Waterworks pump house");
                case 1: return L10n.T("镇区泵站", "Town pump station");
                default: return L10n.T("潮位站", "Tide gauge station");
            }
        }

        private TidegateDeviceInteractable Add(Transform anchor, string id, Vector3 offset, float seconds, Func<string> label, Func<bool> available,
            Action action, int requiredItemId = 0)
        {
            GameObject host = new GameObject("TidegateDevice_" + id);
            host.transform.SetParent(world.Root.transform, false);
            host.transform.position = anchor.position;
            owned.Add(host);
            TidegateDeviceInteractable device = NPCInteractionGroupHelper.GetOrCreateStandaloneInteractable<TidegateDeviceInteractable>(
                host.transform, "Interact", offset, x =>
                {
                    x.Bind(id, seconds, label, delegate { return localValid() && available(); }, action);
                    x.BindRequirement(requiredItemId);
                    SphereCollider sensor = x.GetComponent<SphereCollider>();
                    if (sensor != null) { sensor.radius = 1.1f; sensor.isTrigger = true; }
                });
            if (device == null) Debug.LogWarning(TidegateRaidScene.LogTag + " 机关交互点创建失败：" + id);
            return device;
        }

        private void UseDevice(int index)
        {
            if (BossRushCoop.IsClient && RemoteUse != null) { RemoteUse(index); return; }
            if (index == -1) LightLighthouse();
            else TurnValve(index);
        }

        internal bool TryUseRemote(int index, CharacterMainControl requester)
        {
            if (index == TideGaugeValve || !CanUseRemote(index, requester)) return false;
            if (index == -1)
            {
                LightLighthouse();
                return true;
            }
            TurnValve(index);
            return valves[index];
        }

        internal bool CanUseRemote(int index, CharacterMainControl requester)
        {
            if (!BossRushCoop.IsHost || disposed || requester == null || index < -1 || index >= valves.Length) return false;
            Transform anchor = index == -1 ? world.Lighthouse : world.Valves[index];
            return anchor != null && (requester.transform.position - anchor.position).sqrMagnitude <= 9f
                && (index == -1 ? !lighthouseLit : !valves[index]);
        }

        internal bool WheelReserved { get; set; }

        internal static bool NeedsHandwheel(int index) { return index == TideGaugeValve; }
        internal static int HandwheelIndex { get { return TideGaugeValve; } }

        internal bool TryApplyPaidWheel(int index)
        {
            if (!BossRushCoop.IsHost || disposed || !WheelReserved || index != TideGaugeValve || index >= valves.Length || valves[index]) return false;
            TurnValve(index, true);
            return valves[index];
        }

        private void TurnValve(int index, bool wheelReserved = false)
        {
            if (disposed || valves[index] || fittingHandwheel) return;
            TidegateInventory.Reservation handwheel = null;
            if (index == TideGaugeValve && WheelReserved && !wheelReserved) return;
            if (index == TideGaugeValve && !wheelReserved)
            {
                // 潮位站的手轮被拆走了：身上得带着阀门手轮（挖沙船船舱储物柜），装上就留在阀门上。
                // Dev 演练的旁路不读、也不消耗背包里的手轮（正式构建 DevBypassHandwheel 恒为 false，照常找手轮）。
                Item wheel = DevBypassHandwheel() ? null : TidegateInventory.FindCarried(CharacterMainControl.Main, BossRushItemIds.TidegateHandwheel);
                if (wheel == null && !DevBypassHandwheel())
                {
                    announce(L10n.T("潮位站的阀门手轮被人拆走了。闸房手记里写着，淘沙帮把它扔在了挖沙船船舱里。",
                        "The tide gauge valve has no handwheel. The gatekeeper's log says the Dredge Gang tossed it in the dredger's cabin."), true);
                    return;
                }
                if (wheel != null)
                {
                    fittingHandwheel = true;
                    try
                    {
                        if (!TidegateInventory.Reservation.TryCreate(wheel, false, out handwheel))
                        {
                            announce(L10n.T("手轮还没装上，留在你身上。", "The handwheel isn't fitted. You still have it."), true);
                            return;
                        }
                    }
                    finally { fittingHandwheel = false; }
                }
            }
            using (handwheel)
            {
                if (disposed || !valid()) return;
                valves[index] = true;
                if (OpenValves == valves.Length) tide.OpenSluice();
                if (handwheel != null) handwheel.Commit();
            }
            if (disposed) return;
            if (sounds != null) sounds.Play(TidegateCue.Valve, world.Valves[index].position);
            int open = OpenValves;
            if (open < valves.Length)
            {
                announce(ValveName(index) + L10n.T(" 的阀门开了（", " valve opened (") + open + "/" + valves.Length + L10n.T("）", ")"), false);
                return;
            }
            // 大闸在泻湖那头，多半离得远：闷响跟着玩家放，全图都知道闸起来了。
            if (sounds != null) sounds.Play(TidegateCue.Gate, null);
            reinforceAt = Time.time + 4f;
            announce(L10n.T("大闸提起来了！等退潮进储蓄所。泻湖在放水，千万别游到闸口。",
                "The tide gate is up! The bank will surface at low tide. Stay clear of the sluice intake while the lagoon drains."), true);
        }


        /// <summary>Dev 演练的旁路（TidegateDrillHooks.cs）：潮位站那一处不发物品、当作已经装上手轮。正式构建恒为 false。</summary>
        private bool DevBypassHandwheel()
        {
#if BOSSRUSH_DEV
            return devBypassHandwheel;
#else
            return false;
#endif
        }

        private void LightLighthouse()
        {
            if (disposed || lighthouseLit) return;
            lighthouseLit = true;
            boatAt = Time.time + BoatDelay;
            if (enemies != null) enemies.RevealOnMap(RevealSeconds);
            // 先唤醒远区角色（OnEnable 重订官方声音事件），再发送这次唯一的灯塔声源。
            if (enemies != null) enemies.Lure(world.Lighthouse.position, LureRadius);
            if (sounds != null) sounds.Play(TidegateCue.Lighthouse, world.Lighthouse.position);
            LightBeam();
            announce(L10n.T("灯塔亮了，附近的守卫定是听见了。地图已标出四下动静（持续 40 秒），接应船 45 秒后靠岸。",
                "The lighthouse is lit, and nearby guards are sure to have heard. Your map tracks their movement for 40s; the boat reaches the jetty in 45s."), false);
        }

        /// <summary>
        /// 打开场景包里预置的光束（作者工程 `Visual/VIS_Fx/LighthouseBeam`，默认未激活）。灯室挂一盏真实点光源，但它只照得亮
        /// 官方着色器的角色：潮闸镇的地面与建筑是自研着色器，材质标成 Unlit，URP 的点光和聚光按模板跳过它们，
        /// 所以灯头同时进潮汐 owner 的灯数组（<see cref="TidegateTide.SetBeacon"/>），地面和塔身才和角色一起亮（CR-2026-11-05-020）；
        /// 光柱扫过地面的那一道由 <see cref="TidegateStage"/> 写全局量。
        /// 旧包没有这个节点时只少了光，灯塔照常能点。
        /// </summary>
        private void LightBeam()
        {
            beam = world.Root.transform.Find("Visual/VIS_Fx/LighthouseBeam");
            if (beam == null)
            {
                Debug.LogWarning(TidegateRaidScene.LogTag + " 场景包里没有灯塔光束节点，只点亮不出光");
                return;
            }
            beam.gameObject.SetActive(true);
            if (tide != null) tide.SetBeacon(beam.position, BeaconRange, BeaconColor);
            var go = new GameObject("TidegateLighthouseLight");
            go.transform.SetParent(beam, false);
            beamLight = go.AddComponent<Light>();
            beamLight.type = LightType.Point;
            beamLight.color = new Color(1f, 0.9f, 0.7f);
            beamLight.range = 14f;
            beamLight.intensity = 2.2f;
            beamLight.shadows = LightShadows.None;
            owned.Add(go);
        }

        internal void Tick()
        {
            if (disposed) return;
            if (beam != null) beam.Rotate(0f, BeamSpeed * Time.deltaTime, 0f, Space.World);
            if (!BossRushCoop.HasWorldAuthority) return;
            if (reinforceAt > 0f && Time.time >= reinforceAt)
            {
                reinforceAt = -1f;
                if (enemies != null) foreach (Vector3 point in Reinforcements) enemies.SpawnExtra(point, "digger");
                announce(L10n.T("海堤有动静：淘沙帮正往金库赶。", "Movement on the seawall: the Dredge Gang is headed for the vault."), true);
            }
            if (!boatArrived && boatAt > 0f && Time.time >= boatAt)
            {
                boatArrived = true;
                if (extraction != null) extraction.SetLighthouseBoat(true);
                Transform jetty;
                if (sounds != null && world.Exits.TryGetValue("lh", out jetty)) sounds.Play(TidegateCue.Horn, jetty.position);
                announce(L10n.T("船到灯塔码头了，可以从那边撤。", "The boat is at the lighthouse jetty. You can leave from there."), false);
            }
        }

        internal int CoopFlags()
        {
            int flags = (lighthouseLit ? 1 : 0) | (boatArrived ? 2 : 0);
            for (int i = 0; i < valves.Length && i < 28; i++) if (valves[i]) flags |= 4 << i;
            return flags;
        }

        internal void ApplyCoopFlags(int flags)
        {
            for (int i = 0; i < valves.Length && i < 28; i++) valves[i] = (flags & (4 << i)) != 0;
            if (!lighthouseLit && (flags & 1) != 0)
            {
                lighthouseLit = true;
                LightBeam();
                if (sounds != null && world.Lighthouse != null) sounds.Play(TidegateCue.Lighthouse, world.Lighthouse.position);
            }
            if (!boatArrived && (flags & 2) != 0)
            {
                boatArrived = true;
                if (extraction != null) extraction.SetLighthouseBoat(true);
                Transform jetty;
                if (sounds != null && world.Exits.TryGetValue("lh", out jetty)) sounds.Play(TidegateCue.Horn, jetty.position);
            }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            foreach (GameObject host in owned) if (host != null) UnityEngine.Object.Destroy(host);
            owned.Clear();
            if (beam != null) beam.gameObject.SetActive(false);
            beam = null;
            beamLight = null;
        }
    }

    /// <summary>潮闸镇机关的官方交互点：交互名随语言重写，读条时长写进官方私有字段。</summary>
    public sealed class TidegateDeviceInteractable : TidegateRequirementInteractable
    {
        private string key = "BossRush_Tidegate_Device";
        private Func<string> label;
        private string labelText;
        private Func<bool> available;
        private Action action;

        protected override string InteractNameKey { get { return key; } }
        protected override string LogPrefix { get { return TidegateRaidScene.LogTag + " "; } }

        internal void Bind(string id, float seconds, Func<string> title, Func<bool> canUse, Action callback)
        {
            key = "BossRush_Tidegate_Device_" + id;
            label = title;
            available = canUse;
            action = callback;
            Relabel();
            // 读条时长是官方 InteractableBase 的私有序列化字段，AddComponent 出来恒为 0；写进去再读回核对。
            ModeFItemConfigHelper.SetHiddenMember(this, "interactTime", seconds);
            if (Mathf.Abs(InteractTime - seconds) > 0.01f)
                Debug.LogWarning(TidegateRaidScene.LogTag + " 机关读条时长没有写进官方字段（可能已改名），将变成立即完成：" + id);
        }

        /// <summary>
        /// 交互名在靠近时按当前语言取，字有变化才重新注入。
        /// </summary>
        private void Relabel()
        {
            if (label == null) return;
            string text = label();
            if (string.Equals(text, labelText, StringComparison.Ordinal)) return;
            labelText = text;
            LocalizationHelper.InjectLocalization(key, text);
            ApplyInteractName("bind");
        }

        protected override bool IsBuildingInteractable()
        {
            if (available == null || !available()) return false;
            Relabel();
            return true;
        }

        protected override void OnInteractCompleted()
        {
            if (action != null) action();
        }
    }
}
