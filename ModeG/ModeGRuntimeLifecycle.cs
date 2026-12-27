using System;
using System.Collections.Generic;

namespace BossRush
{
    internal sealed partial class ModeGRuntimeModule
    {
        private void SubscribePlayerDeath()
        {
            if (_playerDeadSubscribed) return;
            try
            {
                Health.OnDead += HandlePlayerDeadEvent;
                _playerDeadSubscribed = true;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ModeG] [WARNING] 玩家死亡订阅失败: " + e.Message);
            }
        }

        private void UnsubscribePlayerDeath()
        {
            if (!_playerDeadSubscribed) return;
            try { Health.OnDead -= HandlePlayerDeadEvent; } catch { /* no-throw cleanup */ }
            _playerDeadSubscribed = false;
        }

        /// <summary>场上恰好只有一只登记在册的 Boss 时返回它，否则 null。用自己的表，不借共用的暂存表：这是事件回调，可能落在别处正在遍历的当口。</summary>
        private CharacterMainControl SoleCoopBoss()
        {
            if (_state == null || _state.TrackedBossCount != 1) return null;
            List<CharacterMainControl> bosses = new List<CharacterMainControl>(1);
            _state.CollectTrackedBosses(bosses);
            return bosses.Count == 1 ? bosses[0] : null;
        }

        private void HandlePlayerDeadEvent(Health health, DamageInfo info)
        {
            try
            {
                if (_state == null || _ended || !CheckCoopAsset()) return;
                if (CoopRunWasClient)
                {
                    // 原生把伤害转到本人机器结算，房主那边不会替客机响 OnDead，等收据等不到。
                    // 路由只认本机主角，End 之后房主迟到的收据只确认不再记账；准入前的死亡由 DriveCoopGuest 补。
                    // 房主转来的 Boss 伤害在客机上不带攻击者（原生只转数值），宿敌归因会落空：场上只有一只 Boss 时算到它头上。
                    // 多只同场认不出是谁，仍只记败北。info 是按值传进来的，改它不影响别的订阅者。
                    if (coopAdmissionReady && info.fromCharacter == null) info.fromCharacter = SoleCoopBoss();
                    if (coopAdmissionReady) ModeGDeathRouting.HandlePlayerDeath(this, health, info);
                    return;
                }
                if (BossRushCoop.IsHost) ModeGEntryRuntime.PublishCoopPlayerDeath(health, info);
                CharacterMainControl main = CharacterMainControl.Main;
                if (main == null || !ReferenceEquals(health, main.Health)) return;
                ModeGDeathRouting.HandlePlayerDeath(this, health, info);
            }
            catch { /* no-throw event boundary */ }
        }

        private static void DestroyBoss(CharacterMainControl boss)
        {
            try
            {
                if (boss != null && boss.gameObject != null)
                {
                    UnityEngine.Object.Destroy(boss.gameObject);
                }
            }
            catch { /* no-throw cleanup */ }
        }
    }
}
