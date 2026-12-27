using System;
using UnityEngine;

namespace BossRush
{
    // StartWarning 与 Blast 从生产代码抽取。模拟特效转发入口和附近两个指向同一角色的碰撞体。
    internal sealed partial class DroneWarningRegression
    {
        private Vector3 target = new Vector3(8f, 2f, -5f);
        private bool water;
        private Func<bool> valid;
        private BestiaryFxTelegraph warning;

        private enum BestiaryFxStyle { Fire = 1 }
        private sealed class BestiaryFxTelegraph
        {
            internal static bool Available = true;
            internal static int Sent;
            internal static Vector3 At;
            internal static float Seconds, Range;
            internal static BestiaryFxTelegraph Create(Vector3 at, float radius, BestiaryFxStyle style)
            {
                return Available ? new BestiaryFxTelegraph() : null;
            }
            internal static void PlayTimed(Vector3 at, float radius, int style, float seconds)
            {
                Sent++;
                At = at;
                Range = radius;
                Seconds = seconds;
            }
        }

        private sealed class CharacterMainControl { public bool Dashing { get; set; } }
        private sealed class Health
        {
            public bool IsDead { get; set; }
            public CharacterMainControl TryGetCharacter() { return null; }
        }
        private sealed class DamageInfo
        {
            public DamageInfo(object source) { }
            public float damageValue;
            public bool isExplosion;
            public int fromWeaponItemID;
            public DamageReceiver toDamageReceiver;
            public Vector3 damagePoint, damageNormal;
        }
        private sealed class DamageReceiver
        {
            public readonly Health health = new Health();
            public readonly Transform transform = new Transform();
            public float Received;
            public void Hurt(DamageInfo info) { Received += info.damageValue; }
        }
        private sealed class Collider
        {
            public bool TryGetComponent(out DamageReceiver receiver) { receiver = Physics.Victim; return true; }
        }
        private enum QueryTriggerInteraction { Collide, Ignore }
        private static class GameplayDataSettings
        {
            public static class Layers { public const int damageReceiverLayerMask = 1, wallLayerMask = 2; }
        }
        private static class Physics
        {
            public static readonly DamageReceiver Victim = new DamageReceiver();
            public static int OverlapSphereNonAlloc(Vector3 center, float radius, Collider[] hits, int mask, QueryTriggerInteraction triggers)
            {
                hits[0] = new Collider();
                hits[1] = new Collider();
                return 2;
            }
            public static bool Linecast(Vector3 a, Vector3 b, int mask, QueryTriggerInteraction triggers) { return false; }
        }

        internal static void Run(Action<bool, string> check)
        {
            bool active = true;
            var wreck = new DroneWarningRegression { valid = () => active };
            Physics.Victim.transform.position = wreck.target;
            BossRushCoop.HasWorldAuthority = BossRushCoop.IsHost = true;
            wreck.StartWarning();
            check(wreck.warning != null && BestiaryFxTelegraph.Sent == 1 &&
                (BestiaryFxTelegraph.At - new Vector3(8f, 2.02f, -5f)).sqrMagnitude < .00001f &&
                BestiaryFxTelegraph.Range == 2.2f && BestiaryFxTelegraph.Seconds == 1.45f,
                "drone_host_projects_real_landing_zone_once");
            wreck.Blast();
            check(Physics.Victim.Received == 28f, "drone_host_hits_one_receiver_once");
            BossRushCoop.HasWorldAuthority = BossRushCoop.IsHost = false;
            wreck.Blast();
            check(Physics.Victim.Received == 28f, "drone_client_cannot_damage_after_authority_change");
            BossRushCoop.HasWorldAuthority = BossRushCoop.IsHost = true;
            active = false;
            wreck.Blast();
            check(Physics.Victim.Received == 28f, "drone_closed_session_does_not_damage");
            var flooded = new DroneWarningRegression { water = true };
            flooded.StartWarning();
            check(flooded.warning == null && BestiaryFxTelegraph.Sent == 1, "drone_deep_water_no_warning");
            BestiaryFxTelegraph.Available = false;
            bool aborted = false;
            try { new DroneWarningRegression().StartWarning(); }
            catch (InvalidOperationException) { aborted = true; }
            check(aborted && BestiaryFxTelegraph.Sent == 1, "drone_missing_local_warning_aborts_before_projection");
            BestiaryFxTelegraph.Available = true;
            BossRushCoop.IsHost = false;
            active = true;
            var solo = new DroneWarningRegression { valid = () => active };
            solo.StartWarning();
            solo.Blast();
            check(solo.warning != null && BestiaryFxTelegraph.Sent == 1 && Physics.Victim.Received == 56f,
                "drone_solo_warning_and_damage_without_projection");
        }
    }
}
