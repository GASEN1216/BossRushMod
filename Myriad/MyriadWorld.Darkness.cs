using System;
using System.Collections.Generic;
using BossRush.Utils;
using Duckov.Utilities;
using ItemStatsSystem;
using UnityEngine;
using Step = CharacterSoundMaker.FootStepTypes;

namespace BossRush
{
    internal sealed partial class MyriadWorld
    {
        // 本趟独立抽签，绝不从发牌、箱子或鼓点的随机流取数。
        private sealed class Night
        {
            internal readonly System.Random Draw = new System.Random();
            internal readonly CharacterMainControl Who = CharacterMainControl.Main;
            internal int Limit, Count, NextEvent, LastEvent, Hand;
            internal float Next, Start, Until, EventAt, PulseUntil, EchoUntil, HandUntil;
            internal float LastStep, StillSince;
            internal bool Soft, SoftTold, Sun, LastGlimpse, Damp, Follower, Walking;
            internal float Boost, Span;
            internal string Footstep, StopLine;
            internal int WetCount;
            internal bool WetTold, Witnessed;
            internal Vector3 EchoAt, Prev, Heading, HandPoint;
            internal readonly (float At,Vector3 Point,Vector3 Heading)[] Pending =
                new (float At,Vector3 Point,Vector3 Heading)[4];
            internal int FirstStep, Steps, FirstStop, Stops;
            internal readonly (float At, Vector3 Foot, string Sound)[] Pauses =
                new (float At, Vector3 Foot, string Sound)[8];
            internal MyriadHouse Home;
            internal MyriadDeck Deck;
            internal ulong Dims, EavesSeen;
            internal HouseLight EavesGlow;
            internal float EavesUntil;
            internal MyriadEcho Echo;
            internal MyriadPaperDouble Doll;
            internal readonly List<AICharacterController> Nearby = new List<AICharacterController>(32);
            internal bool Turned, PaperRound;
            internal MyriadHandLight HandLight;
            internal MyriadHouse HandHome;
            internal int HandPane;
            internal MyriadWetPrints Prints;
            internal MyriadDarkness Hud;
            internal MyriadDarkness Screen { get { return Hud ?? (Hud = new MyriadDarkness()); } }
            internal float Between(float min, float max) { return Mathf.Lerp(min, max, (float)Draw.NextDouble()); }
            internal string Either(string a, string b) { return Draw.Next(2) == 0 ? a : b; }
            internal void Say(string key)
            {
                string text = MyriadLines.Text(key);
                if (key.StartsWith("M2.", StringComparison.Ordinal)) Screen.Murmur(text);
                else Screen.Say(text);
            }
        }

        private Night night;
        // 戏台关掉惊喜会清掉对象和订阅，同一趟的次数、冷却和已用的转身机会仍然保留。
        private (int Limit,int Count,float Next,bool Told,bool Turned) nightBudget;
        private bool Reduced { get { return mapData == null || mapData.ReducedMotion; } }
        // 吓人的这一段出了错，只停它自己，不能把整趟出击退掉。
        private bool hushed;
        private bool CanHaunt { get { return !disposed && !hushed && !First && Story.SecondChapter && !Story.Banished; } }

        private void InitNight()
        {
            if (!CanHaunt || night != null) return;
            var n = night = new Night();
            n.Screen.Preheat();
            if (nightBudget.Limit == 0)
            {
                n.Limit = n.Draw.Next(2, 5);
                n.Next = Time.time + n.Between(45, 90);
            }
            else
            {
                n.Limit = nightBudget.Limit;
                n.Count = nightBudget.Count;
                n.Next = nightBudget.Next;
                n.SoftTold = nightBudget.Told;
                n.Turned = nightBudget.Turned;
            }
            if (n.Who) n.Who.OnShootEvent += NightShot;
            GateLit += NightGate;
            CA_UseItem.OnItemUsedByPlayer += NightUse;
            CharacterSoundMaker.OnFootStepSound += NightStep;
            InitMisdirection();
        }

        // 剧情与战斗永远优先。部分小头目没有专曲，直接检查本层的交战状态。
        private bool NightBlocked(Vector3 p, bool openingMap = false)
        {
            if (!CanHaunt || night == null || !night.Who || !night.Who.Health || night.Who.Health.IsDead ||
                departed != 0 || Traveling || InCloset || TokenBusy || shifting || TowerMoving || Time.timeScale <= 0 ||
                Current == MyriadDeck.Tower || BranchCinematic || doorQuiet != null || restAt > 0 ||
                HoldingKeeper || chiefCard != null && chiefCard.Showing || Narrating || sounds.InBattle ||
                reading != null || DialogueManager.IsDialogueActive || Dialogues.DialogueUI.Active ||
                !openingMap && (map.IsOpen || BossRushUI.IsOfficialHudHidden()) || BossRushUI.IsGamePaused())
                return true;
            foreach (var d in duels.Values)
                if (d.Post.Slot.Chief != MyriadChief.None && d.Post.Home.Deck == Current && ActivePost(d.Post) &&
                    (d.Music || d.Tell.Pending || (p - d.Actor.transform.position).sqrMagnitude < 18f*18f)) return true;
            return false;
        }

