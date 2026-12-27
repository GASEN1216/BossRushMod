using System.Collections.Generic;
using Duckov.Utilities;
using UnityEngine;
using static BossRush.EnemyRecoveryTransformSafety;

namespace BossRush
{
    /// <summary>每波独立的落点与异步占位。每次搜索重读玩家、导航图和场上的角色。</summary>
    internal sealed class ArenaBossPlacement : IRecoveryPlacement
    {
        private readonly WavesArenaRuntimeModule arena;
        internal readonly List<Vector3> Pending = new List<Vector3>();
        private const float BossSpacing = 3f;
        private const float AffixSpacing = 1.8f;
        private const float DefaultRadius = 0.7f;
        private const float DefaultHeight = 2.1f;

        internal ArenaBossPlacement(WavesArenaRuntimeModule arena)
        {
            this.arena = arena;
        }

        private static int SolidMask
        {
            get
            {
                var layers = GameplayDataSettings.Layers;
                return layers.wallLayerMask.value | layers.groundLayerMask.value | layers.halfObsticleLayer.value;
            }
        }

        private static float FlatSqr(Vector3 a, Vector3 b)
        {
            float x = a.x - b.x, z = a.z - b.z;
            return x * x + z * z;
        }

        private static bool Overlaps(Vector3 feet, float radius, float height, int additionalMask = 0)
        {
            // 底端留出坡面余量。角色自身的受击盒、触发器与可移动护盾不属于建筑。
            float low = radius + 0.12f;
            return Physics.CheckCapsule(feet + Vector3.up * low, feet + Vector3.up * Mathf.Max(low, height - radius),
                radius, SolidMask | additionalMask, QueryTriggerInteraction.Ignore);
        }

        public bool IsEmbedded(CharacterMainControl enemy)
        {
            if (enemy.Health != null && enemy.Health.Invincible) return false;
            // 巡检只查移动胶囊内部，贴着掩体开枪、武器或受击盒探出时不传送。
            CapsuleCollider body = enemy.GetComponent<CapsuleCollider>();
            Vector3 scale = enemy.transform.lossyScale;
            float radius = (body != null ? body.radius : 0.3f) * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
            return Overlaps(enemy.transform.position, radius * 0.8f, Mathf.Abs(scale.y) * 1.25f);
        }

        public bool IsIsolated(CharacterMainControl enemy, ref float nextRouteCheck)
        {
            // 集装箱内部有独立的可走面，躯干可能并未碰墙。只在久站且脚下有地面时查连通性。
            if (enemy.Health.Invincible) return false;
            Vector3 feet = enemy.transform.position;
            RaycastHit ground;
            if (!Physics.Raycast(feet + Vector3.up * 0.5f, Vector3.down, out ground, 1.5f,
                GameplayDataSettings.Layers.groundLayerMask, QueryTriggerInteraction.Ignore)) return false;

            Search search = new Search();
            return search.Prepare(this, enemy, 0f, 0f) && search.IsTrapped(ground.point, ref nextRouteCheck);
        }

        internal bool TryFindBoss(Vector3[] points, out Vector3 position)
        {
            Search search = new Search();
            position = Vector3.zero;
            return search.Prepare(this, null, SpawnPositionHelper.DefaultSafeDistance, BossSpacing)
                && search.TryMap(points, out position);
        }

        internal bool TryFindAffix(Vector3 preferred, out Vector3 position, Vector3? origin = null)
        {
            Search search = new Search { Origin = origin };
            position = Vector3.zero;
            return search.Prepare(this, null, 2.5f, AffixSpacing)
                && (search.TryPoint(preferred, out position) || search.TryNearby(preferred, out position));
        }

        internal bool TryBlink(CharacterMainControl enemy, Vector3 raw, out Vector3 position)
        {
            Search search = new Search();
            position = Vector3.zero;
            return search.Prepare(this, enemy, 1.1f, AffixSpacing) && search.TryPoint(raw, out position)
                && FlatSqr(position, raw) <= 1.5f * 1.5f;
        }

        public bool TryFindRecovery(CharacterMainControl enemy, Vector3 current, out Vector3 position)
        {
            Search search = new Search();
            position = Vector3.zero;
            if (!search.Prepare(this, enemy, 10f, AffixSpacing)) return false;
            // 先从墙边就近挪开。坠落、当前位置无法落脚或离玩家太近时再找地图点。
            search.Excluded = current;
            if (search.TryNearby(current, out position) && search.CanReturn(position)) return true;
            return search.TryMap(arena.GetCurrentSpawnPoints(), out position);
        }

        private bool Occupied(Vector3 point, CharacterMainControl self, float spacing)
        {
            float limit = spacing * spacing;
            for (int i = 0; i < Pending.Count; i++)
                if (FlatSqr(Pending[i], point) < limit) return true;

            if (TooClose(arena.CurrentBoss as CharacterMainControl, self, point, limit)) return true;
            var wave = arena.CurrentWaveBosses;
            for (int i = 0; i < wave.Count; i++)
                if (TooClose(wave[i] as CharacterMainControl, self, point, limit)) return true;

            ArenaTrials trials = ArenaTrials.Active;
            if (trials != null && trials.Arena == arena)
            {
                var foes = trials.Foes;
                for (int i = 0; i < foes.Count; i++)
                    if (TooClose(foes[i], self, point, limit)) return true;
            }
            return false;
        }

