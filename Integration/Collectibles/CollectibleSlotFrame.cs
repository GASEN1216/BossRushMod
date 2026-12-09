// ============================================================================
// CollectibleSlotFrame.cs - 6–8 档收集品的格子边框（圆角细金线 + 底部透色，越高越金）
// ============================================================================
// owner 2026-11-19 问答拍板（仍然有效的部分）：
//   - 只有 6、7、8 档有，档次越高越显眼；
//   - 配色越高越金：底部透色与外辉 6 档用官方 6 档红，7 档琥珀金，8 档耀金（owner：金色才是最高级，紫色不够高端；见 TierGlow）；
//   - 范围：所有官方物品格（背包、箱子、仓库、商店、装备槽……都经 ItemDisplay.Setup，见 CollectibleSlotFramePatch）。
//     收藏册（500219）本身不加；收藏册界面的卡片 2026-12-09 起也不加（见下）；
//   - 开箱出货：这件收集品第一次在格子里露面（搜出来的那一刻）放一次光环扩散，同一件只放一次。
// 2026-12-09 玩家反馈原来的斜面鎏金框「有点土」，owner 选 A「细金线」：
//   - 不再套画框：把官方格子自己的圆角描边换成一条细香槟金线，形状和原版格子一致；
//   - 6 档：细线 + 底部淡红透色；7 档：线更金，外面一圈淡光；8 档：再加一道同心内细线，每隔几秒沿线走一道光；
//   - 角花、徽记、星点、扫光、呼吸全部去掉：一屏格子不再一起闪，动的只有出货那一下和 8 档的走光（一次只演一件事）；
//   - 收藏册卡片不挂边框，和别的卡片一样只靠顶上的品质细条：纸底卡片的干笔描边带飞白，染成不透明金色会一边浓一边断，
//     在里面另画细线又像框中套框，owner 看了两版实机截图都说脏 / 丑。
//
// 层级：官方 ItemDisplay 的子物体依次是 BG、Frame、SelectionIndicator、Icon、……、Layout（2026-11-19 UnityPy 读
// resources.assets 的预制体）。线框这一层插在 SelectionIndicator 之前（压住官方 Frame 的灰描边，选中高亮仍压在它上面），
// 透色在图标之下；走光、出货闪光与光环这一层插在 Icon 之后、角标与名字之前。两层根物体都铺满格子、不吃点击、不参与布局。
// 待搜（NeedInspection）时整层收起，搜出来再显示——出货演出就挂在这一刻。
//
// 性能（AGENTS.md §4.12）：格子里不是 6–8 档收集品时，组件所在的根物体是停用的，没有任何每帧成本；
// 补丁对非收集品只做一次按下标取表和一次字典查找。6、7 档平时静止（每帧只做几次判断就返回），
// 8 档走光时每帧改 7 个小光点的位置，两次走光之间整组停用；走 unscaled 时间，官方暂停菜单打开时停推进。
// 贴图全部程序化烘焙（CollectibleSlotFrameArt）；离线原型 docs/guides/ui-fx-kit/slot_frame_proto.py 同步维护。
// ============================================================================

using System;
using System.Collections.Generic;
using Duckov.UI;
using ItemStatsSystem;
using UnityEngine;
using UnityEngine.UI;

namespace BossRush
{
    internal sealed class CollectibleSlotFrame : MonoBehaviour
    {
        private const string UnderRootName = "BossRush_CollectibleFrame";
        private const string OverRootName = "BossRush_CollectibleFrameGleam";
        /// <summary>细线贴着格子外沿画，正好盖住官方 Frame 那条灰描边。</summary>
        private const float SlotInset = 0f;
        private const int TrailLength = 7;
        private const float TrailSpacing = 4f;
        /// <summary>8 档走光：每 RunPeriod 秒沿线走一圈，走一圈用 RunSeconds 秒，慢起慢停。</summary>
        private const float RunPeriod = 7f;
        private const float RunSeconds = 3.2f;
        private const float BurstFlashSeconds = 0.35f;
        private const float BurstRingSeconds = 0.6f;
        private const float BurstRingStagger = 0.12f;
        private const float MaxStep = 0.1f;
        private const float TwoPi = Mathf.PI * 2f;

