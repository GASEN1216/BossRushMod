using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Ink=BossRush.BossRushHudColors;
using Skin=BossRush.BossRushInkSkin;

namespace BossRush
{
    // 暂停时世界 Tick 也会暂停，HUD 显隐仍由 Unity 每帧检查。
    internal sealed class MyriadChiefVisibility : MonoBehaviour
    {
        internal Canvas canvas;

        private void LateUpdate()
        {
            bool visible = !BossRushUI.IsOfficialHudHidden() && !BossRushUI.IsGamePaused();
            canvas.enabled = visible;
        }
    }

    internal sealed partial class MyriadWorld
    {
        // 名条是屏幕 HUD，只在本趟首次交战出现。双门神共用一幅，不给掉落或地图标记挂字。
        private sealed class ChiefCard
        {
            private readonly Canvas canvas;
            private readonly CanvasGroup group;
            private readonly RectTransform page;
            private readonly TextMeshProUGUI title;
            private readonly Image portrait;
            private readonly RectTransform stroke;
            private float start;
            private bool still;
            internal bool Showing { get { return group && group.gameObject.activeSelf; } }

            internal ChiefCard()
            {
                var root=new GameObject("MyriadChiefCard",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(CanvasGroup));
                root.SetActive(false);
                canvas=root.GetComponent<Canvas>();
                canvas.renderMode=RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder=BossRushUILayers.Hud;
                root.AddComponent<MyriadChiefVisibility>().canvas=canvas;
                ZombieModeUIHelper.ConfigureCanvasScaler(root.GetComponent<CanvasScaler>());
                group=root.GetComponent<CanvasGroup>();
                group.interactable=group.blocksRaycasts=false;
                page=new GameObject("Nameplate",typeof(RectTransform)).GetComponent<RectTransform>();
                page.SetParent(root.transform,false);
                // 顶边留给名条，避开原生通知在屏幕上方约 18% 处的第一行。
                // 按画布高度固定留白，窄屏和长英文折行也不会把两条压在一起。
                page.anchorMin=page.anchorMax=new Vector2(.5f,1f);
                page.sizeDelta=new Vector2(584,124);
                var brush=Skin.GetBrushSprite();
                Stroke("Wash",-12,-4,603,110,brush,Ink.BackdropStrong,1.6f);
                Stroke("Ink",6,3,564,121,brush,Ink.Header,-1.1f);
                Stroke("Heel",-165,0,123,119,Skin.GetBlotSprite(),Ink.AccentFill,-8f);
                portrait=Stroke("Portrait",-165,5,117,117,null,Color.white,0);
                portrait.preserveAspect=true;
                stroke=Stroke("Tail",26,-30,334,4,brush,Ink.Accent,-.75f).rectTransform;
                stroke.pivot=new Vector2(0,.5f);
                stroke.anchoredPosition=new Vector2(-108,-29);
                title=ZombieModeUIHelper.CreateText("Name",page,"",41f,new Vector2(58,4),
                    new Vector2(321,66),TextAlignmentOptions.Center,Ink.TextPrimary);
                title.raycastTarget=false;
                title.enableAutoSizing=true;
                title.fontSizeMin=22f;
                title.fontSizeMax=41f;
                title.fontStyle=FontStyles.Bold;
            }

            private Image Stroke(string name,float x,float y,float width,float height,Sprite sprite,Color tint,float angle)
            {
                var image=new GameObject(name,typeof(RectTransform),typeof(CanvasRenderer),typeof(Image)).GetComponent<Image>();
                image.rectTransform.SetParent(page,false);
                image.rectTransform.anchoredPosition=new Vector2(x,y);
                image.rectTransform.sizeDelta=new Vector2(width,height);
                image.rectTransform.localRotation=Quaternion.Euler(0,0,angle);
                image.raycastTarget=false;
                image.sprite=sprite;
                image.color=tint;
                return image;
            }

            internal void Show(MyriadSlot slot,bool reduced)
            {
                Show(MyriadRoster.Name(slot),MyriadIllustrations.Portrait(slot.NameKey),reduced);
            }

            internal void Show(string name,Sprite face,bool reduced)
            {
                title.text=name;
                title.characterSpacing=title.text.Length<=5 ? 12f : 1f;
                portrait.sprite=face;
                portrait.enabled=portrait.sprite;
                start=Time.time;
                still=reduced;
                group.gameObject.SetActive(true);
                Tick();
            }
            internal void Tick()
            {
                if (!Showing) return;
                if (!canvas.enabled) { start+=Time.deltaTime; return; }
                float age=Time.time-start;
                if (age>=2.35f) { Hide(); return; }
                float enter=Mathf.SmoothStep(0,1,age/.23f);
                float leave=Mathf.SmoothStep(0,1,(age-1.95f)/.40f);
                group.alpha=enter*(1-leave);
                page.anchoredPosition=new Vector2(still?0:(enter-1)*22,-78f+(still?0:leave*5));
                stroke.localScale=new Vector3(still?1f:Mathf.SmoothStep(0,1,age/.42f),1,1);
            }
            internal void Hide() { if (group) group.gameObject.SetActive(false); }
            internal void Dispose()
            {
                if (!group) return;
                Hide();
                Object.Destroy(group.gameObject);
            }
        }