        private static bool TooClose(CharacterMainControl other, CharacterMainControl self, Vector3 point, float limit)
        {
            return other != null && other != self && (other.Health == null || !other.Health.IsDead)
                && FlatSqr(other.transform.position, point) < limit;
        }

        private struct Search
        {
            private SpawnPositionHelper.CombatPointSearch navigation;
            private Vector3 player;
            private float minDistance, spacing, radius, height;
            private ArenaBossPlacement placement;
            private CharacterMainControl self;
            private int barrierMask;
            internal Vector3? Excluded, Origin;

            internal bool Prepare(ArenaBossPlacement owner, CharacterMainControl enemy, float distance, float separation)
            {
                // 每次重试重新选活玩家。房主阵亡或脚下没有可用导航面时，仍可从队友所在区域进场。
                Vector3 origin = enemy != null ? enemy.transform.position : Origin.GetValueOrDefault();
                CharacterMainControl main = BossRushCoop.GetCombatTarget(IsFiniteRecoveryVector(origin) ? origin : Vector3.zero);
                if (!TryAnchor(main))
                {
                    if (!BossRushCoop.IsConnected) return false;
                    var players = BossRushCoop.Players;
                    CharacterMainControl fallback = null;
                    for (int i = 0; i < players.Count; i++)
                    {
                        var member = players[i];
                        if (member.IsAlive && member.Character != main && TryAnchor(member.Character))
                        {
                            fallback = member.Character;
                            break;
                        }
                    }
                    if (fallback == null) return false;
                    main = fallback;
                }
                placement = owner;
                self = enemy;
                minDistance = distance;
                spacing = separation;
                var movement = main.GetComponent<ECM2.CharacterMovement>();
                barrierMask = SolidMask;
                if (movement != null) barrierMask |= movement.collisionLayers;
                barrierMask &= ~GameplayDataSettings.Layers.groundLayerMask;
                // 预设生成前还不知道词缀与缩放，给大型首领预留更大的净空。
                radius = enemy == null ? 0.95f : DefaultRadius;
                height = enemy == null ? 2.35f : DefaultHeight;
                // 复位、闪现时按已套用词缀的实际受击胶囊扩大净空。
                if (enemy != null && enemy.mainDamageReceiver != null)
                {
                    var receiver = enemy.mainDamageReceiver.GetComponent<CapsuleCollider>();
                    if (receiver != null)
                    {
                        Vector3 scale = receiver.transform.lossyScale;
                        if (IsFiniteRecoveryVector(scale))
                        {
                            radius = Mathf.Max(radius, receiver.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z)) + 0.1f);
                            height = Mathf.Max(height, receiver.height * Mathf.Abs(scale.y));
                            spacing = Mathf.Max(spacing, radius + DefaultRadius);
                        }
                    }
                }
                return true;
            }

            private bool TryAnchor(CharacterMainControl character)
            {
                if (character == null) return false;
                player = character.transform.position;
                return IsFiniteRecoveryVector(player) && navigation.TryPrepare(player);
            }

            private bool TooCloseToPlayer(Vector3 point)
            {
                float limit = minDistance * minDistance;
                if (FlatSqr(point, player) < limit) return true;
                if (!BossRushCoop.IsConnected) return false;
                var players = BossRushCoop.Players;
                for (int i = 0; i < players.Count; i++)
                {
                    var member = players[i];
                    if (member.IsAlive && FlatSqr(point, member.Character.transform.position) < limit) return true;
                }
                return false;
            }

            private bool Blocked(Vector3 feet)
            {
                return Physics.Linecast(feet + Vector3.up, player + Vector3.up, barrierMask,
                    QueryTriggerInteraction.Ignore);
            }

            internal bool IsTrapped(Vector3 feet, ref float nextRouteCheck)
            {
                Vector3 resolved;
                if (!navigation.TryResolve(feet, out resolved)) return true;
                if (!Blocked(feet)) return false;
                if (!HasExit(feet)) return true;
                // 空气墙可能横穿同一导航区。只在久站且被遮挡时验整条路，避免逐帧同步寻路。
                if (Time.time < nextRouteCheck) return false;
                nextRouteCheck = Time.time + 10f;
                return !FieldAdventureRoute.IsWalkable(feet, player);
            }

            internal bool CanReturn(Vector3 position)
            {
                Vector3 feet = position - Vector3.up * SpawnPositionHelper.DefaultLiftOffset;
                return !Blocked(feet) || FieldAdventureRoute.IsWalkable(feet, player);
            }

