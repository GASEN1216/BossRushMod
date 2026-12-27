// ============================================================================
// SkyIslandMapMarkers.cs - 天空岛在官方地图（M 键）上的撤离点与当前目标
// ============================================================================

using System;
using System.Collections.Generic;
using Duckov.MiniMaps;
using SodaCraft.Localizations;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// COMPAT：天空岛在官方地图上的指引点。
    ///
    /// 场景包里的 MiniMapSettings 只画地形，撤离点与当前目标此前在官方地图上完全没有标记
    /// （CR-2026-09-09-012：钟庭撤离难找）。这里复用官方 <c>SimplePointOfInterest</c>（ModeF 撤离标记同一类型）：
    /// - 撤离点：码头恒显；钟庭与两处航标广场与撤离圈同一事实源（会话的 *ExitIfUnlocked），解锁才出现；
    /// - 当前目标：按剧情进度圈出下一处要去的地方，用官方的区域圈画法；
    ///   去找居民接 / 交任务时圈居民本人、跟着他走（他这一趟不在岛上才圈兜底装置）。
    ///
    /// 纯表现层，不参与任何判定。标记挂在世界根下、随岛一起卸载；<see cref="Apply"/> 只在剧情旗标或解锁状态
    /// 真的变化时重建，平时每帧只比较两个整数。组件建好、属性改完再 <c>Setup</c>：官方 Setup 自带「先注销再注册」，
    /// 不会像先 Setup 再激活那样留下一份重复登记。
    /// </summary>
    internal sealed class SkyIslandMapMarkers : IDisposable
    {
        /// <summary>当前目标的区域圈半径（米）：够圈住航标台 / 钟庭留言板一带，又不至于盖住整座岛。</summary>
        private const float ObjectiveRadius = 12f;
        /// <summary>多久重新确认一次「要找的那位居民在哪」：居民会走动，圈跟着挪；平时只比一个引用。</summary>
        private const float FollowInterval = 0.5f;

        private readonly Transform root;
        private readonly Action<string, bool> notify;
        private readonly Func<int, Transform> giverAnchor;
        private readonly List<GameObject> spawned = new List<GameObject>();
        private int appliedFlags = int.MinValue;
        private int appliedCleared = -1;
        private int appliedExits = -1;
        private SystemLanguage appliedLanguage;
        private Transform contactAnchor, appliedContact;
        /// <summary>走过的岛在地图上的名字：和进岛时报的同一张名表。没走过的还是灰影，不提前写。</summary>
        private static readonly string[] Islands = { "A", "B", "C", "D", "E", "F", "G", "H", "S1", "S2", "S3", "S4" };
        private readonly List<GameObject> names = new List<GameObject>();
        private int namedMask = -1;
        private SystemLanguage namedLanguage;
        private GameObject followPoint;
        private float nextFollowCheck;
        private bool disposed;

        /// <param name="giverAnchor">任务给予者整数 → 这一趟岛上那位居民本人（不在岛上返回 null），见 <see cref="SkyIslandSession.GiverAnchor"/>。</param>
        internal SkyIslandMapMarkers(Transform root, Action<string, bool> notify, Func<int, Transform> giverAnchor)
        {
            this.root = root;
            this.notify = notify;
            this.giverAnchor = giverAnchor;
        }

        internal void Apply(SkyIslandStoryData data, Transform dock, Transform bell, Transform wind, Transform star)
        {
            if (disposed || root == null) return;
            if (Time.unscaledTime >= nextFollowCheck)
            {
                nextFollowCheck = Time.unscaledTime + FollowInterval;
                contactAnchor = ContactAnchor(data);
                FollowContact();
            }
            int exits = (bell != null ? 1 : 0) | (wind != null ? 2 : 0) | (star != null ? 4 : 0);
            // 标签是按当前语言注入的覆盖文本（见 Add）：换了语言也整体重建一次，地图上的字才跟着换。
            SystemLanguage language = LocalizationManager.CurrentLanguage;
            if (data.visitedRegions != namedMask || language != namedLanguage) NameIslands(data.visitedRegions, language);
            // 清掉一伙航标守卫只改清场表、不改旗标：地图圈要跟着从这伙人挪到下一伙 / 灯本身，所以清场数也算变化。
            int cleared = data.clearedEncounters == null ? 0 : data.clearedEncounters.Length;
            // 要找的居民刚刷出来、或者这一趟不在了：圈要在居民与兜底装置之间换一次。
            if (data.flags == appliedFlags && cleared == appliedCleared && exits == appliedExits && language == appliedLanguage
                && contactAnchor == appliedContact) return;
            // 进岛时已经开着的出口不提示；只有这一趟里新点亮的才提示一次。
            int opened = appliedExits < 0 ? 0 : exits & ~appliedExits;
            appliedFlags = data.flags;
            appliedCleared = cleared;
            appliedExits = exits;
            appliedLanguage = language;
            appliedContact = contactAnchor;
            Clear();
            // 撤离点借官方出口的图标（UE-21）：和原版地图上的出口一个样子，一眼认得出「从这里走」；取不到就退回默认图标。
            Sprite exit = ExitIcon();
            Add(dock, L10n.T("码头撤离点", "Dock extraction"), BossRushHudColors.Accent, 0f, exit);
            Add(bell, L10n.T("归航钟庭撤离点", "Bell Court extraction"), BossRushHudColors.SuccessText, 0f, exit);
            Add(wind, L10n.T("悬根林广场撤离点", "Hanging Root Wood extraction"), BossRushHudColors.SuccessText, 0f, exit);
            Add(star, L10n.T("残星工坊广场撤离点", "Fallen Star Workshop extraction"), BossRushHudColors.SuccessText, 0f, exit);
            SkyIslandOfficialQuestDefinition contact = SkyIslandOfficialQuestTable.NextContactQuest(data);
            foreach (string target in ObjectiveTargets(data))
            {
                // 接取 / 复命时只有一个目标（给予者兜底装置的标记）：那位居民在岛上就圈他本人，并跟着他走。
                bool resident = contactAnchor != null;
                // 圈上的字跟着圈住的东西走：人在写找他，人不在写兜底装置（ContactTask）。
                string task = contact != null ? ContactTask(contact.GiverId, resident) : TargetTask(target);
                GameObject point = Add(resident ? contactAnchor : root.Find(target), ObjectiveLabel(task),
                    BossRushHudColors.WarningText, ObjectiveRadius, null);
                if (resident) followPoint = point;
            }
            // 支线 / 可选挑战用紫（UE-21）：旧写法和码头撤离点同为 Accent 青，地图上一眼分不开。
            foreach (string target in SideTargets(data))
                Add(root.Find(target), SideLabel(target, data), BossRushHudColors.RarityEpic, ObjectiveRadius, null);
            if (notify == null) return;
            if ((opened & 2) != 0)
                notify(L10n.T("风标亮了：悬根林广场多了一个返航点，站进绿环即可撤离",
                    "Wind beacon lit: an extraction ring has opened on the Hanging Root Wood plaza; step into the green ring to extract."), false);
            if ((opened & 4) != 0)
                notify(L10n.T("星灯亮了：残星工坊广场多了一个返航点，站进绿环即可撤离",
                    "Star lamp lit: an extraction ring has opened on the Fallen Star Workshop plaza; step into the green ring to extract."), false);
            if ((opened & 1) != 0)
                notify(L10n.T("两端航标都亮了：归航钟庭的撤离点开了", "Both beacons lit: the Bell Court extraction is open"), false);
        }

        /// <summary>
        /// 把走过的岛的名字写在岛中央：目标圈、任务和信里都按名字说地方，地图上却一个名字也没有，得挨个走过去认。
        /// 只有字，没有图标和圈；字色比出口、目标淡一档，挤在一起时由共用的避让换边。
        /// </summary>
        private void NameIslands(int visited, SystemLanguage language)
        {
            namedMask = visited;
            namedLanguage = language;
            Remove(names);
            foreach (string island in Islands)
            {
                if ((visited & SkyIslandStoryService.RegionBit(island)) == 0) continue;
                Transform at = root.Find("Region_" + island);
                // 码头中央挤着撤离点和怪件发件台两块字，岛名写到右边空着的那半边
                Vector3 aside = island == "A" ? new Vector3(28.5f, 0f, 24.5f) : Vector3.zero;
                GameObject point = at == null ? null : Pin("SkyIslandMapName_" + island, "BossRush_SkyIslandMapName_" + island, at.position + aside,
                    "<color=#F2E9D2C8>" + SkyIslandSession.RegionLabel(island) + "</color>", Color.white, 1.15f, 0f, null, true);
                if (point != null) names.Add(point);
            }
        }

        /// <summary>
        /// 眼下要去找哪位居民接 / 交任务，他这一趟在岛上的位置；没有要找的人、或那位居民不在岛上时为 null。
        /// 地图圈与风标罗盘共用这一份（罗盘见 SkyIslandWorldStory.CompassReading）。
        /// </summary>
        internal static Transform ContactAnchor(SkyIslandStoryData data, Func<int, Transform> giverAnchor)
        {
            if (giverAnchor == null || data == null) return null;
            SkyIslandOfficialQuestDefinition contact = SkyIslandOfficialQuestTable.NextContactQuest(data);
            return contact == null ? null : giverAnchor(contact.GiverId);
        }

        private Transform ContactAnchor(SkyIslandStoryData data) { return ContactAnchor(data, giverAnchor); }

        /// <summary>居民走开超过半米就把圈挪过去（官方地图条目发现目标挪了会自己重算位置）。</summary>
        private void FollowContact()
        {
            if (followPoint == null || contactAnchor == null) return;
            Vector3 delta = contactAnchor.position - followPoint.transform.position;
            if (delta.sqrMagnitude > 0.25f) followPoint.transform.position = contactAnchor.position;
        }

        /// <summary>与 <see cref="SkyIslandStoryRules.Objective"/> 同一顺序：先接取/复命，再探索；结局后的未交任务仍保留目标。</summary>
        internal static IEnumerable<string> ObjectiveTargets(SkyIslandStoryData data)
        {
            SkyIslandOfficialQuestDefinition contact = SkyIslandOfficialQuestTable.NextContactQuest(data);
            if (contact != null)
            {
                yield return SkyIslandOfficialQuestTable.FallbackMarkerOfGiver(contact.GiverId);
                yield break;
            }
            if (data.Has(SkyIslandStoryFlag.Ending)) yield break;
            if (!data.BothBeacons)
            {
                // 守卫没清完时圈的是还没清的那几伙人，不是灯：修灯要先清两伙，其中一伙离灯五六十米，
                // 以前只圈灯，玩家清完灯旁那一伙、按装置被拒，地图上找不到另一伙在哪儿（2026-09-29 引导复核）。
                // 每盏灯：修好了不圈；守卫没清完圈没清的那几伙；清完了圈灯本身。
                // 写在本方法里而不是拆 helper：导航执行回归按签名只抽这两个迭代器（tests/fixtures/SkyIslandStory/run.py）。
                SkyIslandStoryFlag[] lamps = { SkyIslandStoryFlag.WindBeacon, SkyIslandStoryFlag.StarLamp };
                string[][] guards = { SkyIslandStoryRules.WindBeaconGuards, SkyIslandStoryRules.StarLampGuards };
                string[] beacons = { "Search_D", "Search_G" };
                for (int lamp = 0; lamp < lamps.Length; lamp++)
                {
                    if (data.Has(lamps[lamp])) continue;
                    bool guarded = false;
                    foreach (string guard in guards[lamp])
                    {
                        if (data.EncounterCleared(guard)) continue;
                        guarded = true;
                        yield return SkyIslandStoryRules.GuardMarker(guard);
                    }
                    if (!guarded) yield return beacons[lamp];
                }
                yield break;
            }
            yield return "Search_H";
        }

        /// <summary>
        /// 可选目标（可玩性评估 R-14）：主线目标卡只管航标与钟庭，结局后更是什么都不圈，支线物证与噬风从来不上地图。
        /// - 两端航标都亮、噬风还没打或中轴旧桥 K3 还没开：圈鸣风栈道的双航标门（`Search_E`）——两件事都在这个装置的面板里点；
        ///   以前圈的是噬风遭遇锚点 `POI_E`（风眼），离装置 31 米，12 米的圈罩不住它，玩家走进圈里找不到能交互的东西
        ///   （玩家反馈 2026-10-16）。结局之后仍没打同样圈。
        ///   结局后打过噬风，「引风」（烧一块晴岚风晶唤回噬风·回响）也在这个装置上点，K3 开了也照样圈：
        ///   以前这时地图上什么都不圈，玩家问「双航标门在哪里，风晶哪里烧」（玩家反馈 2026-10-17）。
        /// - 结局之后：圈还没拿到的支线物证（S1–S4 的物证点）；种植记录拿到了但还没交，就圈风铃集留言板。
        /// 与主线目标一样只在剧情旗标变化时重建（见 <see cref="Apply"/>）；风标罗盘在主线目标都没有时指向这里。
        /// </summary>
        internal static IEnumerable<string> SideTargets(SkyIslandStoryData data)
        {
            if (data.BothBeacons && (!data.StormResolved || !data.Has(SkyIslandStoryFlag.ShortcutK3)
                || SkyIslandStormEchoRules.UnlockedBySave(data))) yield return "Search_E";
            if (!data.Has(SkyIslandStoryFlag.Ending)) yield break;
            if (!data.Has(SkyIslandStoryFlag.PlantingRecord)) yield return "Search_S1";
            else if (!data.Has(SkyIslandStoryFlag.PlantingDelivered)) yield return "Search_B";
            if (!data.Has(SkyIslandStoryFlag.OldLetter)) yield return "Search_S2";
            if (!data.Has(SkyIslandStoryFlag.RouteChart)) yield return "Search_S3";
            if (!data.Has(SkyIslandStoryFlag.Telescope)) yield return "Search_S4";
        }

        /// <summary>
        /// 这个主线目标点要干什么；地图圈与风标罗盘共用（罗盘以前只报「当前目标」，玩家分不清是去打人还是去修灯）。
        /// 认不得的标记返回 null，调用方退回泛称。
        /// </summary>
        internal static string TargetTask(string target)
        {
            switch (target)
            {
                case "EnemySpawn_D": case "Search_D_02": case "EnemySpawn_G": case "Search_G_02":
                    return L10n.T("清掉这伙守卫", "clear these guards");
                case "Search_D": return L10n.T("修风标", "fix the wind beacon");
                case "Search_G": return L10n.T("修星灯", "fix the star lamp");
                // 圈心就是交互点「归航钟 · 钟守留言」：说出它的名字，别让人去找 36 米外挂大钟的钟架（2026-10-17 剧情指引全面核查）。
                case "Search_H": return L10n.T("归航钟庭的钟守留言", "the Bell Keeper's message at the Bell Court");
                // 委托板 / 渡口整备只在接 / 交任务时被圈，那时的字走 ContactTask。
                default: return null;
            }
        }

        /// <summary>
        /// 接 / 交任务时圈上与罗盘上的字。居民在岛上写「找他」；不在（婚后留家、这趟没生成）时圈的是兜底装置，
        /// 写装置走近时的交互名（<see cref="SkyIslandPointText.Name"/> 的前半段）并注明人不在。
        /// 以前一律写「找苇白 / 找浮舟」，钟守那条写「归航钟庭」：人不在时圈里只有装置，玩家照字找人找不到（2026-10-16 指引复核）。
        /// 认不得的给予者返回 null，调用方退回泛称。
        /// </summary>
        internal static string ContactTask(int giverId, bool residentPresent)
        {
            switch (giverId)
            {
                case SkyIslandOfficialQuestTable.WeibaiGiverId:
                    return residentPresent ? L10n.T("找苇白", "find Weibai")
                        : L10n.T("风铃集委托板（苇白不在）", "the Windchime Market board (Weibai is away)");
                case SkyIslandOfficialQuestTable.FuzhouGiverId:
                    return residentPresent ? L10n.T("找浮舟", "find Fuzhou")
                        : L10n.T("渡口整备（浮舟不在）", "Dock refit (Fuzhou is away)");
                case SkyIslandOfficialQuestTable.BellKeeperGiverId:
                    return residentPresent ? L10n.T("找钟守", "find the Bell Keeper")
                        : L10n.T("钟守留言（钟守不在）", "the Bell Keeper's message (he is away)");
                default: return null;
            }
        }

        /// <summary>地图圈上的字：说清圈里要干什么，而不是一律「当前目标」。</summary>
        private static string ObjectiveLabel(string task)
        {
            return task == null ? L10n.T("当前目标", "Current objective") : L10n.T("目标 · ", "Objective · ") + task;
        }

        /// <summary>
        /// 结局后支线圈里要干什么；地图紫圈与风标罗盘共用。以前圈上只写「支线目标」、罗盘只报「还没做完的支线」，
        /// 玩家走过去才知道是找信还是修镜子（2026-10-17 剧情指引全面核查）。认不得的标记退回泛称。
        /// </summary>
        internal static string SideTask(string target)
        {
            switch (target)
            {
                case "Search_S1": return L10n.T("蛙鸣池找晴禾的种植记录", "Qinghe's planting record at Frogsong Pool");
                case "Search_B": return L10n.T("把种植记录交给晴禾或委托板", "give the planting record to Qinghe or the board");
                case "Search_S2": return L10n.T("倒挂邮亭那封没寄出的旧信", "the unsent letter at the Upturned Post Hut");
                case "Search_S3": return L10n.T("听雨洞的旧航路图", "the old route chart in Rainlisten Grotto");
                case "Search_S4": return L10n.T("残星瞭台：清掉守卫、修好观星镜", "Starfall Overlook: clear the guards, fix the telescope");
                default: return L10n.T("还没做完的支线", "an unfinished side path");
            }
        }

        private static string SideLabel(string target, SkyIslandStoryData data)
        {
            if (target != "Search_E") return L10n.T("支线 · ", "Side · ") + SideTask(target);
            if (!data.StormResolved) return L10n.T("双航标门 · 在这儿引噬风", "Twin-beacon gate · call the Windeater here");
            return SkyIslandStormEchoRules.UnlockedBySave(data)
                ? L10n.T("双航标门 · 在这儿烧风晶引风", "Twin-beacon gate · burn a windcrystal here to call the wind")
                : L10n.T("双航标门 · 在这儿开中轴旧桥", "Twin-beacon gate · open the centre bridge here");
        }

        private static readonly System.Reflection.FieldInfo ExitIconField = BossRush.Common.Utils.ReflectionCache.GetField(
            typeof(global::ExitCreator), "icon", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

        /// <summary>
        /// 官方出口在地图上用的图标（<c>ExitCreator</c> 的私有序列化字段 <c>icon</c>，官方 SpawnMapElement 就拿它 Setup）。
        /// 天空岛这张图上没有 ExitCreator、或官方改了字段名时返回 null，地图点退回官方默认图标（纯表现层，不告警）。
        /// </summary>
        internal static Sprite ExitIcon()
        {
            try
            {
                global::LevelManager level = global::LevelManager.Instance;
                global::ExitCreator creator = level != null ? level.ExitCreator : null;
                return creator != null && ExitIconField != null ? ExitIconField.GetValue(creator) as Sprite : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private GameObject Add(Transform anchor, string label, Color color, float areaRadius, Sprite icon)
        {
            if (anchor == null) return null;
            GameObject go = Pin("SkyIslandMapPoint_" + anchor.name, "BossRush_SkyIslandMap_" + spawned.Count, anchor.position, label, color,
                areaRadius > 0f ? 1f : 1.4f, areaRadius, icon, false);
            if (go != null) spawned.Add(go);
            return go;
        }

        private GameObject Pin(string name, string key, Vector3 at, string label, Color color, float scale, float areaRadius, Sprite icon, bool nameOnly)
        {
            try
            {
                var go = new GameObject(name);
                go.transform.SetParent(root, false);
                go.transform.position = at;
                SimplePointOfInterest poi = go.AddComponent<SimplePointOfInterest>();
                poi.Color = color;
                poi.ScaleFactor = scale;
                poi.IsArea = areaRadius > 0f;
                poi.AreaRadius = areaRadius;
                poi.HideIcon = nameOnly;
                // 官方 SimplePointOfInterest.DisplayName 把 displayName 当本地化键去查（ToPlainText），查不到就显示「*键*」：
                // 直接传成品文字，地图上天空岛的标签全带星号（2026-09-15 第五轮截图）。按标记注册一条覆盖文本，再把键交给它。
                LocalizationHelper.InjectLocalization(key, label);
                poi.Setup(icon, key);
                return go;
            }
            catch (Exception e)
            {
                // 纯表现层：标不上地图也绝不能拦住旅程本身。
                Debug.LogWarning("[SkyIsland] 地图标记创建失败 " + name + "：" + e.Message);
                return null;
            }
        }

        private static void Remove(List<GameObject> points)
        {
            for (int i = 0; i < points.Count; i++)
                if (points[i] != null) UnityEngine.Object.Destroy(points[i]);
            points.Clear();
        }

        private void Clear()
        {
            Remove(spawned);
            followPoint = null;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            Clear();
            Remove(names);
        }
    }
}
