// ============================================================================
// BossRushUI.cs - 全 Mod 共享 UI 基础库
// ============================================================================
// 模块说明：
//   收口全 Mod 的 UI 视觉语言：设计 token、Canvas 层级表、圆角九宫格底图，
//   以及模态窗口/卡片/滚动列表等重复了多份的构件。
//
//   字体、缩放与模态输入租约统一由 BossRushUIKit 持有，旧模式经兼容转发共用同一份状态。
//
//   皮肤两步走：当前用运行时程序化生成的圆角九宫格 Sprite；将来出了美术图集，
//   通过 BossRushUISkin.InjectPanelSprite 等注入点替换即可，调用方无需改动。
// ============================================================================

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BossRush
{
    /// <summary>
    /// Canvas 层级表。此前全 Mod 的 sortingOrder 分成 10~1001 与 28000~32000
    /// 两个互不相干的孤岛，跨模式叠加时谁压谁是碰运气；统一到这里。
    /// </summary>
    internal static class BossRushUILayers
    {
        /// <summary>
        /// 全屏氛围层（血月暗角一类）：压在官方 HUD 画布（sortingOrder 0：快捷栏、血条、准星）之下，
        /// 只染场景、不染官方界面（2026-09-23 特效审查 VA-21）。仍是 ScreenSpaceOverlay，照样盖在 3D 画面上。
        /// </summary>
        internal const int ScreenAmbience = -10;
        /// <summary>世界空间标记、常驻角标等最底层装饰。</summary>
        internal const int WorldOverlay = 100;
        /// <summary>ModeF 赏金雷达画布，压住世界装饰、让位各模式 HUD。</summary>
        internal const int ModeFBountyRadar = 240;
        /// <summary>ModeG 常驻 HUD。</summary>
        internal const int ModeGHud = 900;
        /// <summary>ModeG 战后 Recap，压住自家 HUD、让位入口确认页。</summary>
        internal const int ModeGRecap = 940;
        /// <summary>ModeG 入口确认页，ModeG 自己这组里最高。</summary>
        internal const int ModeGEntry = 950;
        /// <summary>ModeH 观战 HUD（拍铃按钮可点，但不暂停时间）。</summary>
        internal const int ModeHHud = 960;
        /// <summary>ModeH 生产兼容性诊断覆盖层，压住自家 HUD。</summary>
        internal const int ModeHDiagnostics = 970;
        /// <summary>ModeH 唯一互动模态根（入口/看盘/赔率/结算/转会/名人堂）。</summary>
        internal const int ModeHModal = 980;
        /// <summary>遗种巢随从 HUD（不接收点击，压在常驻 HUD 之下让位模式界面）。</summary>
        internal const int PetNestCompanionHud = 990;
        /// <summary>常驻 HUD（不接收点击）。</summary>
        internal const int Hud = 1000;
        /// <summary>雷达、状态角标一类的 HUD 附属层。</summary>
        internal const int HudOverlay = 1200;
        /// <summary>普通功能面板（成就、Boss 池设置等）。</summary>
        internal const int Panel = 2000;
        /// <summary>遗种巢主面板（巢/孵化/远征/博物馆），压住普通功能面板。</summary>
        internal const int PetNestPanel = 2100;
        /// <summary>需要抢焦点的模态窗口。</summary>
        internal const int Modal = 3000;
        /// <summary>ModeH 恢复 / Suspended 壳，压住奖励揭晓层。</summary>
        internal const int ModeHRecovery = 3100;
        /// <summary>遗种巢演出层（孵化揭晓 / 远征翻牌），压住自家面板与恢复壳。</summary>
        internal const int PetNestModal = 3150;
        /// <summary>模态之上的确认框。</summary>
        internal const int ModalConfirm = 3200;
        /// <summary>成就解锁一类的瞬时弹窗。</summary>
        internal const int Toast = 4000;
        /// <summary>过场视频，压住一切。</summary>
        internal const int Cutscene = 5000;

        // ── 独立模式层 ─────────────────────────────────────────────
        // ZombieMode 是接管整局的独立模式，它的 HUD 与模态必须压住上面那些
        // 环境级浮层（许愿池动画、成就弹窗、图片查看器），因此整体抬到 28000+。
        // 这不是历史遗留的“第二个孤岛”，而是有意的分层；数值沿用既有实现，
        // 收进常量表只为消除魔法数，不改变任何叠放次序。

        /// <summary>ZombieMode 常驻 HUD。</summary>
        internal const int ZombieHud = 28000;
        /// <summary>ZombieMode 主模态（奖励选择、撤离确认、起始配装）。</summary>
        internal const int ZombieModal = 30000;
        /// <summary>ZombieMode 模态之上的输入框（现金投入）。</summary>
        internal const int ZombieModalInput = 30100;
        /// <summary>ZombieMode 临时 NPC 服务面板，压住奖励面板。</summary>
        internal const int ZombieService = 30500;
        /// <summary>ZombieMode 终端之上的一键回收二次确认弹窗。</summary>
        internal const int ZombieConfirm = 31000;
        /// <summary>婚礼过场视频，全 Mod 最高。</summary>
        internal const int WeddingCutscene = 32000;
    }

    /// <summary>
    /// 设计 token：天空岛纸底（2026-12-03 owner：金边嫌土，全项目换成天空岛的亮调子）。纸底、墨字、朱砂主操作与选中。
    /// 语义名不变，调用方不用改。**直接压在战斗画面上的 HUD 用 <see cref="BossRushHudColors"/>**（深底浅字，名字一一对应）。
    /// 对比度由 SkyIslandUiContrastGuard / UILayoutReadabilityGuard 按游戏的线性色彩空间复算。
    /// </summary>
    internal static class BossRushUIColors
    {
        internal static readonly Color Backdrop = new Color(0.035f, 0.040f, 0.045f, 0.52f);
        /// <summary>全屏看图/看视频用的强遮罩：正片内容需要压住背后的战斗画面，0.52 会透出干扰。</summary>
        internal static readonly Color BackdropStrong = new Color(0.020f, 0.022f, 0.025f, 0.90f);
        /// <summary>面板纸色。面板档另铺一张画着淡岛的撕边纸（<see cref="BossRushPaperSheet"/>），这里是它盖不到处的底。</summary>
        internal static readonly Color Surface = new Color(0.945f, 0.890f, 0.795f, 1f);
        /// <summary>卡片、列表行：比面板亮一档的纸，靠软影浮起来，不画框。</summary>
        internal static readonly Color SurfaceRaised = new Color(0.968f, 0.925f, 0.845f, 0.94f);
        /// <summary>选中、已得到的卡片：最亮的白纸。</summary>
        internal static readonly Color SurfaceSelected = new Color(0.992f, 0.968f, 0.918f, 1f);
        /// <summary>次级按钮：比卡片深一档的旧纸，放在卡片上也分得开。</summary>
        internal static readonly Color ButtonSurface = new Color(0.925f, 0.862f, 0.758f, 0.97f);
        internal static readonly Color Header = new Color(0.860f, 0.775f, 0.645f, 0.26f);
        internal static readonly Color Divider = new Color(0.520f, 0.375f, 0.255f, 0.24f);
        /// <summary>
        /// 面板 / 卡片 / 列表行的常态描边：一道很淡的墨，只把纸边收住，不成框（框是这次要去掉的东西）。
        /// 卡片靠亮纸与软影浮起来；选中、焦点换 <see cref="Accent"/>。
        /// </summary>
        internal static readonly Color Stroke = new Color(0.395f, 0.275f, 0.205f, 0.16f);
        /// <summary>墨色（#2F1F16）。在纸底上约 13:1。</summary>
        internal static readonly Color TextPrimary = new Color(0.185f, 0.120f, 0.085f, 1f);
        /// <summary>淡墨（#654634）。在纸底上约 6.8:1。</summary>
        internal static readonly Color TextSecondary = new Color(0.395f, 0.275f, 0.205f, 1f);
        /// <summary>朱砂（#AA3726）：标题一笔、选中、焦点、强调字。在纸底上约 5.4:1。</summary>
        internal static readonly Color Accent = new Color(0.665f, 0.215f, 0.150f, 1f);
        /// <summary>主操作的填充色：实心朱砂，每屏一处，白字约 6:1。</summary>
        internal static readonly Color AccentFill = new Color(0.640f, 0.190f, 0.130f, 1f);
        // Success / Warning 承托白字，底色亮度压在 WhiteLabelMaxLuminance（0.143）以下才过 4.5:1。
        internal static readonly Color Success = new Color(0.150f, 0.420f, 0.300f, 1f);
        internal static readonly Color Warning = new Color(0.490f, 0.350f, 0.135f, 1f);
        /// <summary>危险红。按钮上不铺红块：Danger 底的按钮换成浅纸 + 红边 + 红字（BossRushInkTheme）。</summary>
        internal static readonly Color Danger = new Color(0.700f, 0.140f, 0.120f, 1f);
        internal static readonly Color Disabled = new Color(0.800f, 0.745f, 0.655f, 0.80f);
        // 直接写在纸面上的提示字：石绿、赭石、朱红。
        internal static readonly Color SuccessText = new Color(0.120f, 0.365f, 0.225f, 1f);
        internal static readonly Color WarningText = new Color(0.525f, 0.310f, 0.040f, 1f);
        internal static readonly Color DangerText = new Color(0.660f, 0.120f, 0.095f, 1f);
        /// <summary>深色填充（朱砂、石绿、赭石）上的字：纸白。</summary>
        internal static readonly Color TextOnAccent = new Color(0.985f, 0.955f, 0.895f, 1f);

        /// <summary>稀有度描边，供奖励卡一类需要分级的构件使用。</summary>
        internal static readonly Color RarityCommon = new Color(0.470f, 0.430f, 0.380f, 0.9f);
        internal static readonly Color RarityUncommon = new Color(0.230f, 0.500f, 0.290f, 0.95f);
        internal static readonly Color RarityRare = new Color(0.175f, 0.400f, 0.640f, 0.95f);
        internal static readonly Color RarityEpic = new Color(0.470f, 0.260f, 0.650f, 0.95f);
        internal static readonly Color RarityLegendary = new Color(0.720f, 0.430f, 0.060f, 1f);
    }

    /// <summary>
    /// 底图分档。同一个 <c>radius</c> 在图集里对应的不是同一张图：3px 的强调竖条、
    /// 一行分隔线、一个按钮、一张卡片、一块面板、一个滚动条滑块是六种东西。
    ///
    /// 【为什么必须分档】图集注入之前只有「面板 / 按钮」两档，于是 3px 的强调竖条穿的是
    /// 32×32 / border 10 的按钮图：Unity 的 <c>Image.GetAdjustedBorders</c> 会把 10+10
    /// 压进 3px（各 1.5px、中心区归零），画出来是按钮圆角的一道糊痕，**比程序化皮肤还差**。
    /// 反过来 <c>divider</c>（8×8 / border 2）与 <c>scroll_handle</c>（24×24 / border 8）
    /// 明明在 bundle 里躺着，却因为没有档位而从来取不出来。
    /// </summary>
    internal enum BossRushUISkinPart
    {
        /// <summary>按 radius 自动分档（≤3 细条 / 4–11 按钮 / ≥12 面板）。默认值。</summary>
        Auto = 0,
        /// <summary>细条（强调竖条、细轨）。**一律程序化**：图集里的每一张在 3px 上都会被压变形。</summary>
        Hairline,
        /// <summary>横向分隔线。用 <c>divider</c>——它的亮带是横向的，竖着用会转 90°。</summary>
        Rule,
        /// <summary>按钮。用 <c>button_normal</c>。</summary>
        Button,
        /// <summary>卡片、列表行、常驻小卡。用 <c>panel_raised</c>。</summary>
        Card,
        /// <summary>模态窗口、大面板。用 <c>panel_surface</c>。</summary>
        Panel,
        /// <summary>滚动条轨道与滑块。用 <c>scroll_handle</c>（胶囊）。</summary>
        ScrollHandle
    }

    /// <summary>
    /// 皮肤注入点。默认使用程序化生成的圆角九宫格；打好 UI 图集
    /// （见 docs/guides/BossRushUI_图集规格.md）后在此注入即可全局换皮。
    ///
    /// 【注入哪几张】<c>bossrush_ui_skin</c> 里六张：面板 / 卡片 / 按钮 / 悬停 / 分隔线 / 滚动滑块。
    /// 其中 <c>button_hover</c> **刻意不注入**：按钮三态走 <see cref="BossRushUI.GetHoverColor"/>
    /// 与 ColorBlock 的绝对色，再换一张底图会和乘色打架（规格 §2 也把它写成可选项）。
    /// </summary>
    internal static class BossRushUISkin
    {
        private static Sprite injectedPanelSprite;
        private static Sprite injectedButtonSprite;
        private static Sprite injectedRaisedSprite;
        private static Sprite injectedRuleSprite;
        private static Sprite injectedHandleSprite;

        /// <summary>注入面板九宫格底图。传 null 恢复程序化默认皮肤。</summary>
        internal static void InjectPanelSprite(Sprite sprite)
        {
            injectedPanelSprite = sprite;
        }

        /// <summary>注入按钮九宫格底图。传 null 恢复程序化默认皮肤。</summary>
        internal static void InjectButtonSprite(Sprite sprite)
        {
            injectedButtonSprite = sprite;
        }

        /// <summary>注入卡片 / 列表行底图。传 null 恢复程序化默认皮肤。</summary>
        internal static void InjectRaisedSprite(Sprite sprite)
        {
            injectedRaisedSprite = sprite;
        }

        /// <summary>注入横向分隔线底图。传 null 恢复程序化默认皮肤。</summary>
        internal static void InjectRuleSprite(Sprite sprite)
        {
            injectedRuleSprite = sprite;
        }

        /// <summary>注入滚动条滑块底图。传 null 恢复程序化默认皮肤。</summary>
        internal static void InjectScrollHandleSprite(Sprite sprite)
        {
            injectedHandleSprite = sprite;
        }

        /// <summary>
        /// 某一档当前实际拿到的图；没注入过返回 null（程序化兜底由 <see cref="BossRushUI.ApplyPanelSkin(Image,int,BossRushUISkinPart)"/> 决定）。
        /// 卡片没单独出图时退到面板图、滚动滑块退到按钮图。这是全库唯一的取图入口：
        /// 旧的 GetPanelSprite / GetRaisedSprite 一类取图函数没有调用方、兜底口径还与 ApplyPanelSkin 不一致，已删。
        /// </summary>
        internal static Sprite GetInjected(BossRushUISkinPart part)
        {
            // 水墨主题（2026-11-25 全项目统一）接管面板 / 卡片 / 按钮 / 分隔线四档；滚动滑块仍取图集的胶囊。
            Sprite ink = BossRushInkTheme.GetSurface(part);
            if (ink != null) return ink;
            switch (part)
            {
                case BossRushUISkinPart.Panel: return injectedPanelSprite;
                case BossRushUISkinPart.Card: return injectedRaisedSprite != null ? injectedRaisedSprite : injectedPanelSprite;
                case BossRushUISkinPart.Button: return injectedButtonSprite;
                case BossRushUISkinPart.Rule: return injectedRuleSprite;
                case BossRushUISkinPart.ScrollHandle: return injectedHandleSprite != null ? injectedHandleSprite : injectedButtonSprite;
                default: return null;   // Hairline 一律程序化
            }
        }
    }

    /// <summary>
    /// 全 Mod 共享的 UI 构件工厂。
    /// </summary>
    internal static class BossRushUI
    {
        // 半径 -> 九宫格 Sprite。全 Mod 共享，不随界面销毁而释放：
        // 这些贴图很小（ARGB32，最大 66×66），且下一个界面马上又要用。
        private static readonly Dictionary<int, Sprite> roundedSpriteCache = new Dictionary<int, Sprite>();

        // 分隔线档（Rule）没注入图集时的程序化兜底，形状照图集 divider，见 GetRuleSprite。
        private static Sprite ruleSprite;

        // 半径 -> 圆角「描边环」Sprite（中心透明）。与上面一张是两件事，不能合并：
        // 底图被调用方的深色 token 乘过之后，图集里烤进去的那圈内描边只剩 2.9/255 的通道差
        // （panel_surface × BossRushUIColors.Surface 实算），肉眼不可见。描边必须是独立 Image、
        // 用独立的亮色 token 才活得下来。详见 ApplyPanelStroke 的注释。
        private static readonly Dictionary<int, Sprite> strokeSpriteCache = new Dictionary<int, Sprite>();

        // Image.Type.Filled / Tiled 专用的纯色底图，同样全 Mod 共享。
        private static Sprite solidSprite;

        /// <summary>
        /// 释放程序化生成的 Sprite / Texture 与字体缓存。
        /// 这些对象带 HideFlags.DontSave，切场景不会自动回收，必须显式销毁。
        /// </summary>
        public static void ResetStaticCaches()
        {
            foreach (KeyValuePair<int, Sprite> pair in roundedSpriteCache)
            {
                Sprite sprite = pair.Value;
                if (sprite == null)
                {
                    continue;
                }

                Texture2D texture = sprite.texture;
                Object.Destroy(sprite);
                if (texture != null)
                {
                    Object.Destroy(texture);
                }
            }
            roundedSpriteCache.Clear();

            foreach (KeyValuePair<int, Sprite> pair in strokeSpriteCache)
            {
                Sprite stroke = pair.Value;
                if (stroke == null)
                {
                    continue;
                }

                Texture2D strokeTexture = stroke.texture;
                Object.Destroy(stroke);
                if (strokeTexture != null)
                {
                    Object.Destroy(strokeTexture);
                }
            }
            strokeSpriteCache.Clear();

            if (solidSprite != null)
            {
                Texture2D solidTexture = solidSprite.texture;
                Object.Destroy(solidSprite);
                if (solidTexture != null)
                {
                    Object.Destroy(solidTexture);
                }
                solidSprite = null;
            }

            if (ruleSprite != null)
            {
                Texture2D ruleTexture = ruleSprite.texture;
                Object.Destroy(ruleSprite);
                if (ruleTexture != null)
                {
                    Object.Destroy(ruleTexture);
                }
                ruleSprite = null;
            }

            BossRushUIDepth.ResetStaticCaches();
            BossRushUISound.ResetStaticCaches();
            BossRushUIKit.ResetStaticCaches();
            BossRushConfirmDialog.ResetStaticCaches();  // 共享确认弹窗（DontDestroyOnLoad 宿主 + 模态租约），卸载时收掉
            BossRushFxMaterials.ResetStaticCaches();   // 共享程序化特效材质（Common/Effects），同样是 DontSave，挂在这条已有的卸载路径上
            BossRushFxKit.ResetStaticCaches();          // 共享特效小件（含粒子贴图），与特效材质同一条卸载路径
            BossRushInkSkin.ResetStaticCaches();        // 水墨主题的程序化贴图（Common/UI/BossRushInkSkin.cs）
            BossRushLocalPrefs.ResetStaticCaches();     // 界面本地偏好（出征令上次的选择等），卸载后下次重读文件

            cachedLegacyFont = null;
            legacyFontResolved = false;
            hideTokensField = null;
            hideTokensResolved = false;

            // 官方右上角提示栈的实例缓存（GetTopRightHudTop）：随场景销毁后 Unity 判空会自己重找，
            // 这里显式放掉，模块销毁后不再握着已销毁对象的托管壳。
            officialIndicator = null;
            nextIndicatorSearch = 0f;
        }

        /// <summary>
        /// 取一张指定圆角半径的九宫格 Sprite。程序化生成：贴图边长取
        /// radius*2+2，中间留 2px 可拉伸区，border 设为 radius，
        /// 这样任意尺寸拉伸后圆角都不变形。
        /// </summary>
        internal static Sprite GetRoundedSprite(int radius)
        {
            if (radius < 1)
            {
                radius = 1;
            }
            if (radius > 32)
            {
                radius = 32;
            }

            Sprite cached;
            if (roundedSpriteCache.TryGetValue(radius, out cached) && cached != null)
            {
                return cached;
            }

            Sprite sprite = BuildRoundedSprite(radius);
            roundedSpriteCache[radius] = sprite;
            return sprite;
        }

        /// <summary>
        /// 纯色九宫格无关底图。`Image.Type.Filled` 与 `Tiled` **必须**有 sprite：
        /// sprite 为 null 时 Unity 的 `Image.OnPopulateMesh` 会直接退回基类的整块矩形，
        /// `type` 与 `fillAmount` 被完全忽略——进度条/倒计时条会永远满格。
        /// </summary>
        internal static Sprite GetSolidSprite()
        {
            if (solidSprite != null)
            {
                return solidSprite;
            }

            Texture2D texture = new Texture2D(4, 4, TextureFormat.ARGB32, false);
            texture.name = "BossRushUI_Solid";
            texture.filterMode = FilterMode.Bilinear;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.hideFlags = HideFlags.HideAndDontSave;
            Color32[] solid = new Color32[16];
            for (int i = 0; i < solid.Length; i++)
            {
                solid[i] = new Color32(255, 255, 255, 255);
            }
            texture.SetPixels32(solid);
            texture.Apply(false, false);

            solidSprite = Sprite.Create(
                texture, new Rect(0f, 0f, 4f, 4f), new Vector2(0.5f, 0.5f), 100f);
            solidSprite.name = "BossRushUI_Solid";
            solidSprite.hideFlags = HideFlags.HideAndDontSave;
            return solidSprite;
        }

        /// <summary>
        /// 分隔线档（Rule）没注入图集时的程序化兜底：8×8、border 2，与图集 `divider` 同形——
        /// 中间两行实、上下各一行半透明柔边、再往外全透明，线头两列半透明。
        /// 旧兜底是调用方半径的实心圆角条，铺分隔线的 rect 是 8 高，缺包时就画成一整条 8px 的实心粗条（2026-09-14 审核 F-17）。
        /// </summary>
        internal static Sprite GetRuleSprite()
        {
            if (ruleSprite != null)
            {
                return ruleSprite;
            }

            const int size = 8;
            float[] band = { 0f, 0f, 0.35f, 1f, 1f, 0.35f, 0f, 0f };
            Texture2D texture = new Texture2D(size, size, TextureFormat.ARGB32, false);
            texture.name = "BossRushUI_Rule";
            texture.filterMode = FilterMode.Bilinear;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.hideFlags = HideFlags.HideAndDontSave;
            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float ends = x == 0 || x == size - 1 ? 0.5f : 1f;
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(band[y] * ends * 255f));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, false);

            ruleSprite = Sprite.Create(
                texture,
                new Rect(0f, 0f, size, size),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect,
                new Vector4(2f, 2f, 2f, 2f));
            ruleSprite.name = "BossRushUI_Rule";
            ruleSprite.hideFlags = HideFlags.HideAndDontSave;
            return ruleSprite;
        }

        private static Sprite BuildRoundedSprite(int radius)
        {
            int size = radius * 2 + 2;
            Texture2D texture = new Texture2D(size, size, TextureFormat.ARGB32, false);
            texture.name = "BossRushUI_Rounded_" + radius;
            texture.filterMode = FilterMode.Bilinear;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.hideFlags = HideFlags.HideAndDontSave;

            Color32[] pixels = new Color32[size * size];
            float r = radius;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // 到最近圆心的距离：四角各一个圆心，中间两列/两行是直边。
                    float dx = x < radius ? radius - x : (x > size - 1 - radius ? x - (size - 1 - radius) : 0f);
                    float dy = y < radius ? radius - y : (y > size - 1 - radius ? y - (size - 1 - radius) : 0f);
                    float distance = Mathf.Sqrt(dx * dx + dy * dy);
                    // 1px 过渡带做抗锯齿，避免程序化圆角出现台阶。
                    float alpha = Mathf.Clamp01(r - distance + 0.5f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, false);

            Sprite sprite = Sprite.Create(
                texture,
                new Rect(0f, 0f, size, size),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect,
                new Vector4(radius, radius, radius, radius));
            sprite.name = "BossRushUI_Rounded_" + radius;
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }

        /// <summary>
        /// 描边环的厚度（本库画布单位）。1.5 在直边上画出**一个满覆盖的纹素 + 外侧一个半覆盖的纹素**：
        /// 1080p 下是一条实心 1px 加半像素柔边；4K 下画布缩放系数是 2，自然变成 2px，不需要另配一套。
        ///
        /// 【为什么不是 1.25（2026-09-14 审核 F-02）】距离场按纹素算，1.25 在直边上只剩覆盖率 0.50 与 0.75 两个纹素、
        /// 一个满覆盖的都没有：乘上 Stroke 的 alpha 之后描边实际不透明度最多 0.585，
        /// 按满覆盖算出来的「≥3.1:1」实际只有 2.3–2.4:1。守卫 SkyIslandUiContrastGuard 按这里的算式复算覆盖率。
        /// </summary>
        internal const float StrokeThickness = 1.5f;

        /// <summary>
        /// 圆角「描边环」九宫格：只有沿边的一圈，中心完全透明。
        ///
        /// 【为什么不把描边烤进图集，而要单开一张环】
        ///   图集规格 §2 要求「描边画进图里」＋「颜色一律由 Image.color 施加」。这两条在本 Mod 的
        ///   深色 token 上是互相抵消的：bossrush_ui_skin 的 panel_surface 里描边像素 L≈250、
        ///   填充 L≈193（灰度差 49/255），乘上 BossRushUIColors.Surface(0.045,0.055,0.065) 之后，
        ///   屏幕上的最大通道差只剩 **2.9/255**（卡片底 SurfaceRaised 是 4.9/255）——8bit 量化底噪级别。
        ///   亮底按钮（Accent）上还剩 35.3/255，所以「图集有描边」这件事只在亮底上成立。
        ///   要让深色面板有边，描边必须是**独立 Image + 独立亮色 token**，这样它不被面板色乘。
        ///
        /// 形状与 <see cref="BuildRoundedSprite"/> 用同一个距离场，保证描边与底图的圆角严丝合缝：
        /// <c>f = radius - distance</c> 就是像素到边界的向内深度，外沿做 0.5px 抗锯齿、
        /// 内沿在深度 <see cref="StrokeThickness"/> 处淡出。九宫格中心区深度恒等于 radius，
        /// 因此拉伸出来的整块中心是透明的——环不会随面积变粗。
        /// </summary>
        internal static Sprite GetStrokeSprite(int radius)
        {
            if (radius < 1)
            {
                radius = 1;
            }
            if (radius > 32)
            {
                radius = 32;
            }

            Sprite cached;
            if (strokeSpriteCache.TryGetValue(radius, out cached) && cached != null)
            {
                return cached;
            }

            Sprite sprite = BuildStrokeSprite(radius);
            strokeSpriteCache[radius] = sprite;
            return sprite;
        }

        private static Sprite BuildStrokeSprite(int radius)
        {
            int size = radius * 2 + 2;
            Texture2D texture = new Texture2D(size, size, TextureFormat.ARGB32, false);
            texture.name = "BossRushUI_Stroke_" + radius;
            texture.filterMode = FilterMode.Bilinear;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.hideFlags = HideFlags.HideAndDontSave;

            Color32[] pixels = new Color32[size * size];
            float r = radius;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x < radius ? radius - x : (x > size - 1 - radius ? x - (size - 1 - radius) : 0f);
                    float dy = y < radius ? radius - y : (y > size - 1 - radius ? y - (size - 1 - radius) : 0f);
                    float distance = Mathf.Sqrt(dx * dx + dy * dy);
                    float depth = r - distance;                                  // 向内深度，边界处为 0
                    float outer = Mathf.Clamp01(depth + 0.5f);                   // 外沿 1px 抗锯齿
                    float inner = Mathf.Clamp01(StrokeThickness - depth + 0.5f); // 内沿在厚度处淡出
                    float alpha = outer * inner;
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, false);

            Sprite sprite = Sprite.Create(
                texture,
                new Rect(0f, 0f, size, size),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect,
                new Vector4(radius, radius, radius, radius));
            sprite.name = "BossRushUI_Stroke_" + radius;
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }

        /// <summary>
        /// 给一块底图铺一圈描边。描边是 <paramref name="surface"/> 的**子物体**，
        /// 整块拉满父矩形，永不接收点击，也不参与父物体的布局。
        ///
        /// 调用顺序必须在 <see cref="ApplyPanelSkin(Image,int,BossRushUISkinPart)"/> 之后：
        /// 圆角要按图集实际画出来的弧取（<see cref="GetSkinCornerRadius"/>），而那要先知道分档。
        /// </summary>
        /// <param name="surface">已经套好底图的那个 Image，描边会挂到它的 GameObject 下。</param>
        /// <param name="radius">调用方声明的圆角半径（与 ApplyPanelSkin 传的同一个）。</param>
        /// <param name="part">分档，与 ApplyPanelSkin 传的同一个。</param>
        /// <param name="color">描边色。深色面板上用 <see cref="BossRushUIColors.Stroke"/>——
        /// 不要用面板自己的 Surface（那等于没画），也不要用 Divider（a=0.32，只有 1.54:1）。</param>
        internal static Image ApplyPanelStroke(Image surface, int radius, BossRushUISkinPart part, Color color)
        {
            if (surface == null)
            {
                return null;
            }

            GameObject obj = new GameObject("Stroke");
            obj.transform.SetParent(surface.transform, false);
            RectTransform rect = obj.AddComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            // 描边只是底图上的一层皮：宿主带 LayoutGroup 时（F3 天空岛面板），不忽略布局的话它会被当成第一行子项排进去——
            // 面板外沿没边、顶上多出一个空框（2026-09-14 审核 F-16）。
            obj.AddComponent<LayoutElement>().ignoreLayout = true;

            Image stroke = obj.AddComponent<Image>();
            stroke.raycastTarget = false;   // 描边永远不吃点击，否则会盖住底图上的按钮
            stroke.color = color;
            // 水墨主题：面板 / 卡片 / 按钮三档换墨笔边（BossRushInkTheme）；细条档照旧画圆角描边环。
            stroke.sprite = BossRushInkTheme.TryApplyFrame(stroke, radius, part) ? stroke.sprite : GetStrokeSprite(GetSkinCornerRadius(radius, part));
            if (stroke.sprite != null && stroke.type != Image.Type.Sliced)
            {
                stroke.type = Image.Type.Sliced;
                stroke.fillCenter = false;   // 中心本来就透明，关掉可以少画一个整块四边形
                stroke.pixelsPerUnitMultiplier = 1f;
            }
            // 有边的面 = 立起来的面：外投影 + 顶边内高光（BossRushUIFeel.cs，2026-09-23「塑料感」验收）。幂等。水墨主题下不挂。
            BossRushUIDepth.ApplySurfaceDepth(surface, radius, part);
            // 之后加的全宽标题栏 / 页脚不能把框线盖掉：描边随层级变化挪回最上层（审美审查 UD-01）。
            BossRushStrokeOnTop.Track(surface, stroke);
            return stroke;
        }

        /// <summary>
        /// 深色面板 / 卡片的底图与描边一次套上：<see cref="ApplyPanelSkin(Image,int,BossRushUISkinPart)"/> 之后接
        /// <see cref="ApplyPanelStroke"/>（描边色 <see cref="BossRushUIColors.Stroke"/>），返回描边。
        /// 存量界面迁到分档 + 描边时用它（2026-09-14 审核附录 A），调用点行数不变。
        /// </summary>
        internal static Image ApplyFramedPanelSkin(Image image, int radius, BossRushUISkinPart part)
        {
            ApplyPanelSkin(image, radius, part);
            return ApplyPanelStroke(image, radius, part, BossRushHudColors.StrokeOn(image != null ? image.color : BossRushUIColors.Surface));
        }

        /// <summary>
        /// 给已创建的 TMP 文本套上游戏字体。
        /// 字体解析走 BossRushUIKit.GetGameFont() 的四级回退（TMP_Settings →
        /// HealthBar 反射 → 场景内任意 TMP_Text → ObjectCache），不要另起一套。
        /// </summary>
        internal static void ApplyGameFont(TMPro.TextMeshProUGUI text)
        {
            if (text == null)
            {
                return;
            }

            TMPro.TMP_FontAsset font = BossRushUIKit.GetGameFont();
            if (font != null)
            {
                text.font = font;
            }
        }

        private static Font cachedLegacyFont;
        private static bool legacyFontResolved;

        /// <summary>
        /// 给仍在用 legacy UI.Text 的界面取一个尽量能显示中文的 Font。
        ///
        /// 优先用游戏 TMP 字体的 sourceFontFile；取不到时回退内置 Arial（与改动前一致，
        /// 不构成回退）。这是调试面板的过渡方案——正解是转成 TMP，
        /// 但 F3 菜单把 Font 贯穿了十来个辅助方法且混用 legacy InputField，
        /// 不在本轮"调试 UI 只统一字体"的范围内。
        /// </summary>
        internal static Font GetLegacyChineseFont()
        {
            if (legacyFontResolved && cachedLegacyFont != null)
            {
                return cachedLegacyFont;
            }

            legacyFontResolved = true;
            try
            {
                TMPro.TMP_FontAsset tmpFont = BossRushUIKit.GetGameFont();
                if (tmpFont != null && tmpFont.sourceFontFile != null)
                {
                    cachedLegacyFont = tmpFont.sourceFontFile;
                    return cachedLegacyFont;
                }
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[BossRushUI] 解析 legacy 字体失败: " + e.Message);
            }

            cachedLegacyFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
            return cachedLegacyFont;
        }

        /// <summary>
        /// 给 Image 套上指定分档的九宫格底图。
        ///
        /// 【Auto 的分档口径，以及为什么 ≤3 一律程序化】
        ///   图集里最小的一张也有 border 2（divider 8×8）。3px 宽的强调竖条上，
        ///   Unity 的 <c>GetAdjustedBorders</c> 会把任何 border 等比压下去并把中心区压到 0，
        ///   于是画出来的是那张图边角的一道糊痕，而不是一条干净的线。细条走程序化半径最稳。
        /// </summary>
        internal static void ApplyPanelSkin(Image image, int radius, BossRushUISkinPart part)
        {
            if (image == null)
            {
                return;
            }

            part = ResolvePart(radius, part);
            Sprite injected = BossRushUISkin.GetInjected(part);
            // 注入了这一档就用这一档的图；没注入（或本档一律程序化）时保留调用方的半径——
            // 2px 细轨不能误用 8px 按钮圆角。分隔线档例外：退到与图集 divider 同形的程序化条，
            // 调用方半径的实心圆角条铺在 8 高的 rect 上会画成一整条粗条（2026-09-14 审核 F-17）。
            image.sprite = injected != null
                ? injected
                : (part == BossRushUISkinPart.Rule ? GetRuleSprite() : GetRoundedSprite(radius));
            if (image.sprite == null)
            {
                return;
            }

            image.type = Image.Type.Sliced;
            // 面板通常比九宫格贴图大得多，关掉 fillCenter 之外的自动缩放，
            // 否则小尺寸控件上 Unity 会按 pixelsPerUnit 把边角压扁。
            image.pixelsPerUnitMultiplier = 1f;
        }

        /// <summary>
        /// 给 Image 套上圆角九宫格底图。颜色由调用方决定，底图只提供形状。
        /// 分档按 radius 自动推（见 <see cref="ResolvePart"/>）；要指定分隔线或滚动滑块用三参重载。
        ///
        /// 【为什么这个转发器排在实现的后面】`BossRushUISkinLoaderGuard` 断言
        /// 「ApplyPanelSkin 必须现查 BossRushUISkin」，它按**第一个**同名方法取方法体。
        /// 转发器排在前面会让它取到一个只有一行转发的壳，守卫就失去了对真实实现的约束力。
        /// </summary>
        internal static void ApplyPanelSkin(Image image, int radius)
        {
            ApplyPanelSkin(image, radius, BossRushUISkinPart.Auto);
        }

        /// <summary>Auto 档按 radius 落位；显式档原样返回。</summary>
        internal static BossRushUISkinPart ResolvePart(int radius, BossRushUISkinPart part)
        {
            if (part != BossRushUISkinPart.Auto)
            {
                return part;
            }

            if (radius <= 3) return BossRushUISkinPart.Hairline;
            if (radius >= 12) return BossRushUISkinPart.Panel;
            return BossRushUISkinPart.Button;
        }

        /// <summary>
        /// 这一档画出来的**实际**圆角弧半径（本库画布单位）。描边环按它生成，四角才和底图的弧对得上。
        ///
        /// 没注入图集时就是调用方的半径（程序化圆角的 border 等于弧半径）。注入之后不能直接用 border：
        /// border 是九宫格的切线位置，比图里画出来的弧大一圈——<c>panel_surface</c> border 16、弧半径约 14，
        /// <c>button_normal</c> border 10、弧约 9（2026-09-14 审核 F-14 读图集像素）；按 border 画，45° 方向错开约 0.8 单位。
        /// 图集 sprite 的 <c>pixelsPerUnit</c> 与画布 <c>referencePixelsPerUnit</c> 同为 100，像素数就是画布单位数。
        /// </summary>
        internal static int GetSkinCornerRadius(int radius, BossRushUISkinPart part)
        {
            BossRushUISkinPart resolved = ResolvePart(radius, part);
            Sprite injected = BossRushUISkin.GetInjected(resolved);
            if (injected != null && injected.border.x > 0.5f)
            {
                int arc = resolved == BossRushUISkinPart.Button || resolved == BossRushUISkinPart.ScrollHandle
                    ? InjectedButtonArcRadius
                    : InjectedPanelArcRadius;
                return Mathf.Clamp(Mathf.Min(Mathf.RoundToInt(injected.border.x), arc), 1, 32);
            }

            return Mathf.Clamp(radius, 1, 32);
        }

        /// <summary>图集面板 / 卡片图里画出来的弧半径（像素），比 border 16 小一圈。重打图集时按像素复核。</summary>
        private const int InjectedPanelArcRadius = 14;
        /// <summary>图集按钮 / 滑块图里画出来的弧半径（像素），比 border 10 小一圈。</summary>
        private const int InjectedButtonArcRadius = 9;

        /// <summary>
        /// 二次 ease-out：<c>1-(1-t)²</c>。**元素飞进屏幕时几乎总是对的**——它模拟物体自然停稳的方式：
        /// 起手最快、越接近终点越慢。退场不要用它（没人在看元素离开，线性更省事也更快）。
        ///
        /// 与 SmoothStep（两头都收）的分工：原地长出来的用 SmoothStep，真的在位移的用 EaseOut。
        /// 全 Mod 的缓动只有这两条，**不引入 DOTween / PrimeTween**：Mod 每多一个依赖就多一个分发面，
        /// 而这两个函数各一行。
        /// </summary>
        internal static float EaseOut(float t)
        {
            t = Mathf.Clamp01(t);
            float inv = 1f - t;
            return 1f - inv * inv;
        }

        /// <summary>SmoothStep。原地淡入 / 淡出用它，两头都收，不显得砸下来。</summary>
        internal static float SmoothStep(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        /// <summary>亮底判定阈值（WCAG 相对亮度）。余量说明见 GetButtonTextColor。</summary>
        internal const float LightBackgroundLuminance = 0.30f;

        /// <summary>
        /// WCAG 相对亮度。`Color.linear` 与项目色彩空间无关，恒做 gamma→linear 换算。
        /// </summary>
        internal static float RelativeLuminance(Color color)
        {
            Color linear = color.linear;
            return linear.r * 0.2126f + linear.g * 0.7152f + linear.b * 0.0722f;
        }

        /// <summary>
        /// 亮底按钮用深字，避免青绿主按钮和纸面按钮的白字低对比。
        ///
        /// 阈值取 0.30 而不是贴着中灰：本 Mod 的 Warning(≈0.145)、Success(≈0.154)
        /// 两个常用底色挤在 0.15 附近，用中灰阈值时任何一次配色微调
        /// 都会把标签静默从白翻黑，而且没有任何守卫会拦。0.30 距下方的 Warning / Success
        /// 有 51.6% / 48.6% 余量、距上方最近的 Accent(≈0.378) 有 25.8%，两边都不在刀刃上。
        /// 中间带一律回落白字——深色 UI 的默认。余量由 UILayoutReadabilityGuard 断言。
        /// </summary>
        internal static Color GetButtonTextColor(Color background)
        {
            if (BossRushInkTheme.IsDangerFill(background)) return BossRushUIColors.DangerText;   // 危险按钮：浅纸红字
            return RelativeLuminance(background) > LightBackgroundLuminance
                ? BossRushUIColors.TextPrimary
                : BossRushUIColors.TextOnAccent;
        }

        /// <summary>悬停向白提亮的比例。</summary>
        private const float HoverLift = 0.22f;
        /// <summary>纸面按钮本来就亮，提得多一点才看得出悬停。</summary>
        private const float PaperHoverLift = 0.65f;
        /// <summary>白字底提亮会让标签跌破 4.5:1 时，悬停改为压暗的比例。要浅于按下的 0.20，三态梯度才分得开。</summary>
        private const float HoverDarken = 0.10f;

        /// <summary>
        /// 白字标签（TextPrimary 宣纸色，相对亮度 ≈0.821）在 4.5:1 下允许的底色相对亮度上限：(0.821+0.05)/4.5−0.05 ≈ 0.1436，取 0.143。
        /// </summary>
        internal const float WhiteLabelMaxLuminance = 0.143f;

        /// <summary>
        /// 由底色派生按钮三态。ColorTint 与 Graphic.color 相乘，所以调用方必须把
        /// Graphic 置白、由 ColorBlock 承担绝对色——**不要**用大于 1 的中性乘色做悬停：
        /// CanvasRenderer 的 tint 存的是 32 位色，超过 1 会被夹回白色，悬停等于没做。
        ///
        /// 【白字底的悬停改压暗（2026-09-14 审核附带项）】Success(0.154)、Warning(0.145) 向白提 0.22 会冲到 0.26 / 0.25，
        /// 白字标签只剩 3.4:1——鼠标一移上去就不合格；按上限封顶的话只能提到 0.162，悬停几乎看不出来。
        /// 这种底色改成浅压暗 <see cref="HoverDarken"/>：主流 UI 库（Bootstrap 一类）实心彩色按钮的悬停本来就是压暗，
        /// 按下压得更深（0.20），三态梯度仍在。暗底（Danger、Surface 一类）提亮不越线，照旧向白提亮。
        /// 只在建按钮时调，不是每帧路径。
        /// </summary>
        internal static Color GetHoverColor(Color background)
        {
            Color hover = Color.Lerp(background, Color.white, RelativeLuminance(background) > LightBackgroundLuminance ? PaperHoverLift : HoverLift);
            if (RelativeLuminance(background) <= WhiteLabelMaxLuminance
                && RelativeLuminance(hover) > WhiteLabelMaxLuminance)
            {
                hover = Color.Lerp(background, Color.black, HoverDarken);
            }
            hover.a = background.a;
            return hover;
        }

        /// <summary>按下色：压暗，与悬停一起构成可分辨的三态梯度。</summary>
        internal static Color GetPressedColor(Color background)
        {
            Color pressed = Color.Lerp(background, Color.black, 0.20f);
            pressed.a = background.a;
            return pressed;
        }

        /// <summary>禁用色：往中性灰收并降透明度，和"可点但未悬停"明确区分。</summary>
        internal static Color GetDisabledColor(Color background)
        {
            // 深底往深里收、纸底往浅里收；彩色填充褪成灰褐且不透明，上面的浅字才读得出。
            bool fill = !BossRushHudColors.IsDark(background) && RelativeLuminance(background) <= WhiteLabelMaxLuminance;
            Color muted = fill ? new Color(0.46f, 0.40f, 0.35f) : BossRushHudColors.IsDark(background) ? BossRushHudColors.Disabled : BossRushUIColors.Disabled;
            Color disabled = Color.Lerp(background, muted, 0.55f);
            disabled.a = background.a * (fill ? 1f : 0.85f);
            return disabled;
        }

        /// <summary>
        /// 官方 HUD 此刻是否让位。逐条照抄官方 `HUDManager.ShouldDisplay` 的五条条件：
        /// 任何官方 View 打开（背包、地图等）、对话界面、捏脸界面、拍照模式，以及存活的隐藏令牌。
        ///
        /// 自绘常驻 HUD 必须跟它一起让位：官方 View 与对话画在 sortingOrder 100 的画布上
        /// （`LevelManager/GameplayUICanvas`、`DialogueInteractiveCanvas`，UnityPy 读游戏资源确认），
        /// 本库的 HUD 层是 <see cref="BossRushUILayers.HudOverlay"/>（1200），不跟随就会浮在背包与地图**上面**。
        ///
        /// 【隐藏令牌为什么也要读（2026-09-14 审核 F-20）】官方游戏机 `GamingConsole` 打开时注册令牌、官方 HUD 淡出，
        /// 本 Mod 的常驻 HUD 不跟就留在屏幕上。令牌表是私有静态 List，FieldInfo 取一次缓存。
        /// 每帧调用：四次静态读取 + 一次引用读取与一次遍历（通常 0–1 个元素），无分配。
        /// </summary>
        internal static bool IsOfficialHudHidden()
        {
            try
            {
                return global::Duckov.UI.View.ActiveView != null || global::Dialogues.DialogueUI.Active
                    || global::CustomFaceUI.ActiveView != null || global::CameraMode.Active
                    || AnyOfficialHideToken();
            }
            catch (System.Exception)
            {
                return false;
            }
        }

        private static System.Reflection.FieldInfo hideTokensField;
        private static bool hideTokensResolved;

        /// <summary>官方 `HUDManager.hideTokens` 里有没有未销毁的令牌，口径同 ShouldDisplay 的 `Any(e => e != null)`。</summary>
        private static bool AnyOfficialHideToken()
        {
            if (!hideTokensResolved)
            {
                hideTokensResolved = true;
                hideTokensField = typeof(global::HUDManager).GetField("hideTokens",
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            }
            List<Object> tokens = hideTokensField != null ? hideTokensField.GetValue(null) as List<Object> : null;
            if (tokens == null)
            {
                return false;
            }
            for (int i = 0; i < tokens.Count; i++)
            {
                if (tokens[i] != null)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// 官方暂停菜单是否开着（`GameManager.Paused` = pauseMenu.Shown；`TimeScaleManager` 同时把 timeScale 压到 0）。
        /// 暂停菜单不是 View，官方 HUD 不因它隐藏，但它的画布 sortingOrder 是 10000，整个盖在 HUD 上面。
        /// 每帧调用：一次静态读取，无分配。
        /// </summary>
        internal static bool IsGamePaused()
        {
            try { return global::GameManager.Paused; }
            catch (System.Exception) { return false; }
        }

        /// <summary>右上角常驻卡片（CampaignHud / SkyIslandHud）顶边距屏幕顶边的最小值，本库画布单位。</summary>
        internal const float TopRightHudTopMin = 110f;
        /// <summary>卡片与官方右上角提示栈之间留的间隙，本库画布单位。</summary>
        internal const float TopRightHudGap = 12f;

        private static global::IndicatorHUD officialIndicator;
        private static float nextIndicatorSearch;
        private static readonly Vector3[] indicatorCorners = new Vector3[4];

        /// <summary>
        /// 右上角常驻卡片的顶边（距屏幕顶边，<paramref name="canvas"/> 的画布单位）：
        /// 不低于 <see cref="TopRightHudTopMin"/>，并排在官方「操作说明」提示栈的**实际**下沿之下。
        ///
        /// 官方提示栈是 `LevelManager/HUDCanvas/SimpleIndicators`（组件 IndicatorHUD，UnityPy 读 resources.assets 确认）：
        /// 钉在右上角 (-25,-100)（2560×1440 参考）并随 ContentSizeFitter 向下长。默认只显示一行「操作说明」开关，
        /// 玩家按键展开后是 11 行按键提示，一路长到屏幕中部——写死的 y 必然被它盖住。
        /// 总览画布下 `GetWorldCorners` 就是屏幕像素，除以本画布的缩放系数即得本库单位。
        /// 调用方自己节流（0.25 秒一次足够）；实例丢了每 2 秒重找一次，找到之后每次只做判空。
        /// 找不到官方提示栈（例如某张图没有官方 HUD）时退回最小值，不影响卡片显示。
        /// </summary>
        internal static float GetTopRightHudTop(Canvas canvas)
        {
            float top = TopRightHudTopMin;
            if (canvas == null) return top;
            try
            {
                if (officialIndicator == null)
                {
                    if (Time.unscaledTime < nextIndicatorSearch) return top;
                    nextIndicatorSearch = Time.unscaledTime + 2f;
                    officialIndicator = UnityEngine.Object.FindObjectOfType<global::IndicatorHUD>();
                    if (officialIndicator == null) return top;
                }
                if (!officialIndicator.isActiveAndEnabled) return top;
                RectTransform rect = officialIndicator.transform as RectTransform;
                if (rect == null) return top;
                rect.GetWorldCorners(indicatorCorners);
                float bottom = Mathf.Min(indicatorCorners[0].y, indicatorCorners[3].y);
                float scale = canvas.scaleFactor > 0f ? canvas.scaleFactor : 1f;
                return Mathf.Max(top, (Screen.height - bottom) / scale + TopRightHudGap);
            }
            catch (System.Exception)
            {
                officialIndicator = null;
                return top;
            }
        }

        /// <summary>
        /// 低频构建时测量多行文本。由容器提供宽度、让高度容纳正文，避免把长说明缩成小字。
        /// 调用方必须把返回高度计入卡片/滚动内容；不得给固定 HUD 使用 Overflow。
        /// </summary>
        internal static float MeasureTextHeight(TMPro.TextMeshProUGUI text, float width, float minimum)
        {
            text.enableAutoSizing = false;
            text.enableWordWrapping = true;
            text.overflowMode = TMPro.TextOverflowModes.Overflow;
            text.margin = Vector4.zero;
            float height = Mathf.Max(minimum, Mathf.Ceil(text.GetPreferredValues(
                text.text, Mathf.Max(1f, width), float.PositiveInfinity).y) + 4f);
            text.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            text.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            return height;
        }

        /// <summary>
        /// 给已有纵向列表补齐空白区滚轮命中、可拖动滚动条和一致的滚动手感。
        /// 内容须在右侧预留 20px；官方 ScrollRect 已有滑块时直接沿用。
        /// </summary>
        internal static void ConfigureScrollRect(ScrollRect scroll)
        {
            if (scroll == null || scroll.viewport == null) return;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 32f;
            Image hitArea = scroll.viewport.GetComponent<Image>();
            if (hitArea == null)
            {
                hitArea = scroll.viewport.gameObject.AddComponent<Image>();
                hitArea.color = Color.clear;
            }
            hitArea.raycastTarget = true;
            if (scroll.verticalScrollbar != null) return;

            GameObject track = ZombieModeUIHelper.CreateRect(
                "Scrollbar", scroll.viewport, new Vector2(1f, 0f), new Vector2(1f, 1f),
                new Vector2(-8f, 0f), new Vector2(12f, -8f), new Vector2(0.5f, 0.5f));
            Image trackImage = track.AddComponent<Image>();
            // 轨道用淡金 Divider：Surface 与水墨面板同色，只看得见滑块、看不出能滚多远（2026-11-25 复核）
            trackImage.color = BossRushUIColors.Divider;
            // 轨道与滑块都用 scroll_handle（24×24 / border 8）：8+8 放不进 12px 宽，Unity 按比例把左右 border
            // 压成 6+6、中心区 0，两端的弧正好拼成胶囊——滚动条该有的形状。旧写法走按钮图（32×32 / border 10），
            // 同样压成 6+6，但按钮图的弧只占 border 的一部分，画出来是两个方角夹一段直边，不像一条轨。
            ApplyPanelSkin(trackImage, 4, BossRushUISkinPart.ScrollHandle);
            GameObject handle = ZombieModeUIHelper.CreateRect(
                "Handle", track.transform, Vector2.zero, Vector2.one,
                Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
            Image handleImage = handle.AddComponent<Image>();
            handleImage.color = BossRushUIColors.TextSecondary;
            ApplyPanelSkin(handleImage, 4, BossRushUISkinPart.ScrollHandle);
            Scrollbar scrollbar = track.AddComponent<Scrollbar>();
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scrollbar.handleRect = handle.GetComponent<RectTransform>();
            scrollbar.targetGraphic = handleImage;
            scroll.verticalScrollbar = scrollbar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        }

        /// <summary>
        /// 创建一个带 Canvas + Scaler + Raycaster 的 UI 根。此前这三件套在
        /// 20 处各写各的，其中 9 处手写 Scaler 参数、1 处忘了配（高分屏直接缩成一小块）。
        /// </summary>
        internal static Canvas CreateCanvasRoot(string name, int sortingOrder, bool interactive)
        {
            GameObject root = new GameObject(name);
            Canvas canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;

            CanvasScaler scaler = root.AddComponent<CanvasScaler>();
            BossRushUIKit.ConfigureCanvasScaler(scaler);

            GraphicRaycaster raycaster = root.AddComponent<GraphicRaycaster>();
            // HUD 类界面必须让点击穿透过去，否则会挡住游戏内的交互。
            raycaster.enabled = interactive;
            return canvas;
        }

        /// <summary>
        /// 全屏遮罩。统一使用 Backdrop token，替换掉散落各处的 (0,0,0,0.7)。
        /// </summary>
        internal static Image CreateBackdrop(Transform parent)
        {
            GameObject obj = new GameObject("Backdrop");
            obj.transform.SetParent(parent, false);
            Image image = obj.AddComponent<Image>();
            image.color = BossRushUIColors.Backdrop;
            RectTransform rect = obj.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            BossRushUIKit.StyleBackdrop(image);   // 暗角 + 0.15 秒淡入（审美审查 UD-04 / UD-10）
            return image;
        }

        /// <summary>
        /// 圆角卡片。左侧 accent 竖条是本 Mod 已有的视觉语言（奖励卡、服务按钮、
        /// 模态标题都在用），这里收成一份。
        ///
        /// 卡片走 Card 档并描边（AGENTS §4.14）：旧写法两参 Auto，radius 10 落进按钮档、也没有边，
        /// 深色卡底对面板底只有 1.0x:1，征程板、展柜、Mode H 押品、遗种巢、随机事件的卡片都靠文字撑轮廓（审核 F-15）。
        /// </summary>
        internal static GameObject CreateCard(
            string name,
            Transform parent,
            Vector2 position,
            Vector2 size,
            Color surfaceColor,
            Color accentColor,
            bool showAccentRail = true)
        {
            GameObject card = ZombieModeUIHelper.CreateRect(name, parent, new Vector2(0.5f, 0.5f), size);
            RectTransform cardRect = card.GetComponent<RectTransform>();
            cardRect.anchoredPosition = position;

            Image background = card.AddComponent<Image>();
            background.color = surfaceColor;
            ApplyPanelSkin(background, 10, BossRushUISkinPart.Card);
            ApplyPanelStroke(background, 10, BossRushUISkinPart.Card, BossRushHudColors.StrokeOn(surfaceColor));

            if (showAccentRail)
            {
                GameObject rail = ZombieModeUIHelper.CreateRect(
                    name + "_Accent",
                    card.transform,
                    new Vector2(0f, 0f),
                    new Vector2(0f, 1f),
                    new Vector2(BossRushInkTheme.Active ? 8f : 3f, 0f),   // 水墨主题：让开卡片的墨笔边
                    new Vector2(BossRushInkTheme.Active ? 3f : 4f, BossRushInkTheme.Active ? -20f : -12f),
                    new Vector2(0f, 0.5f));
                Image railImage = rail.AddComponent<Image>();
                railImage.color = accentColor;
                ApplyPanelSkin(railImage, 2, BossRushUISkinPart.Hairline);
                if (BossRushInkTheme.Active)
                {
                    RectTransform railRect = rail.GetComponent<RectTransform>();
                    railRect.anchoredPosition = new Vector2(9f, 0f);
                    railRect.sizeDelta = new Vector2(5f, -20f);
                    railImage.sprite = BossRushInkSkin.GetVerticalBrushSprite();
                    railImage.type = Image.Type.Sliced;
                    railImage.pixelsPerUnitMultiplier = 2f;
                }
                railImage.raycastTarget = false;
            }

            return card;
        }

        /// <summary>
        /// 面板打开时的淡入+微放大。
        ///
        /// 不用官方 Duckov.UI.Animations.ScaleFade：它的 duration/scale 全是私有
        /// [SerializeField]，运行时 AddComponent 得到的 HiddenScale 恰好等于正常
        /// 缩放（uniformScale 与 scale 都是 0），动画不可见，而且它要靠 FadeElement
        /// 的 Show/Hide 驱动。与其反射改私有字段，不如用一个自包含组件。
        /// </summary>
        internal static void PlayOpenAnimation(GameObject panel)
        {
            if (panel == null)
            {
                return;
            }

            BossRushUIOpenAnimation animation = panel.GetComponent<BossRushUIOpenAnimation>();
            if (animation == null)
            {
                animation = panel.AddComponent<BossRushUIOpenAnimation>();
            }
            animation.Restart();
        }
    }
}