            internal bool TryPoint(Vector3 raw, out Vector3 position)
            {
                position = Vector3.zero;
                Vector3 nav;
                if (!IsFiniteRecoveryVector(raw) || !navigation.TryResolve(raw, out nav) || !IsFiniteRecoveryVector(nav))
                    return false;

                // A* 会把墙内坐标拉到走道边缘。必须在吸附后的 XYZ 重新验地面、间距和整段身体。
                nav.y -= SpawnPositionHelper.DefaultLiftOffset;
                if (TooCloseToPlayer(nav) ||
                    (Excluded.HasValue && FlatSqr(nav, Excluded.Value) < 1f) ||
                    placement.Occupied(nav, self, spacing)) return false;

                RaycastHit hit;
                if (!Physics.Raycast(nav + Vector3.up * 0.6f, Vector3.down, out hit, 1.2f,
                    GameplayDataSettings.Layers.groundLayerMask, QueryTriggerInteraction.Ignore) ||
                    !IsFiniteRecoveryVector(hit.point) || hit.normal.y < 0.7f ||
                    Mathf.Abs(hit.point.y - nav.y) > 0.45f || Overlaps(hit.point, radius, height, barrierMask)) return false;
                // 随从与分裂体不能隔墙落在另一间房，优先换到来源这一侧。
                if (Origin.HasValue && (!IsFiniteRecoveryVector(Origin.Value) ||
                    Physics.Linecast(Origin.Value + Vector3.up, hit.point + Vector3.up, barrierMask,
                        QueryTriggerInteraction.Ignore))) return false;
                if (!HasExit(hit.point)) return false;
                position = hit.point + Vector3.up * SpawnPositionHelper.DefaultLiftOffset;
                return true;
            }

            // 同一导航区内也可能有关闭的门或空气墙。至少要能从落点走到两米外的导航面。
            private bool HasExit(Vector3 feet)
            {
                Vector3 bottom = feet + Vector3.up * 0.57f;
                Vector3 top = feet + Vector3.up * 1.24f;
                for (int i = 0; i < 8; i++)
                {
                    float angle = i * (Mathf.PI / 4f);
                    Vector3 dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                    if (Physics.CapsuleCast(bottom, top, 0.4f, dir, 2f, barrierMask, QueryTriggerInteraction.Ignore))
                        continue;
                    Vector3 dest = feet + dir * 2f, exit;
                    if (navigation.TryResolve(dest, out exit) && FlatSqr(exit, dest) <= 0.5f * 0.5f &&
                        Mathf.Abs(exit.y - SpawnPositionHelper.DefaultLiftOffset - feet.y) <= 0.6f) return true;
                }
                return false;
            }

            internal bool TryNearby(Vector3 center, out Vector3 position)
            {
                return TryRing(center, 2f, 8, out position) || TryRing(center, 4f, 12, out position);
            }

            private bool TryRing(Vector3 center, float distance, int samples, out Vector3 position)
            {
                for (int i = 0; i < samples; i++)
                {
                    float angle = i * (2f * Mathf.PI / samples);
                    Vector3 raw = center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance;
                    if (TryPoint(raw, out position)) return true;
                }
                position = Vector3.zero;
                return false;
            }

            // 附近有其它进场方向时，避免三个首领挤在一条通道。窄图仍允许同向进场。
            private float CrowdCost(Vector3 point, Vector3 other, float distance)
            {
                float gap = Mathf.Sqrt(FlatSqr(point, other));
                float cost = Mathf.Max(0f, 9f - gap);
                Vector3 a = point - player, b = other - player;
                float length = Mathf.Sqrt(b.x * b.x + b.z * b.z);
                if (length < 1f) return cost;
                float cosine = (a.x * b.x + a.z * b.z) / (distance * length);
                return cost + Mathf.Max(0f, cosine - 0.7f) * 16f;
            }

            private float Score(Vector3 point)
            {
                float distance = Mathf.Sqrt(FlatSqr(point, player));
                if (self != null) return distance;
                float cost = 0f;
                for (int i = 0; i < placement.Pending.Count; i++)
                    cost = Mathf.Max(cost, CrowdCost(point, placement.Pending[i], distance));
                var bosses = placement.arena.CurrentWaveBosses;
                for (int i = 0; i < bosses.Count; i++)
                {
                    var boss = bosses[i] as CharacterMainControl;
                    if (boss != null && (boss.Health == null || !boss.Health.IsDead))
                        cost = Mathf.Max(cost, CrowdCost(point, boss.transform.position, distance));
                }
                return distance + cost;
            }

            internal bool TryMap(Vector3[] points, out Vector3 position)
            {
                float best = float.MaxValue;
                position = Vector3.zero;
                if (points != null)
                {
                    for (int i = 0; i < points.Length; i++)
                    {
                        // 导航最多水平吸附 2 米。只跳过吸附后仍不可能更优的点。
                        if (best < float.MaxValue && FlatSqr(points[i], player) >= (best + 2f) * (best + 2f)) continue;
                        Vector3 candidate;
                        if (!TryPoint(points[i], out candidate)) continue;
                        float score = Score(candidate);
                        if (score >= best) continue;
                        best = score;
                        position = candidate;
                    }
                }
                return best < float.MaxValue || TryRing(player, 17f, 16, out position)
                    || TryRing(player, 23f, 16, out position);
            }
        }
    }
}
