using System;
using BossRush.Utils;
using UnityEngine;
using S = BossRush.MyriadStrokePage;

namespace BossRush
{
    internal sealed partial class MyriadWorld
    {
        // 字牌和粉笔属于本趟。只把见过的写法送给字帖，不存敌人、屋号或笔的位置。
        internal readonly MyriadStrokePage strokes = new MyriadStrokePage();
        private bool inkLearned, inkSunTaken, inkInFrame;
        private float inkNextCall, inkNextShade, inkShadeEnd, inkNextBird, inkMessageAt;
        private long inkQuietShot;
        private int inkOld = -1;
        private MyriadHouse inkHouse;
        private Transform inkFrame;
        private MyriadEcho inkTwin;
        private float inkCaptureAt;
        internal bool InkReady { get { return inkLearned || Story.Ink != 0; } }
        internal bool InkInPassage { get { return inLoom && InkReady; } }
        internal bool InkBusy
        {
            get
            {
                var p = CharacterMainControl.Main;
                return !CanUseSite() || !Session || !Session.Ready || !p || !p.Health || p.Health.IsDead ||
                    !InkReady || InCloset != inLoom || BranchCinematic || TellingEnding || Traveling || TokenBusy ||
                    shifting || TowerMoving || !Navigation.Ready || jarModel || seated || departed!=0 || serving;
            }
        }

        private void LearnInk()
        {
            bool first = !InkReady;
            inkLearned = true;
            InkCue("school",first ? "揭下粉笔门框。打开 M 图选「改字」，把手里的横添在火上。" :
                "粉笔门框在手。打开 M 图，选「改字」。",
                first ? "Chalk frame taken. On the map (M), choose Strokes. Add the bar above fire." :
                "Use Strokes on the map (M) to edit the frame.");
        }

        internal char InkMark(string key)
        {
            switch(key)
            {
                case "flame": return strokes[S.Flame];
                case "eye": return strokes[S.Eye];
                case "gate": return strokes[S.Gate];
                case "watch": return strokes[S.Watch];
                case "puppet": return strokes[S.Puppet];
                case "drawer": return strokes[S.Drawer];
                case "shadow": return strokes[S.Shadow];
                case "bird": return strokes[S.Bird];
                case "loom": return strokes[S.Loom];
                case "tenant": return strokes[S.Tenant];
                default: return '\0';
            }
        }

        internal void InkCue(string key,string zh,string en)
        {
            if (disposed || key!="school" && Time.time<inkMessageAt) return;
            inkMessageAt=Time.time+1.5f;
            Duckov.UI.NotificationText.Push(L10n.T(zh,en));
        }

        internal bool InkWrite(int slot,char from,char next)
        {
            if (InkBusy || (uint)slot>=S.Count || strokes[slot]!=from) return false;
            bool was=strokes.Returned;
            if(!strokes.Write(slot,next))return false;
            CheckReturned(was);
            NoteInk(S.Key[slot],next);
            if (slot==S.Bird)
            {
                paper?.ChangeLight(Hall(15));
                if (Current==MyriadDeck.Gallery) sounds.Play("H08",Hall(15).Position);
                inkNextBird=Time.time+2f;
            }
            if (slot==S.Tenant && next=='户') inkShadeEnd=0;
            if (slot==S.Loom && loomCell>=0 && loomHall) LabelLoom();
            if (slot==S.Shadow && next!='自') inkTwin?.Visible(false);
            RefreshInkDrawing();
            StrokeSound();
            return true;
        }

        internal bool InkShelf(int kind)
        {
            bool was=strokes.Returned;
            if (InkBusy || !strokes.Shelf(kind)) return false;
            CheckReturned(was);
            StrokeSound();
            return true;
        }

        private void CheckReturned(bool was)
        {
            if (was || !strokes.Returned) return;
            InkReturned();
            InkCue("return","一笔勾销。借走的那一笔，兜了五扇门又还回来了。",
                "Settled in one stroke. The same stroke visited five signs and came home.");
        }