        private static readonly Color GlintHead = new Color(1f, 0.95f, 0.80f, 1f);
        private static readonly Color RingGold = new Color(1f, 0.85f, 0.45f, 1f);

        private sealed class Look
        {
            internal Color Line;
            internal float TintAlpha, OuterAlpha, InnerLineAlpha;
            internal int BurstRings;
            internal bool RunLight;
        }

        /// <summary>下标 = 边框档（1 = 6 档、2 = 7 档、3 = 8 档）。线色是低饱和的香槟金，越高越亮越金。</summary>
        private static readonly Look[] Looks =
        {
            null,
            new Look { Line = new Color(0.80f, 0.68f, 0.46f, 0.95f),
                TintAlpha = 0.20f, OuterAlpha = 0f, InnerLineAlpha = 0f, BurstRings = 1, RunLight = false },
            new Look { Line = new Color(0.90f, 0.75f, 0.46f, 0.95f),
                TintAlpha = 0.24f, OuterAlpha = 0.22f, InnerLineAlpha = 0f, BurstRings = 2, RunLight = false },
            new Look { Line = new Color(0.98f, 0.84f, 0.55f, 0.95f),
                TintAlpha = 0.28f, OuterAlpha = 0.30f, InnerLineAlpha = 0.55f, BurstRings = 3, RunLight = true },
        };

        /// <summary>
        /// 底部透色、外辉、走光尾巴与出货光环的主色，下标 = 边框档。owner 2026-11-19：金色才是最高级，档次越高越金。
        ///   6 档：官方 6 档光晕红 #ff2e2e，和物品本身的官方光晕一致；
        ///   7 档：琥珀金（比官方 5 档橙 #ff7d25 偏黄，免得和没边框的 5 档撞色）；8 档：耀金，最亮。
        /// 官方品质光晕表（2026-11-19 按字节读 resources.assets 的 UIStyle.displayQualityLooks）只到 6 档，
        /// 7、8 档走官方默认的黑色投影（0,0,0,0.72），没有颜色可跟，所以三档都在这里写死，不在运行时查官方样式。
        /// </summary>
        private static readonly Color[] TierGlow =
        {
            new Color(0f, 0f, 0f, 0f),
            new Color(1f, 0.18f, 0.18f, 1f),
            new Color(1f, 0.68f, 0.22f, 1f),
            new Color(1f, 0.86f, 0.36f, 1f),
        };

        private static readonly Dictionary<int, CollectibleSlotFrame> liveByDisplay = new Dictionary<int, CollectibleSlotFrame>();
        private static readonly HashSet<int> freshDrops = new HashSet<int>();

        private ItemDisplay display;
        private int displayId;
        private Item target;
        private RectTransform underRoot, overRoot, underContent, overContent, runGroup;
        private float inset;
        private int builtTier;
        private Look look;
        private Color qualityColor;
        private Image outerGlow, tint, line, innerLine, flash;
        private Image[] trail, rings;
        private System.Random random;
        private float clock, runOffset, burstClock = -1f;
        private bool contentShown, running;
        private Vector2 laidOutSize;
        private float pathHalfW, pathHalfH, pathRadius, pathLength;

        // ====================================================================
        // 对外入口
        // ====================================================================

        /// <summary>收集品品质 → 边框档：6、7、8 档各一级，其余没有。</summary>
        internal static int FrameTier(int quality)
        {
            if (quality >= 8) return 3;
            if (quality == 7) return 2;
            return quality == 6 ? 1 : 0;
        }

        internal static bool HasFrame(int quality)
        {
            return FrameTier(quality) > 0;
        }