        private bool NearDrum(float seconds)
        {
            return galleryClock.Due > 0 && galleryClock.Due - Time.time <= seconds ||
                wellClock.Due > 0 && wellClock.Due - Time.time <= seconds;
        }

        private bool NightDimmed(MyriadDeck layer, int id)
        {
            return night != null && night.Deck == layer && (night.Dims & (1UL << id)) != 0;
        }

        private void Shade(Night n, MyriadHouse home)
        {
            if (home == n.Home) return;
            ulong mask = 0;
            if (home != null)
            {
                mask = 1UL << home.Id;
                for (int side = 0; side < 4; ++side)
                {
                    var neighbour = Find(home.Deck, home.Position + NightAxis(side) * MyriadGrid.Pitch);
                    if (neighbour != null) mask |= 1UL << neighbour.Id;
                }
            }
            ulong changed = n.Dims ^ mask;
            n.Home = home;
            n.Dims = mask;
            for (int i = 0; changed != 0; ++i, changed >>= 1)
            {
                if ((changed & 1) == 0) continue;
                bool other = n.Deck == MyriadDeck.Gallery && (grannyDark.Contains(i) ||
                    flickerRoom != null && flickerRoom.Id == i);
                // 只收回自己的一层暗色。Dim 仍让每面纸窗按各自的灯芯和击灭状态重算。
                paper?.Dim(n.Deck, i, other || (mask & (1UL << i)) != 0);
            }
        }

        private static Vector3 NightAxis(int side)
        {
            return side == 0 ? Vector3.forward : side == 1 ? Vector3.right : side == 2 ? Vector3.back : Vector3.left;
        }

        private void NightShot(DuckovItemAgent agent)
        {
            PulseLight();
            NightGun(agent);
            if (night != null && night.Hand != 0) RemoveHand(night);
            if (night != null && night.Doll) RemoveDouble(night);
        }
        private void NightGate(int id) { PulseLight(); }

        // 点灯只能在檐上，那里不触发孤灯。灯油真正点燃的那盏灯在下层口投光，
        // 每次孤灯首次走过该盏正下方时扩圈。跟随檐门实际位置，不另给点灯或撤离资格。
        private void EavesLightBelow(Night n,Vector3 point,float now)
        {
            if (LampCount==0) return;
            foreach (var site in lampChoices)
            {
                if (!site || !site.Glow || !site.Glow.enabled) continue;
                ulong bit=1UL<<site.Room.Id;
                if ((n.EavesSeen&bit)!=0) continue;
                var anchor=site.Glow.transform;
                var source=anchor.position;
                float dx=point.x-source.x,dz=point.z-source.z;
                if (dx*dx+dz*dz>5.4f*5.4f) continue;
                n.EavesSeen|=bit;
                PulseLight();
                n.EavesUntil=n.PulseUntil;
                n.EavesGlow.Anchor=anchor;
                n.EavesGlow.Point=anchor.InverseTransformPoint(new Vector3(source.x,point.y+2.35f,source.z));
                n.EavesGlow.Colour=site.Glow.color;
                break;
            }
            if (!n.EavesGlow.Anchor) return;
            float remaining=Mathf.Clamp01((n.EavesUntil-now)/.78f);
            n.EavesGlow.Render(Root,Session,.83f*Mathf.SmoothStep(0,1,remaining));
            if (remaining==0) n.EavesGlow.Anchor=null;
        }
        private void NightUse(Item item)
        {
            if (night == null || !item) return;
            if (item.Tags != null && (item.Tags.Contains("Injector") || item.Tags.Contains("Medic") || item.Tags.Contains("Medical")))
            {
                PulseLight();
                if (night.Doll) RemoveDouble(night);
                var usage = item.GetComponent<UsageUtilities>();
                if (usage && usage.hasSound) RecordAction(usage.useSound);
            }
        }
        internal void PulseLight(float scale = 1.4f, float seconds = .78f)
        {
            var n = night;
            if (n != null && n.Until > Time.time && !n.Soft && !Reduced && CanHaunt)
            {
                n.Boost = Mathf.Clamp(scale, 1, 1.4f) - 1;
                n.Span = Mathf.Clamp(seconds, .6f, .9f);
                n.PulseUntil = Time.time + n.Span;
            }
        }

        private void NightStep(Vector3 at, Step type, CharacterMainControl who)
        {
            var n = night;
            if (n == null || who != n.Who || !who || type == Step.swim || n.Until <= Time.time ||
                !n.Damp && !n.Follower || who.FootStepMaterialType == Duckov.AudioManager.FootStepMaterialType.noSound)
                return;
            if (n.Damp && n.Steps<n.Pending.Length)
            {
                // 冲刺时两次触地可能只隔 0.2 秒。前一个湿印还未落下时也得记住下一步。
                n.Pending[(n.FirstStep+n.Steps)%n.Pending.Length]=(Time.time+.27f,at,n.Heading);
                n.Steps++;
            }
            if (n.Follower)
            {
                bool heavy = type == Step.walkHeavy || type == Step.runHeavy;
                n.Footstep = "Char/Footstep/footstep_" + who.FootStepMaterialType + (heavy ? "_heavy" : "_light");
                n.LastStep = Time.time;
            }
        }

