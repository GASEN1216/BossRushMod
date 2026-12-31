using System;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using S = BossRush.MyriadStrokePage;
using Ink = BossRush.BossRushUIColors;
using Skin = BossRush.BossRushInkSkin;

namespace BossRush
{
    // 与选排共用官方 M 图的输入、可见性、退回键和字号缩放。布廊内只打开字牌，绝不开放敲鼓。
    internal sealed partial class MyriadMap
    {
        private RectTransform normalPage, slatePage;
        private Button inkOpen, inkBack, inkPlant, inkUse;
        private readonly Button[] inkSlots=new Button[S.Count], inkEdits=new Button[3], inkTray=new Button[4];
        private readonly char[] inkTo=new char[3];
        private TMP_Text inkHead, inkDetail, inkFace, inkStatus, inkMessage, inkHand, inkMark;
        private TMP_Text inkCount;
        private RectTransform demo, roller, walker, leftFoot, rightFoot;
        private Image lightCore;
        private float demoStart;
        private int inkSlot, inkRevision;
        private float inkTick;
        private bool inkBusy, inkPassage;
        private string inkReply;
        private char inkFrom;
        private MyriadWorld Slate { get { return data.Slate; } }
        private bool EditingInk { get { return slatePage && slatePage.gameObject.activeSelf; } }
        private static string B(string zh,string en) { return L10n.T(zh,en); }

        private static Button InkButton(string name, Transform parent,float x,float y,float w,float h,
            UnityAction press, bool primary=false)
        {
            var button=ZombieModeUIHelper.CreateButton(name,parent," ",Middle,new Vector2(x,y),new Vector2(w,h),
                primary?Ink.AccentFill:Ink.ButtonSurface,20f,new Vector2(w-15,h-5),press,true);
            if (!primary) BossRushUIKit.StyleSecondaryButton(button);
            var txt=button.GetComponentInChildren<TMP_Text>(true);
            txt.enableAutoSizing=true;
            txt.fontSizeMin=14; txt.fontSizeMax=21;
            txt.enableWordWrapping=true;
            return button;
        }
        private static void InkText(Button btn,string str)
        {
            btn.GetComponentInChildren<TMP_Text>(true).text=str;
        }

