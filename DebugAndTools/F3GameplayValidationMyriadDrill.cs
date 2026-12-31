#if BOSSRUSH_DEV
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Saves;
using UnityEngine;
using UnityEngine.UI;

namespace BossRush
{
    // 上排为会自动还原的同步核对。其余是专用测试档上的人工控制，实际运行当前地图逻辑。
    internal sealed partial class F3GameplayValidationRunner
    {
        internal static void MapDrillPanels(ModBehaviour host, Transform parent, Font font, Action<string,bool> tell)
        {
            MoonwatchPanel(host, parent, font, tell);
            MyriadPanel(host, parent, font, tell);
        }

        internal static void MyriadPanel(ModBehaviour host,Transform parent,Font font,Action<string,bool> tell)
        {
            var line=F3DebugUiKit.CreateRow(parent).transform;
            F3DebugUiKit.CreateActionButton(line,font,L10n.T("万间演练（图内）","Myriad drill (in raid)"),
                BossRushHudColors.Warning,()=>MyriadControl(host,tell,0,null,null));
            F3DebugUiKit.CreateActionButton(line,font,L10n.T("清空万间进度（测试档）","Reset Myriad (test save)"),
                BossRushHudColors.Warning,()=>MyriadReset.Confirm(host,parent.gameObject,tell));
            line=F3DebugUiKit.CreateRow(parent).transform;
            var seed=F3DebugUiKit.CreateInputField(line,font,"-1",86);
            F3DebugUiKit.CreateLabel(line,font,L10n.T("摆法种子（-1 首访）","Layout seed (-1 first visit)"),16,
                BossRushHudColors.TextPrimary,FontStyle.Normal);
            line=F3DebugUiKit.CreateRow(parent).transform;
            var pattern=F3DebugUiKit.CreateInputField(line,font,"0",55);
            F3DebugUiKit.CreateActionButton(line,font,L10n.T("出发 0 平 1 急 2 反 3 哑","Enter 0 Plain 1 Rush 2 Reverse 3 Silent"),
                BossRushHudColors.SurfaceRaised,()=>MyriadControl(host,tell,1,seed,pattern));
            line=F3DebugUiKit.CreateRow(parent).transform;
            var lane=F3DebugUiKit.CreateInputField(line,font,"0",55);
            var steps=F3DebugUiKit.CreateInputField(line,font,"1",55);
            F3DebugUiKit.CreateActionButton(line,font,L10n.T("排 0–5 横 6–13 竖，±1 或 ±2","Row 0–5 / col 6–13, ±1 or ±2"),
                BossRushHudColors.SurfaceRaised,()=>MyriadControl(host,tell,2,lane,steps));
            line=F3DebugUiKit.CreateRow(parent).transform;
            var target=F3DebugUiKit.CreateInputField(line,font,"0",55);
            F3DebugUiKit.CreateActionButton(line,font,L10n.T("推到门口（屋号 0–47）","Bring to door (0–47)"),
                BossRushHudColors.SurfaceRaised,()=>MyriadControl(host,tell,3,target,null));
            F3DebugUiKit.CreateActionButton(line,font,L10n.T("立刻敲鼓","Beat now"),
                BossRushHudColors.SurfaceRaised,()=>MyriadControl(host,tell,4,null,null));
            line=F3DebugUiKit.CreateRow(parent).transform;
            var deck=F3DebugUiKit.CreateInputField(line,font,"0",55);
            F3DebugUiKit.CreateActionButton(line,font,L10n.T("去 0 檐 1 廊 2 井 3 鼓楼","0 Eaves 1 Hall 2 Well 3 Tower"),
                BossRushHudColors.SurfaceRaised,()=>MyriadControl(host,tell,5,deck,null));
            line=F3DebugUiKit.CreateRow(parent).transform;
            var boss=F3DebugUiKit.CreateInputField(line,font,"1",55);
            F3DebugUiKit.CreateActionButton(line,font,L10n.T("召头目（1–12，1 掌鼓人）","Summon chief (1–12, 1 Drumkeeper)"),
                BossRushHudColors.SurfaceRaised,()=>MyriadControl(host,tell,6,boss,null));
        }

        private static void MyriadControl(ModBehaviour host,Action<string,bool> tell,int button,InputField a,InputField b)
        {
            try
            {
                int x=0,y=0;
                if (a && !int.TryParse(a.text,out x) || b && !int.TryParse(b.text,out y))
                { tell(L10n.T("请输入整数","Enter whole numbers"),true); return; }
                string message;
                bool ok=MyriadAction(host,button,x,y,tell,out message);
                tell(message,!ok);
            }
            catch (Exception ex) { tell(ex.Message,true); }
        }