        private void FollowSteps(Night n, Vector3 p)
        {
            var delta = p - n.Prev;
            delta.y = 0;
            n.Prev = p;
            if (delta.sqrMagnitude > .16f * Time.deltaTime * Time.deltaTime)
            {
                n.Heading = delta.normalized;
                n.Walking = true;
                n.StillSince = 0;
            }
            else if (n.Walking)
            {
                n.StillSince = Time.time;
                n.Walking = false;
                if (n.Follower && n.Footstep!=null && n.StillSince-n.LastStep < .55f && n.Stops<n.Pauses.Length)
                {
                    // 延迟脚步属于停下的那一刻，重新起步也要响在身后原处。
                    var behind = n.StopLine == "M2.ev3.2"
                        ? -n.Heading*.78f + Vector3.Cross(n.Heading,Vector3.up)*.25f : -n.Heading*.82f;
                    n.Pauses[(n.FirstStop+n.Stops)%n.Pauses.Length]=(Time.time+.4f,p+behind,n.Footstep);
                    ++n.Stops;
                }
                n.Footstep = null;
            }
            while (n.Stops>0 && Time.time>=n.Pauses[n.FirstStop].At)
            {
                var stop=n.Pauses[n.FirstStop];
                n.Pauses[n.FirstStop]=default;
                n.FirstStop=(n.FirstStop+1)%n.Pauses.Length;
                --n.Stops;
                if (!sounds.Whisper(stop.Sound,stop.Foot,.64f)) continue;
                n.Witnessed = true;
                if (n.StopLine != null && !n.Screen.Speaking)
                {
                    n.Say(n.StopLine);
                    n.StopLine = null;
                }
            }
            while (n.Damp && n.Steps>0 && Time.time>=n.Pending[n.FirstStep].At)
            {
                var step=n.Pending[n.FirstStep];
                n.FirstStep=(n.FirstStep+1)%n.Pending.Length;
                --n.Steps;
                var foot = (n.Walking || n.Steps>0 ? step.Point : p) - step.Heading*.28f;
                RaycastHit hit;
                if (Physics.Raycast(foot + Vector3.up*.55f, Vector3.down, out hit, 1.05f,
                    GameplayDataSettings.Layers.groundLayerMask.value, QueryTriggerInteraction.Ignore))
                {
                    n.Prints.Leave(hit.point, step.Heading);
                    sounds.Whisper("Char/Footstep/footstep_swim", hit.point, .13f);
                    // 站着不动时没有尾随者的动静。看见一排印或最后一掌追到脚后跟，才给相应的原句。
                    n.Witnessed = true;
                    ++n.WetCount;
                    bool atHeel = !n.Walking && n.Steps == 0;
                    if (!n.WetTold && !n.Screen.Speaking && (atHeel || n.WetCount >= 2))
                    {
                        n.Say(atHeel ? "M2.ev2.2" : "M2.ev2.1");
                        n.WetTold = true;
                    }
                }
            }
            n.Prints?.Tick();
        }

        private bool SolidFoot(Vector3 point, out Vector3 floor)
        {
            RaycastHit hit;
            floor = point;
            if (!Physics.Raycast(point + Vector3.up*.65f, Vector3.down, out hit, 1.22f,
                GameplayDataSettings.Layers.groundLayerMask.value, QueryTriggerInteraction.Ignore)) return false;
            floor = hit.point;
            return !Physics.CheckCapsule(floor + Vector3.up*.32f, floor + Vector3.up*1.12f, .28f,
                (1 << 6) | (1 << paperLayer), QueryTriggerInteraction.Ignore);
        }