        /// <summary>ItemDisplay.Setup 的后置补丁调用：是 6–8 档收集品就显示边框，否则收起这个格子上已有的边框。</summary>
        internal static void BindItemDisplay(ItemDisplay display, Item item, Image icon, GameObject selectionIndicator)
        {
            if (display == null) return;
            int id = display.GetInstanceID();
            CollectibleSlotFrame frame;
            if (liveByDisplay.TryGetValue(id, out frame) && frame == null)
            {
                liveByDisplay.Remove(id);
                frame = null;
            }
            int quality = QualityOf(item);
            if (quality <= 0)
            {
                if (frame != null) frame.Hide();
                return;
            }
            if (frame == null)
            {
                frame = Create(display.transform, selectionIndicator != null ? selectionIndicator.transform : null,
                    icon != null ? icon.transform : null, SlotInset);
                frame.display = display;
                frame.displayId = id;
                liveByDisplay[id] = frame;
            }
            frame.Show(item, quality);
        }

        /// <summary>开箱交付的那一件：它第一次在格子里露面时放出货演出。</summary>
        internal static void MarkFreshDrop(Item item)
        {
            if (QualityOf(item) > 0) freshDrops.Add(item.GetInstanceID());
        }

        /// <summary>过图清掉没来得及露面的出货标记（实例 ID 不跨场景复用，留着只会越攒越多）。</summary>
        internal static void ClearFreshDrops()
        {
            freshDrops.Clear();
        }

        internal static void ResetStaticCaches()
        {
            var frames = new List<CollectibleSlotFrame>(liveByDisplay.Values);
            liveByDisplay.Clear();
            for (int i = 0; i < frames.Count; i++)
            {
                try
                {
                    CollectibleSlotFrame frame = frames[i];
                    if (frame == null) continue;
                    if (frame.overRoot != null) Destroy(frame.overRoot.gameObject);
                    Destroy(frame.gameObject);
                }
                catch (Exception) { /* 销毁失败不得拖崩宿主清理链 */ }
            }
            freshDrops.Clear();
            CollectibleSlotFrameArt.ResetStaticCaches();
        }

        private static int QualityOf(Item item)
        {
            if (item == null || CollectiblesRuntimeModule.Current == null) return 0;
            CollectibleDefinition def = CollectibleCatalog.Get(item.TypeID);
            return def != null && HasFrame(def.Quality) ? def.Quality : 0;
        }

        // ====================================================================
        // 创建与绑定
        // ====================================================================

        /// <summary>在 host 下建两层根：线框层插在 drawBefore 之前，光效层插在 drawAfter 之后（都按 host 的直接子物体算）。</summary>
        private static CollectibleSlotFrame Create(Transform host, Transform drawBefore, Transform drawAfter, float inset)
        {
            RectTransform under = NewRoot(UnderRootName, host);
            RectTransform over = NewRoot(OverRootName, host);
            Transform before = TopChild(host, drawBefore);
            Transform after = TopChild(host, drawAfter);
            if (before != null) under.SetSiblingIndex(before.GetSiblingIndex());
            else if (after != null) under.SetSiblingIndex(after.GetSiblingIndex());
            if (after != null) over.SetSiblingIndex(after.GetSiblingIndex() + 1);
            CollectibleSlotFrame frame = under.gameObject.AddComponent<CollectibleSlotFrame>();
            frame.underRoot = under;
            frame.overRoot = over;
            frame.inset = inset;
            frame.random = new System.Random(under.GetInstanceID());
            return frame;
        }

        private void Show(Item item, int quality)
        {
            target = item;
            int tier = FrameTier(quality);
            qualityColor = TierGlow[tier];
            if (tier != builtTier) Build(tier);
            underRoot.gameObject.SetActive(true);
            overRoot.gameObject.SetActive(true);
            runOffset = (float)random.NextDouble() * RunPeriod;   // 一屏几件 8 档不同时走光
            StopRun();
            StopBurst();
            bool shown = IsContentVisible();
            SetContentShown(shown);
            if (shown) TryPlayFreshBurst();
        }

        private void Hide()
        {
            target = null;
            StopRun();
            StopBurst();
            if (underRoot != null) underRoot.gameObject.SetActive(false);
            if (overRoot != null) overRoot.gameObject.SetActive(false);
        }

        private bool IsContentVisible()
        {
            // 官方格子里待搜的物品先收起，搜出来再亮。
            return target == null || !target.NeedInspection;
        }

        private void SetContentShown(bool shown)
        {
            contentShown = shown;
            if (underContent != null) underContent.gameObject.SetActive(shown);
            if (overContent != null) overContent.gameObject.SetActive(shown);
        }

