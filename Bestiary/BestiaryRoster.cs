// ============================================================================
// BestiaryRoster.cs - 当前关卡里官方刷出来的角色、性能上限的记账与百兽志的刷点（只读记录）
// ============================================================================
// 两个来源，都由 BestiarySpawnerPatches 的只读后置转发，不改官方角色、刷怪器与刷怪根的任何字段：
//   1) 官方 CharacterSpawnerRoot.AddCreatedCharacter：每创建一个官方角色调一次。记角色引用（每秒点官方醒着的数与玩家附近的敌对数）、
//      登记进 BestiaryCeiling（原版本趟最挤处醒着的数，性能上限）、出生位置记成刷点。
//   2) 官方 RandomCharacterSpawner / WaveCharacterSpawner.Init：关卡初始化时每个刷怪器调一次（编组里的子刷怪器也会被调）。
//      刷怪器的敌人表里有官方普通敌人（数据表里任一家族的底模）时，把它关卡设计放的全部点位记成刷点：这趟没抽中的点也算，
//      开局官方角色站在自己的点上，用不了的只是被占的那几个。
// 官方刷怪根在关卡初始化时就开刷，早于出击判定能成立的时候（FieldAdventureSupport.TryGetRaid 要 AfterInit），
// 所以记录按 LevelManager 归档、由 BestiaryRuntimeModule 持有，出击状态建立时直接接手；换了关卡就清空重记。
// 刷点能不能用、能不能走到，在 BestiaryRaid 选点时判（玩家所在子场景、刷怪环、离敌人的间距、导航连通与真算路）。
// 同一子场景里 PointMerge 内的算一个点；一趟最多 BestiaryRules.MaxPoints 个，线性去重不分配。
// ============================================================================

using System.Collections.Generic;
using Duckov.Utilities;
using UnityEngine;

namespace BossRush
{
    internal sealed class BestiaryPoint
    {
        internal Vector3 Position;
        /// <summary>官方刷怪根的 RelatedScene（子场景的 build index）；百兽志怪也按它归到那个子场景下。</summary>
        internal int Scene;
        /// <summary>真算路通过过一次：点在地图里、不在空气墙外，之后只做一次 O(1) 的导航连通判断。</summary>
        internal bool Verified;
        internal int Fails;
        internal float RetryAt;
        /// <summary>环上兜底取到的（P7 读数：刷点来源记成「环上」，不是官方点位或守备槽位）。</summary>
        internal bool Sampled;
    }

    internal sealed class BestiaryRoster
    {
        internal LevelManager Level { get; private set; }
        internal readonly List<CharacterMainControl> Officials = new List<CharacterMainControl>();
        /// <summary>与 Officials 同下标：每个官方角色在 Ceiling 里的格号（BestiaryRaid 清点时一起压缩）。</summary>
        internal readonly List<int> Slots = new List<int>();
        internal readonly BestiaryCeiling Ceiling = new BestiaryCeiling();
        internal readonly List<BestiaryPoint> Points = new List<BestiaryPoint>();
        /// <summary>刷点里来自官方（关卡设计的点位与官方角色出生位置）的、来自环上兜底取点的（F3 与 RAID_CLOSE 读数）。</summary>
        internal int OfficialPoints, SampledPoints;
        /// <summary>Mod 图经登记入口报进来的守备槽位数与守备角色数（F3 与 RAID_CLOSE 读数）。</summary>
        internal int GarrisonSlots, GarrisonCharacters;

        internal void Reset(LevelManager level)
        {
            Level = level;
            Officials.Clear();
            Slots.Clear();
            Ceiling.Reset();
            Points.Clear();
            OfficialPoints = 0;
            SampledPoints = 0;
            GarrisonSlots = 0;
            GarrisonCharacters = 0;
        }

        /// <summary>官方距离休眠的半径（官方序列化默认 100 m；读不到时按默认）。</summary>
        internal static float SleepRadius()
        {
            SetActiveByPlayerDistance sleep = SetActiveByPlayerDistance.Instance;
            return sleep != null && sleep.Distance > 0f ? sleep.Distance : BestiaryRules.SleepDistance;
        }