        private bool NightDouble(Night n, Vector3 p, bool doorway)
        {
            if (!GameCamera.Instance || n.Home == null || peripheral == null) return false;
            var cam = GameCamera.Instance.renderCamera;
            if (!cam) return false;
            int count = doorway ? 4 : 16;
            int offset = n.Draw.Next(count);
            // 靠近镜头一侧，门楣和瓦檐会盖住歪头。两侧门柱轮流试，不能拿穿墙网点当残影。
            for (int i = 0; i < (doorway ? 8 : count); ++i)
            {
                int dir = (offset+i) % count;
                if (doorway && (n.Home.Doors & ~n.Home.RaisedSide & (1 << dir)) == 0) continue;
                Vector3 axis = doorway ? NightAxis(dir) : Quaternion.Euler(0, dir*22.5f, 0) * Vector3.forward;
                var at = doorway ? n.Home.Position + axis*9.14f +
                    Vector3.Cross(Vector3.up,axis)*((i < count ? 1 : -1)*(n.Home.LaneHalf-.56f)) : p + axis*6.5f;
                Vector3 floor;
                if ((at-p).sqrMagnitude < 4 || !MyriadView.InFrame(cam, at + Vector3.up*.8f) ||
                    Physics.Linecast(p+Vector3.up*.81f, at+Vector3.up*.81f, (1<<6)|(1<<paperLayer),
                        QueryTriggerInteraction.Ignore) || !SolidFoot(at, out floor)) continue;
                var room = doorway ? n.Home : Find(Current, floor);
                var head = cam.WorldToViewportPoint(floor + Vector3.up*.82f);
                if (room == null || head.y < .15f || head.y > .91f || !peripheral.ExposedDouble(cam,room,floor)) continue;
                var image = MyriadEcho.Capture(n.Who, Root, false);
                if (image == null) return false;
                n.Echo = image;
                n.EchoAt = floor;
                n.EchoUntil = Time.time + (doorway ? .25f : 1.8f);
                n.Echo.Place(floor, Quaternion.LookRotation(doorway ? (p-floor).normalized : axis));
                if (doorway) n.Echo.Tilt(36f);
                return true;
            }
            return false;
        }

        // 第一次凑近背影只留记忆。以后另一次单签才有机会转身，不能挤掉同轮的第二签或门框残影。
        private const float PaperLife = 1.7f;
        private void Approach(Night n, float now)
        {
            if (Story.PaperMet == 0)
            {
                if (MyriadRuntimeModule.Persistence?.MarkPaper(1) == true) Story.PaperMet = 1;
                return;
            }
            var who = n.Who;
            var cam = GameCamera.Instance ? GameCamera.Instance.renderCamera : null;
            if (!n.PaperRound || n.Turned || n.NextEvent != 0 || n.LastGlimpse || n.Damp || n.Follower ||
                now + PaperLife > n.Start + 21.95f || InterruptedPaper(who, now) ||
                !MyriadView.InFrame(cam, n.EchoAt + Vector3.up*.8f) || !MyriadPaperDouble.Drawn ||
                !ClearPaperPath(cam, who.transform.position, n.EchoAt)) return;
            n.Doll = MyriadPaperDouble.Raise(who, PaperLife, false, true);
            if (!n.Doll) return;
            n.Turned = true;
            n.Doll.CanPerform = PaperSafe;
            n.Doll.Rushed = SawPaper;
            n.Doll.transform.SetParent(Root, true);
            var away = n.EchoAt - who.transform.position;
            away.y = 0;
            n.Doll.Stand(n.EchoAt, Quaternion.LookRotation(away).eulerAngles.y);
            n.Doll.Burning = at => fx?.Scraps(at, Vector3.up);
            n.Until = Mathf.Max(n.Until, now + PaperLife + .05f);
            peripheral?.Rest(150);
        }

        private bool InterruptedPaper(CharacterMainControl who, float now)
        {
            return !who || Reduced || NearDrum(8f) || now < lastCombat+8f || who.IsInAdsInput ||
                who.CurrentAction != null && who.CurrentAction.Running ||
                who.useItemAction && who.useItemAction.Running || EnemyByPaper(who.transform.position);
        }

        // 未警戒、在背后、追随从的敌人也有威胁。取当前脚点，不等视野表的下一次刷新。
        // 只在起身前及纸人自己的 Update / LateUpdate 中查，不能挤掉同签背影或重置战斗计时。
        private bool EnemyByPaper(Vector3 feet)
        {
            var nearby = night.Nearby;
            nearby.Clear();
            Tenants.CollectEyes(nearby);
            foreach (var ai in nearby)
            {
                var actor = ai.CharacterMainControl;
                if (actor && actor.gameObject.activeInHierarchy && actor.Health && !actor.Health.IsDead &&
                    Team.IsEnemy(actor.Team, Teams.player) && Near(actor, feet, MyriadSight.Torch)) return true;
            }
            return false;
        }

        private bool PaperSafe(MyriadPaperDouble doll)
        {
            var n = night;
            if (n == null || !ReferenceEquals(n.Doll, doll) || n.Until <= 0 || n.Deck != Current ||
                countdown != null || InterruptedPaper(n.Who, Time.time)) return false;
            var feet = n.Who.transform.position;
            if (NightBlocked(feet)) return false;
            if (doll.Rushed == null) return true;
            var cam = GameCamera.Instance ? GameCamera.Instance.renderCamera : null;
            return ClearPaperPath(cam, feet, n.EchoAt);
        }

        // 角色转过门柱或纸窗后，背影可能仍在视口里。只在纸人转身到扑抵之间复核真实遮挡。
        private bool ClearPaperPath(Camera eye, Vector3 feet, Vector3 at)
        {
            if (!eye) return false;
            int walls = (1 << 6) | (1 << paperLayer);
            Vector3 chest = feet + Vector3.up * .81f;
            Vector3 centre = at + Vector3.up * .82f;
            Vector3 shoulder = Vector3.Cross(Vector3.up, centre - chest).normalized * .23f;
            Vector3 lens = eye.transform.position;
            float ceiling = Height(Current) + 6.7f;
            // 一根窄窗棂遮住中心时，旁边还能看到纸人。相机射线只检查本层，避开已切掉的顶层。
            return ClearPaperSide(chest, lens, centre, walls, ceiling) ||
                ClearPaperSide(chest, lens, centre + shoulder, walls, ceiling) ||
                ClearPaperSide(chest, lens, centre - shoulder, walls, ceiling);
        }

