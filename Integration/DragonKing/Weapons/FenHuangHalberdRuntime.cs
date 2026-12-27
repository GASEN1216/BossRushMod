using System.Collections.Generic;
using Duckov.Utilities;
using HarmonyLib;
using UnityEngine;

namespace BossRush
{
    internal static class FenHuangHalberdRuntime
    {
        private const float AimEpsilonSqr = 0.001f;
        private const float PreviewOriginHeight = 1.1f;
        private const float GroundSampleHeight = 8f;
        private const float GroundRayDistance = 30f;
        private const float LeapArcHeight = 3.5f;

        private static int? cachedGroundMask;
        private static int? cachedWallMask;
        private static int? cachedPreviewObstacleMask;
        private static int? cachedDamageReceiverMask;

        public static bool IsHoldingHalberd(CharacterMainControl character)
        {
            if (character == null)
            {
                return false;
            }

            ItemAgent_MeleeWeapon melee = character.GetMeleeWeapon();
            if (melee != null && melee.Item != null && melee.Item.TypeID == FenHuangHalberdIds.WeaponTypeId)
            {
                return true;
            }

            DuckovItemAgent holdItemAgent = character.CurrentHoldItemAgent;
            return holdItemAgent != null &&
                   holdItemAgent.Item != null &&
                   holdItemAgent.Item.TypeID == FenHuangHalberdIds.WeaponTypeId;
        }

        public static bool EnsureDragonKingAssetsLoaded()
        {
            // 预览和技能入口只查询就绪状态，不抢占尚未完成的异步资源请求。
            return DragonKingAssetManager.IsLoaded;
        }

        public static Vector3 GetPreviewOrigin(CharacterMainControl character)
        {
            if (character == null)
            {
                return Vector3.zero;
            }

            if (character.CurrentUsingAimSocket != null)
            {
                return character.CurrentUsingAimSocket.position;
            }

            if (character.characterModel != null)
            {
                if (character.characterModel.MeleeWeaponSocket != null)
                {
                    return character.characterModel.MeleeWeaponSocket.position;
                }

                if (character.characterModel.RightHandSocket != null)
                {
                    return character.characterModel.RightHandSocket.position;
                }
            }

            return character.transform.position + Vector3.up * PreviewOriginHeight;
        }

        /// <summary>
        /// 获取角色当前瞄准方向上的目标位置，不限制距离，允许跳到屏幕任意位置。
        /// </summary>
        public static Vector3 GetAimPoint(CharacterMainControl character)
        {
            if (character == null)
            {
                return Vector3.zero;
            }

            Vector3 origin = character.transform.position;
            Vector3 aimPoint = character.GetCurrentAimPoint();
            Vector3 flatDirection = aimPoint - origin;
            flatDirection.y = 0f;

            if (flatDirection.sqrMagnitude < AimEpsilonSqr)
            {
                flatDirection = character.CurrentAimDirection;
                flatDirection.y = 0f;
            }

            if (flatDirection.sqrMagnitude < AimEpsilonSqr)
            {
                flatDirection = character.transform.forward;
                flatDirection.y = 0f;
            }

            flatDirection.Normalize();

            Vector3 aimDistanceDelta = aimPoint - origin;
            aimDistanceDelta.y = 0f;
            float distance = Mathf.Sqrt(aimDistanceDelta.sqrMagnitude);

            Vector3 result = origin + flatDirection * distance;
            result.y = aimPoint.y;
            return result;
        }



        public static Vector3 SnapToGround(Vector3 position, float fallbackY)
        {
            RaycastHit hit;
            Vector3 sample = position + Vector3.up * GroundSampleHeight;

            if (Physics.Raycast(sample, Vector3.down, out hit, GroundRayDistance, GroundLayerMask))
            {
                return hit.point;
            }

            position.y = fallbackY;
            return position;
        }

        public static void FillTrajectory(Vector3[] points, Vector3 start, Vector3 target)
        {
            if (points == null || points.Length == 0)
            {
                return;
            }

            int lastIndex = points.Length - 1;
            for (int i = 0; i <= lastIndex; i++)
            {
                float t = lastIndex > 0 ? (float)i / lastIndex : 1f;
                points[i] = EvaluateTrajectoryPoint(start, target, t);
            }
        }

        public static Vector3 EvaluateTrajectoryPoint(Vector3 start, Vector3 target, float t)
        {
            Vector3 startFlat = start;
            startFlat.y = 0f;
            Vector3 targetFlat = target;
            targetFlat.y = 0f;

            Vector3 currentFlat = Vector3.Lerp(startFlat, targetFlat, Mathf.Clamp01(t));
            float baseHeight = Mathf.Lerp(start.y, target.y, Mathf.Clamp01(t));
            float jumpOffset = Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI) * LeapArcHeight;
            return currentFlat + Vector3.up * (baseHeight + jumpOffset);
        }

        public static DamageReceiver TryGetDamageReceiver(Component source)
        {
            if (source == null)
            {
                return null;
            }

            DamageReceiver receiver = source.GetComponent<DamageReceiver>();
            if (receiver != null)
            {
                return receiver;
            }

            receiver = source.GetComponentInParent<DamageReceiver>();
            if (receiver != null)
            {
                return receiver;
            }

            return source.GetComponentInChildren<DamageReceiver>();
        }