        internal static bool MyriadAction(ModBehaviour host,int button,int x,int y,Action<string,bool> tell,out string message)
        {
            EnsureAttached(host);
            message=L10n.T("请先标记专用测试档，等切图与保存结束","Mark a test save and wait for loading and saving to finish");
            if (!host || !ModBehaviour.DevModeEnabled || !_instance || _instance._running || !IsDedicatedCurrentSlot() ||
                SavesSystem.IsSaving || SceneLoader.IsSceneLoading || !LevelManager.AfterInit ||
                !CharacterMainControl.Main || !BossRushPacks.IsOn(BossRushPackIds.Myriad)) return false;
            if (button==1)
            {
                if (!CanRunManualProgression(host,out message)) return false;
                message=L10n.T("请检查种子、鼓谱和万间资源包","Check seed, pattern and Myriad assets");
                if (x< -1 || (uint)y>=4 || !MyriadSession.CanEnter(host) || !MyriadRaidScene.HasAssets()) return false;
                MyriadSession.DevEnter(host,(MyriadPattern)y,x);
                message="Myriad "+(MyriadPattern)y+" #"+x;
                return true;
            }
            message=L10n.T("请进万间，等移排与弹窗结束","Enter the Myriad, wait for shifts and close popups");
            var session=host.GetComponent<MyriadSession>();
            if (!session || !session.Ready || Dialogues.DialogueUI.Active || ZombieModeUIHelper.ModalInputLeaseCount!=0) return false;
            var game=MyriadRoster.Live;
            if (game==null || !game.DevReady) return false;
            if (button!=0) return game.DevAction(button,x,y,tell,out message);
            return _instance.MyriadSuite(game,out message);
        }

        private bool MyriadSuite(MyriadWorld game,out string message)
        {
            var previous=_coverage;
            _running=true;
            try
            {
                _coverage=null;
                _failedIds.Clear();
                _skippedIds.Clear();
                _passed=_failed=_skipped=_warnings=0;
                _reportWriteFailed=false;
                _runId="myriad_"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff");
                _lastReportPath=_reportPath=Path.Combine(Application.persistentDataPath,"BossRushTestReports",
                    "BossRushValidation_"+_runId+".log");
                Directory.CreateDirectory(Path.GetDirectoryName(_reportPath));
                WriteRaw("Myriad | runId="+_runId+" | read_only=false | drill=true | save=false");
                RunSyncCase("MY_DRILL_ASSEMBLY",game.DevAssembly);
                RunSyncCase("MY_DRILL_BOARDS",game.DevBoards);
                RunSyncCase("MY_DRILL_ROSTER",game.DevRoster);
                bool ok=_failed==0 && _skipped==0 && !_reportWriteFailed;
                _status="Myriad "+(ok?"PASS":"INCOMPLETE")+" | pass="+_passed+" fail="+_failed;
                WriteRaw("SUMMARY | "+_status);
                message=_status+" "+_reportPath;
                return ok && !_reportWriteFailed;
            }
            finally
            {
                _coverage=previous;
                _running=false;
            }
        }
    }

    internal sealed partial class MyriadSession
    {
        private int? devLayout;
        internal static void DevEnter(ModBehaviour owner,MyriadPattern pattern,int seed)
        {
            var session=Create(owner,pattern);
            session.devLayout=seed;
            session.StartCoroutine(session.LoadGuarded());
        }
    }

    internal sealed partial class MyriadWorld
    {
        private bool devMoving;
        internal bool DevReady
        {
            get { return !disposed && !SoundingBeat && !shifting && !Traveling && !InCloset && !devMoving && !TokenBusy &&
                !TowerMoving && CanLeaveTower && Navigation.Ready && Enemies!=null; }
        }
        internal bool DevAssembly(out string metrics,out string reason)
        {
            int[] n=new int[4];
            int stable=0,anchored=0;
            var masks=new HashSet<int>();
            foreach (var room in Rooms)
            {
                if (room==null) continue;
                ++n[(int)room.Deck];
                if (room.Root && room.Body && Mathf.Abs(room.Position.y-Height(room.Deck))<.1f &&
                    Find(room.Deck,room.Position)==room) ++stable;
                if (room.Walk.Length==0) continue;
                var v=room.Walk[0];
                Vector3 point;
                if (Navigation.TryNearest(room.Deck,room.Position+new Vector3(v.x,0,v.y),.1f,out point)) ++anchored;
                masks.Add(Navigation.Mask(room.Deck).value);
            }
            return MyriadDrillJudges.Assembly(n[0],n[1],n[2],n[3],stable,anchored,masks.Count,out metrics,out reason);
        }