        private ChiefCard chiefCard;
        private int announced;
        private const float KeeperHold=1.5f;
        private float keeperLensUntil;
        private GameCamera heldLens;
        private Transform keeperDepth;
        private CharacterMainControl oldFocus, keeperFocus;
        private FOW.FogOfWarHider keeperHider;
        private bool framedKeeper;

        // 镜头切到掌鼓人时玩家可以背朝他。只借亮相这一个人的显示，
        // 不转玩家的枪口，不改雾图、感知半径、血条归属或其他人的观察者。
        private void ReturnKeeperSight()
        {
            if (framedKeeper && keeperFocus && keeperHider && keeperHider.isActiveAndEnabled &&
                keeperHider.NumObservers==0 && !keeperFocus.Hidden && oldFocus && oldFocus.Health &&
                !oldFocus.Health.IsDead && keeperFocus.Health && !keeperFocus.Health.IsDead)
                keeperFocus.Hide();
            framedKeeper=false;
        }

        private void FrameKeeper()
        {
            if (!keeperHider || !keeperHider.isActiveAndEnabled || keeperHider.NumObservers>0)
            {
                // 原生观察者已接手，收镜时也须保留正常视野。
                framedKeeper=false;
                return;
            }
            if (!keeperFocus || !oldFocus || !heldLens || heldLens.target!=keeperFocus)
            {
                ReturnKeeperSight();
                return;
            }
            if (!framedKeeper && !keeperFocus.Hidden) return;
            var layers=Duckov.Utilities.GameplayDataSettings.Layers;
            if (Physics.Linecast(oldFocus.transform.position+Vector3.up*.90f,
                    keeperFocus.transform.position+Vector3.up*.85f,
                    layers.wallLayerMask.value | layers.fowBlockLayers.value, QueryTriggerInteraction.Ignore))
            {
                ReturnKeeperSight();
                return;
            }
            if (keeperFocus.Hidden)
            {
                keeperFocus.Show();
                framedKeeper=true;
            }
        }
        private bool KeeperAnnounced { get { return (announced&(1<<(int)MyriadChief.Drum))!=0; } }
        private bool HoldingKeeper { get { return keeperLensUntil>0; } }

        // 借镜时原生 Update 会把景深点写成掌鼓人的瞄点。搬过半圈后瞄点还可能在旧桥头。
        // 只在自己的俯视镜头跟随胸口，保留玩家、首领各自的瞄准和官方景深参数。
        private static bool CanFocusKeeper(GameCamera lens)
        {
            return lens && lens==GameCamera.Instance && lens.renderCamera && lens.mainCamDepthPoint &&
                !CameraMode.Active && !MyriadView.EyeLevel(lens.renderCamera);
        }

        private void FocusKeeper()
        {
            if (!keeperFocus || !CanFocusKeeper(heldLens) || heldLens.target!=keeperFocus) return;
            keeperDepth=heldLens.mainCamDepthPoint;
            keeperDepth.position=keeperFocus.transform.position+Vector3.up;
        }

        private bool NameChief(Duel d)
        {
            var kind=d.Post.Slot.Chief;
            int bit=1<<(int)kind;
            bool master=kind==MyriadChief.Drum;
            if ((announced&bit)!=0 || !master && chiefCard.Showing) return false;
            if (master)
            {
                var lens=GameCamera.Instance;
                if (lens && lens.target==shotOwner)
                {
                    heldLens=lens;
                    oldFocus=lens.target;
                    keeperFocus=d.Actor;
                    lens.SetTarget(keeperFocus);
                    FocusKeeper();
                    keeperHider=keeperFocus.GetComponentInChildren<FOW.FogOfWarHider>(true);
                    FrameKeeper();
                }
                keeperLensUntil=Time.time+KeeperHold;
                // 休息过的掌鼓人由玩家开火唤醒，也要等镜头还给玩家，再留出正常的两秒反应时间。
                d.Cool=Mathf.Max(d.Cool,keeperLensUntil+2f);
                d.Duty.Stop();
            }
            announced|=bit;
            chiefCard.Show(d.Post.Slot,mapData!=null && mapData.ReducedMotion);
            return master;
        }

        private void RestoreLens()
        {
            if (heldLens && oldFocus && ReferenceEquals(heldLens.target,keeperFocus))
            {
                heldLens.SetTarget(oldFocus);
                if (!disposed && keeperDepth && CanFocusKeeper(heldLens) && keeperDepth==heldLens.mainCamDepthPoint &&
                    heldLens.target==oldFocus && oldFocus==CharacterMainControl.Main && oldFocus.Health && !oldFocus.Health.IsDead)
                    keeperDepth.position=oldFocus.GetCurrentAimPoint();
            }
            keeperDepth=null;
            ReturnKeeperSight();
            keeperHider=null;
            oldFocus=keeperFocus=null;
            heldLens=null;
            keeperLensUntil=0;
        }
        private void TickEntrance()
        {
            chiefCard?.Tick();
            if (!HoldingKeeper) return;
            if (Time.time>=keeperLensUntil || !shotOwner || Current!=MyriadDeck.Tower || Traveling ||
                keeper==null || !ActivePost(keeper.Post)) RestoreLens();
            else FrameKeeper();
        }
        private void HideEntrance()
        {
            RestoreLens();
            chiefCard?.Hide();
        }
    }
}