        private void BuildSlate()
        {
            var p=slatePage=Rect("InkPage",page,0,0,1320,760);
            Label("InkHeading",p,-399,322,433,58,32,Ink.Accent,TextAlignmentOptions.Left).text=
                B("万间 · 拆字诀","The Chalk Gate");
            Stamp("InkFold",p,-161,0,3,684,Skin.GetVerticalBrushSprite(),Ink.Divider);
            for (int i=0;i<inkSlots.Length;++i)
            {
                int j=i;
                inkSlots[i]=InkButton("InkSlot"+i,p,-523+i%2*216,218-i/2*89,201,71,()=>
                {
                    inkSlot=j;
                    demoStart=Time.unscaledTime;
                    inkReply=null;
                    PaintSlate();
                });
            }
            inkPlant=InkButton("InkPlant",p,-415,-242,400,54,()=>
            {
                inkReply=Slate.PlantInk();
                PaintSlate();
            });
            inkStatus=Label("InkAddress",p,-415,-312,418,60,20,Ink.TextSecondary);
            inkHead=Label("InkName",p,132,322,518,55,27,Ink.Accent,TextAlignmentOptions.Left);
            inkHand=Label("InkHand",p,466,322,290,55,23,Ink.TextPrimary,TextAlignmentOptions.Right);
            Stamp("InkTop",p,241,279,748,3,Skin.GetBrushSprite(),Ink.Divider);
            Stamp("InkSquare",p,-9,141,222,222,Skin.GetSurfaceSprite(),Ink.SurfaceRaised).type=Image.Type.Sliced;
            for(int i=0;i<4;i++)
            {
                var strip=Stamp("InkGuide",p,-9,141,i<2?205:271,1,Skin.GetBrushSprite(),Ink.Divider);
                strip.rectTransform.localRotation=Quaternion.Euler(0,0,i*45f);
            }
            inkFace=Label("InkGlyph",p,-9,146,200,208,132,Ink.TextPrimary);
            inkDetail=Label("InkDetail",p,373,160,464,167,24,Ink.TextPrimary,TextAlignmentOptions.Left);
            inkDetail.enableWordWrapping=true;
            inkMark=Label("InkAction",p,373,57,464,54,18,Ink.Accent,TextAlignmentOptions.Left);
            for(int i=0;i<3;i++)
            {
                int j=i;
                inkEdits[i]=InkButton("InkEdit"+i,p,0,-28,230,57,()=>EditInk(j));
            }
            inkMessage=Label("InkMessage",p,242,-105,746,80,21,Ink.TextPrimary);
            inkMessage.enableWordWrapping=true;
            Stamp("InkFoot",p,241,-157,746,3,Skin.GetBrushSprite(),Ink.Divider);
            for(int i=0;i<4;i++)
            {
                int kind=i+1;
                inkTray[i]=InkButton("InkTray"+kind,p,-40+i*188,-207,172,50,()=>
                {
                    if (Slate.InkShelf(kind)) inkReply=null;
                    else inkReply=Slate.strokes.Held==kind ? B("笔架已满，先把这笔写进另一个字。","That rack is full. Write this stroke into a sign.") :
                        B("笔头一次只留一笔。可以从字上擦下一笔，也可以从笔架取。","Carry one stroke. Erase one from a sign or take one from the rack.");
                    PaintSlate();
                });
            }
            inkBack=InkButton("InkBack",p,451,-307,319,55,LeaveSlate,true);
            inkUse=InkButton("InkUse",p,54,-307,354,55,()=>
            {
                inkReply=inkSlot==S.Loom?Slate.ReadInkCurtain():Slate.UseInkGate();
                PaintSlate();
            });
            inkCount=Label("CopybookCount",p,54,-307,366,60,20,Ink.TextSecondary);
            BuildLesson(p);
        }

        // 第一课的纸上小戏。全套笔触只随字牌创建一次，跟着减轻晃动选项停在过门后。
        private void BuildLesson(Transform p)
        {
            demo=Rect("ChalkLesson",p,54,-307,354,78);
            var line=Skin.GetBrushSprite();
            var brush=Skin.GetVerticalBrushSprite();
            var brown=Ink.TextPrimary;
            Stamp("Floor",demo,0,-24,337,3,line,Ink.TextSecondary);
            Stamp("Lintel",demo,0,29,61,7,line,Ink.Accent);
            for(int i=-1;i<=1;i+=2) Stamp("Post",demo,i*21,2,5,54,brush,Ink.Accent);
            roller=Rect("Roller",demo,0,-4,39,39);
            lightCore=Stamp("Light",roller,0,0,35,35,Skin.GetBlotSprite(),Ink.AccentFill);
            Stamp("Rim",roller,0,0,40,40,Skin.GetRingSprite(),brown);
            for(int i=-1;i<=1;i+=2)
            {
                Stamp("Rib",roller,i*6,0,3,30,brush,brown);
                Stamp("End",roller,0,i*16,19,4,line,brown);
            }
            walker=Rect("WoodenMan",demo,0,0,38,54);
            Stamp("Head",walker,0,17,19,19,Skin.GetBlotSprite(),brown);
            Stamp("Chest",walker,0,0,13,22,brush,brown);
            Stamp("Arms",walker,6,5,32,6,line,Ink.Accent);
            leftFoot=Stamp("Step",walker,-5,-15,6,18,brush,brown).rectTransform;
            rightFoot=Stamp("Step",walker,5,-15,6,18,brush,brown).rectTransform;
        }

