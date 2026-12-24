// ============================================================================
// StormShell.cs - 岚君和三只岚使借来管血条的那只官方角色
// ============================================================================
// 照沙暴冠军那条路：复制底模 preset、卸武器、停掉原来的 AI。它自己不站地面、不挡路、看不见，位置由各自的身体每帧摆。
// 借到一半出错，这里自己收干净再抛出去；借到手以后由拿到它的一方负责（Discard 或交给控制器）。
// ============================================================================

using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using ItemStatsSystem;
using ItemStatsSystem.Items;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRush
{
    internal sealed class StormShell
    {
        internal CharacterMainControl Boss { get; private set; }
        internal CharacterRandomPreset Preset { get; private set; }

        /// <summary>still 问「还在不在这一趟里」：不在就当没来过（OperationCanceledException）。</summary>
        internal static async UniTask<StormShell> BorrowAsync(string presetName, string nameKey, Vector3 at, float health, Func<bool> still, bool standby = false)
        {
            var shell = new StormShell();
            try
            {
                CharacterRandomPreset source = FindBase();
                if (source == null) throw new InvalidOperationException("storm_base_preset_unavailable");
                CharacterRandomPreset preset = shell.Preset = UnityEngine.Object.Instantiate(source);
                preset.name = presetName;
                preset.nameKey = nameKey;
                preset.isBoss = true;
                preset.showName = true;
                preset.showHealthBar = !standby;
                preset.hasSkill = false;
                preset.skillPfb = null;
                preset.specialAttachmentBases = new List<AISpecialAttachmentBase>();   // 底模带着一张整屏红调色，不摘掉整个画面都是红的
                preset.defaultWeaponOut = false;
                CharacterMainControl boss = shell.Boss = await preset.CreateCharacterAsync(at, Vector3.back, SceneManager.GetActiveScene().buildIndex, null, false);
                if (boss == null || boss.Health == null || boss.CharacterItem == null) throw new InvalidOperationException("storm_character_unavailable");
                if (!still()) throw new OperationCanceledException();
                new BossAIController(boss, presetName).Pause();
                SandstormChampionBoss.StopVanillaAI(boss);
                Disarm(boss);
                boss.gameObject.name = presetName;
                boss.characterPreset = preset;
                boss.isBossCharacter = true;
                boss.dropBoxOnDead = false;
                if (BossRushEagerReflectionCache.CharacterRandomPreset_CharacterIconType != null)
                    BossRushEagerReflectionCache.CharacterRandomPreset_CharacterIconType.SetValue(preset, CharacterIconTypes.boss);
                if (!Team.IsEnemy(Teams.player, boss.Team)) boss.SetTeam(Teams.wolf);
                Stat life = boss.CharacterItem.GetStat("MaxHealth");
                if (life == null) throw new InvalidOperationException("storm_health_stat_unavailable");
                life.BaseValue = health;
                boss.Health.SetHealth(boss.Health.MaxHealth);
                await UniTask.Yield();
                if (!still()) throw new OperationCanceledException();
                boss.gameObject.SetActive(!standby);
                if (!standby) SpawnedEnemyActivationHelper.ReleaseFromPlayerDistanceSleep(boss);
                return shell;
            }
            catch
            {
                shell.Discard();
                throw;
            }
        }

        internal void Activate(Vector3 at)
        {
            Boss.Health.SetInvincible(true);
            if (Boss.movementControl != null) Boss.movementControl.enabled = false;
            Boss.transform.position = at;
            Boss.gameObject.SetActive(true);
            SpawnedEnemyActivationHelper.ReleaseFromPlayerDistanceSleep(Boss);
        }

        internal void ShowHealth()
        {
            if (Boss == null || Boss.Health == null) return;
            Preset.showHealthBar = true;
            Boss.Health.showHealthBar = true;
            Boss.Health.RequestHealthBar();
        }

        internal void Discard()
        {
            if (Boss != null) UnityEngine.Object.Destroy(Boss.gameObject);
            if (Preset != null) UnityEngine.Object.Destroy(Preset);
        }

        private static void Disarm(CharacterMainControl boss)
        {
            if (boss.CurrentAction != null) boss.CurrentAction.StopAction();
            boss.CancleSkill();
            boss.Trigger(false, false, true);
            boss.ChangeHoldItem(null);
            Slot[] slots = { boss.PrimWeaponSlot(), boss.SecWeaponSlot(), boss.MeleeWeaponSlot() };
            for (int i = 0; i < slots.Length; i++)
            {
                Item weapon = slots[i] != null && slots[i].Content != null ? slots[i].Unplug() : null;
                if (weapon != null) weapon.DestroyTree();
            }
        }

        // 同一趟多次摇铃时复用官方底模。只留弱引用，切图后允许 Unity 卸载原资源。
        private static WeakReference<CharacterRandomPreset> lastBase;
        private static CharacterRandomPreset FindBase()
        {
            CharacterRandomPreset known;
            if (lastBase != null && lastBase.TryGetTarget(out known) && known != null) return known;
            CharacterRandomPreset[] presets = Resources.FindObjectsOfTypeAll<CharacterRandomPreset>();
            foreach (string key in SandstormChampionConfig.BasePresetNames)
                foreach (CharacterRandomPreset preset in presets)
                    if (preset != null && preset.nameKey == key)
                    {
                        lastBase = new WeakReference<CharacterRandomPreset>(preset);
                        return preset;
                    }
            return null;
        }
    }
}