        public static int GroundLayerMask
        {
            get
            {
                if (!cachedGroundMask.HasValue)
                {
                    try
                    {
                        cachedGroundMask = GameplayDataSettings.Layers.groundLayerMask;
                    }
                    catch
                    {
                        cachedGroundMask = LayerMask.GetMask("Ground", "Default");
                    }
                }

                return cachedGroundMask.Value;
            }
        }

        public static int WallLayerMask
        {
            get
            {
                if (!cachedWallMask.HasValue)
                {
                    try
                    {
                        cachedWallMask = GameplayDataSettings.Layers.wallLayerMask;
                    }
                    catch
                    {
                        cachedWallMask = LayerMask.GetMask("Wall");
                    }
                }

                return cachedWallMask.Value;
            }
        }

        public static int PreviewObstacleLayerMask
        {
            get
            {
                if (!cachedPreviewObstacleMask.HasValue)
                {
                    try
                    {
                        cachedPreviewObstacleMask = GameplayDataSettings.Layers.wallLayerMask |
                                                    GameplayDataSettings.Layers.fowBlockLayers;
                    }
                    catch
                    {
                        cachedPreviewObstacleMask = LayerMask.GetMask("Wall", "Default");
                    }
                }

                return cachedPreviewObstacleMask.Value;
            }
        }

        public static int DamageReceiverLayerMask
        {
            get
            {
                if (!cachedDamageReceiverMask.HasValue)
                {
                    try
                    {
                        cachedDamageReceiverMask = GameplayDataSettings.Layers.damageReceiverLayerMask;
                    }
                    catch
                    {
                        cachedDamageReceiverMask = ~0;
                    }
                }

                return cachedDamageReceiverMask.Value;
            }
        }
    }

    /// <summary>
    /// 联机客机：断界戟和龙铳打中敌人那一刻先记一笔（戟记连招段数，铳记弹丸标记），等房主回执到了再按先后领回来用。
    /// 回执要一个网络往返，那时连招可能已经推进到下一段；回执里也不带龙铳写在 buffChance 里的标记。
    /// 单机与房主不记。对不上回执的（房主没认这一下）过时作废。
    /// </summary>
    internal static class DragonWeaponPendingHits
    {
        private const int MostStrikes = 64;
        private const float KeepSeconds = 1.5f;

        private struct Strike
        {
            public Health Target;
            public int WeaponId;
            public float Tag;
            public float At;
        }

        private static readonly List<Strike> strikes = new List<Strike>();

        internal static void Note(Health target, int weaponId, float tag)
        {
            float now = Time.unscaledTime;
            while (strikes.Count > 0 && (strikes.Count >= MostStrikes || now - strikes[0].At > KeepSeconds))
            {
                strikes.RemoveAt(0);
            }

            strikes.Add(new Strike { Target = target, WeaponId = weaponId, Tag = tag, At = now });
        }

        internal static bool TryTake(Health target, int weaponId, out float tag)
        {
            tag = -1f;
            float now = Time.unscaledTime;
            for (int i = 0; i < strikes.Count; i++)
            {
                Strike strike = strikes[i];
                if (strike.WeaponId != weaponId || !ReferenceEquals(strike.Target, target) || now - strike.At > KeepSeconds)
                {
                    continue;
                }

                tag = strike.Tag;
                strikes.RemoveAt(i);
                return true;
            }

            return false;
        }

        internal static void Clear()
        {
            strikes.Clear();
        }
    }

    /// <summary>
    /// 客机上所有命中（官方弹丸、自定义弹丸、范围伤害、挥砍）都经过受击体，在这里统一记账。
    /// 只看不改；不是联机客机时第一句就返回。
    /// </summary>
    [BossRushAlwaysOn("武器命中与护盾伤害来源跟随已获得的装备")]
    [HarmonyPatch(typeof(DamageReceiver), nameof(DamageReceiver.Hurt), new System.Type[] { typeof(DamageInfo) })]
    internal static class DragonWeaponPendingHitPatch
    {
        [HarmonyPrefix]
        private static void Prefix(DamageReceiver __instance, DamageInfo damageInfo)
        {
            if (!BossRushCoop.IsClient || damageInfo.isFromBuffOrEffect)
            {
                return;
            }

            int weaponId = damageInfo.fromWeaponItemID;
            bool halberd = weaponId == FenHuangHalberdIds.WeaponTypeId;
            if (!halberd && (weaponId != DragonKingBossGunConfig.WeaponTypeId || damageInfo.isExplosion))
            {
                return;
            }

            Health health = __instance.health;
            CharacterMainControl attacker = damageInfo.fromCharacter;
            if (health == null || health.IsDead || attacker == null || attacker != CharacterMainControl.Main)
            {
                return;
            }

            // 没有联机编号的（只在本机有的东西）照原样在本机结算，Health.OnHurt 会响，不用记
            CharacterMainControl target = health.TryGetCharacter();
            if (target == null || BossRushCoop.GetAiId(target) == 0)
            {
                return;
            }

            float tag = damageInfo.buffChance;
            if (halberd)
            {
                FenHuangComboManager combo = FenHuangComboManager.Instance;
                tag = combo != null ? combo.ClaimClientStrike(attacker, health) : -1f;
            }

            DragonWeaponPendingHits.Note(health, weaponId, tag);
        }
    }
}
