// 岚潮到站。只认时刻表当帧摆出来的车体，挂哪一节就跟哪一节；不另推演车速、弯道和道岔。
using UnityEngine;

namespace BossRush
{
    internal static class StormEyeRails
    {
        private static bool open, hinted;

        internal static void Tick(Vector3 center, float radius, bool greater)
        {
            open = greater && radius > 0f;
            if (!open || hinted) return;
            CharacterMainControl player = CharacterMainControl.Main;
            if (!player) return;
            Vector3 at = player.transform.position;
            Vector3 delta = at - center;
            if (delta.x * delta.x + delta.z * delta.z > radius * radius || !CarAt(at)) return;
            hinted = true;
            Duckov.UI.NotificationText.Push(L10n.T(
                "这班车的股道已定。用岚鸢牵住大风眼，再到车厢旁用一次挂车。",
                "This train's route is set. Tether the greater eye with a Storm Kite, then use it again beside a wagon."));
        }

        internal static void Clear()
        {
            open = hinted = false;
        }

        internal static Transform CarAt(Vector3 at)
        {
            BestiaryRuntimeModule module = BestiaryRuntimeModule.Current;
            if (!open || module == null || !module.Host) return null;
            LastShiftSession yard = module.Host.GetComponent<LastShiftSession>();
            return yard && yard.IsReady ? yard.WagonAt(at) : null;
        }

        // 岚君仍由坝顶风柱引出。大风眼出生时用同一个落点，不另开一条召唤路径。
        internal static bool TryGetDamAnchor(out Vector3 at)
        {
            at = StormLordGate.Foot;
            BestiaryRuntimeModule module = BestiaryRuntimeModule.Current;
            if (module == null || !module.Host) return false;
            MoonwatchSession river = module.Host.GetComponent<MoonwatchSession>();
            if (!river || !river.IsReady || river.Region != "main") return false;
            int mask = StormEnvoyHost.Beaten();
            return (mask & StormEnvoyRules.AllBeaten) == StormEnvoyRules.AllBeaten
                && (mask & StormEnvoyRules.LordBeaten) == 0;
        }
    }

    internal sealed partial class LastShiftSession
    {
        internal Transform WagonAt(Vector3 at)
        {
            return trains != null ? trains.WagonAt(at) : null;
        }
    }

    internal sealed partial class LastShiftTrains
    {
        internal Transform WagonAt(Vector3 at)
        {
            if (disposed || !timetable.TrainOnLine) return null;
            Transform near = null;
            float best = 6f * 6f;
            for (int i = 0; i < bodies.Length; ++i)
            {
                BoxCollider body = bodies[i];
                if (!used[i] || !body || !body.enabled || !body.gameObject.activeInHierarchy ||
                    !cars[i] || !cars[i].activeInHierarchy) continue;
                Transform wagon = cars[i].transform;
                if (Mathf.Abs(at.y - wagon.position.y) > 4f) continue;
                Vector3 delta = body.ClosestPoint(at) - at;
                float score = delta.x * delta.x + delta.z * delta.z;
                if (score > best) continue;
                best = score;
                near = wagon;
            }
            return near;
        }
    }
}
