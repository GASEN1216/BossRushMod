using System;
using System.Collections;
using System.Collections.Generic;
using Duckov.Utilities;
using HarmonyLib;
using ItemStatsSystem;
using NodeCanvas.Tasks.Actions;
using UnityEngine;

namespace BossRush
{
    internal static partial class MyriadItemRuntime
    {
        private static readonly Dictionary<int,float> bell = new Dictionary<int,float>();
        private static MyriadPaperDouble decoy;
        private static float decoyUntil, decoyReady;

        static partial void PassiveChanged(int lost)
        {
            if ((lost & Flag(BossRushItemIds.MyriadEaveBell)) != 0) bell.Clear();
            if ((lost & Flag(BossRushItemIds.MyriadLanternReel)) != 0) RemoveDecoy();
            if ((lost & Flag(BossRushItemIds.MyriadHundredDrawers)) != 0) SplitMedicine();
            if (!MyriadPaperDouble.Drawn && Has(BossRushItemIds.MyriadLanternReel)) Later(DrawFaces());
        }

        // 纸人的三张脸戴上走马灯才描，每帧两行，几秒描完。
        private static IEnumerator DrawFaces()
        {
            while (!MyriadPaperDouble.Drawn && Has(BossRushItemIds.MyriadLanternReel))
            {
                MyriadPaperDouble.Draw(2);
                yield return null;
            }
        }

        static partial void ClearPassive()
        {
            bell.Clear();
            RemoveDecoy();
            decoyReady = 0;
        }

        internal static bool Defend(DamageReceiver victim, ref DamageInfo info)
        {
            if (equipped == 0 || !player || victim.health != player.Health || info.damageValue <= 0 ||
                victim.IsDead || !LevelManager.Instance || player != CharacterMainControl.Main) return true;
            bool paper = Has(BossRushItemIds.MyriadPaperCoat);
            bool stud = Has(BossRushItemIds.MyriadStuddedHelm);
            if (!paper && !stud) return true;
            bool shot = false;
            if (!info.isExplosion && !info.isFromBuffOrEffect && info.fromCharacter != player && info.fromWeaponItemID > 0)
            {
                Item weapon = ItemAssetsCollection.GetPrefab(info.fromWeaponItemID);
                shot = weapon && weapon.GetComponent<ItemSetting_Gun>();
            }
            if (paper && player.GetArmorItem() && player.GetArmorItem().Durability > 0 && coat.Combat(Time.time,shot))
            {
                // 这一枪没伤着人，得让他听见、看见是纸衣替他挨的。
                Vector3 chest = player.transform.position + Vector3.up * .95f;
                Vector3 back = info.fromCharacter ? chest - info.fromCharacter.transform.position : -player.CurrentAimDirection;
                GearCue("P13", chest);
                GearSpark(true, chest, StormArmsCombat.Flat(back).normalized);
                return false;
            }
            if (shot && stud && player.GetHelmatItem() && player.GetHelmatItem().Durability > 0 &&
                Physics.Raycast(player.transform.position + Vector3.up, -StormArmsCombat.Flat(player.CurrentAimDirection),
                    2.4f, GameplayDataSettings.Layers.wallLayerMask, QueryTriggerInteraction.Ignore))
                info.damageValue *= MyriadGearRules.HelmScale;
            return true;
        }

        // 自己发力的位移先打个招呼，千斤坠就放这一下过去。只认同一帧里紧跟着的那一次。
        private static CharacterMainControl striding;
        private static int strideFrame = -1;
        internal static void Stride(CharacterMainControl who)
        {
            striding = who;
            strideFrame = Time.frameCount;
        }

        internal static bool TakeStride(CharacterMainControl who)
        {
            bool own = who && striding == who && strideFrame == Time.frameCount;
            striding = null;
            return own;
        }

        internal static bool Immovable(Movement motion)
        {
            return Has(BossRushItemIds.MyriadDeadweight) && player.movementControl == motion && !player.Swimming;
        }

        internal static bool WaitForAlert(SpawnAlertFx task)
        {
            if (!Has(BossRushItemIds.MyriadWoodenFace) || !task.agent || !task.agent.searchedEnemy ||
                task.agent.searchedEnemy.health != player.Health || !task.agent.CharacterMainControl ||
                !Team.IsEnemy(player.Team, task.agent.CharacterMainControl.Team)) return false;
            return StormArmsCombat.Flat(player.Velocity).sqrMagnitude <= .01f && task.elapsedTime < 2f * task.alertTime.value;
        }

