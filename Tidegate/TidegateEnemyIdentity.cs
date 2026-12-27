using System;
using ItemStatsSystem;
using ItemStatsSystem.Items;
using UnityEngine;

namespace BossRush
{
    /// <summary>官方 Scav 的身份与配装。只在创建时处理，不挂每帧外观扫描或复制共享材质。</summary>
    internal static class TidegateEnemyIdentity
    {
        private sealed class Outfit
        {
            internal readonly string Key, Zh, En;
            internal readonly int Helmet, Armor, Face;
            internal readonly float Scale;
            internal Outfit(string key, string zh, string en, int helmet, int armor, int face = 0, float scale = 1f)
            { Key = key; Zh = zh; En = en; Helmet = helmet; Armor = armor; Face = face; Scale = scale; }
        }

        // ID / 原始名称已对照本机官方 resources.assets 的 ItemAssetsCollection。
        // 穿在身上的就是尸体可搜到的装备；只用普通 1–4 级件，外形差异不靠额外奖励箱。
        private static readonly Outfit Trooper = new Outfit("BossRush_TidegateEnemy_Trooper", "突击队员", "Assault Trooper", 42, 33);
        private static readonly Outfit Captain = new Outfit("BossRush_TidegateEnemy_Captain", "突击队长", "Assault Captain", 43, 2, 744, 1.08f);
        private static readonly Outfit Dockhand = new Outfit("BossRush_TidegateEnemy_Dockhand", "码头游荡者", "Dock Prowler", 104, 32);
        private static readonly Outfit Ambusher = new Outfit("BossRush_TidegateEnemy_Ambusher", "芦苇伏兵", "Reed Ambusher", 1143, 32, 27);
        private static readonly Outfit Digger = new Outfit("BossRush_TidegateEnemy_Digger", "淘沙帮伙计", "Dredge Gang Hand", 138, 33, 27);
        private static readonly Outfit Grenadier = new Outfit("BossRush_TidegateEnemy_Grenadier", "淘沙帮投掷手", "Dredge Grenadier", 59, 33, 27);
        private static readonly Outfit Guard = new Outfit("BossRush_TidegateEnemy_Guard", "水厂警卫", "Waterworks Guard", 1146, 2);
        private static readonly Outfit CapeGuard = new Outfit("BossRush_TidegateEnemy_CapeGuard", "灯塔守卫", "Lighthouse Guard", 1145, 1142);
        private static readonly Outfit Marksman = new Outfit("BossRush_TidegateEnemy_Marksman", "水厂狙击手", "Waterworks Marksman", 104, 2, 741);
        private static readonly Outfit CapeScout = new Outfit("BossRush_TidegateEnemy_CapeScout", "岬角巡哨", "Cape Scout", 1144, 32);
        private static readonly Outfit Hound = new Outfit("BossRush_TidegateEnemy_Hound", "巡街猎犬", "Patrol Hound", 0, 0);
        // 不是拾荒者身形的两种（2026-12-24）：机器不穿戴；壮汉只扣一顶草帽。随身件在各自的岗位文件里挂。
        private static readonly Outfit Drone = new Outfit("BossRush_TidegateEnemy_Drone", "巡检无人机", "Patrol Drone", 0, 0);
        private static readonly Outfit Hauler = new Outfit("BossRush_TidegateEnemy_Hauler", "扛砂工", "Sand Hauler", 1636, 0);
        private static readonly Outfit Boss = new Outfit(TidegateText.MapBossKey, "沙老大·铅锤", "Leadline, the Dredge Boss", 44, 34, 26);
        private static readonly Outfit[] All = { Trooper, Captain, Dockhand, Ambusher, Digger, Grenadier, Guard, CapeGuard, Marksman, CapeScout, Hound, Drone, Hauler, Boss };

        // 同岗换装（2026-12-24 owner「确保不要都是拾荒者」）：镇街和渔港人最多，一条街上不再是同一个人。
        // 只换同级的帽盔与布面罩，甲不动；第 0 身就是原来那一套，脸也各配一张（TidegateEnemyAppearance）。
        private static readonly int[] TrooperHelmets = { 42, 1144, 1313 }, TrooperFaces = { 0, 0, 27 };
        private static readonly int[] DockhandHelmets = { 104, 1636, 1635 }, DiggerHelmets = { 138, 1635, 104 };