        private static bool ClearPaperSide(Vector3 chest, Vector3 lens, Vector3 point, int walls, float ceiling)
        {
            if (Physics.Linecast(chest, point, walls, QueryTriggerInteraction.Ignore)) return false;
            if (lens.y > ceiling)
                lens = Vector3.Lerp(point, lens, (ceiling - point.y) / (lens.y - point.y));
            return !Physics.Linecast(lens, point, walls | (1 << 7), QueryTriggerInteraction.Ignore);
        }

        // 扑到镜头的那一刻记下。不能等到烧完，玩家可能已经按开地图、撤离或换了层。
        private void SawPaper(MyriadPaperDouble doll)
        {
            if (night != null && ReferenceEquals(night.Doll, doll) && doll.Leapt && Story.PaperMet == 1 &&
                MyriadRuntimeModule.Persistence?.MarkPaper(2) == true) Story.PaperMet = 2;
        }

        // 纸人烧尽才复明。转身走开或中途被打断，原来的孤灯照常计时。
        private void KeepDoll(Night n, Vector3 p, float now)
        {
            if (ReferenceEquals(n.Doll, null)) return;
            if (n.Doll && n.Until > 0) return;
            bool leapt = n.Doll.Leapt;
            n.Doll = null;
            if (leapt && n.Until > 0)
            {
                EndNight(n, p, true);
                sounds.Whisper("D16", p, .55f);
            }
        }

        private void RemoveDouble(Night n)
        {
            if (n.Doll)
            {
                n.Doll.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(n.Doll.gameObject);
            }
            n.Doll = null;
            n.Echo?.Visible(false);
            n.Echo?.Dispose();
            n.Echo = null;
        }

