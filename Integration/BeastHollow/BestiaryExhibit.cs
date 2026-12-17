// ============================================================================
// BestiaryExhibit.cs - 只看样子的百兽：停 AI、无敌、不掉箱、不进百兽志这一趟的名额与计数
// ============================================================================
// 地底百兽厅与 Dev 测试台的陈列共用这一份造法：克隆 preset 走正式的 Tune / Adopt，外观与场上那只逐件相同。
// 克隆交给 BestiaryMember.Preset 持有，角色销毁时一起收；失败时这里自己收干净。每帧动态由调用方驱动（Frame）。
// ============================================================================

using System;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace BossRush
{
    internal sealed class BestiaryExhibit
    {
        internal BestiaryFamily Family;
        internal CharacterMainControl Character;
        internal BestiaryBody Body;
        /// <summary>没摆出来的原因；摆出来了是 null。</summary>
        internal string Error;
        /// <summary>原地动态出过错就停在当前姿势（身体留着，收起时照常撤）。</summary>
        internal bool Still;

        internal static async UniTask<BestiaryExhibit> Create(BestiaryFamily family, Vector3 position, Vector3 facing, int scene, bool bar, Func<bool> cancelled)
        {
            var result = new BestiaryExhibit { Family = family };
            CharacterRandomPreset source = null;
            foreach (string name in family.Bases)
            {
                source = BestiaryData.OfficialPreset(name);
                if (source != null) break;
            }
            if (source == null) { result.Error = "no_base"; return result; }
            CharacterRandomPreset clone = UnityEngine.Object.Instantiate(source);
            CharacterMainControl created = null;
            bool kept = false;
            try
            {
                clone.name = source.name + "(Clone) BossRush_BestiaryExhibit_" + family.Id;
                clone.setActiveByPlayerDistance = false;
                clone.dropBoxOnDead = false;
                BestiaryActors.Tune(clone, family);
                if (!bar)
                {
                    clone.showHealthBar = false;
                    clone.showName = false;
                }
                created = await clone.CreateCharacterAsync(position, facing, scene, null, false);
                if (cancelled != null && cancelled()) { result.Error = "closed"; return result; }
                if (created == null || created.Health == null) { result.Error = "create_failed"; return result; }
                SpawnedEnemyActivationHelper.ReleaseFromPlayerDistanceSleep(created);
                BestiaryMember member = BestiaryActors.Adopt(created, family);
                if (member == null) { result.Error = "adopt_failed"; return result; }
                EclipseBloomBoss.StopVanillaAI(created);
                created.Health.SetInvincible(true);
                if (family.Body != BestiaryBodyKind.None)
                {
                    string reason;
                    result.Body = BestiaryBody.Attach(created, family, out reason);
                    if (result.Body == null) { result.Error = "body: " + reason; return result; }
                }
                member.Preset = clone;
                clone = null;
                result.Character = created;
                kept = true;
                return result;
            }
            finally
            {
                if (!kept && created != null)
                {
                    created.gameObject.SetActive(false);
                    UnityEngine.Object.Destroy(created.gameObject);
                }
                if (clone != null) UnityEngine.Object.Destroy(clone, created != null ? 0.1f : 0f);
            }
        }

        /// <summary>原地待着的动态：自制身体平时由巢穴与事件驱动，陈列的这里补上。没有身体的由官方动画自己动。</summary>
        internal void Frame(float now, float dt)
        {
            if (Body == null || Still || !Body.Alive || Character == null) return;
            try { Body.Frame(now, dt, false, 0f); }
            catch (Exception e)
            {
                Still = true;
                Debug.LogWarning(BestiaryData.LogPrefix + "陈列的原地动态停了 " + Family.Id + "：" + e.Message);
            }
        }

        internal void Dispose()
        {
            if (Body != null) Body.Dispose();
            Body = null;
            if (Character == null) return;
            Character.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(Character.gameObject);
            Character = null;
        }
    }
}