        private static Outfit For(string group, string kind, TidegateEnemyRole role)
        {
            if (kind == "boss") return Boss;
            if (role == TidegateEnemyRole.Hound) return Hound;
            if (role == TidegateEnemyRole.Marksman) return Marksman;
            if (role == TidegateEnemyRole.Gunner) return Grenadier;
            if (role == TidegateEnemyRole.Captain) return Captain;
            if (role == TidegateEnemyRole.Drone) return Drone;
            if (role == TidegateEnemyRole.Hauler) return Hauler;
            if (group == "dig" || group == "vault") return Digger;
            if (kind == "guard") return group == "cape" ? CapeGuard : Guard;
            if (group == "docks") return Dockhand;
            if (group == "reeds") return Ambusher;
            if (group == "cape") return CapeScout;
            return Trooper;
        }

        internal static void InjectLabels()
        {
            foreach (Outfit outfit in All) LocalizationHelper.InjectLocalization(outfit.Key, L10n.T(outfit.Zh, outfit.En));
        }

        internal static void Tune(CharacterRandomPreset clone, string group, string kind, TidegateEnemyRole role)
        {
            // 官方血条和击杀记录都读 characterPreset.nameKey；只改 GameObject 名字不会改玩家看到的名字。
            clone.nameKey = For(group, kind, role).Key;
            clone.showName = true;
            clone.showHealthBar = true;
            if (kind != "boss") clone.isBoss = false;
        }

        /// <summary><paramref name="index"/> 是这名守备在同岗里排第几（TidegateEnemies.LookFor）：同岗的人按它轮着换帽盔和脸。</summary>
        internal static void Dress(CharacterMainControl character, string group, string kind, TidegateEnemyRole role, int index = 0)
        {
            if (character == null || role == TidegateEnemyRole.Hound || role == TidegateEnemyRole.Drone) return;
            Outfit outfit = For(group, kind, role);
            int helmet = outfit.Helmet, faceGear = outfit.Face;
            if (outfit == Trooper) { helmet = Pick(TrooperHelmets, index); faceGear = Pick(TrooperFaces, index); }
            else if (outfit == Dockhand) helmet = Pick(DockhandHelmets, index);
            else if (outfit == Digger) helmet = Pick(DiggerHelmets, index);
            try
            {
                Equip(character, "Helmat", helmet);
                Equip(character, "Armor", outfit.Armor);
                // 这些饰件有固定岗位归属；移除随机面罩 / 耳机，避免遮住指定帽盔和面部辨识点。
                Equip(character, "FaceMask", faceGear);
                Equip(character, "Headset", role == TidegateEnemyRole.Marksman ? 679 : 0);
                if (character.characterModel != null && outfit.Scale != 1f)
                    character.characterModel.transform.localScale = Vector3.one * outfit.Scale;
            }
            catch (Exception e) { Debug.LogWarning(TidegateRaidScene.LogTag + " 岗位外观准备失败 " + outfit.Key + "：" + e.Message); }
            // 官方异步创建已完成并装好岗位装备，此时捏脸不会被 ScavBlue 再覆盖。
            // 配装失败仍可应用脸型；失败装备沿用原件，捏脸本身有独立回滚。
            // 壮汉鸭没有官方捏脸组件：羽色在岗位文件里染过了。
            if (role == TidegateEnemyRole.Hauler) return;
            TidegateEnemyAppearance.Apply(character, outfit.Key, index);
        }

        private static int Pick(int[] choices, int index) { return choices[(index & 0x7fffffff) % choices.Length]; }

        /// <summary>F3 只读核对当前存活角色；不重新捏脸、不改装备或 renderer。</summary>
        internal static bool DescribeAppearance(CharacterMainControl character, string group, string kind, TidegateEnemyRole role, out string details)
        {
            if (role == TidegateEnemyRole.Hound || role == TidegateEnemyRole.Drone || role == TidegateEnemyRole.Hauler)
            {
                bool native = character != null && character.characterModel != null && character.characterModel.CustomFace == null;
                details = "profile=native_" + (role == TidegateEnemyRole.Hound ? "wolf" : role == TidegateEnemyRole.Drone ? "drone" : "brute") + ",custom_face=none,match=" + native;
                return native;
            }
            return TidegateEnemyAppearance.Matches(character, For(group, kind, role).Key, out details);
        }

        // 换穿官方装备的写法与核过的官方名称表在 Utilities/EnemyOutfitKit.cs（2026-11-29 与末班编组站、百兽志合并成一处，行为不变）。
        private static void Equip(CharacterMainControl character, string slotName, int typeId)
        {
            EnemyOutfitKit.Equip(character, slotName, typeId);
        }
    }
}
