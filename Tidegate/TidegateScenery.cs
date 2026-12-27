using System;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// 潮闸镇会动的布景的门面：水汽（<see cref="TidegateAir"/>）、机关与船（<see cref="TidegateStage"/>）、海鸥螃蟹（<see cref="TidegateLife"/>）。
    /// 会话只认这一个 owner。三块各自隔离：哪一块出错就停哪一块、记一次日志，另外两块和玩法照常。
    /// </summary>
    internal sealed class TidegateScenery : IDisposable
    {
        private TidegateAir air;
        private TidegateStage stage;
        private TidegateLife life;
        private readonly TidegateTide tide;
        private readonly TidegateEnemies enemies;

        internal TidegateScenery(TidegateWorld world, TidegateTide tide, TidegateDevices devices, TidegateExtraction extraction, TidegateEnemies enemies,
            CharacterMainControl player)
        {
            try { air = new TidegateAir(world, tide, enemies, player); } catch (Exception e) { Fault("水汽", e); }
            try { stage = new TidegateStage(world, tide, devices, extraction, air); } catch (Exception e) { Fault("机关与船", e); }
            try { life = new TidegateLife(world, tide); } catch (Exception e) { Fault("海鸥螃蟹", e); }
            this.tide = tide;
            this.enemies = enemies;
            if (enemies != null) enemies.Swept = Swept;
        }

        /// <param name="dt">游戏时间：暂停和拍照模式压到 0 时整套停住。</param>
        internal void Tick(Vector3 player, float dt)
        {
            if (stage != null) try { stage.Tick(player, dt); } catch (Exception e) { Fault("机关与船", e); stage.Dispose(); stage = null; }
            if (life != null) try { life.Tick(player, dt); } catch (Exception e) { Fault("海鸥螃蟹", e); life.Dispose(); life = null; }
            if (air != null) try { air.Tick(player, dt); } catch (Exception e) { Fault("水汽", e); air.Dispose(); air = null; }
        }

        /// <summary>淘沙帮的人被潮水卷走：水面翻一下，人就没影了。</summary>
        private void Swept(Vector3 at)
        {
            if (air == null) return;
            at.y = tide.WaterLevelAt(at);
            air.Surf(at, 0.85f);
            air.Ripple(at, 1f);
        }

        private static void Fault(string part, Exception e) { Debug.LogWarning(TidegateRaidScene.LogTag + " 布景停用（" + part + "）：" + e); }

        public void Dispose()
        {
            if (enemies != null) enemies.Swept = null;
            if (stage != null) stage.Dispose();
            if (life != null) life.Dispose();
            if (air != null) air.Dispose();
            stage = null;
            life = null;
            air = null;
        }
    }
}