        private void TryPlayFreshBurst()
        {
            if (target != null && freshDrops.Remove(target.GetInstanceID())) StartBurst();
        }

        private void OnDestroy()
        {
            if (overRoot != null) Destroy(overRoot.gameObject);
            CollectibleSlotFrame live;
            if (displayId != 0 && liveByDisplay.TryGetValue(displayId, out live) && ReferenceEquals(live, this)) liveByDisplay.Remove(displayId);
        }

        // ====================================================================
        // 每帧
        // ====================================================================

        private void Update()
        {
            try
            {
                Tick();
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(CollectibleTuning.LogPrefix + "[WARNING] 格子边框更新异常，已收起: " + e.Message);
                Hide();
            }
        }

        private void Tick()
        {
            if (CollectiblesRuntimeModule.Current == null) { Hide(); return; }
            // 官方回收格子（NotifyReleased）不走 Setup：发现格子换了物品或空了就收起。
            if (display != null && (target == null || display.Target != target)) { Hide(); return; }
            if (BossRushUI.IsGamePaused()) return;
            bool shown = IsContentVisible();
            if (shown != contentShown)
            {
                SetContentShown(shown);
                if (shown) TryPlayFreshBurst();
            }
            if (!shown || look == null) return;
            // 格子第一次有尺寸、或尺寸变了才重新摆（平时只比一次尺寸）。
            if (!EnsureLayout()) return;
            // 平时静止：只有 8 档走光和出货那一下要逐帧推进。
            if (!look.RunLight && burstClock < 0f) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, MaxStep);
            clock += dt;
            AnimateRun();
            AnimateBurst(dt);
        }

        private void AnimateRun()
        {
            if (trail == null || runGroup == null) return;
            float local = Mathf.Repeat(clock + runOffset, RunPeriod);
            if (local >= RunSeconds)
            {
                StopRun();
                return;
            }
            if (!running)
            {
                runGroup.gameObject.SetActive(true);
                running = true;
            }
            float p = local / RunSeconds;
            float head = BossRushUI.SmoothStep(p);
            float fade = Mathf.Min(1f, Mathf.Min(p, 1f - p) * 6f);   // 起步与收尾淡入淡出，不突然冒出来
            for (int j = 0; j < trail.Length; j++)
            {
                Image dot = trail[j];
                if (dot == null) continue;
                dot.rectTransform.anchoredPosition = PathPoint(head - j * TrailSpacing / pathLength);
                SetAlpha(dot, fade * Mathf.Lerp(0.85f, 0.08f, (float)j / (TrailLength - 1)));
            }
        }

        private void StopRun()
        {
            running = false;
            if (runGroup != null) runGroup.gameObject.SetActive(false);
        }

        private void StartBurst()
        {
            if (look == null) return;
            burstClock = 0f;
            if (flash != null) flash.gameObject.SetActive(true);
            if (rings != null) for (int i = 0; i < rings.Length; i++) if (rings[i] != null) rings[i].gameObject.SetActive(true);
        }

        private void StopBurst()
        {
            burstClock = -1f;
            if (flash != null) flash.gameObject.SetActive(false);
            if (rings != null) for (int i = 0; i < rings.Length; i++) if (rings[i] != null) rings[i].gameObject.SetActive(false);
            if (look != null)
            {
                if (tint != null) SetAlpha(tint, look.TintAlpha);
                if (outerGlow != null) SetAlpha(outerGlow, look.OuterAlpha);
            }
        }