        internal bool DevRoster(out string metrics,out string reason)
        {
            var names=new HashSet<MyriadChief>();
            int attached=0;
            foreach (var post in Enemies.Posts)
            {
                if (post.Slot.Chief!=MyriadChief.None) names.Add(post.Slot.Chief);
                if (post.Home!=null && ById[(int)post.Home.Deck,post.Home.Id]==post.Home) ++attached;
            }
            return MyriadDrillJudges.Roster(Enemies.Posts.Count,names.Count,Enemies.Active,Enemies.Outstanding,attached,out metrics,out reason);
        }

        internal bool DevBoards(out string metrics,out string reason)
        {
            int moves=0,reversed=0,requested=0,delivered=0;
            foreach (var board in new[] { Gallery,Well })
            {
                for (int lane=0;lane<14;++lane)
                    for (int step=-2;step<=2;++step)
                    {
                        if (step==0) continue;
                        var copy=board.Copy();
                        var shift=new MyriadShift(lane<6,lane<6?lane:lane-6,step);
                        ++moves;
                        copy.Shift(shift);
                        copy.Shift(shift.Inverse);
                        bool same=true;
                        for (int i=0;i<48;i++) same&=copy.RoomAt(i)==board.RoomAt(i);
                        if (same) ++reversed;
                    }
                for (int id=1;id<48;id++)
                {
                    ++requested;
                    var route=MyriadDrillJudges.Bring(board,0,id);
                    if (route==null) continue;
                    var copy=board.Copy();
                    foreach (var op in route) copy.Shift(op);
                    if (copy.CellOf(0)==board.CellOf(0) && MyriadDrillJudges.Door(copy,0,id)) ++delivered;
                }
            }
            return MyriadDrillJudges.Board(moves,reversed,requested,delivered,out metrics,out reason);
        }

        private bool DevVisit(MyriadHouse room)
        {
            if (room==null) return false;
            Vector3 target;
            if (!Navigation.TryNearest(room.Deck,room.Position,8,out target)) return false;
            ChangeFloor(room.Deck);
            CharacterMainControl.Main.SetPosition(target+Vector3.up*.04f);
            CompanionBeat();
            return true;
        }

        internal bool DevAction(int button,int a,int b,Action<string,bool> report,out string message)
        {
            message=L10n.T("检查编号、层、落点和头目是否仍在","Check the number, floor, landing and chief");
            if (button==5)
            {
                if ((uint)a>=4 || !CharacterMainControl.Main) return false;
                var floor=(MyriadDeck)a;
                // 出生檐门可能在任一边。按真实脚点选最近的一间，不能跳到另一侧的逻辑 0 号格。
                Vector3 center=CharacterMainControl.Main.transform.position;
                if ((Current==MyriadDeck.Tower)!=(floor==MyriadDeck.Tower))
                {
                    center=Vector3.zero;
                    int n=0;
                    foreach (var h in Rooms) if (h.Deck==floor) { center+=h.Position; ++n; }
                    if (n==0) return false;
                    center/=n;
                }
                MyriadHouse spot=null;
                float gap=float.MaxValue;
                foreach (var h in Rooms)
                {
                    if (h.Deck!=floor) continue;
                    float d=(h.Position-center).sqrMagnitude;
                    if (d<gap) { spot=h; gap=d; }
                }
                if (!DevVisit(spot)) return false;
                message=Current.ToString();
                return true;
            }
            if (button==6)
            {
                if (a<1 || a>12 || Enemies.Outstanding!=0) return false;
                var post=Enemies.Posts.Find(p=>p.Slot.Chief==(MyriadChief)a && !p.Dead && !p.Waiting);
                if (post==null) return false;
                var anchor=post.Alive?post.Actor.transform.position:post.Position;
                MyriadHouse stop=null;
                float best=float.MaxValue;
                foreach (var room in Rooms)
                {
                    if (room.Deck!=post.Home.Deck || room==post.Home) continue;
                    float d=Mathf.Abs(Vector3.Distance(room.Position,anchor)-26f);
                    if (d>=best) continue;
                    best=d;stop=room;
                }
                if (!DevVisit(stop)) return false;
                message=MyriadRoster.Name(post.Slot);
                Session.StartCoroutine(DevSummon(post,SavesSystem.CurrentSlot,report));
                return true;
            }
            if (Current!=MyriadDeck.Well && Current!=MyriadDeck.Gallery) return false;
            if (button==2 && (uint)a<14 && b!=0 && b>=-2 && b<=2)
            {
                if (!BeginManual(new MyriadShift(a<6,a<6?a:a-6,b))) return false;
                message="Myriad "+a+" "+b;
                return true;
            }
            if (button==4)
            {
                var clock=Current==MyriadDeck.Well?wellClock:galleryClock;
                if (pausedUntil>Time.time) return false;
                clock.Due=Mathf.Max(.001f,Time.time);
                message=Pattern.ToString();
                return true;
            }
            if (button!=3 || (uint)a>=48) return false;
            int player=Find(Current,CharacterMainControl.Main.transform.position).Id;
            var route=MyriadDrillJudges.Bring(ActiveGrid,player,a) ?? MyriadDrillJudges.Bring(ActiveGrid,player,a,false);
            if (route==null) return false;
            message=player+" → "+a+" ("+route.Length+")";
            Session.StartCoroutine(DevRoute(Current,player,a,route,SavesSystem.CurrentSlot,report));
            return true;
        }

