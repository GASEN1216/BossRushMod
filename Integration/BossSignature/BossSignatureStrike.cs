// ============================================================================
// BossSignatureStrike.cs - 三只自定义 Boss 招牌打法的共用落刀口：只打玩家、翻滚能穿、必杀不看护甲
// ============================================================================
// 数值与几何在 BossSignatureRules；这里只碰角色。伤害一律走玩家自己的 DamageReceiver（官方受击表现、
// 受伤前缀里的岚潮技能 ×2 都在那条路上），没有接收体时才直接落到 Health。
// ============================================================================

using System;
using Duckov.Utilities;
using UnityEngine;

namespace BossRush
{
    internal static class BossSignatureStrike
    {
        /// <summary>
        /// 招牌打法这会儿能不能用：联机房间里不能（独立联机版，同步主线 2.9.0 时定）。
        /// 这些招的演出是出招那台机器上的本地舞台，落刀和拖拽只认本机主角：别的玩家看不到起手、也不在判定里，
        /// 房主却要一个人面对更狠的 Boss。所以房间里三只 Boss 一律走老打法（和鸭王杯里 Boss 互打同一条路），
        /// 岚使、岚化巢穴主的新招、岚化首领的风刃、流沙葬也看这一个开关不出场。
        /// </summary>
        internal static bool Available { get { return !BossRushCoop.IsConnected; } }

        /// <summary>这个目标是不是主角本人、还活着：新招和新伤害只对他用。联机房间里一律不是（见 Available）。</summary>
        internal static bool IsPlayer(CharacterMainControl target)
        {
            return Available && target != null && ReferenceEquals(target, CharacterMainControl.Main) && target.Health != null && !target.Health.IsDead;
        }

        /// <summary>Boss 在不在画面里：看不见它起手就不放必杀。</summary>
        internal static bool InView(CharacterMainControl boss)
        {
            GameCamera camera = GameCamera.Instance;
            if (boss == null || camera == null || camera.renderCamera == null) return false;
            Vector3 view = camera.renderCamera.WorldToViewportPoint(boss.transform.position + Vector3.up);
            return view.z > 0f && view.x > 0.03f && view.x < 0.97f && view.y > 0.03f && view.y < 0.97f;
        }

        /// <summary>两点之间有没有挡着：墙总是挡，halfCover 时半人高的掩体也挡。</summary>
        internal static bool Blocked(Vector3 from, Vector3 to, bool halfCover)
        {
            int mask = GameplayDataSettings.Layers.wallLayerMask;
            if (halfCover) mask |= GameplayDataSettings.Layers.halfObsticleLayer;
            return mask != 0 && Physics.Linecast(from, to, mask, QueryTriggerInteraction.Ignore);
        }

        /// <summary>必杀落到主角身上：不看护甲、不看难度、不看抗性。翻滚中跳过。返回这一下有没有打中。</summary>
        internal static bool Ultimate(CharacterMainControl boss, float share, Vector3 from)
        {
            CharacterMainControl player = CharacterMainControl.Main;
            if (boss == null || !IsPlayer(player) || BossSkillDamageRules.IsDodging(player)) return false;
            DamageInfo info = Info(boss, player, from);
            info.damageValue = BossSignatureRules.UltimateDamage(player.Health.MaxHealth, share, player.Health.ElementFactor(ElementTypes.physics));
            info.ignoreArmor = true;
            info.ignoreDifficulty = true;
            return Send(player, info);
        }

        /// <summary>重招落到主角身上：吃护甲、吃难度；scale 是 Boss 当前倍率相对基线的比值。</summary>
        internal static bool Heavy(CharacterMainControl boss, float damage, float scale, Vector3 from, float armorPiercing = 0f)
        {
            CharacterMainControl player = CharacterMainControl.Main;
            if (boss == null || !IsPlayer(player) || BossSkillDamageRules.IsDodging(player)) return false;
            DamageInfo info = Info(boss, player, from);
            info.damageValue = damage * scale;
            info.armorPiercing = armorPiercing;
            return Send(player, info);
        }

        private static DamageInfo Info(CharacterMainControl boss, CharacterMainControl player, Vector3 from)
        {
            DamageInfo info = new DamageInfo(boss);
            info.damageType = DamageTypes.normal;
            info.damagePoint = player.transform.position + Vector3.up;
            Vector3 away = player.transform.position - from;
            away.y = 0f;
            info.damageNormal = away.sqrMagnitude > 1e-4f ? away.normalized : Vector3.up;
            info.AddElementFactor(ElementTypes.physics, 1f);
            return info;
        }

        private static bool Send(CharacterMainControl player, DamageInfo info)
        {
            try
            {
                if (player.mainDamageReceiver != null) return player.mainDamageReceiver.Hurt(info);
                player.Health.Hurt(info);
                return true;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[BossSignature] [WARNING] 落刀失败: " + e.Message);
                return false;
            }
        }

        /// <summary>往一处吸：每帧调一次。主角自己的走动照算（own 是脚下还剩几成力气），再叠一股拖力；翻滚时不拖。</summary>
        internal static void Drag(CharacterMainControl player, Vector3 pull, float own = 1f)
        {
            if (!IsPlayer(player) || player.Dashing || player.movementControl == null) return;
            try
            {
                Vector3 walk = Vector3.ClampMagnitude(player.movementControl.MoveInput, 1f) * (own * (player.Running ? player.CharacterRunSpeed : player.CharacterWalkSpeed));
                pull.y = walk.y = 0f;
                player.SetForceMoveVelocity(walk + pull);
            }
            catch (Exception e) { ModBehaviour.DevLog("[BossSignature] [WARNING] 拖拽失败: " + e.Message); }
        }

        /// <summary>被重招带一下：往外推开一小段。</summary>
        internal static void Push(CharacterMainControl target, Vector3 from, float speed)
        {
            if (target == null) return;
            Vector3 away = target.transform.position - from;
            away.y = 0f;
            if (away.sqrMagnitude < 1e-4f) return;
            try { target.SetForceMoveVelocity(away.normalized * speed); }
            catch (Exception e) { ModBehaviour.DevLog("[BossSignature] [WARNING] 推开失败: " + e.Message); }
        }
    }
}