        internal static void AimChanged(AICharacterController actor, Transform target)
        {
            if (!Has(BossRushItemIds.MyriadEaveBell) || !actor || !actor.CharacterMainControl || !player.mainDamageReceiver) return;
            int id = actor.GetInstanceID();
            float stopped;
            bool known = bell.TryGetValue(id,out stopped);
            if (target != player.mainDamageReceiver.transform && target != player.transform)
            {
                if (known && float.IsPositiveInfinity(stopped)) bell[id] = Time.time;
                return;
            }
            if (!Team.IsEnemy(player.Team,actor.CharacterMainControl.Team)) return;
            bell[id] = float.PositiveInfinity;
            if (known && Time.time - stopped < .5f) return;
            if (!GameCamera.Instance || !GameCamera.Instance.renderCamera) return;
            Vector3 where = actor.CharacterMainControl.transform.position;
            Camera cam = GameCamera.Instance.renderCamera;
            Vector3 v = cam.WorldToViewportPoint(where + Vector3.up);
            bool visible = v.z > 0 && v.x >= 0 && v.x <= 1 && v.y >= 0 && v.y <= 1;
            Vector3 delta = where - player.transform.position;
            if (MyriadGearRules.Bell(visible,true,delta.sqrMagnitude))
                GearCue(Vector3.Dot(delta,cam.transform.right) < 0 ? "E06" : "E07", where);
        }

        private static void RemoveDecoy()
        {
            if (decoy) { decoy.gameObject.SetActive(false); UnityEngine.Object.Destroy(decoy.gameObject); }
            decoy = null;
            decoyUntil = 0;
        }

        internal static void Dash(CharacterMainControl who)
        {
            if (!Has(BossRushItemIds.MyriadLanternReel) || who != player || Time.time < decoyReady || !who.characterModel) return;
            RemoveDecoy();
            // 打架时随时在翻滚，这里的纸人只往前探一下脸，不扑到镜头上挡枪线。
            decoy = MyriadPaperDouble.Raise(who, MyriadGearRules.DecoyTime, Quiet(), false);
            if (!decoy) return;
            RaycastHit hit;
            if (Ground(who,out hit)) decoy.transform.SetParent(hit.collider.transform, true);
            decoy.Burning = at => GearSpark(true, at, Vector3.up);
            decoyUntil = Time.time + MyriadGearRules.DecoyTime;
            decoyReady = Time.time + MyriadGearRules.DecoyCooldown;
        }

        // M 图里勾了「减轻晕动」，纸人就老实站着烧完，不扭头也不长脸。
        private static bool Quiet()
        {
            try
            {
                var save = MyriadRuntimeModule.Persistence;
                return save != null && save.Load().ReducedMotion;
            }
            catch { return false; }
        }

        // 只改实际瞄点。AI 原本的索敌对象保持有效，影子过期的下一次瞄准自动回到原目标。
        internal static void Attract(CharacterMainControl shooter, ref Vector3 aim)
        {
            if (!decoy || Time.time >= decoyUntil || shooter == player || !shooter.aiCharacterController ||
                !Has(BossRushItemIds.MyriadLanternReel) || !Team.IsEnemy(shooter.Team,player.Team)) return;
            var ai = shooter.aiCharacterController;
            if (!ai.aimTarget || !player.mainDamageReceiver ||
                (ai.aimTarget != player.mainDamageReceiver.transform && ai.aimTarget != player.transform)) return;
            Vector3 to = decoy.transform.position + Vector3.up;
            if ((shooter.transform.position-to).sqrMagnitude <= ai.sightDistance * ai.sightDistance &&
                !StormArmsCombat.Walled(shooter.transform.position,to)) aim = to;
        }

        private static bool Medicine(Item item)
        {
            return item && item.Tags != null && (item.Tags.Contains("Medic") || item.Tags.Contains("Medical"));
        }

        internal static void Limit(Item item, ref int limit)
        {
            if (limit < 2 || !Medicine(item)) return;
            // StackCount 的 getter 会走 Stackable 再回到 MaxStackCount，在这里必须直接读实存变量。
            bool wearing = Has(BossRushItemIds.MyriadHundredDrawers) && item.InInventory && item.InInventory == Pack();
            limit = MyriadGearRules.StackLimit(limit,item.GetInt("Count",1),wearing,true);
        }

        private static void SplitMedicine()
        {
            var bag = Pack();
            if (!bag || bag.GetFirstEmptyPosition() < 0) return;
            var candidates = new List<Item>();
            foreach (var item in bag)
                if (Medicine(item) && item.StackCount > 1) candidates.Add(item);
            foreach (var item in candidates)
            {
                if (!item || item.InInventory != bag) continue;
                var template = ItemAssetsCollection.GetPrefab(item.TypeID);
                if (!template || template.MaxStackCount < 2) continue;
                int limit = template.MaxStackCount;
                int extra = item.StackCount - limit;
                if (extra <= 0 || extra > limit) continue;
                int index = bag.GetFirstEmptyPosition();
                if (index < 0 || index >= bag.Capacity) break;
                // 先取得空位再拆。无位时允许原堆保持实际件数，不允许继续合并进来。
                var split = ItemAssetsCollection.InstantiateSync(item.TypeID);
                if (!split) continue;
                split.Inspected = item.Inspected;
                split.StackCount = extra;
                if (split.StackCount == extra && bag.AddAt(split,index)) item.StackCount = limit;
                else split.DestroyTree();
            }
        }
    }

