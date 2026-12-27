using System;
using System.Collections.Generic;
using BossRush.Utils;
using Duckov.UI;
using Duckov.Utilities;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// 末班编组站的列车与调度运行时（第二期）。规则全在 <see cref="LastShiftTimetable"/>，这里只把它落到场景里：
    /// 车厢从场景包 `Templates/VIS_vehicles` 克隆、逐帧摆位；车体是会动的墙层碰撞（挡人挡枪），擦到人只往外推；
    /// 车头正面撞人走 <see cref="TidegateHazards.ResolveLethalImpact"/>（一次官方 Hurt，保留墓碑与结算）；首班撞飞示范推车；
    /// 行车时按股道包络封导航，停车时按各节实体车厢封导航；条件出口按班次开关；司机室道岔、轨道车铃、班次运单牌三个交互。
    /// 第七轮 owner 采纳的反馈都在这里：首班等玩家站到南护栏、看完演示才给道岔、扳岔站场广播 + 沿股道亮 8 秒、锁着的出口说明条件。
    /// 看得见的那一层（车轮、烟、灯、火花、贴轨流光）在 <see cref="LastShiftTrainFx"/> 与 <see cref="LastShiftYardFx"/>，坏了不影响行车。
    /// </summary>
    internal sealed partial class LastShiftTrains : IDisposable
    {
        private static readonly string[] Bodies = { "31 hood shunter", "Sealed sundries", "Twin coil bolster", "Green brake van", "Twin coil bolster.001" };
        /// <summary>按班次开关的出口（北公路恒开不在内）；`last` 是末班车押运车厢的尾梯。</summary>
        internal static readonly string[] ConditionalExits = { "west", "east", "bell", "last" };
        private const string CartBody = "Teaching cart";
        private const float BodyHeight = 3.6f;

        private readonly LastShiftWorld world;
        private readonly LastShiftTimetable timetable;
        private readonly ArenaPrototypeNavigation navigation;
        private readonly LastShiftExtraction extraction;
        private readonly Action<string, bool> status;
        private readonly Func<bool> valid;
        private readonly Action<string, int> request;
        private readonly Action<CharacterMainControl> impact;
        private readonly Transform holder;
        private readonly GameObject[] cars = new GameObject[5];
        private readonly Quaternion[] baseRotation = new Quaternion[5];
        private readonly BoxCollider[] bodies = new BoxCollider[5];
        private readonly bool[] used = new bool[5];
        private GameObject cart;
        private Quaternion cartRotation;
        private readonly List<GameObject> interactables = new List<GameObject>();
        private const float NoticeSeconds = 8f;
        private float noticeUntil = -1f, nextExits;
        private char noticeLine;
        private LastShiftTrainFx fx;
        private bool fxFaulted;
        private string navState = "";
        private bool railReminded, demoForcedAnnounced, dispatchWaitAnnounced, disposed;
        private readonly int wallLayer;
        /// <summary>末班车押运车厢的尾梯（会动的出口 `last` 的锚点）：每帧摆到押运车厢靠货台那一侧的尾部。</summary>
        private readonly Transform vanStep;
        /// <summary>尾梯离押运车厢中心线的横向距离、离车尾的纵向距离（米）。</summary>
        internal const float VanStepAcross = 1.45f, VanStepBack = 1.2f;
        private static readonly Vector3 VanStepParking = new Vector3(0f, 0f, 105f);

        /// <summary>站场表现（信号臂、贴轨流光）与灯数组，会话装好后接上；没有就只少那一层。</summary>
        internal LastShiftYardFx Yard { get; set; }
        internal LastShiftLighting Lights { get; set; }

        internal LastShiftTimetable Timetable { get { return timetable; } }
        internal string Manifest { get; private set; }
        /// <summary>故事收尾后余响替你打听加价台：运单牌与开局一句会提前说出下一班的加价台（会话接 <see cref="LastShiftStory.Journal"/>）。</summary>
        internal Func<bool> KnowsPremium { get; set; }

        internal LastShiftTrains(LastShiftWorld world, LastShiftTimetable timetable, ArenaPrototypeNavigation navigation, LastShiftExtraction extraction,
            string manifest, Action<string, bool> status, Func<bool> valid, Action<string, int> request = null,
            Action<CharacterMainControl> impact = null)
        {
            this.world = world; this.timetable = timetable; this.navigation = navigation; this.extraction = extraction;
            this.status = status; this.valid = valid; Manifest = manifest;
            this.request = request; this.impact = impact;
            wallLayer = FirstLayer(GameplayDataSettings.Layers.wallLayerMask.value);
            holder = new GameObject("LastShiftTrains").transform;
            holder.SetParent(world.Root.transform, false);
            Transform templates = world.Root.transform.Find("Templates/VIS_vehicles");
            if (templates == null) throw new InvalidOperationException("场景包缺少车辆模板 Templates/VIS_vehicles");
            for (int i = 0; i < Bodies.Length; i++)
            {
                Transform body = templates.Find(Bodies[i]);
                if (body == null) throw new InvalidOperationException("车辆模板缺少 " + Bodies[i]);
                cars[i] = Clone(body, "Car_" + i, out baseRotation[i]);
                bodies[i] = AddBody(cars[i].name);
            }
            Transform cartTemplate = templates.Find(CartBody);
            if (cartTemplate != null) { cart = Clone(cartTemplate, "TeachingCart", out cartRotation); cart.SetActive(true); }
            vanStep = new GameObject("LastShiftLastTrainStep").transform;
            vanStep.SetParent(holder, false);
            vanStep.position = VanStepParking; // 末班车来之前放在站界外；出口环此时关着。
            if (extraction != null) extraction.AddMoving("last", vanStep, 2.5f);
            timetable.PhaseChanged += OnPhase;
            AddInteract("switch", 0.8f, SwitchLabel, valid, delegate { if (request == null) ThrowSwitch(); else request("switch", timetable.Line); });
            AddInteract("bell", 0.6f, delegate { return L10n.T("拉轨道车铃", "Ring the railcar bell"); }, delegate { return valid() && timetable.BellAt < 0 && !timetable.YardClosed; },
                delegate { if (request == null) RingBell(); else request("bell", 0); });
            AddInteract("manifest", 0.4f, delegate { return L10n.T("看班次运单牌", "Read the shift manifest"); }, delegate { return valid(); }, ReadManifest);
            try { fx = new LastShiftTrainFx(world, cars, baseRotation); }
            catch (Exception e) { Debug.LogWarning(LastShiftRaidScene.LogTag + " 列车表现没建起来，行车照常：" + e); }
            Place();
            RefreshNavigation();
        }

        private GameObject Clone(Transform template, string name, out Quaternion rotation)
        {
            rotation = template.rotation;
            GameObject copy = UnityEngine.Object.Instantiate(template.gameObject, holder, true);
            copy.name = name;
            copy.SetActive(false);
            return copy;
        }

        private BoxCollider AddBody(string name)
        {
            var go = new GameObject("COL_" + name);
            go.transform.SetParent(holder, false);
            go.layer = wallLayer;
            BoxCollider box = go.AddComponent<BoxCollider>();
            go.SetActive(false);
            return box;
        }

        private void AddInteract(string id, float seconds, Func<string> label, Func<bool> available, Action action)
        {
            Transform anchor;
            if (!world.Interacts.TryGetValue(id, out anchor)) { Debug.LogWarning(LastShiftRaidScene.LogTag + " 缺少交互标记 " + id); return; }
            var host = new GameObject("LastShiftInteract_" + id);
            host.transform.SetParent(world.Root.transform, false);
            host.transform.position = anchor.position;
            interactables.Add(host);
            var device = NPCInteractionGroupHelper.GetOrCreateStandaloneInteractable<LastShiftDeviceInteractable>(host.transform, "Interact", LastShiftWorld.InteractOffset(id), x =>
            {
                x.Bind(id, seconds, label, available, action);
                SphereCollider sensor = x.GetComponent<SphereCollider>();
                if (sensor != null) { sensor.radius = 1.2f; sensor.isTrigger = true; }
            });
            if (device == null) Debug.LogWarning(LastShiftRaidScene.LogTag + " 交互点创建失败：" + id);
        }

        // ---------------- 交互 ----------------
        private string SwitchLabel()
        {
            char other = timetable.Line == 'W' ? 'E' : 'W';
            return other == 'W' ? L10n.T("扳道岔：改走西台", "Throw the switch: west platform") : L10n.T("扳道岔：改走东台", "Throw the switch: east platform");
        }

        private void ThrowSwitch()
        {
            char target = timetable.Line == 'W' ? 'E' : 'W';
            string reason;
            if (!timetable.TrySwitch(target, out reason))
            {
                status(reason == "demo" ? L10n.T("道岔还锁着。先回南护栏后面，看首班车开进来。", "The switch is still locked. Go back behind the south rail and watch the first train come in.")
                    : reason == "closed" ? L10n.T("手柄用铁丝绑死了。末班车走了，今晚不会再有车。", "The lever's been wired down. The last train's gone; nothing else is coming tonight.")
                    : L10n.T("这一班已经锁了线，等车出站再扳。", "This train has the route locked. Wait for it to leave."), true);
                return;
            }
            DispatchNotice(target, NoticeSeconds, true);
            RefreshNavigation();
        }

        private void DispatchNotice(char target, float remaining, bool announce)
        {
            bool changed = noticeUntil < 0f || noticeLine != target;
            noticeLine = target; noticeUntil = Time.time + remaining;
            if (changed && Yard != null) Yard.ShowRoute(target);
            if (!announce) return;
            LastShiftSounds.PlayAtPlayer(LastShiftSounds.TannoyChime);
            status(target == 'W'
                ? L10n.T("站场广播：货车改走西线，西货台接车。", "Yard tannoy: freight switched to the west line, west platform receiving.")
                : L10n.T("站场广播：货车改走东线，东货台接车。", "Yard tannoy: freight switched to the east line, east platform receiving."), false);
        }

        private void RingBell()
        {
            if (timetable.BellAt >= 0) return;
            timetable.RingBell();
            BellNotice();
            Ringing = true;
        }

        private void BellNotice()
        {
            status(L10n.T("拉了铃，铃声传遍站场。轨道车十几秒后到接客亭。", "The bell rings across the yard. The railcar reaches the shelter in about fourteen seconds."), false);
        }

        internal void ExecuteDevice(string id, int expectedLine)
        {
            if (id == "switch" && expectedLine == timetable.Line) ThrowSwitch();
            else if (id == "bell") RingBell();
        }

        internal float NoticeLeft { get { return Mathf.Max(0f, noticeUntil - Time.time); } }
        internal int NoticeLine { get { return noticeLine; } }

        internal bool ApplyWorld(LastShiftTimetable.State state, int line, float noticeLeft, bool announce)
        {
            bool cartWasHit = timetable.CartHit;
            double oldBell = timetable.BellAt;
            if (!timetable.Apply(state, announce)) return false;
            if (noticeLeft > 0f && (line == 'E' || line == 'W'))
                DispatchNotice((char)line, Mathf.Min(NoticeSeconds, noticeLeft), announce && (noticeUntil < 0f || noticeLine != line));
            if (announce && !cartWasHit && timetable.CartHit) ShowCartWarning();
            if (announce && oldBell < 0 && timetable.BellAt >= 0) BellNotice();
            RefreshNavigation();
            RefreshExits();
            return true;
        }

        /// <summary>
        /// 故事收尾后余响「跟调度打过招呼」：开局把道岔放到指定一侧（不播广播、不亮股道，只重刷导航）。
        /// 只在班次表允许扳岔时生效（回访开局总在预告或净空），返回是否改了。
        /// </summary>
        internal bool PresetLine(char line)
        {
            string reason;
            if (timetable.Line == line || !timetable.TrySwitch(line, out reason)) return false;
            RefreshNavigation();
            return true;
        }

        /// <summary>拉过铃（敌人 owner 读它把附近巡逻引过去，读完清零）。</summary>
        internal bool Ringing { get; set; }

        private void ReadManifest()
        {
            string head = L10n.T("本趟班单：", "This run's manifest: ") + LastShiftText.ManifestName(Manifest)
                + L10n.T("。每班车一张签收单。", ". One signature sheet per train. ");
            string premium;
            if (timetable.YardClosed) premium = L10n.T("末班车已发出，后面一栏空着。", "The last train has gone; the rest of the board is blank.");
            else if (KnowsPremium != null && KnowsPremium())
                premium = L10n.T("余响在下一班那一栏用铅笔圈了", "Yu Xiang has pencilled a ring around the next train's slot: premium tag on the ")
                    + LastShiftText.PlatformName(timetable.UpcomingPremium) + L10n.T("台的加价签。", " platform.");
            else premium = L10n.T("加价签那一栏空着，车进站才贴。", "The premium-tag column is blank. They stick it on when the train pulls in.");
            status(head + premium + (ManifestExtra == null ? "" : " " + ManifestExtra()), false);
        }

        /// <summary>运单牌末尾追加的一行（会话接站台记录）。</summary>
        internal Func<string> ManifestExtra { get; set; }

        // ---------------- 每帧 ----------------
        /// <summary>每推进一步叫一次，给时刻表和车头原来的位置（岚使「脱轨」站在股道上会被撞趴）。谁订谁退。</summary>
        internal static event Action<LastShiftTimetable, double> Rolled;

        /// <summary>推进班次并落到场景；返回 true 表示玩家被车撞死（会话停止本帧其余推进）。</summary>
        internal bool Tick(CharacterMainControl player, float advance)
        {
            if (disposed || player == null && !BossRushCoop.IsHost) return false;
            Vector3 p = player == null ? world.PlayerSpawn.position : player.transform.position;
            double px = p.x, pz = -p.z;
            float ground = p.y;
            double oldLead = timetable.LeadZ;
            if (BossRushCoop.HasWorldAuthority)
            {
                Vector3 watcher = Watcher(p);
                oldLead = timetable.Tick(advance, watcher.x, -watcher.z);
                TickTutorialNotes(watcher.x, -watcher.z);
                if (Rolled != null) Rolled(timetable, oldLead);
                if (timetable.Training && !timetable.CartHit && timetable.FrontHit(oldLead, LastShiftTimetable.CartX, LastShiftTimetable.CartZ, 0))
                {
                    timetable.MarkCartHit();
                    ShowCartWarning();
                }
            }
            else timetable.ProjectMotion(advance);
            Place();
            TickFx(advance, player);
            if (Time.unscaledTime >= nextExits)
            {
                nextExits = Time.unscaledTime + 0.5f;
                RefreshExits();
            }
            if (noticeUntil >= 0f && Time.time > noticeUntil) noticeUntil = -1f;
            if (advance <= 0f) return false;
            if (valid()) PushOut(player, px, pz, ground);
            if (impact != null)
            {
                if (!BossRushCoop.IsHost || timetable.Training) return false;
                foreach (BossRushCoopPlayer peer in BossRushCoop.Players)
                {
                    if (!peer.IsAlive) continue;
                    Vector3 at = peer.Character.transform.position;
                    if (timetable.FrontHit(oldLead, at.x, -at.z, at.y)) impact(peer.Character);
                }
                return false;
            }
            if (!valid()) return false;
            if (!timetable.Training && timetable.FrontHit(oldLead, px, pz, ground) && !player.Health.IsDead)
            {
                bool dead = TidegateHazards.ResolveLethalImpact(player.Health, p,
                    delegate { return L10n.T("被进站列车正面撞中", "Hit head-on by an incoming train"); });
                Debug.Log(LastShiftRaidScene.LogTag + " TRAIN_IMPACT dead=" + dead + " phase=" + timetable.Phase);
                if (dead) { status(L10n.T("你被进站列车正面撞中。", "You were hit head-on by an incoming train."), true); return true; }
            }
            return false;
        }

        private Vector3 Watcher(Vector3 fallback)
        {
            if (!BossRushCoop.IsHost || !timetable.Training) return fallback;
            foreach (BossRushCoopPlayer peer in BossRushCoop.Players)
            {
                if (!peer.IsAlive) continue;
                Vector3 at = peer.Character.transform.position;
                if (LastShiftTimetable.AtSouthRail(at.x, -at.z)) return at;
            }
            // 房主阵亡后，原身体可能正好留在护栏后。
            return new Vector3(float.PositiveInfinity, 0f, float.PositiveInfinity);
        }

        private void ShowCartWarning()
        {
            status(L10n.T("手推车被车头撞飞了。往后别站在车前面。", "The engine smashes the hand cart off the track. Don't stand in front of a train."), true);
        }

        private void RefreshExits()
        {
            // 四个按班次开关的出口都在这里开关，含末班车的尾梯 last；漏掉哪个，哪个就永远不开。
            foreach (string id in ConditionalExits) extraction.SetOpen(id, timetable.ExitOpen(id));
        }

        private void TickTutorialNotes(double px, double pz)
        {
            if (!timetable.Training) return;
            if (timetable.Phase == LastShiftPhase.Approach && !timetable.CartHit && !LastShiftTimetable.AtSouthRail(px, pz) && !railReminded && timetable.AwayFromRail > 0)
            {
                railReminded = true;
                status(L10n.T("首班车还没动。回南护栏后面站好，它才进站。", "The first train hasn't moved. Get back behind the south rail and it'll come in."), false);
            }
            if (timetable.DemoForced && !demoForcedAnnounced)
            {
                demoForcedAnnounced = true;
                status(L10n.T("首班车不等了，已经开过来。", "The first train isn't waiting any longer. Here it comes."), false);
            }
            if (timetable.DispatchWait && !dispatchWaitAnnounced)
            {
                dispatchWaitAnnounced = true;
                status(L10n.T("车停在岔心前，等司机室扳道岔。", "The train is holding before the turnout, waiting for the switch in the cab."), false);
            }
        }

        private void OnPhase(LastShiftPhase previous, LastShiftPhase next)
        {
            RefreshNavigation();
            if (!valid()) return;
            string label = timetable.IsLastTrain ? LastShiftText.LastTrainLabel : LastShiftText.EventLabel(timetable.Event);
            switch (next)
            {
                case LastShiftPhase.Approach:
                    LastShiftSounds.PlayAtPlayer(LastShiftSounds.TannoyChime);
                    int lead = Mathf.RoundToInt((float)timetable.PhaseLength(LastShiftPhase.Approach));
                    string note = timetable.IsLastTrain ? LastShiftText.LastTrainNote : LastShiftText.EventNote(timetable.Event);
                    status(L10n.T("站场广播：第 ", "Yard tannoy: train ") + timetable.Trip + L10n.T(" 班，", ", ") + label
                        + L10n.T("，" + lead + " 秒后进站。", ", in " + lead + " seconds. ") + note, timetable.IsExpress || timetable.IsLastTrain);
                    break;
                case LastShiftPhase.Arrival:
                    // 汽笛从车头那节车厢发出（官方事件挂在发声体上做 3D 定位）；进站那一帧车头可能还没摆出来，就跟着玩家放。
                    if (cars[0] != null && cars[0].activeInHierarchy) LastShiftSounds.Play(LastShiftSounds.TrainWhistle, cars[0]);
                    else LastShiftSounds.PlayAtPlayer(LastShiftSounds.TrainWhistle);
                    if (timetable.IsExpress)
                        status(L10n.T("直通快车过站！离开股道！", "Express coming through! Get off the track!"), true);
                    else if (timetable.Training && !timetable.DispatchChosen) { /* 首班：车在岔心停下时另有一句（TickTutorialNotes），这里不重复。 */ }
                    else status(ArrivalLine(), false);
                    break;
                case LastShiftPhase.Dwell:
                    if (timetable.IsLastTrain)
                        status(L10n.T("末班车停稳了。押运车厢的尾梯放了下来，车上的人在往下跳。", "The last train has stopped. The brake van's rear step is down, and the escorts aboard are jumping off."), true);
                    else
                        status(L10n.T("车停稳了，" + LastShiftText.PlatformName(timetable.LineUsed) + "台卸货。",
                            "The train has stopped. Unloading at the " + LastShiftText.LineName(timetable.LineUsed) + " platform."), false);
                    break;
                case LastShiftPhase.Clear:
                    if (timetable.YardClosed)
                    {
                        LastShiftSounds.PlayAtPlayer(LastShiftSounds.TannoyChime);
                        status(L10n.T("末班车出站了。站场广播：封站。便门落了锁，北公路上有人在拉路障。",
                            "The last train has left. Yard tannoy: the yard is closed. The gates are padlocked and someone is dragging a barricade across the north road."), true);
                    }
                    else status(L10n.T("车出站了，股道空了。", "The train's gone. The track is clear."), false);
                    break;
            }
        }

        /// <summary>进站这一刻揭晓加价签：贴在这一侧就是加价货，贴在另一侧这班就没赶上（只写现场看到的）。</summary>
        private string ArrivalLine()
        {
            char line = timetable.LineUsed;
            string into = L10n.T("车进" + LastShiftText.PlatformName(line) + "台了。", "The train is pulling into the " + LastShiftText.LineName(line) + " platform. ");
            if (timetable.Premium == line)
                return into + L10n.T("车皮上贴着加价签。", "There's a premium tag on the wagon.");
            return into + L10n.T("加价签贴在" + LastShiftText.PlatformName(timetable.Premium) + "台的调度单上，这班没赶上。",
                "The premium tag was on the " + LastShiftText.LineName(timetable.Premium) + " platform's dispatch sheet. Not this one.");
        }

        // ---------------- 场景落位 ----------------
        /// <summary>表现层跟在落位后面；出一次错就整层停掉，行车、碰撞、撤离不受影响。</summary>
        private void TickFx(float advance, CharacterMainControl player)
        {
            if (fx == null || fxFaulted) return;
            try { fx.Tick(timetable, advance, Lights, player); }
            catch (Exception e)
            {
                fxFaulted = true;
                Debug.LogWarning(LastShiftRaidScene.LogTag + " 列车表现出错，本趟停用：" + e);
            }
        }

        /// <summary>此刻场上看得见的车：在线的整列；股道刚算空的那几秒是还没进棚的尾车。</summary>
        private List<LastShiftCar> OnTrack()
        {
            List<LastShiftCar> list = timetable.Cars();
            return list.Count > 0 ? list : timetable.LeavingCars();
        }

        private void Place()
        {
            List<LastShiftCar> list = OnTrack();
            Array.Clear(used, 0, used.Length);
            foreach (LastShiftCar c in list)
            {
                int m = c.Model;
                bool show = c.Z >= LastShiftTimetable.ShedZ && c.Z <= 84;
                used[m] = show;
                if (!show) continue;
                Quaternion yaw = Quaternion.Euler(0f, -(float)(c.Yaw * Mathf.Rad2Deg), 0f);
                Vector3 at = new Vector3((float)c.X, 0.06f, -(float)c.Z);
                cars[m].transform.SetPositionAndRotation(at, yaw * baseRotation[m]);
                if (!cars[m].activeSelf) cars[m].SetActive(true);
                BoxCollider body = bodies[m];
                body.transform.SetPositionAndRotation(at + Vector3.up * (BodyHeight * 0.5f), yaw);
                body.size = new Vector3((float)c.Width, BodyHeight, (float)c.Depth);
                if (!body.gameObject.activeSelf) body.gameObject.SetActive(true);
            }
            for (int i = 0; i < cars.Length; i++)
                if (!used[i] && cars[i].activeSelf) { cars[i].SetActive(false); bodies[i].gameObject.SetActive(false); }
            PlaceVanStep();
            if (cart != null)
            {
                double x, y, z;
                timetable.CartPose(out x, out y, out z);
                float spin = timetable.CartHit ? (float)Math.Min(1.2, timetable.Clock - timetable.CartHitClock) * 300f : 0f;
                cart.transform.SetPositionAndRotation(new Vector3((float)x, (float)y + 0.06f, -(float)z), Quaternion.Euler(spin, spin * 0.4f, 0f) * cartRotation);
            }
        }

        /// <summary>
        /// 末班车押运车厢的尾梯：车尾往前 <see cref="VanStepBack"/> m、靠货台那一侧车身外 <see cref="VanStepAcross"/> m，贴地。
        /// 只在末班车在线时跟车；其余时候不动（出口环由班次表关着）。
        /// </summary>
        private void PlaceVanStep()
        {
            LastShiftCar van;
            if (vanStep == null) return;
            if (!timetable.IsLastTrain || !timetable.TryVan(out van))
            {
                // 车不在：锚点回到站界外，关着的出口不留在股道上（走过去也不会冒「封站」那一句）。
                if (vanStep.position != VanStepParking) vanStep.position = VanStepParking;
                return;
            }
            double co = Math.Cos(van.Yaw), sn = Math.Sin(van.Yaw);
            double side = timetable.LineUsed == 'W' ? -1 : 1, back = van.Depth * 0.5 - VanStepBack, across = van.Width * 0.5 + VanStepAcross;
            // 车身坐标：沿车 (sin, cos) 指向车尾（+z），横向 (cos, -sin)。
            double x = van.X + sn * back + co * side * across, z = van.Z + co * back - sn * side * across;
            Vector3 at = new Vector3((float)x, 0f, -(float)z);
            float ground;
            if (world.TryGroundAt(at, out ground)) at.y = ground;
            vanStep.position = at;
        }

        /// <summary>车体擦到人：只往同一侧推出去，不带着人走、也不让人从车身里穿过去（原型 resolveTrainSides）。司机室楼面与跨线桥上不推。</summary>
        private void PushOut(CharacterMainControl player, double px, double pz, float y)
        {
            if (y > 3.6f) return;
            foreach (LastShiftCar c in OnTrack())
            {
                double dx = px - c.X, dz = pz - c.Z, co = Math.Cos(c.Yaw), sn = Math.Sin(c.Yaw);
                double across = co * dx - sn * dz, along = sn * dx + co * dz;
                if (Math.Abs(across) > c.Width / 2 + 0.24 || Math.Abs(along) > c.Depth / 2 + 0.24) continue;
                double side = across < 0 ? -1 : 1, r = c.Width / 2 + 0.25;
                double xx = c.X + co * side * r + sn * along, zz = c.Z - sn * side * r + co * along;
                player.SetPosition(new Vector3((float)xx, y + 0.05f, -(float)zz));
                return;
            }
        }

        /// <summary>进出站保留整条股道的封线；车停稳后按实际车厢占地封路，让寻路绕过车头与车尾。</summary>
        private void RefreshNavigation()
        {
            if (navigation == null) return;
            char line = timetable.LineUsed;
            bool stopped = timetable.Phase == LastShiftPhase.Dwell;
            bool heavy = timetable.IsHeavy;
            string state = stopped ? "parked" + line + (heavy ? "_heavy" : "") : timetable.TrainOnLine ? "on" + line : "clear";
            if (state == navState) return;
            if (timetable.TrainOnLine)
            {
                LastShiftParkedTrain parked = stopped ? LastShiftTimetable.ParkedTrain(line, heavy) : null;
                navigation.SetWalkable((a, b, c) => !TrainBlocksTriangle(a, b, c, line, parked));
            }
            else navigation.SetWalkable(delegate { return true; });
            navState = state;
        }

        internal static bool TrainBlocksTriangle(Vector3 a, Vector3 b, Vector3 c, char line, LastShiftParkedTrain parked)
        {
            return LastShiftTimetable.TrainBlocksTriangle(a.x, a.y, -a.z, b.x, b.y, -b.z, c.x, c.y, -c.z, line, parked);
        }

        /// <summary>HUD 小标行：哪台进车、到哪一步、还剩几秒、班次事件。</summary>
        internal string Chip()
        {
            if (timetable.YardClosed) return L10n.T("封站 · 不再来车", "Yard closed · no more trains");
            string phase;
            switch (timetable.Phase)
            {
                case LastShiftPhase.Approach: phase = L10n.T("鸣笛预告", "Whistle"); break;
                case LastShiftPhase.Arrival: phase = L10n.T("进站", "Arriving"); break;
                case LastShiftPhase.Dwell: phase = L10n.T("停靠卸货", "Unloading"); break;
                case LastShiftPhase.Depart: phase = L10n.T("出站", "Departing"); break;
                default: phase = L10n.T("线路净空", "Line clear"); break;
            }
            string seconds = timetable.DispatchWait ? L10n.T(" · 等你扳岔", " · waiting for the switch") : " " + Mathf.CeilToInt((float)timetable.SecondsLeft) + L10n.T(" 秒", " s");
            string evt = timetable.IsLastTrain && timetable.Phase != LastShiftPhase.Clear ? " · " + LastShiftText.LastTrainLabel
                : timetable.Event == LastShiftEvent.Normal || timetable.Phase == LastShiftPhase.Clear ? "" : " · " + LastShiftText.EventLabel(timetable.Event);
            string premium = timetable.PremiumRevealed && timetable.Premium == timetable.LineUsed ? L10n.T(" · 加价", " · premium") : "";
            int left = timetable.Phase == LastShiftPhase.Clear ? timetable.TrainsLeft - 1 : timetable.TrainsLeft;
            string count = timetable.UpcomingIsLast && timetable.Phase == LastShiftPhase.Clear ? L10n.T(" · 下一班是末班", " · next is the last")
                : left <= 1 ? "" : L10n.T(" · 封站前还有 " + left + " 班", " · " + left + " trains before closing");
            return LastShiftText.PlatformName(timetable.Line) + L10n.T("台", "") + " · " + phase + seconds + evt + premium + count;
        }

        /// <summary>
        /// HUD 目标行：首班教学按步骤给；之后给常态目标。只在字变化时才算「目标更新」（SkyIslandHud 自己去重）。
        /// <paramref name="signedThisTrain"/> 是这一班已经签过，<paramref name="signatures"/> 是本趟一共签了几柜。
        /// </summary>
        internal string Objective(bool signedThisTrain, int signatures)
        {
            if (timetable.Training && !timetable.CartHit)
                return L10n.T("站到南护栏后面，看首班车进站", "Stand behind the south rail and watch the first train come in");
            if (timetable.Training && !timetable.DispatchChosen)
                return L10n.T("沿坡道上悬车楼司机室，扳道岔，把首班车放进东台", "Climb the ramp to the suspended cab and throw the switch to send the first train to the east platform");
            if (timetable.Training && timetable.Phase == LastShiftPhase.Arrival)   // 岔扳好了，车还没停稳：这时道岔已经锁住，不能再叫人去扳
                return timetable.LineUsed == 'W'
                    ? L10n.T("下楼去西台，等首班车停稳", "Head down to the west platform and wait for the first train to stop")
                    : L10n.T("下楼去东台，等首班车停稳", "Head down to the east platform and wait for the first train to stop");
            if (timetable.YardClosed)
                return L10n.T("封站了：闯过北公路的路障撤离", "The yard is closed: fight through the north road barricade");
            bool docked = timetable.Phase == LastShiftPhase.Dwell;
            if (timetable.IsLastTrain && (docked || timetable.Phase == LastShiftPhase.Depart))
                return signedThisTrain || !docked
                    ? L10n.T("扒上末班车押运车厢的尾梯撤离", "Grab the last train's brake-van step to get out")
                    : L10n.T("签下末班这一柜，再扒上押运车厢的尾梯", "Sign for the last train's cabinet, then grab the brake-van step");
            string manifest = LastShiftText.ManifestName(Manifest);
            string manifestSuffix = L10n.T("（" + manifest + "）", " (" + manifest + ")");
            if (docked && !signedThisTrain)
                return L10n.T("在停靠一侧的铅封柜签收", "Sign for the sealed cargo at the platform where the train stops") + manifestSuffix;
            if (signatures == 0)
                return L10n.T("扳道岔选台，等下一班进站签收", "Throw the switch, then sign when the next train stops") + manifestSuffix;
            return L10n.T("再等一班多签一柜，或带货从北公路撤离", "Wait for another train and sign again, or leave with the cargo by the north road");
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            timetable.PhaseChanged -= OnPhase;
            if (fx != null) { try { fx.Dispose(); } catch (Exception e) { Debug.LogWarning(LastShiftRaidScene.LogTag + " 列车表现收尾失败：" + e.Message); } }
            fx = null;
            Yard = null;
            Lights = null;
            if (navigation != null) { try { navigation.SetWalkable(delegate { return true; }); } catch (Exception e) { Debug.LogWarning(LastShiftRaidScene.LogTag + " 收尾恢复导航可走性失败：" + e.Message); } }
            foreach (GameObject g in interactables) if (g != null) UnityEngine.Object.Destroy(g);
            interactables.Clear();
            if (holder != null) UnityEngine.Object.Destroy(holder.gameObject);
        }

        private static int FirstLayer(int mask)
        {
            for (int i = 0; i < 32; i++) if ((mask & (1 << i)) != 0) return i;
            return 0;
        }
    }

    /// <summary>编组站的机关交互（道岔、轨道车铃、运单牌、押运钢印侧柜……）：名字在靠近时按当前语言取，读条时长写进官方私有字段。</summary>
    public sealed class LastShiftDeviceInteractable : BossRushBuildingInteractableBase
    {
        private string key = "BossRush_LastShift_Device";
        private Func<string> label;
        private string labelText;
        private Func<bool> available;
        private Action action;

        protected override string InteractNameKey { get { return key; } }
        protected override string LogPrefix { get { return LastShiftRaidScene.LogTag + " "; } }

        internal void Bind(string id, float seconds, Func<string> title, Func<bool> canUse, Action callback)
        {
            key = "BossRush_LastShift_Device_" + id;
            label = title; available = canUse; action = callback;
            Relabel();
            ModeFItemConfigHelper.SetHiddenMember(this, "interactTime", seconds);
            if (Mathf.Abs(InteractTime - seconds) > 0.01f)
                Debug.LogWarning(LastShiftRaidScene.LogTag + " 机关读条时长没有写进官方字段（可能已改名），将变成立即完成：" + id);
        }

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

        protected override void OnInteractCompleted() { if (action != null) action(); }
    }
}
