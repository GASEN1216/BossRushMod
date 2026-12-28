// ============================================================================
// BestiaryMapPins.cs - 百兽志的地图图钉小工具（计划 6.12，P2 包；巢穴、稀有、精英、Boss 遭遇、事件都调它）
// ============================================================================
// 原则（owner 11-30）：这一趟在场就标，刷出来（或开图）那一刻就有，不用玩家先走到跟前；不在的这一趟不标。
// 做法：官方 SimplePointOfInterest（契约 §7.1）。官方地图每帧读图钉对象的位置，这里把图钉根放在场景里、
//   每帧把跟人的图钉挪到目标身上（同时最多十来个，不挂在怪的层级下：官方 0.5 秒后销毁尸体，挂着就会跟着一起没）。
// 文字只写名字（家族名或 Boss 名的本地化键，中英双语已注入）；头目朱砂、稀有鎏金、其余暖灰，淡色的是发现过的巢穴位置。
// 文字与颜色会被官方地图缓存：换样式、换语言时调原生 Setup 重新登记（每秒比一次当前语言，变了就全部重登）。
// 摘：目标倒下（每帧看 Health）、被收回（调用方 RemoveOn）、离开出击与切图（BestiaryRaid.Dispose → Dispose）。
//   只清自己建的图钉，不动官方其它标记。拟态与小动物不挂图钉（调用方不调）。
// ============================================================================