    [BossRushAlwaysOn("纸衣甲与门钉盔只在本人佩戴且未损坏时参与承伤，首领分身和门神只在万间战局生效")]
    [HarmonyPatch(typeof(DamageReceiver),nameof(DamageReceiver.Hurt),new Type[] {typeof(DamageInfo)})]
    internal static class MyriadDefensePatch
    {
        [HarmonyPrefix]
        internal static bool Prefix(DamageReceiver __instance,ref DamageInfo damageInfo,ref bool __result)
        {
            var live=MyriadRoster.Live;
            if (MyriadItemRuntime.Defend(__instance,ref damageInfo) &&
                (live==null || !__instance || live.MasterDamage(__instance,ref damageInfo))) return true;
            __result = false;
            return false;
        }
    }

    [BossRushAlwaysOn("木头人面具延长站定时的识别时间，不清除既有仇恨")]
    [HarmonyPatch(typeof(SpawnAlertFx),"OnUpdate",new Type[] { })]
    internal static class MyriadMaskPatch
    {
        [HarmonyPrefix]
        internal static bool Prefix(SpawnAlertFx __instance) { return !MyriadItemRuntime.WaitForAlert(__instance); }
    }

    [BossRushAlwaysOn("檐铃只听敌人改换瞄准目标")]
    [HarmonyPatch(typeof(AICharacterController),nameof(AICharacterController.SetTarget),new Type[] {typeof(Transform)})]
    internal static class MyriadBellPatch
    {
        [HarmonyPostfix]
        internal static void Postfix(AICharacterController __instance,Transform _aimTarget)
        {
            MyriadItemRuntime.AimChanged(__instance,_aimTarget);
        }
    }

    [BossRushAlwaysOn("走马灯在开始翻滚时留影。原版这一刻尚未写入 Dashing")]
    [HarmonyPatch(typeof(CA_Dash),"OnStart",new Type[] { })]
    internal static class MyriadDashPatch
    {
        [ThreadStatic] internal static CharacterMainControl Starting;
        [HarmonyPrefix]
        internal static void Prefix(CA_Dash __instance) { Starting = __instance.characterController; }
        [HarmonyPostfix]
        internal static void Postfix(CA_Dash __instance,bool __result)
        {
            Starting = null;
            if (__result) MyriadItemRuntime.Dash(__instance.characterController);
        }
        [HarmonyFinalizer]
        internal static void Finalizer() { Starting = null; }
    }

    [BossRushAlwaysOn("千斤坠免受外力，保留本人的翻滚、传送、游泳与随屋位移")]
    [HarmonyPatch(typeof(Movement),nameof(Movement.SetForceMoveVelocity),new Type[] {typeof(Vector3)})]
    internal static class MyriadDeadweightPatch
    {
        [HarmonyPrefix]
        internal static bool Prefix(Movement __instance,Vector3 _forceMoveVelocity)
        {
            if (_forceMoveVelocity == Vector3.zero || !MyriadItemRuntime.Immovable(__instance)) return true;
            var main = CharacterMainControl.Main;
            return MyriadItemRuntime.TakeStride(main) || main == MyriadDashPatch.Starting || main.Dashing || main.CurrentAction is CA_Dash;
        }
    }

    [BossRushAlwaysOn("千斤坠阻止击飞，保留正常下落和游泳")]
    [HarmonyPatch(typeof(Movement),nameof(Movement.SetYVelocity),new Type[] {typeof(float)})]
    internal static class MyriadLiftPatch
    {
        [HarmonyPrefix]
        internal static bool Prefix(Movement __instance,float _yVelocity)
        {
            return _yVelocity <= 0f || !MyriadItemRuntime.Immovable(__instance);
        }
    }

    [BossRushAlwaysOn("走马灯留影期间，能看见影子的敌人优先瞄准影子")]
    [HarmonyPatch(typeof(CharacterMainControl),nameof(CharacterMainControl.SetAimPoint),new Type[] {typeof(Vector3)})]
    internal static class MyriadDecoyPatch
    {
        [HarmonyPrefix]
        internal static void Prefix(CharacterMainControl __instance,ref Vector3 _aimPoint)
        {
            MyriadItemRuntime.Attract(__instance,ref _aimPoint);
        }
    }

    [BossRushAlwaysOn("百斗匣只扩大本人随身药品的堆叠上限")]
    [HarmonyPatch(typeof(Item),nameof(Item.MaxStackCount),MethodType.Getter)]
    internal static class MyriadMedicinePatch
    {
        [HarmonyPostfix]
        internal static void Postfix(Item __instance,ref int __result) { MyriadItemRuntime.Limit(__instance,ref __result); }
    }
}