        // 纸窗碰撞是一整面，木棂各有窄碰撞。沿纸面切出净空格，掌心落在纸上，
        // 避开抬墙后的空洞、背向镜头的墙以及被灯罩或遮挡挡住的格子。
        private bool PaperHand(Night n, Vector3 p)
        {
            if (!GameCamera.Instance || n.Home == null || !n.Home.Windows.enabled || !peripheral?.Grasp) return false;
            var cam = GameCamera.Instance.renderCamera;
            if (!cam) return false;
            float best = float.PositiveInfinity, span = 0, width = 0, height = 0;
            int selected = -1;
            Vector3 at = default, face = default;
            var body = p + Vector3.up*.75f;
            Vector2 chest = cam.WorldToViewportPoint(body);
            var edge = cam.WorldToViewportPoint(body+cam.transform.right*Mathf.Min(6.2f,n.Screen.Radius));
            float radius = (edge.x-chest.x)*cam.aspect;
            // 第一人称不受黑圈边缘约束，哪扇窗就在眼前用哪扇。
            bool level = MyriadView.EyeLevel(cam);
            if (!level && radius <= .001f) return false;
            var shapes = Library.Get(n.Home.Key).Shapes;
            for (int i = 0; i < shapes.Length; ++i)
            {
                var pane = shapes[i];
                if (pane.Kind != 2 || !n.Home.HasPane(i)) continue;
                var center = n.Home.Position + pane.Center;
                bool x = pane.Size.x < pane.Size.z;
                var normal = x ? Vector3.right : Vector3.forward;
                if (Vector3.Dot(p-center, normal) < 0) normal = -normal;
                // 月光和掌影都在窗棂后、纸面前，两层之间留出深度余量。
                center += normal * (.5f * (x ? pane.Size.x : pane.Size.z) + .021f);
                if (Vector3.Dot(-cam.transform.forward, normal) < .38f) continue;
                var along = x ? Vector3.forward : Vector3.right;
                float half = .5f * (x ? pane.Size.z : pane.Size.x);
                float left = -half;
                for (int bay = 0; bay <= shapes.Length && left < half; ++bay)
                {
                    // 窗棂按包内真实尺寸取左右边界，不能假设等距。每轮都越过一根木棂。
                    float right = half, next = half;
                    foreach (var bar in shapes)
                    {
                        if (bar.Kind != 0 || bar.Size.y < pane.Size.y*.55f) continue;
                        var delta = bar.Center - pane.Center;
                        if (Mathf.Abs(delta.y) > .34f || Mathf.Abs(Vector3.Dot(delta,normal)) > .26f) continue;
                        float post = Vector3.Dot(delta,along), extent = .5f * (x ? bar.Size.z : bar.Size.x);
                        if (post+extent <= left+.0001f || post-extent >= right) continue;
                        right = post-extent;
                        next = post+extent;
                    }
                    float gap = right-left;
                    var point = center + along * ((right+left)*.5f);
                    if (next <= left) break;
                    left = next;
                    if (gap < 1.32f || pane.Size.y < 1.84f || !MyriadView.InFrame(cam,point)) continue;
                    float distance = Vector3.Distance(point,p);
                    if (distance < 2.5f || distance > 8.9f) continue;
                    // 成品瓦檐内沿距纸面约 .72 米。斜看时掌心虽在屏幕里，上半掌可能全在檐后。
                    // 从纸面指向实际镜头求净高，再扣掉跨视线的门柱厚度。不能只用相机朝向。
                    var sight = (cam.transform.position-point).normalized;
                    float facing = Vector3.Dot(sight,normal);
                    if (facing < .43f) continue;
                    float top = 3.67f - .72f * sight.y/facing;
                    float open = gap - .21f * Mathf.Abs(Vector3.Dot(sight,along))/facing;
                    float size = Mathf.Min(1.99f,Mathf.Min(pane.Size.y-.2f,open*1.31f));
                    if (size < 1.62f || top < pane.Center.y+size*.39f) continue;
                    var view = cam.WorldToViewportPoint(point);
                    float area = size * facing / (view.z * Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad)*2);
                    if (area < .039f || view.y < .10f || view.y > .916f) continue;
                    Vector2 deltaView = (Vector2)view-chest;
                    deltaView.x *= cam.aspect;
                    float ratio = level ? .82f : deltaView.magnitude / radius;
                    if (ratio > 1.09f) continue;
                    bool caption = Mathf.Abs(view.y-.79f) < .072f;
                    float score = Mathf.Abs(ratio-.82f)*4f + Mathf.Abs(distance-5.7f)*.34f - facing
                        + (caption ? .86f : 0f);
                    if (score >= best) continue;
                    int solid = (1<<6)|(1<<paperLayer);
                    if (Physics.Linecast(p+Vector3.up*.88f,point,solid,QueryTriggerInteraction.Ignore)) continue;
                    // 角色瞄准必须能打透纸，镜头到掌心和两侧指尖也须无实物遮挡。
                    var reach = along * (.26f * size);
                    var high = point + Vector3.up * (.29f * size);
                    if (Physics.Raycast(point,sight,3.84f,solid,QueryTriggerInteraction.Ignore) ||
                        Physics.Raycast(high+reach,sight,3.84f,solid,QueryTriggerInteraction.Ignore) ||
                        Physics.Raycast(high-reach,sight,3.84f,solid,QueryTriggerInteraction.Ignore)) continue;
                    best = score;
                    selected = i;
                    face = normal;
                    at = point;
                    width = gap;
                    height = pane.Size.y;
                    span = size;
                }
            }
            if (selected < 0) return false;
            var anchor = n.Home.Windows.transform;
            n.Hand = fx.Shadow(anchor, at, face, MyriadPuppet.Slap, span, 1.38f, peripheral.Grasp);
            if (n.Hand <= 0) return false;
            n.HandPoint = at;
            n.HandHome = n.Home;
            n.HandPane = selected;
            n.HandUntil = Time.time + 1.38f;
            n.HandLight = new MyriadHandLight(anchor, at, face, width, height);
            sounds.Whisper("P14", at, .81f);
            return true;
        }

        private void RemoveHand(Night n)
        {
            if (n.Hand != 0) fx?.Cancel(n.Hand);
            n.HandLight?.Dispose();
            n.HandLight = null;
            n.HandHome = null;
            n.Hand = 0;
        }

        private void NightEvent(Night n, int kind, Vector3 p)
        {
            // 场地不合适时改抽短句或脚步，禁止把背影放到墙里，把掌印放到空处。
            if (kind == 6)
            {
                n.LastGlimpse = true;
                return;
            }
            if (kind == 1 && !NightDouble(n,p,false) || kind == 4 && !PaperHand(n,p))
                kind = n.LastEvent == 5 || n.NextEvent == 5 ? 3 : 5;
            if (kind == n.LastEvent) kind = kind == 3 ? 5 : 3;
            switch (kind)
            {
                case 1:
                    n.Say(n.Either("M2.ev1.1","M2.ev1.2"));
                    n.Screen.ClearSightline(n.EchoAt + Vector3.up*.82f);
                    break;
                case 2:
                    n.Damp = true;
                    n.Prints = new MyriadWetPrints(Root);
                    n.WetCount = 0;
                    n.WetTold = false;
                    break;
                case 3:
                    n.Follower = true;
                    n.StopLine = n.Either("M2.ev3.1","M2.ev3.2");
                    break;
                case 4:
                    n.Say(n.Either("M2.ev4.1","M2.ev4.2"));
                    n.Screen.ClearSightline(n.HandPoint);
                    break;
                case 5:
                    n.Screen.Flash(MyriadLines.Text(n.Draw.Next(3) == 0 ? "M2.ev5.1" :
                        n.Either("M2.ev5.2","M2.ev5.3")), 1.5f, true);
                    break;
            }
            n.LastEvent = kind;
            if (kind == 1 || kind == 4 || kind == 5) n.Witnessed = true;
        }