        private void AnimateLesson()
        {
            if (!demo || !demo.gameObject.activeSelf) return;
            float phase=data.ReducedMotion ? .8f : Mathf.Repeat((Time.unscaledTime-demoStart)/3.8f,1f);
            float x=Mathf.Lerp(-139,139,Mathf.Min(phase*1.14f,1));
            if (inkSlot==S.Flame)
            {
                roller.anchoredPosition=new Vector2(x,-4);
                roller.localRotation=Quaternion.Euler(0,0,-x*2.87f);
                bool hot=x<0 || inkFrom=='火';
                lightCore.color=hot ? Ink.AccentFill : Ink.SurfaceRaised;
                return;
            }
            bool stop=(inkFrom=='目'||Slate.strokes[S.Shadow]=='目') && x>=-47;
            if (stop) x=-47;
            float pace=stop || x>=139 ? 0 : Mathf.Sin(x*.22f);
            walker.anchoredPosition=new Vector2(x,Mathf.Abs(pace)*2);
            leftFoot.localRotation=Quaternion.Euler(0,0,pace*38);
            rightFoot.localRotation=Quaternion.Euler(0,0,-pace*38);
        }

        private void ShowSlate(bool passage)
        {
            if (!Visible || !page || Slate==null || choosing || BossRushConfirmDialog.IsOpen) return;
            if (!Slate.InkReady)
            {
                Duckov.UI.NotificationText.Push(B("先去廊间私塾，靠近黑板按 F「写一个字」。",
                    "Visit the gallery school. Use Write at the blackboard first."));
                return;
            }
            if (!slatePage) BuildSlate();
            inkPassage=passage;
            demoStart=Time.unscaledTime;
            if (passage) inkSlot=S.Loom;
            inkReply=null;
            page.gameObject.SetActive(true);
            normalPage.gameObject.SetActive(false);
            slatePage.gameObject.SetActive(true);
            PaintSlate();
        }

        private void HideSlate()
        {
            if (normalPage) normalPage.gameObject.SetActive(true);
            if (slatePage) slatePage.gameObject.SetActive(false);
            nextCheck=0;
        }

        private void ReleaseSlate()
        {
            normalPage=slatePage=null;
            Array.Clear(inkSlots,0,inkSlots.Length);
            Array.Clear(inkEdits,0,inkEdits.Length);
            Array.Clear(inkTray,0,inkTray.Length);
            inkOpen=inkBack=inkUse=inkPlant=null;
            inkHead=inkDetail=inkFace=inkStatus=inkMessage=inkHand=inkMark=null;
            inkCount=null;
            demo=roller=walker=leftFoot=rightFoot=null;
            lightCore=null;
        }

        private void LeaveSlate()
        {
            if (!EditingInk) return;
            if (inkPassage && view) view.Close();
            else { HideSlate(); Reset(); Tick(); }
        }

        private void TickSlate()
        {
            AnimateLesson();
            if (Time.unscaledTime<inkTick) return;
            inkTick=Time.unscaledTime+.15f;
            if (inkPassage!=Slate.InkInPassage) { view.Close(); return; }
            if (inkBusy!=Slate.InkBusy || inkRevision!=Slate.strokes.Revision) PaintSlate();
        }

        private void EditInk(int index)
        {
            char to=inkTo[index];
            var s=Slate.strokes;
            int move=s.Delta(inkSlot,to);
            if (move==0 || Slate.InkBusy || inkFrom!=s[inkSlot]) { PaintSlate(); return; }
            if(!s.Can(move))
            {
                inkReply=s.Held!=0 ?
                    B("手上还有一笔","Use or return the ") + StrokeName(s.Held) +
                        B("，先写出去或放回笔架。"," you are holding first.") :
                    B("要借一笔","You need a ") + StrokeName(move) +
                        B("。从别的字上擦，或在下方笔架取。",". Erase it elsewhere or take one below.");
            }
            else if(Slate.InkWrite(inkSlot,inkFrom,to))
            {
                demoStart=Time.unscaledTime-.75f;
                inkReply=InkResult(inkSlot,to);
            }
            PaintSlate();
        }

