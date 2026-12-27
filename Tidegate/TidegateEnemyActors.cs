using System;
using UnityEngine;

namespace BossRush
{
    /// <remarks>2026-12-24 追加两种不是拾荒者身形的岗位：巡检无人机（TidegateDrone）、扛砂工（TidegateHauler）。只往后追加，旧值不变。</remarks>
    internal enum TidegateEnemyRole { Regular, Hound, Marksman, Gunner, Captain, Drone, Hauler }

    // 地图 owner 决定岗位；各角色只负责自己的官方预设、克隆与装备，没接成功就保留普通守备。
    internal static partial class TidegateEnemyActors
    {
        internal static CharacterRandomPreset Source(TidegateEnemyRole role, CharacterRandomPreset fallback)
        {
            CharacterRandomPreset source = fallback;
            try
            {
                switch (role)
                {
                    case TidegateEnemyRole.Hound: PrepareHound(ref source); break;
                    case TidegateEnemyRole.Marksman: PrepareMarksman(ref source); break;
                    case TidegateEnemyRole.Gunner: PrepareGunner(ref source); break;
                    case TidegateEnemyRole.Drone: PrepareDrone(ref source); break;
                    case TidegateEnemyRole.Hauler: PrepareHauler(ref source); break;
                }
            }
            catch (Exception e) { Warn(role, e); }
            return source != null ? source : fallback;
        }

        /// <summary>换了整副身体的岗位，官方预设真拿到了没有；没拿到就由调用方退回普通守备（名字、数值、外观一起退）。</summary>
        internal static bool Staffed(TidegateEnemyRole role, CharacterRandomPreset source)
        {
            bool ok = role != TidegateEnemyRole.Drone && role != TidegateEnemyRole.Hauler;
            if (role == TidegateEnemyRole.Drone) CheckDrone(source, ref ok);
            else if (role == TidegateEnemyRole.Hauler) CheckHauler(source, ref ok);
            return ok;
        }

        internal static void Tune(TidegateEnemyRole role, CharacterRandomPreset clone)
        {
            try
            {
                switch (role)
                {
                    case TidegateEnemyRole.Hound: TuneHound(clone); break;
                    case TidegateEnemyRole.Marksman: TuneMarksman(clone); break;
                    case TidegateEnemyRole.Gunner: TuneGunner(clone); break;
                    case TidegateEnemyRole.Drone: TuneDrone(clone); break;
                    case TidegateEnemyRole.Hauler: TuneHauler(clone); break;
                }
            }
            catch (Exception e) { Warn(role, e); }
        }

        internal static bool Equip(TidegateEnemyRole role, CharacterMainControl character, TidegateTide tide, Func<bool> valid)
        {
            bool handled = false;
            try
            {
                switch (role)
                {
                    case TidegateEnemyRole.Hound: EquipHound(character); break;
                    case TidegateEnemyRole.Marksman: EquipMarksman(character, ref handled); break;
                    case TidegateEnemyRole.Gunner: EquipGunner(character, tide, valid); break;
                    case TidegateEnemyRole.Drone: EquipDrone(character, tide, valid, ref handled); break;
                    case TidegateEnemyRole.Hauler: EquipHauler(character, tide, valid); break;
                }
            }
            catch (Exception e) { Warn(role, e); }
            return handled;
        }

        private static void Warn(TidegateEnemyRole role, Exception e)
        {
            Debug.LogWarning(TidegateRaidScene.LogTag + " 岗位配置失败 " + role + "：" + e.Message);
        }
        static partial void PrepareHound(ref CharacterRandomPreset source);
        static partial void PrepareMarksman(ref CharacterRandomPreset source);
        static partial void PrepareGunner(ref CharacterRandomPreset source);
        static partial void PrepareDrone(ref CharacterRandomPreset source);
        static partial void PrepareHauler(ref CharacterRandomPreset source);
        static partial void CheckDrone(CharacterRandomPreset source, ref bool ok);
        static partial void CheckHauler(CharacterRandomPreset source, ref bool ok);
        static partial void TuneHound(CharacterRandomPreset clone);
        static partial void TuneMarksman(CharacterRandomPreset clone);
        static partial void TuneGunner(CharacterRandomPreset clone);
        static partial void TuneDrone(CharacterRandomPreset clone);
        static partial void TuneHauler(CharacterRandomPreset clone);
        static partial void EquipHound(CharacterMainControl character);
        static partial void EquipMarksman(CharacterMainControl character, ref bool handled);
        static partial void EquipGunner(CharacterMainControl character, TidegateTide tide, Func<bool> valid);
        static partial void EquipDrone(CharacterMainControl character, TidegateTide tide, Func<bool> valid, ref bool handled);
        static partial void EquipHauler(CharacterMainControl character, TidegateTide tide, Func<bool> valid);
    }
}