        private void StrokeSound()
        {
            sounds.Play("H14",CharacterMainControl.Main.transform.position);
        }

        internal bool InkGateAt(Vector3 point)
        {
            if (!inkFrame || inkHouse==null || inkHouse.Deck!=Current || InCloset || FloorMoving ||
                !inkFrame.gameObject.activeInHierarchy) return false;
            Vector3 d=point-inkFrame.position;
            return Mathf.Abs(d.y)<3f && d.x*d.x+d.z*d.z<=6.25f;
        }

        internal bool InkEye(Vector3 target)
        {
            if (!HasInkFrame || inkHouse.Deck!=Current || InCloset || FloorMoving ||
                (strokes[S.Eye]!='目' && strokes[S.Shadow]!='目')) return false;
            Vector3 d=target-inkFrame.position;
            return d.sqrMagnitude<=13f*13f && Find(Current,target)==inkHouse &&
                !Physics.Linecast(inkFrame.position+Vector3.up*1.1f,target+Vector3.up*.88f,1<<6,QueryTriggerInteraction.Ignore);
        }

        internal bool InkUnseen
        {
            get { return inkHouse!=null && Time.time<inkShadeEnd && shotNo==inkQuietShot && !InCloset && !Traveling &&
                strokes[S.Tenant]=='尸' && Current==inkHouse.Deck; }
        }

        internal bool CanPlantInk
        {
            get { return !InkBusy && !inLoom && (Current==MyriadDeck.Gallery || Current==MyriadDeck.Well); }
        }
        internal bool HasInkFrame { get { return inkFrame && inkHouse!=null; } }
        internal bool CanUseInkGate
        {
            get { return HasInkFrame && Current==inkHouse.Deck && !inLoom &&
                (strokes[S.Gate]=='问' || strokes[S.Gate]=='间' && Current==MyriadDeck.Gallery); }
        }
        internal string InkAddress()
        {
            if (!HasInkFrame) return L10n.T("尚未贴门框","Frame in hand");
            string house=inkHouse.Deck==MyriadDeck.Gallery ? LoomName(inkHouse.Id) :
                L10n.T("井底 ","Well ")+(inkHouse.Id+1);
            return L10n.T("门框 · ","Frame · ")+house;
        }

        internal string PlantInk()
        {
            if (!CanPlantInk) return L10n.T("到廊间或井底站稳后再贴。","Stand in a gallery or well room first.");
            var who=CharacterMainControl.Main;
            var feet=who.transform.position;
            var home=Find(Current,feet);
            if (home==null || !TrySupport(feet,1.7f,out var place) || Find(Current,place)!=home ||
                Mathf.Abs(place.y-feet.y)>1.2f)
                return L10n.T("门槛太窄，往屋里挪两步。","No clear floor here. Move further inside.");
            if (!inkFrame) MakeInkFrame(home);
            inkHouse=home;
            inkFrame.SetParent(home.Root,false);
            inkFrame.position=place;
            inkFrame.localRotation=Quaternion.identity;
            inkFrame.gameObject.SetActive(true);
            inkInFrame=false;
            inkShadeEnd=0;
            RefreshInkDrawing();
            StrokeSound();
            return L10n.T("脚下的门框随这间屋走。换地方再贴，旧印就会消失。",
                "The frame travels with this room. Place it again to move it.");
        }