        private void PaintSlate()
        {
            var s=Slate.strokes;
            inkRevision=s.Revision;
            inkBusy=Slate.InkBusy;
            inkFrom=s[inkSlot];
            for(int i=0;i<S.Count;i++)
            {
                InkText(inkSlots[i],s[i]+"   "+SignName(i));
                Select(inkSlots[i],i==inkSlot);
            }
            inkFace.text=inkFrom.ToString();
            inkHead.text=SignName(inkSlot)+"   ·   "+S.Forms[inkSlot];
            inkHand.text=s.Held==0?B("笔头空着","Chalk empty"):B("手中 · ","Holding · ")+StrokeName(s.Held);
            inkDetail.text=Lesson(inkSlot,inkFrom);
            inkMark.text=SignSite(inkSlot);
            inkStatus.text=Slate.InkAddress();
            inkPlant.gameObject.SetActive(Slate.CanPlantInk);
            InkText(inkPlant,Slate.HasInkFrame ? B("把门框移到脚下","Move frame to my feet"):B("在脚下贴上门框","Lay frame at my feet"));
            InkText(inkBack,inkPassage?B("放下粉笔","Close"):B("回到地图","Back to map"));
            int n=0;
            foreach(char c in S.Forms[inkSlot])
            {
                int change=s.Delta(inkSlot,c);
                if (change==0) continue;
                var b=inkEdits[n];
                b.gameObject.SetActive(true);
                inkTo[n++]=c;
                string act=change>0?B("添","Add "):B("擦","Erase ");
                InkText(b,act+StrokeName(Math.Abs(change))+"   →   "+c);
                Select(b,!inkBusy && s.Can(change));
            }
            for(int i=0;i<3;i++)
            {
                if(i>=n) { inkEdits[i].gameObject.SetActive(false); continue; }
                ((RectTransform)inkEdits[i].transform).anchoredPosition=new Vector2(242+(i-(n-1)*.5f)*249,-28);
            }
            inkMessage.text=inkBusy ? B("屋子正在变动，站稳了再写。","Wait for the room and your footing to settle.") :
                inkReply??InkHint(inkSlot,s);
            for(int i=1;i<=4;i++)
            {
                var btn=inkTray[i-1];
                bool take=s.Stored(i);
                InkText(btn,(take?B("取","Take "):s.Held==i?B("存","Store "):B("空位 · ","Empty · "))+StrokeName(i));
                Select(btn,!inkBusy && (s.Held==0?take:s.Held==i&&!take));
            }
            bool ahead=inkPassage && inkSlot==S.Loom && (inkFrom=='旦'||inkFrom=='早');
            bool gate=inkSlot==S.Gate && Slate.CanUseInkGate;
            inkUse.gameObject.SetActive(!inkBusy && (gate||ahead));
            bool practice=inkSlot==S.Flame || inkSlot==S.Eye;
            demo.gameObject.SetActive(practice);
            roller.gameObject.SetActive(inkSlot==S.Flame);
            walker.gameObject.SetActive(inkSlot==S.Eye);
            inkCount.gameObject.SetActive(!practice && !gate && !ahead);
            if (practice) AnimateLesson();
            else if (!gate && !ahead) inkCount.text=B("字帖  ","Bound  ")+Slate.InkBound+" / 29   ·   "+
                B("新拓  ","Fresh  ")+Slate.InkFresh;
            if (gate||ahead) InkText(inkUse,gate?(inkFrom=='间'?B("借日晒暗格","Expose sun cache"):B("向门里喊一声","Call through gate")):
                inkFrom=='旦'?B("看下一声鼓","Preview next beat"):B("提前掀开暗格","Lift next cache early"));
        }
    }
}