        private void BeginNight(Night n, MyriadHouse home, Vector3 p, float seconds)
        {
            n.Count++;
            n.Soft = Reduced;
            n.EavesSeen = 0;
            n.Start = Time.time;
            n.Until = n.Start + seconds;
            n.Deck = home.Deck;
            n.Sun = n.Deck == MyriadDeck.Gallery && home.Id == Gallery.SunRoom;
            n.Prev = p;
            n.Heading = Vector3.forward;
            n.LastEvent = 0;
            n.PaperRound = false;
            n.Witnessed = false;
            n.EventAt = n.Start + 2.4f;
            // 凑近过一回，下一趟头一次黑下来它还来，这回等着你。
            n.NextEvent = n.Soft ? 0 : Story.PaperMet == 1 && n.Count == 1 ? 1 : n.Draw.Next(1, 7);
            if (!n.Soft)
            {
                Shade(n, home);
                n.Say(n.Either("M2.dark_in.1","M2.dark_in.2"));
                sounds.Whisper("P14", p, .46f);
            }
            else if (!n.SoftTold) { n.SoftTold = true; n.Say("M2.soft_tip"); }
        }

        private void EndNight(Night n, Vector3 p, bool natural)
        {
            bool finish = natural && n.LastGlimpse;
            n.Next = Time.time + n.Between(90,150);
            n.Damp = n.Walking = n.Follower = n.LastGlimpse = false;
            n.Steps=n.FirstStep=n.Stops=n.FirstStop=0;
            Array.Clear(n.Pauses,0,n.Pauses.Length);
            n.Until = n.StillSince = n.PulseUntil = n.EavesUntil = 0;
            n.EavesGlow.Anchor=null;
            if (n.EavesGlow.Host) n.EavesGlow.Host.SetActive(false);
            n.NextEvent = 0;
            n.Footstep = n.StopLine = null;
            RemoveHand(n);
            RemoveDouble(n);
            n.Prints?.Dispose();
            n.Prints = null;
            n.Hud?.Clear(natural || n.Soft != Reduced);
            if (finish && NightDouble(n, p, true))
            {
                sounds.Whisper("D16", n.EchoAt, .55f);
                n.Witnessed = true;
                n.Say(n.Either("M2.ev6.1","M2.ev6.2"));
                n.Screen.ClearSightline(n.EchoAt + Vector3.up*.82f);
            }
            else if (finish && !n.Witnessed && !n.Soft && !Reduced && CanHaunt)
            {
                // 只有复明签落空，且本场从未发生过任何事件时才补位。此时灯已亮，不能再说「灯马上亮了」。
                n.Witnessed = true;
                n.LastEvent = 5;
                n.Screen.Flash(MyriadLines.Text(n.Either("M2.ev5.1","M2.ev5.3")), 1.5f, true);
            }
            // 整座楼卸载时，纸窗和灯的渲染组件可能已经销毁。
            if (!disposed) Shade(n, null);
        }