        /// <summary>
        /// 官方角色此刻算不算「醒着」：在场景里激活，且在官方休眠半径内。官方距离休眠只管登记在当前活动场景的角色，
        /// 角色归到别的子场景时整张图都保持激活（2026-12-02 实机：37 号实验区官方醒着数一直顶满上限 9，整趟一只没刷）；
        /// 性能上限记的是原版最挤处休眠半径内的人数，醒着数按同一半径数才对得上。
        /// </summary>
        internal static bool Awake(CharacterMainControl c, Vector3 player, float sleep)
        {
            return c.gameObject.activeInHierarchy && (c.transform.position - player).sqrMagnitude < sleep * sleep;
        }

        /// <summary>只读：记下官方刚创建的角色，登记进性能上限，出生位置记成刷点。</summary>
        internal void Add(CharacterMainControl character, int scene)
        {
            Vector3 at = character.transform.position;
            Officials.Add(character);
            Slots.Add(Ceiling.Add(at.x, at.y, at.z, scene, SleepRadius()));
            if (AddPoint(at, scene, false)) OfficialPoints++;
        }

        /// <summary>只读：刷怪器的敌人表里有官方普通敌人时，把它关卡设计放的全部点位记成刷点。</summary>
        internal void AddSpawnerPoints(Points points, List<CharacterRandomPresetInfo> presets, int scene)
        {
            if (points == null || points.points == null || presets == null) return;
            bool ordinary = false;
            for (int i = 0; i < presets.Count && !ordinary; i++)
            {
                CharacterRandomPreset preset = presets[i].randomPreset;
                ordinary = preset != null && BestiaryData.IsFamilyBase(preset.name);
            }
            if (!ordinary) return;
            for (int i = 0; i < points.points.Count; i++)
                if (AddPoint(points.GetPoint(i), scene, false)) OfficialPoints++;
        }

        /// <summary>
        /// Mod 图登记入口（计划 6.7）：潮闸镇、末班编组站、天空岛的守备队由各自模块直接调官方 CreateCharacterAsync 造，不经官方刷怪根，
        /// 而且走近才刷，开局数不出最挤处。各图开局把计划内的守备槽位一次报进来：槽位按「已经站着一个人」进性能上限，
        /// 上限照样是这些槽位里最挤处的数（和官方图同一条算法），槽位位置同时记成刷点。槽位不会倒下，上限不降。
        /// </summary>
        internal void AddGarrisonSlot(Vector3 at, int scene)
        {
            Ceiling.Add(at.x, at.y, at.z, scene, SleepRadius());
            GarrisonSlots++;
            if (AddPoint(at, scene, false)) OfficialPoints++;
        }

        /// <summary>
        /// Mod 图登记入口：守备队造出来的角色也报进来，每秒清点时才数得到醒着的和玩家附近的敌对数。
        /// 它的名额已经由开局报的槽位占着，所以不再进性能上限（格号 -1，倒下时 MarkDead 直接跳过）。同一个角色报两次只记一次。
        /// </summary>
        internal void AddGarrisonCharacter(CharacterMainControl character)
        {
            if (character == null) return;
            for (int i = 0; i < Officials.Count; i++)
                if (Officials[i] == character) return;
            Officials.Add(character);
            Slots.Add(-1);
            GarrisonCharacters++;
        }

        /// <summary>环上兜底取到、已经过了可达判据的点：记成已核刷点，之后直接复用。</summary>
        internal void AddSampled(Vector3 at, int scene)
        {
            if (!AddPoint(at, scene, true)) return;
            SampledPoints++;
            Points[Points.Count - 1].Sampled = true;
        }

        private bool AddPoint(Vector3 at, int scene, bool verified)
        {
            if (Points.Count >= BestiaryRules.MaxPoints) return false;
            float merge = BestiaryRules.PointMerge * BestiaryRules.PointMerge;
            for (int i = 0; i < Points.Count; i++)
                if (Points[i].Scene == scene && (Points[i].Position - at).sqrMagnitude < merge) return false;
            Points.Add(new BestiaryPoint { Position = at, Scene = scene, Verified = verified });
            return true;
        }
    }
}