        private void TickInk(CharacterMainControl who)
        {
            if (!who || !Session || !Session.Ready || !who.Health || who.Health.IsDead || Traveling || FloorMoving ||
                BranchCinematic || TellingEnding || departed!=0) return;
            if (!InCloset) TickInkBook(who);
            if (!InkReady || InCloset) return;
            if (strokes[S.Bird]=='乌' && Current==MyriadDeck.Gallery && Time.time>=inkNextBird)
            {
                inkNextBird=Time.time+2.8f;
                if (guideActive && bird) sounds.Play("H08",bird);
                else if (Find(Current,who.transform.position)==Hall(15))
                    sounds.Play("H08",Hall(15).Position+new Vector3(4f,1f,2.98f));
            }
            if (!HasInkFrame) return;
            bool inside=InkGateAt(who.transform.position);
            if (inside && !inkInFrame && strokes[S.Tenant]=='尸' && inkNextShade<=Time.time)
            {
                inkShadeEnd=Time.time+6f;
                inkNextShade=Time.time+24f;
                inkQuietShot=shotNo;
                InkCue("tenant","少算了一户。六秒内避开守屋人的眼睛，开枪就露馅。",
                    "Uncounted. Hide from house guards for six seconds, unless you fire.");
            }
            inkInFrame=inside;
            if (strokes[S.Shadow]!='自' || Current!=inkHouse.Deck || !who.characterModel ||
                (inkFrame.position-who.transform.position).sqrMagnitude>400f)
            {
                inkTwin?.Visible(false);
                return;
            }
            if (inkTwin==null && Time.time<inkCaptureAt) return;
            try
            {
                if (inkTwin==null)
                {
                    inkCaptureAt=Time.time+5;
                    inkTwin=MyriadEcho.Capture(who,inkFrame,true);
                }
                inkTwin?.PoseAt(inkFrame.position+Vector3.forward*.58f,who.characterModel.transform.rotation);
            }
            catch (Exception e)
            {
                // 自定义外观的网格丢失，只停这趟的投影，不打断出击。
                inkCaptureAt=float.PositiveInfinity;
                var old=inkTwin;
                inkTwin=null;
                old?.Dispose();
                Debug.LogWarning("[Myriad] chalk reflection disabled " + e.Message);
            }
        }

        internal string UseInkGate()
        {
            if (InkBusy || inLoom || !HasInkFrame || Current!=inkHouse.Deck)
                return L10n.T("先在本层贴上门框。","Place the frame on this floor first.");
            char letter=strokes[S.Gate];
            if(letter=='问')
            {
                if (Time.time<inkNextCall) return L10n.T("等回声散一散。","Wait for the echo to fade.");
                inkNextCall=Time.time+8f;
                AIMainBrain.MakeSound(new AISound { pos=inkFrame.position, radius=32f, fromTeam=Teams.player,
                    soundType=SoundTypes.unknowNoise, fromCharacter=null, fromObject=null });
                sounds.Play("H08",inkFrame);
                bool tea=inkHouse==Hall(19) && states.Current(MyriadSite.Tea).Baseline && !teaAwake;
                return tea ? L10n.T("「谁在里面？」四个人齐声喊「没人！」","Four voices answer in unison. Nobody here!") :
                    L10n.T("「谁在里面？」附近的守卫听见了门里的动静。","You called through the frame. Nearby guards can hear it.");
            }
            if (letter=='间' && Current==MyriadDeck.Gallery) return BorrowInkSun(inkHouse.Id,false);
            return L10n.T("闸等着接子弹。「间」只能晒廊间普通屋。","The sluice catches bullets. Sunlight needs an ordinary gallery room.");
        }

        private bool inkEarlyTaken;
        private string BorrowInkSun(int id,bool early)
        {
            if (early?inkEarlyTaken:inkSunTaken) return L10n.T("纸上的日头已经用过了。","This paper sun has been spent.");
            if ((uint)id>=MyriadGrid.ExitA || id>=30 && id<=34 || rewards==null)
                return L10n.T("只照普通屋。日头得亲自去开青灯。","Ordinary rooms only. An exit needs the real sun.");
            if ((rewards.Sunned & (1UL<<id))!=0 || !Loot.OnSun(id))
                return L10n.T("这间屋没有未开的暗格。换一间试试。","No unopened sun cache here. Try another room.");
            if (early) inkEarlyTaken=true; else inkSunTaken=true;
            Hall(id).CheckChests();
            MapReveal(MyriadDeck.Gallery,id);
            sounds.Play("H14",Hall(id).Position);
            return LoomName(id)+L10n.T("的暗格开了，去屋里取。"," · Cache exposed. Collect it in the room.");
        }
    }
}