        private void AnimateBurst(float dt)
        {
            if (burstClock < 0f) return;
            burstClock += dt;
            float boost = 1f - BossRushUI.EaseOut(Mathf.Clamp01(burstClock / BurstRingSeconds));
            SetAlpha(tint, look.TintAlpha + boost * 0.35f);
            if (outerGlow != null) SetAlpha(outerGlow, look.OuterAlpha + boost * 0.4f);
            if (flash != null) SetAlpha(flash, 0.55f * (1f - BossRushUI.SmoothStep(burstClock / BurstFlashSeconds)));
            if (rings != null)
            {
                for (int i = 0; i < rings.Length; i++)
                {
                    Image ring = rings[i];
                    if (ring == null) continue;
                    float local = burstClock - i * BurstRingStagger;
                    float q = Mathf.Clamp01(local / BurstRingSeconds);
                    float scale = 1f + 0.5f * BossRushUI.EaseOut(q);
                    ring.rectTransform.localScale = new Vector3(scale, scale, 1f);
                    SetAlpha(ring, local < 0f ? 0f : 0.9f * (1f - q) * (1f - q));
                }
            }
            int ringCount = rings != null ? rings.Length : 1;
            if (burstClock >= BurstRingSeconds + BurstRingStagger * (ringCount - 1)) StopBurst();
        }

        private static void SetAlpha(Graphic graphic, float alpha)
        {
            if (graphic == null) return;
            alpha = Mathf.Clamp01(alpha);
            Color color = graphic.color;
            if (Mathf.Abs(color.a - alpha) < 0.004f) return;
            color.a = alpha;
            graphic.color = color;
        }

        // ====================================================================
        // 构建与布局
        // ====================================================================

        private void Build(int tier)
        {
            ClearContent();
            builtTier = tier;
            look = Looks[tier];
            underContent = NewContainer("Content", underRoot);
            overContent = NewContainer("Content", overRoot);

            if (look.OuterAlpha > 0f)
                outerGlow = NewImage("OuterGlow", underContent, CollectibleSlotFrameArt.OuterGlow, true, Tint(qualityColor, look.OuterAlpha));
            tint = NewImage("Tint", underContent, CollectibleSlotFrameArt.Tint, false, Tint(qualityColor, look.TintAlpha));
            line = NewImage("Line", underContent, CollectibleSlotFrameArt.Line, true, look.Line);
            if (look.InnerLineAlpha > 0f)
                innerLine = NewImage("InnerLine", underContent, CollectibleSlotFrameArt.InnerLine, true, Tint(look.Line, look.InnerLineAlpha));

            if (look.RunLight)
            {
                runGroup = NewContainer("Run", underContent);
                trail = new Image[TrailLength];
                for (int j = 0; j < TrailLength; j++)
                {
                    float k = (float)j / (TrailLength - 1);
                    trail[j] = NewImage("Glint", runGroup, CollectibleSlotFrameArt.Dot, false, Tint(Color.Lerp(GlintHead, qualityColor, k * 0.6f), 0f));
                }
            }

            flash = NewImage("Flash", overContent, CollectibleSlotFrameArt.Dot, false, Tint(Color.Lerp(GlintHead, qualityColor, 0.3f), 0f));
            rings = new Image[look.BurstRings];
            for (int i = 0; i < rings.Length; i++)
                rings[i] = NewImage("Ring", overContent, CollectibleSlotFrameArt.OuterGlow, true, Tint(Color.Lerp(RingGold, qualityColor, 0.35f), 0f));
            StopRun();
            StopBurst();
            laidOutSize = Vector2.zero;
        }

        private void ClearContent()
        {
            if (underContent != null) Destroy(underContent.gameObject);
            if (overContent != null) Destroy(overContent.gameObject);
            underContent = overContent = runGroup = null;
            outerGlow = tint = line = innerLine = flash = null;
            trail = rings = null;
            running = false;
        }

        private bool EnsureLayout()
        {
            Rect rect = underRoot.rect;
            Vector2 size = new Vector2(rect.width, rect.height);
            if (size.x < 16f || size.y < 16f) return false;
            if ((size - laidOutSize).sqrMagnitude < 0.01f) return true;
            laidOutSize = size;
            Layout(size);
            return true;
        }