        private void DarknessFrame(Night n, Vector3 p, float now)
        {
            var home = Find(Current,p);
            if (n.Until <= 0)
            {
                if (n.Count >= n.Limit || n.Next > now || home == null || NearDrum(16f)) return;
                float duration = n.Between(12, 22);
                if (NearDrum(duration + 4)) return;
                BeginNight(n, home, p, duration);
            }
            if (now >= n.Until || home == null)
            {
                EndNight(n, p, home != null);
                return;
            }
            float age = now - n.Start;
            float edge = Mathf.Min(age, n.Until - now);
            float radius = 5.5f + .7f * Mathf.Cos(age * .97f);
            if (n.Soft)
            {
                n.Screen.Mask(6.2f, .58f * Mathf.SmoothStep(0,1,edge/2.2f));
                return;
            }
            Shade(n, home);
            bool sun = Current == MyriadDeck.Gallery && home.Id == Gallery.SunRoom;
            if (sun && !n.Sun) PulseLight();
            n.Sun = sun;
            EavesLightBelow(n,p,now);
            if (now < n.PulseUntil)
                radius *= 1 + n.Boost * Mathf.SmoothStep(0, 1, (n.PulseUntil - now) / n.Span);
            float veil = .955f * Mathf.SmoothStep(0, 1, age / .14f);
            // 纸人站在圈边上，灯圈往它那边挪过去，两个都照得见。脸扑上来时黑幕让开，由它自己压暗。
            // 背影还没转身时只歪过去一点，刚好够看清那身衣服。
            n.Screen.Lean(n.EchoAt, n.Doll ? .62f * Mathf.SmoothStep(0, 1, n.Doll.Age / .4f) :
                n.Echo != null ? .36f * Mathf.SmoothStep(0, 1, (now - n.EchoUntil + 1.8f) / .4f) : 0);
            if (n.Doll && n.Doll.Flying) veil = 0;
            n.Screen.Mask(radius, veil);
            if (n.NextEvent > 0 && now >= n.EventAt)
            {
                int kind = n.NextEvent;
                n.NextEvent = 0;
                if (!n.PaperRound && n.LastEvent == 0 && !n.LastGlimpse && n.Draw.Next(2) == 1)
                {
                    int other = n.Draw.Next(1,6);
                    n.NextEvent = other >= kind ? other+1 : other;
                    n.EventAt = now + n.Between(3.2f, 5.2f);
                }
                if (kind == 1 && !n.PaperRound && n.LastEvent == 0 && n.NextEvent == 0 && !n.LastGlimpse &&
                    !n.Turned && n.Until - n.Start >= 12.25f && Story.PaperMet > 0 &&
                    (Story.PaperMet == 1 || n.Draw.Next(6) == 0))
                {
                    // 先抽完原有的一至两签。只把单独的背影留到尾声，仍给满 1.8 秒靠近。
                    // 最早听见 P10 时再演 1.7 秒已满 12 秒，最迟也赶得及在 22 秒内收束。
                    n.PaperRound = true;
                    n.NextEvent = 1;
                    n.EventAt = Mathf.Clamp(n.Until - PaperLife - .9f, n.Start + 10.35f, n.Start + 18.35f);
                }
                else NightEvent(n, kind, p);
            }
            if (n.Hand != 0)
            {
                if (now >= n.HandUntil || !n.HandHome.HasPane(n.HandPane)) RemoveHand(n);
                else n.HandLight.Tick(n.HandUntil-now);
            }
            if (n.Damp || n.Follower) FollowSteps(n, p);
            // 一直没迈步的玩家不可能被脚印追上。保留原来的抽签数，只把一次未生效的签换成短句。
            // 只在正常黑圈内处理，减晕、离层、开图、关闭惊喜等收尾均不会来到这里。
            if (!n.Witnessed && !n.LastGlimpse && n.NextEvent == 0 && (n.Damp || n.Follower) &&
                n.Until-now <= 2f && n.Steps == 0 && n.Stops == 0)
            {
                n.Damp = n.Follower = false;
                NightEvent(n, 5, p);
            }
        }

        private void TickNight(Vector3 p)
        {
            var n = night;
            if (n == null) return;
            if (!CanHaunt) { DisposeNight(); return; }
            float now = Time.time;
            bool blocked = NightBlocked(p) || NearDrum(4) || countdown != null;
            bool indoors = Current == MyriadDeck.Gallery || Current == MyriadDeck.Well;
            if (blocked || !indoors || n.Until > 0 && (n.Deck != Current || n.Soft != Reduced))
            {
                if (n.Until > 0) EndNight(n, p, false);
                if (n.Echo != null) RemoveDouble(n);
                if (n.Hud != null && n.Hud.Speaking) n.Hud.Hush();
            }
            if (n.Echo != null && (now >= n.EchoUntil || n.Until > 0 && (p - n.EchoAt).sqrMagnitude <= 5.1f*5.1f))
            {
                bool near = n.Until > 0 && now < n.EchoUntil;
                // 记的是玩家凑近时背影散去。声道暂满也不能吞掉这次相遇。
                if (n.Until > 0) sounds.Whisper("P10", n.EchoAt, .64f);
                RemoveDouble(n);
                if (near && !blocked) Approach(n, now);
            }
            KeepDoll(n, p, now);
            if (!blocked && indoors) DarknessFrame(n, p, now);
            TickMisdirection(p, blocked || Reduced || n.Until > 0 || n.Echo != null);
            MyriadPaperDouble.Draw(2);
        }

        private void HushNight(Exception why)
        {
            hushed = true;
            Debug.LogError("[Myriad] night stopped " + why);
            DisposeNight();
        }

        private void DisposeNight()
        {
            var n = night;
            if (n == null) return;
            if (n.Who) n.Who.OnShootEvent -= NightShot;
            GateLit -= NightGate;
            CA_UseItem.OnItemUsedByPlayer -= NightUse;
            CharacterSoundMaker.OnFootStepSound -= NightStep;
            if (n.Until > 0) EndNight(n, Vector3.zero, false);
            if (n.EavesGlow.Host) UnityEngine.Object.Destroy(n.EavesGlow.Host);
            nightBudget=(n.Limit,n.Count,n.Next,n.SoftTold,n.Turned);
            RemoveDouble(n);
            DisposeMisdirection();
            sounds?.StopWhispers();
            n.Hud?.Dispose();
            night = null;
        }

        // 只控制半程错字。撤离读秒独立于惊喜开关、孤灯界面与减晕偏好。
        private bool ShowWrongExit(float elapsed, float hold)
        {
            return elapsed >= hold * .5f && elapsed < hold * .5f + .3f &&
                night != null && night.Who && !Reduced && !NightBlocked(night.Who.transform.position);
        }

        partial void InitMisdirection();
        partial void TickMisdirection(Vector3 p, bool blocked);
        partial void RecordAction(string key);
        partial void DisposeMisdirection();
    }
}
