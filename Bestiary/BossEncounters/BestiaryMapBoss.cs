// ============================================================================
// BestiaryMapBoss.cs - 地图版 Boss 的身份：生成请求、标记、登记与图钉（计划 6.11「放进地图」）
// ============================================================================
// 三只进地图的 Boss（龙裔遗族、焚天龙皇、幽灵女巫）仍由各自的生成方法造（同一套外形、技能与死亡处理），
//   地图遭遇（BestiaryBossEncounters）调宿主生成入口之前 Offer 一份「这一只是地图版」的请求，生成方法开头同步 Take：
//   拿到请求的那一次：  归属绑到目标子场景（不按活动场景判过期，子场景卸载时角色一起销毁），
//                      生成后 Adopt：打标记（BestiaryMapBossMark）、进百兽志的同时在场清点、按岚潮加强、官方尸体箱照开；
//                      竞技场的掉落登记、波次身份与专属 BGM 都不走（掉落改由死亡前缀的统一结算 BestiaryMapBossLoot 管）。
//   没拿到请求（竞技场、各模式、随机事件、征程）：一切照旧，没有标记，不加强、不进统一结算。
// 请求只在 Offer 的同一帧有效（生成方法在第一个 await 之前就 Take 掉），过帧作废，不会被别处的生成拿走。
// 地图版龙皇「孩儿护我」召唤的龙裔：生成方法以 isChildProtectionSummon 来 Take，场上有活着的地图版龙皇时拿到一份子代请求：
//   只打标记（Child），死亡时剥掉身上的龙头 / 龙甲 / 龙息、不另给专属物和岚晶（不能成为绕过每日上限的第二个来路）。
// 状态：标记挂在角色自己身上，随角色销毁；静态登记表只放活着的标记，每秒清掉已销毁的，BestiaryRuntimeModule.OnDestroy 清空。
// ============================================================================

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRush
{
    /// <summary>挂在地图版 Boss 身上的标记：稳定 id、加强与结算的读数（F3 读回）。</summary>
    internal sealed class BestiaryMapBossMark : MonoBehaviour
    {
        internal string BossId;
        /// <summary>地图版龙皇召唤的龙裔：只剥专属装备，不结算。</summary>
        internal bool Child;
        internal CharacterMainControl Character;
        /// <summary>岚潮加强写成并读回一致。</summary>
        internal bool Buffed;
        internal float LifeBefore, LifeTarget, LifeAfter;
        /// <summary>技能伤害按 ×2 套保险（登记进 StormSurgeMapBuff）。</summary>
        internal bool SkillArmed;
        internal bool Settled;
        internal MapBossLootOutcome Outcome;
        internal int ExclusiveTypeId, Crystals, Stripped;
        internal bool Delivered;
    }

    /// <summary>一次地图版生成的请求（地图遭遇 Offer，生成方法 Take）。</summary>
    internal sealed class BestiaryMapBossSpawn
    {
        internal readonly string BossId;
        internal readonly bool Child;
        internal readonly Scene Scene;
        private readonly Scene levelScene;
        private readonly LevelManager levelOwner;
        private readonly Func<bool> live;

        private static BestiaryMapBossSpawn offered;
        private static int offeredFrame = -1;

        internal BestiaryMapBossSpawn(string bossId, Scene scene, Scene levelScene, LevelManager levelOwner, Func<bool> live)
        {
            BossId = bossId;
            Scene = scene;
            this.levelScene = levelScene;
            this.levelOwner = levelOwner;
            this.live = live;
        }

        private BestiaryMapBossSpawn(string bossId)
        {
            BossId = bossId;
            Child = true;
        }

        internal static void Offer(BestiaryMapBossSpawn request)
        {
            offered = request;
            offeredFrame = Time.frameCount;
        }

        internal static void Withdraw()
        {
            offered = null;
            offeredFrame = -1;
        }

        /// <summary>
        /// 生成方法开头同步调（第一个 await 之前）：这一次是不是地图版。child 为「孩儿护我」召唤：场上有活着的地图版龙皇时给一份子代请求。
        /// </summary>
        internal static BestiaryMapBossSpawn Take(string bossId, bool child = false)
        {
            if (child)
                return string.Equals(bossId, MapBossIds.DragonDescendant, StringComparison.Ordinal)
                    && BestiaryMapBoss.AnyLive(MapBossIds.DragonKing) ? new BestiaryMapBossSpawn(bossId) : null;
            BestiaryMapBossSpawn request = offered;
            if (request == null || offeredFrame != Time.frameCount
                || !string.Equals(request.BossId, bossId, StringComparison.Ordinal)) return null;
            Withdraw();
            return request;
        }

        /// <summary>地图版这一只还该不该继续造：遭遇的代际令牌仍有效、关卡 owner 没换、目标子场景仍在（不看活动场景）。</summary>
        internal bool IsCurrent()
        {
            if (Child) return true;
            return BestiaryRuntimeModule.Current != null && (live == null || live())
                && EclipseBloomEncounterPlacement.IsCurrent(Scene, levelScene, levelOwner);
        }

        /// <summary>生成方法的过期判据：地图版换成 IsCurrent（+ 调用方自己的检查），其余照原判据。</summary>
        internal static Func<bool> CurrentCheck(BestiaryMapBossSpawn request, Func<bool> original, Func<bool> isActiveCheck)
        {
            if (request == null || request.Child) return original;
            return () => request.IsCurrent() && (isActiveCheck == null || isActiveCheck());
        }

        /// <summary>官方 CreateCharacterAsync 的 relatedScene：地图版用目标子场景，其余照原值（活动场景）。</summary>
        internal static int RelatedScene(BestiaryMapBossSpawn request, int original)
        {
            return request == null || request.Child ? original : request.Scene.buildIndex;
        }

        /// <summary>生成方法在设好 Boss 属性之后调（代替全局 Boss 倍率）：绑子场景、打标记、进清点、按岚潮加强。</summary>
        internal void Adopt(CharacterMainControl character)
        {
            if (character == null) throw new InvalidOperationException("bestiary_map_boss_missing");
            if (!Child) EclipseBloomEncounterPlacement.BindToScene(character.gameObject, Scene);
            BestiaryMapBoss.Adopt(character, BossId, Child, !Child);
        }
    }

    /// <summary>地图版 Boss 的登记表与读写口。</summary>
    internal static class BestiaryMapBoss
    {
        private static readonly List<BestiaryMapBossMark> live = new List<BestiaryMapBossMark>(4);

        /// <summary>有没有活着的地图版 Boss（死亡前缀与受伤前缀的 O(1) 早返）。</summary>
        internal static bool Any { get { return live.Count > 0; } }
        internal static int Count { get { return live.Count; } }

        /// <summary>
        /// 打标记、进百兽志同时在场清点（BestiaryRuntimeModule.RegisterMapBoss：只进清点、不抬上限），官方尸体箱照旧由 preset 决定，
        /// buff 为真时按岚潮加强（StormSurgeMapBuff 里再看「岚潮后、正常出击」）。同一只调两次只记一次。
        /// </summary>
        internal static BestiaryMapBossMark Adopt(CharacterMainControl character, string bossId, bool child, bool buff)
        {
            if (character == null || string.IsNullOrEmpty(bossId)) return null;
            BestiaryMapBossMark mark = character.GetComponent<BestiaryMapBossMark>();
            if (mark == null)
            {
                mark = character.gameObject.AddComponent<BestiaryMapBossMark>();
                live.Add(mark);
            }
            mark.BossId = bossId;
            mark.Child = child;
            mark.Character = character;
            BestiaryRuntimeModule.RegisterMapBoss(character);
            if (buff) StormSurgeMapBuff.TryBuffMapBoss(character, mark);
            if (buff) RaidTierEnemyScaling.OnMapBoss(character, bossId);
            return mark;
        }

        internal static BestiaryMapBossMark MarkOf(CharacterMainControl character)
        {
            return character != null && live.Count > 0 ? character.GetComponent<BestiaryMapBossMark>() : null;
        }

        internal static bool AnyLive(string bossId)
        {
            for (int i = 0; i < live.Count; i++)
            {
                BestiaryMapBossMark m = live[i];
                if (m == null || m.Child || m.Character == null || !string.Equals(m.BossId, bossId, StringComparison.Ordinal)) continue;
                Health h = m.Character.Health;
                if (h != null && !h.IsDead) return true;
            }
            return false;
        }

        /// <summary>每秒：清掉已销毁的标记。</summary>
        internal static void Tick()
        {
            for (int i = live.Count - 1; i >= 0; i--)
                if (live[i] == null || live[i].Character == null) live.RemoveAt(i);
        }

        internal static void ResetStaticCaches()
        {
            live.Clear();
            BestiaryMapBossSpawn.Withdraw();
            BossEncounterPins.ResetStaticCaches();
        }

#if BOSSRUSH_DEV
        internal static IList<BestiaryMapBossMark> DevLive { get { return live; } }
#endif
    }

    /// <summary>
    /// 地图遭遇的图钉（计划 6.12，P2 的 BestiaryMapPins 头目朱砂样式）：这一趟在家就从开图起钉在圈心，刷出来以后挪到 Boss 身上跟着走，
    /// 倒下由 BestiaryMapPins 自己摘。图钉归这一趟的 BestiaryRaid；出击状态没建立（不在正常出击里）时不钉。
    /// </summary>
    internal static class BossEncounterPins
    {
        private sealed class Entry
        {
            internal BestiaryMapPins Pins;
            internal int Id;
        }

        private static readonly Dictionary<string, Entry> entries = new Dictionary<string, Entry>(StringComparer.Ordinal);

        private static BestiaryMapPins Current()
        {
            BestiaryRuntimeModule module = BestiaryRuntimeModule.Current;
            BestiaryRaid raid = module != null ? module.Raid : null;
            return raid != null ? raid.Pins : null;
        }

        /// <summary>在家：钉在圈心（同一趟同一只只钉一次）。scene 是目标子场景。</summary>
        internal static bool Home(string bossId, string labelKey, Vector3 at, Scene scene)
        {
            BestiaryMapPins pins = Current();
            if (pins == null || string.IsNullOrEmpty(bossId)) return false;
            Entry e;
            if (entries.TryGetValue(bossId, out e) && e.Pins == pins && pins.Has(e.Id)) return true;
            int id = pins.PinAt(at, scene.IsValid() ? scene.buildIndex : -1, labelKey, BestiaryPinStyle.Head);
            if (id != 0) entries[bossId] = new Entry { Pins = pins, Id = id };
            return id != 0;
        }

        internal static bool Has(string bossId)
        {
            Entry e;
            BestiaryMapPins pins = Current();
            return pins != null && entries.TryGetValue(bossId, out e) && e.Pins == pins && pins.Has(e.Id);
        }

        /// <summary>刷出来了：摘掉圈心那枚，钉到 Boss 身上跟着走。</summary>
        internal static void OnBoss(string bossId, string labelKey, CharacterMainControl boss)
        {
            BestiaryMapPins pins = Current();
            if (pins == null || boss == null || string.IsNullOrEmpty(bossId)) return;
            Clear(bossId);
            if (pins.HasOn(boss)) return;
            Scene scene = boss.gameObject.scene;
            int id = pins.PinOn(boss, scene.IsValid() ? scene.buildIndex : -1, labelKey, BestiaryPinStyle.Head);
            if (id != 0) entries[bossId] = new Entry { Pins = pins, Id = id };
        }

        /// <summary>摘掉这只的圈心图钉（这一趟不在了）。跟人的那枚由 BestiaryMapPins 在倒下时自己摘。</summary>
        internal static void Clear(string bossId)
        {
            Entry e;
            if (string.IsNullOrEmpty(bossId) || !entries.TryGetValue(bossId, out e)) return;
            entries.Remove(bossId);
            BestiaryMapPins pins = Current();
            if (pins != null && e.Pins == pins) pins.Remove(e.Id);
        }

        internal static bool TryPosition(string bossId, out Vector3 position)
        {
            position = Vector3.zero;
            Entry e;
            BestiaryMapPins pins = Current();
            return pins != null && entries.TryGetValue(bossId, out e) && e.Pins == pins && pins.TryPosition(e.Id, out position);
        }

#if BOSSRUSH_DEV
        internal static bool DevReadPublishedPin(string bossId, Scene scene, CharacterMainControl actor, out Vector3 position)
        {
            position = Vector3.zero;
            Entry e;
            BestiaryMapPins pins = Current();
            return scene.IsValid() && pins != null && entries.TryGetValue(bossId, out e) && e.Pins == pins
                && pins.DevReadEncounterPin(e.Id, scene.buildIndex, actor != null ? actor.transform : null, out position);
        }
#endif

        internal static void ResetStaticCaches()
        {
            entries.Clear();
        }
    }
}
