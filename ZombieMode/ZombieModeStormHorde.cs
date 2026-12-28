using UnityEngine;

namespace BossRush
{
    /// <summary>每十波一次，只作用于当波尸团；一波最多一簇，下一波或退出时收回。</summary>
    internal sealed class ZombieModeStormHorde
    {
        private GameObject mist;
        private BestiaryFxStormTaint fx;
        private StormSurgeCluster cluster;
        private bool paid;
        internal bool Enabled { get; private set; }

        internal static bool Due(int wave, bool flipped)
        {
            // 7、17、27… 均为常规尸团波，不改初见或首领波。
            return flipped && wave >= 7 && (wave - 7) % 10 == 0;
        }

        internal void Begin(int wave)
        {
            Reset();
            Enabled = Due(wave, StormSurgeState.AfterFlip);
        }

        internal string Title(string name)
        {
            return Enabled ? L10n.T("岚化 · ", "Gale · ") + name : name;
        }

        internal float Knock(float meters)
        {
            return Enabled && meters > 0f ? meters + .75f : meters;
        }

        internal void Follow(Vector3 point)
        {
            if (!Enabled) return;
            if (mist == null)
            {
                mist = new GameObject("BossRush_HordeGale");
                mist.transform.position = point;
                var main = CharacterMainControl.Main;
                fx = BestiaryFxStormTaint.Attach(mist.transform, main != null ? main.transform : null);
            }
            mist.transform.position = point;
        }

        private void ClearMist()
        {
            if (mist != null)
            {
                if (fx != null) fx.Release(mist.transform);
                Object.Destroy(mist);
            }
            mist = null;
            fx = null;
        }

        internal void EndFormation(ZombieModeRuntimeModule host, ZombieModeHordeEndReason reason, Vector3 center)
        {
            ClearMist();
            if (!Enabled || paid || host == null || !host.HordeCombatLive) return;
            if (reason != ZombieModeHordeEndReason.Defeated && reason != ZombieModeHordeEndReason.Crashed
                && reason != ZombieModeHordeEndReason.Interrupted) return;
            var main = CharacterMainControl.Main;
            if (main == null) return;
            int run = host.HordeRunId, wave = host.HordeWave;
            Vector3 feet = main.transform.position;
            // 不把晶簇压到脚下、墙里或安全区。近处没空间则尝试尸团原中心。
            for (int i = 0; i <= 8; i++)
            {
                Vector3 p = i < 8 ? feet + Quaternion.Euler(0f, 45f * i, 0f) * Vector3.forward * 3f : center;
                Vector3 at;
                // 与尸团的集结点共用可达性检查。官方关卡使用 A*，没有烘焙的 Unity 导航面。
                if (!SpawnPositionHelper.TryResolveReachableFrom(p, feet, 1.2f, 0f, out at)
                    || (at - feet).sqrMagnitude < 4f || host.HordeInsideSafeZone(at)
                    || !ZombieModeHordeRuntime.ClearLine(feet, at)
                    || !ZombieModeHordeRuntime.IsOpen(at, feet, .8f)) continue;
                cluster = StormSurgeCluster.Create(at, 0f, c =>
                {
                    if (!Enabled || cluster != c || host.HordeRunId != run || host.HordeWave != wave) return;
                    cluster = null;
                    host.HordeReward(false, c.transform.position);
                });
                paid = cluster != null;
                if (paid) ZombieModeInkBanner.Show(L10n.T("敲碎晶簇领取涌动和支援令", "Break the crystal for surge and requisitions"), ZombieModeInkBannerTone.Alert);
                break;
            }
        }

        internal void Reset()
        {
            Enabled = false;
            paid = false;
            ClearMist();
            if (cluster != null) Object.Destroy(cluster.gameObject);
            cluster = null;
        }
    }
}