using System;
using System.Collections.Generic;
using Duckov.MiniMaps;
using Duckov.Scenes;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRush
{
    internal sealed class BestiaryMapPins : IDisposable
    {
        private static readonly Color WarmGray = new Color(0.66f, 0.61f, 0.54f, 1f);
        private static readonly Color FadedGray = new Color(0.66f, 0.61f, 0.54f, 0.42f);
        /// <summary>岚潮占住的地方：压暗的灰青，和暖灰的兽窝一眼分开。</summary>
        private static readonly Color StormSlate = new Color(0.36f, 0.58f, 0.60f, 1f);

        private sealed class Pin
        {
            internal int Id;
            internal Transform Target;
            internal Health Health;
            internal GameObject Root;
            internal SimplePointOfInterest Poi;
            internal string LabelKey;
            internal string SceneId;
            internal BestiaryPinStyle Style;
            /// <summary>跟人的图钉（目标被销毁后 Target 与 Health 都成了 Unity 的空，不能拿它们判是不是固定图钉）。</summary>
            internal bool Follows;
#if BOSSRUSH_DEV
            internal int Published;
#endif
        }

        private readonly List<Pin> pins = new List<Pin>();
        private int nextId = 1;
        private bool chinese;
        private bool disposed;

        internal int Count { get { return pins.Count; } }

        internal BestiaryMapPins()
        {
            chinese = L10n.IsChinese;
        }

        internal static Color ColorOf(BestiaryPinStyle style)
        {
            switch (style)
            {
                case BestiaryPinStyle.Head: return BossRushInkColors.Cinnabar;
                case BestiaryPinStyle.Rare: return BossRushInkColors.Gold;
                case BestiaryPinStyle.Faded: return FadedGray;
                case BestiaryPinStyle.Storm: return StormSlate;
                default: return WarmGray;
            }
        }

        /// <summary>挂在角色身上、跟着走的图钉；角色倒下即摘。scene 是角色所在子场景的 buildIndex（-1 为主场景）。返回图钉编号，失败为 0。</summary>
        internal int PinOn(CharacterMainControl character, int scene, string labelKey, BestiaryPinStyle style)
        {
            if (disposed || character == null || string.IsNullOrEmpty(labelKey)) return 0;
            for (int i = 0; i < pins.Count; i++)
                if (pins[i].Target == character.transform) return pins[i].Id;
            return Create(character.transform, character.Health, character.transform.position, SceneIdOf(scene), labelKey, style);
        }

        /// <summary>钉在固定位置的图钉（巢穴）。</summary>
        internal int PinAt(Vector3 position, int scene, string labelKey, BestiaryPinStyle style)
        {
            if (disposed || string.IsNullOrEmpty(labelKey)) return 0;
            return Create(null, null, position, SceneIdOf(scene), labelKey, style);
        }

        /// <summary>换样式（巢穴主倒下后巢穴图钉转淡色这类）：重新 Setup，官方地图才会刷新颜色。</summary>
        internal void MoveEye(int id, Vector3 position)
        {
            Pin pin = Find(id);
            if (pin != null && pin.Root != null && pin.Target == null)
                pin.Root.transform.position = position;
        }

        internal void Restyle(int id, BestiaryPinStyle style)
        {
            Pin pin = Find(id);
            if (pin == null || pin.Style == style) return;
            BestiaryPinStyle previous = pin.Style;
            pin.Style = style;
            if (!Apply(pin)) pin.Style = previous;
        }

        internal void Remove(int id)
        {
            for (int i = pins.Count - 1; i >= 0; i--)
                if (pins[i].Id == id) { Destroy(pins[i]); pins.RemoveAt(i); return; }
        }

        /// <summary>收回、换身之类的：摘掉挂在这个角色身上的图钉。</summary>
        internal void RemoveOn(CharacterMainControl character)
        {
            if (character == null) return;
            Transform t = character.transform;
            for (int i = pins.Count - 1; i >= 0; i--)
                if (pins[i].Target == t) { Destroy(pins[i]); pins.RemoveAt(i); }
        }

        internal bool Has(int id)
        {
            Pin pin = Find(id);
            return pin != null && pin.Root != null;
        }

        /// <summary>借用官方地图窗口时，只放行本次出击仍在管理的图钉。</summary>
        internal bool OwnsPoint(MonoBehaviour point)
        {
            if (disposed || !point) return false;
            for (int i = 0; i < pins.Count; i++)
                if (pins[i].Poi == point) return true;
            return false;
        }

        /// <summary>挂在这个角色身上的图钉编号（没有为 0；只读，不会新建）。</summary>
        internal int IdOn(CharacterMainControl character)
        {
            if (character == null) return 0;
            for (int i = 0; i < pins.Count; i++) if (pins[i].Target == character.transform) return pins[i].Id;
            return 0;
        }

        internal bool HasOn(CharacterMainControl character)
        {
            if (character == null) return false;
            for (int i = 0; i < pins.Count; i++) if (pins[i].Target == character.transform) return true;
            return false;
        }

        /// <summary>图钉此刻的位置（全自动验收读回：跟着走、倒下就摘）。</summary>
        internal bool TryPosition(int id, out Vector3 position)
        {
            Pin pin = Find(id);
            position = pin != null && pin.Root != null ? pin.Root.transform.position : Vector3.zero;
            return pin != null && pin.Root != null;
        }

#if BOSSRUSH_DEV
        /// <summary>读取这一枚遭遇标记在官方对应地图层的登记，核对是固定图钉还是跟随指定角色。</summary>
        internal bool DevReadEncounterPin(int id, int scene, Transform target, out Vector3 position)
        {
            position = Vector3.zero;
            Pin pin = Find(id);
            if (pin == null || pin.Poi == null || pin.Style != BestiaryPinStyle.Head || pin.Follows != (target != null)
                || !ReferenceEquals(pin.Target, target) || !PointsOfInterests.Points.Contains(pin.Poi)) return false;
            int index = pin.Poi.OverrideScene;
            if (index < 0) index = pin.Poi.gameObject.scene.buildIndex;
            if (index != scene) return false;
            position = pin.Poi.transform.position;
            return true;
        }

        /// <summary>按官方地图的场景规则读取已登记的真实图钉。</summary>
        internal bool DevReadPublishedPin(int id, out Vector3 position, out string label, out int revision)
        {
            position = Vector3.zero;
            label = null;
            revision = 0;
            Pin pin = Find(id);
            Scene? scene = MultiSceneCore.ActiveSubScene;
            if (pin == null || pin.Poi == null || !PointsOfInterests.Points.Contains(pin.Poi) || !scene.HasValue) return false;
            int index = pin.Poi.OverrideScene;
            if (index < 0) index = pin.Poi.gameObject.scene.buildIndex;
            if (index != scene.Value.buildIndex) return false;
            position = pin.Poi.transform.position;
            label = pin.Poi.DisplayName;
            revision = pin.Published;
            return true;
        }
#endif

        /// <summary>每帧：跟人的图钉挪到目标身上；目标没了或倒下就摘（赶在官方 0.5 秒销毁尸体之前）。</summary>
        internal void Frame()
        {
            for (int i = pins.Count - 1; i >= 0; i--)
            {
                Pin pin = pins[i];
                if (pin.Root == null) { pins.RemoveAt(i); continue; }
                if (!pin.Follows) continue;
                if (pin.Target == null || pin.Health == null || pin.Health.IsDead)
                {
                    Destroy(pin);
                    pins.RemoveAt(i);
                    continue;
                }
                pin.Root.transform.position = pin.Target.position;
            }
        }

        /// <summary>每秒：语言变了就全部重新 Setup（官方地图缓存了文字）。</summary>
        internal void Tick()
        {
            bool now = L10n.IsChinese;
            if (now == chinese) return;
            bool applied = true;
            for (int i = 0; i < pins.Count; i++) applied &= Apply(pins[i]);
            if (applied) chinese = now;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            for (int i = 0; i < pins.Count; i++) Destroy(pins[i]);
            pins.Clear();
        }

        private int Create(Transform target, Health health, Vector3 position, string sceneId, string labelKey, BestiaryPinStyle style)
        {
            GameObject root = null;
            try
            {
                root = new GameObject("BossRush_BestiaryPin");
                // 官方地图也把 POI 放在主场景；目标图层由 SimplePointOfInterest 的 sceneID 决定。
                Scene? main = MultiSceneCore.MainScene;
                if (!main.HasValue && LevelManager.Instance != null) main = LevelManager.Instance.gameObject.scene;
                if (main.HasValue && main.Value.IsValid() && main.Value.isLoaded && root.scene != main.Value)
                    SceneManager.MoveGameObjectToScene(root, main.Value);
                root.transform.position = position;
                var pin = new Pin
                {
                    Id = nextId++,
                    Target = target,
                    Health = health,
                    Root = root,
                    Poi = root.AddComponent<SimplePointOfInterest>(),
                    LabelKey = labelKey,
                    SceneId = sceneId,
                    Style = style,
                    Follows = target != null,
                };
                // Setup 会同步通知已打开的地图，回调查询归属时必须已经能找到这枚图钉。
                pins.Add(pin);
                if (!Apply(pin))
                {
                    pins.Remove(pin);
                    UnityEngine.Object.Destroy(root);
                    return 0;
                }
                return pin.Id;
            }
            catch (Exception e)
            {
                if (root != null) UnityEngine.Object.Destroy(root);
                ModBehaviour.DevLog(BestiaryData.LogPrefix + "[WARNING] 地图图钉创建失败: " + e.Message);
                return 0;
            }
        }

        private static bool Apply(Pin pin)
        {
            try
            {
                SimplePointOfInterest poi = pin.Poi;
                if (poi == null) return false;
                Color color = ColorOf(pin.Style);
                poi.Color = color;
                poi.ShadowColor = color;
                poi.ScaleFactor = pin.Style == BestiaryPinStyle.Head ? 1.25f : pin.Style == BestiaryPinStyle.Faded ? 0.85f : 1f;
                poi.IsArea = false;
                poi.HideIcon = false;
                poi.Setup(BossMapBeaconFx.GetIcon(), pin.LabelKey, false, pin.SceneId);
#if BOSSRUSH_DEV
                pin.Published++;
#endif
                return true;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(BestiaryData.LogPrefix + "[WARNING] 地图图钉登记失败: " + e.Message);
                return false;
            }
        }

        private static void Destroy(Pin pin)
        {
            if (pin.Root != null) UnityEngine.Object.Destroy(pin.Root);
            pin.Root = null;
            pin.Poi = null;
        }

        private Pin Find(int id)
        {
            for (int i = 0; i < pins.Count; i++) if (pins[i].Id == id) return pins[i];
            return null;
        }

        /// <summary>子场景 buildIndex 换成官方场景 ID（MapPointSceneResolver 的第一条规则）；主场景（-1）或查不到时按当前激活场景解析。</summary>
        private static string SceneIdOf(int scene)
        {
            if (scene >= 0)
            {
                try
                {
                    string id = SceneInfoCollection.GetSceneID(scene);
                    if (!string.IsNullOrEmpty(id)) return id;
                }
                catch (Exception) { }
            }
            return MapPointSceneResolver.Resolve();
        }
    }
}