        private bool DevCurrent(int slot)
        {
            return !disposed && Session && Session.Ready && ModBehaviour.DevModeEnabled &&
                SavesSystem.CurrentSlot==slot && F3GameplayValidationRunner.IsDedicatedCurrentSlot() &&
                !SceneLoader.IsSceneLoading && !SavesSystem.IsSaving;
        }

        private IEnumerator DevRoute(MyriadDeck layer,int player,int target,MyriadShift[] route,int slot,Action<string,bool> report)
        {
            devMoving=true;
            try
            {
                float until=Time.time+24;
                foreach (var move in route)
                {
                    while (DevCurrent(slot) && (SoundingBeat || shifting || !Navigation.Ready) && Time.time<until) yield return null;
                    if (!DevCurrent(slot) || Current!=layer || Time.time>=until || Traveling || InCloset ||
                        Find(layer,CharacterMainControl.Main.transform.position).Id!=player || !BeginManual(move))
                    { report(L10n.T("挪排被打断，重新选屋","Shift interrupted. Select the room again."),true);yield break; }
                }
                while (DevCurrent(slot) && shifting && Time.time<until) yield return null;
                if (!DevCurrent(slot)) yield break;
                bool adjacent=Current==layer && !shifting && MyriadGrid.Touching(ActiveGrid.CellOf(player),ActiveGrid.CellOf(target));
                bool open=adjacent && MyriadDrillJudges.Door(ActiveGrid,player,target);
                report(open ? L10n.T("两屋已通","Rooms connected") : adjacent ?
                    L10n.T("推到门外，但两屋没有相对的门","Room at the door, but the doors cannot align") :
                    L10n.T("未对准，请重试","Not aligned. Try again."),!open);
            }
            finally { devMoving=false; }
        }

        private IEnumerator DevSummon(MyriadRoster.Post post,int slot,Action<string,bool> report)
        {
            devMoving=true;
            try
            {
                float until=Time.time+15;
                while (DevCurrent(slot) && Time.time<until && !post.Dead && Current==post.Home.Deck && (!post.Alive || post.Away))
                {
                    if (!shifting && Navigation.Ready && !TowerMoving) Enemies.DevCall(post,CharacterMainControl.Main.transform.position);
                    yield return null;
                }
                if (!DevCurrent(slot)) yield break;
                bool alive=post.Alive && !post.Away;
                report(alive?MyriadRoster.Name(post.Slot):L10n.T("没能叫来头目，请检查空位","Chief unavailable. Check free slots."),!alive);
            }
            finally { devMoving=false; }
        }
    }

    internal sealed partial class MyriadRoster
    {
        internal void DevCall(Post p,Vector3 player)
        {
            if (closed || Outstanding!=0 || p.Waiting || p.Dead || p.Home.Deck!=world.Current || world.Tenants.Frozen(p.Home)) return;
            if (Active>=MyriadCombatTuning.ActiveLimit)
            {
                var spare=Posts.Find(other=>other.Alive && !other.Away && !other.AI.searchedEnemy &&
                    !other.OnPatrol && !OnCamera(other.Actor.transform.position));
                if (spare==null) return;
                StandDown(spare);
                --Active;
            }
            if (p.Issued && p.Alive && p.Away)
            {
                SpawnedEnemyActivationHelper.ReleaseFromPlayerDistanceSleep(p.Actor);
                p.Actor.gameObject.SetActive(true);
                world.Tenants.Register(p.Actor);
                p.Away=false;
                ++Active;
                return;
            }
            Vector3 spawn;
            if (!p.Issued && Landing(p,player,out spawn)) Spawn(p,spawn);
        }
    }
}
#endif