        private void Layout(Vector2 size)
        {
            float w = size.x - inset * 2f, h = size.y - inset * 2f;
            float extent = CollectibleSlotFrameArt.OuterGlowExtent;
            if (outerGlow != null) Stretch(outerGlow.rectTransform, inset - extent);
            if (tint != null) Stretch(tint.rectTransform, inset);
            if (line != null) Stretch(line.rectTransform, inset);
            if (innerLine != null) Stretch(innerLine.rectTransform, inset);
            for (int i = 0; i < rings.Length; i++) Stretch(rings[i].rectTransform, inset - extent);

            float depth = CollectibleSlotFrameArt.LineDepth;
            pathHalfW = w * 0.5f - depth;
            pathHalfH = h * 0.5f - depth;
            pathRadius = Mathf.Clamp(CollectibleSlotFrameArt.CornerRadius - depth, 1f, Mathf.Min(pathHalfW, pathHalfH));
            pathLength = 2f * (2f * (pathHalfW - pathRadius) + 2f * (pathHalfH - pathRadius)) + TwoPi * pathRadius;

            if (trail != null)
            {
                float shortSide = Mathf.Min(w, h);
                float head = Mathf.Clamp(shortSide * 0.075f, 6f, 9f);
                for (int j = 0; j < trail.Length; j++)
                {
                    float dot = Mathf.Lerp(head, head * 0.45f, (float)j / (TrailLength - 1));
                    Center(trail[j].rectTransform, new Vector2(dot, dot));
                }
            }
            Center(flash.rectTransform, new Vector2(w * 1.25f, h * 1.25f));
        }

        /// <summary>细线中线上的点：u 从左上角起顺时针走一圈（0..1），坐标相对格子中心，圆角按弧线走。</summary>
        private Vector2 PathPoint(float u)
        {
            float r = pathRadius, hw = pathHalfW, hh = pathHalfH;
            float straightW = 2f * (hw - r), straightH = 2f * (hh - r), arc = Mathf.PI * 0.5f * r;
            float d = Mathf.Repeat(u, 1f) * pathLength;
            if (d < straightW) return new Vector2(-hw + r + d, hh);
            d -= straightW;
            if (d < arc) return Arc(hw - r, hh - r, Mathf.PI * 0.5f - d / r);
            d -= arc;
            if (d < straightH) return new Vector2(hw, hh - r - d);
            d -= straightH;
            if (d < arc) return Arc(hw - r, -hh + r, -d / r);
            d -= arc;
            if (d < straightW) return new Vector2(hw - r - d, -hh);
            d -= straightW;
            if (d < arc) return Arc(-hw + r, -hh + r, -Mathf.PI * 0.5f - d / r);
            d -= arc;
            if (d < straightH) return new Vector2(-hw, -hh + r + d);
            d -= straightH;
            return Arc(-hw + r, hh - r, Mathf.PI - Mathf.Min(d, arc) / r);
        }

        private Vector2 Arc(float cx, float cy, float angle)
        {
            return new Vector2(cx + Mathf.Cos(angle) * pathRadius, cy + Mathf.Sin(angle) * pathRadius);
        }

        // ====================================================================
        // 小工具
        // ====================================================================

        private static Color Tint(Color color, float alpha)
        {
            color.a = alpha;
            return color;
        }

        private static Transform TopChild(Transform host, Transform descendant)
        {
            Transform t = descendant;
            while (t != null && t.parent != host) t = t.parent;
            return t;
        }

        private static RectTransform NewRoot(string name, Transform parent)
        {
            RectTransform rt = NewContainer(name, parent);
            rt.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            return rt;
        }

        private static RectTransform NewContainer(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            RectTransform rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            Stretch(rt, 0f);
            return rt;
        }

        private static Image NewImage(string name, Transform parent, Sprite sprite, bool sliced, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            Image image = go.AddComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            image.color = color;
            if (sliced && sprite != null)
            {
                image.type = Image.Type.Sliced;
                image.fillCenter = false;   // 这几张 9 宫格中心都是透明的，不画中间那块
            }
            // 贴图烘焙失败时 sprite 为空，Image 会画成白方块：宁可少一层，也不盖住物品。
            if (sprite == null) image.enabled = false;
            Center(image.rectTransform, Vector2.zero);
            return image;
        }

        /// <summary>铺满父物体，四边各往里收 inset（负数就是往外扩）。</summary>
        private static void Stretch(RectTransform rt, float insetUnits)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(insetUnits, insetUnits);
            rt.offsetMax = new Vector2(-insetUnits, -insetUnits);
        }

        private static void Center(RectTransform rt, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
        }
    }
}
