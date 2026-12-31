using System;
using System.Collections;
using System.Collections.Generic;
using Duckov.Utilities;
using HarmonyLib;
using ItemStatsSystem;
using UnityEngine;

namespace BossRush
{
    internal static partial class MyriadEquipment
    {
        static partial void AttachActive(Item item)
        {
            var usage = item.GetComponent<UsageUtilities>() ?? item.gameObject.AddComponent<UsageUtilities>();
            var action = item.GetComponent<MyriadTotemUsage>() ?? item.gameObject.AddComponent<MyriadTotemUsage>();
            if (usage.behaviors == null) usage.behaviors = new List<UsageBehavior>();
            usage.behaviors.Clear();
            usage.behaviors.Add(action);
            usage.useDurability = false;
            usage.durabilityUsage = 0;
            ModeFItemConfigHelper.BindUsageUtilitiesToItem(item, usage, 0f);
        }
    }

    public sealed class MyriadTotemUsage : UsageBehavior
    {
        public override DisplaySettingsData DisplaySettings
        {
            get
            {
                var item = GetComponent<Item>();
                return new DisplaySettingsData { display = true, description = item && item.TypeID == BossRushItemIds.MyriadSwapDrum ?
                    L10n.T("换位", "Swap places") : L10n.T("弹墨线", "Snap the line") };
            }
        }

        public override bool CanBeUsed(Item item, object user)
        {
            return MyriadItemRuntime.CanUseTotem(item, user as CharacterMainControl);
        }

        protected override void OnUse(Item item, object user)
        {
            if (CanBeUsed(item, user)) MyriadItemRuntime.UseTotem(item.TypeID);
        }
    }

    internal static partial class MyriadItemRuntime
    {
        private static Transform imprint;
        private static float imprintUntil, swapReady;
        private static readonly List<StormArmsTarget> near = new List<StormArmsTarget>(48);
        private static readonly List<BossAIController> paused = new List<BossAIController>(8);
        private const float Radius = 2.6f, Width = 1.2f, ImprintTime = 6f;
        private static readonly float InkCos = Mathf.Cos(8f * Mathf.Deg2Rad);

        static partial void GearCue(string code, Vector3 position);
        static partial void GearSeam(Vector3 exit, Vector3 entry);
        static partial void GearSeal(int id, Vector3 position, float radius, float seconds);
        static partial void GearSpark(bool paper, Vector3 at, Vector3 axis);
        static partial void ClearGearFx();
        static partial void PassiveChanged(int lost);
        static partial void ClearPassive();

        static partial void OtherGearChanged(int previousMask, Item previousWeapon)
        {
            if (!ReferenceEquals(previousWeapon, held)) RemoveImprint();
            PassiveChanged(previousMask & ~equipped);
        }

        static partial void ClearOtherGear()
        {
            RemoveImprint();
            near.Clear();
            swapReady = 0;
            ClearPassive();
            ClearGearFx();
            if (clock) UnityEngine.Object.Destroy(clock.gameObject);
            clock = null;
        }

        // 主角一瞬移，挂在他身上的协程会全部停掉。敌人醒转由这只钟来等，跨门绕圈照样走完。
        private static MyriadGearClock clock;

        private static void Later(IEnumerator wait)
        {
            if (!clock) clock = new GameObject("MyriadGearClock").AddComponent<MyriadGearClock>();
            clock.StartCoroutine(wait);
        }

        private static void RemoveImprint()
        {
            if (imprint) { imprint.gameObject.SetActive(false); UnityEngine.Object.Destroy(imprint.gameObject); }
            imprint = null;
            imprintUntil = 0;
            foreach (var lease in paused) lease.Resume();
            paused.Clear();
        }

        private static IEnumerator ReleaseStun(BossAIController lease, float delay)
        {
            yield return new WaitForSeconds(delay);
            if (paused.Remove(lease)) lease.Resume();
        }

        internal static void Swing(CharacterMainControl who)
        {
            if (!who || who != player) return;
            if (Has(BossRushItemIds.MyriadPaperCoat)) coat.Combat(Time.time, false);
            if (!Has(BossRushItemIds.MyriadFinalBeat)) return;
            if (!imprint || Time.time >= imprintUntil)
            {
                imprint = DrawMark(true);
                if (imprint)
                {
                    imprintUntil = Time.time + ImprintTime;
                    GearCue("E03", imprint.position);
                }
                return;
            }
            Vector3 center = imprint.position;
            imprint.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(imprint.gameObject);
            imprint = null;
            GearCue("E04", center);
            GearSeal(BossRushItemIds.MyriadFinalBeat,center,Radius,.45f);
            StormArmsCombat.Around(who, center, Radius + Width / 2, near);
            foreach (var target in near)
            {
                var enemy = target.Who;
                if (!enemy || !enemy.aiCharacterController) continue;
                Vector3 d = enemy.transform.position - center;
                if (Mathf.Abs(d.y) > 1.2f || !MyriadGearRules.OnRing(StormArmsCombat.Flat(d).sqrMagnitude, Radius, Width)) continue;
                var lease = new BossAIController(enemy, "Myriad");
                lease.Pause();
                if (!lease.IsPaused) continue;
                paused.Add(lease);
                Later(ReleaseStun(lease, MyriadGearRules.Stun(BestiaryWeaponTraits.IsBoss(enemy))));
            }
            near.Clear();
        }

        // 墨线是一根贴在起点平面上的直线。仅在施放时检查，不把门槛接缝误当成洞口。
        private static bool CanPlaceInk(RaycastHit start, Vector3 facing)
        {
            var layers = GameplayDataSettings.Layers;
            Vector3 edge = start.point + start.normal * .13f;
            if (Physics.CheckCapsule(edge, edge + facing * MyriadGearRules.InkLength, .046f,
                    layers.wallLayerMask, QueryTriggerInteraction.Ignore)) return false;
            int ground = layers.groundLayerMask;
            int samples = Mathf.CeilToInt(MyriadGearRules.InkLength / .2f);
            for (int i = 1; i <= samples; ++i)
            {
                var p = start.point + facing * (MyriadGearRules.InkLength * i / samples);
                if (InkSupport(p, start.normal, ground)) continue;
                // 正落在两块地面之间时，两边都要有同一高度的承托。末端也不能越过边缘。
                if (!InkSupport(p - facing * .08f, start.normal, ground) ||
                    !InkSupport(p + facing * .08f, start.normal, ground)) return false;
            }
            return true;
        }

        private static bool InkSupport(Vector3 point, Vector3 normal, int mask)
        {
            return Physics.Raycast(point + normal * .08f, -normal, .16f, mask, QueryTriggerInteraction.Ignore);
        }

        private static Transform DrawMark(bool ring)
        {
            RaycastHit hit;
            if (!Ground(player, out hit)) return null;
            Vector3 facing = Vector3.ProjectOnPlane(player.CurrentAimDirection,hit.normal).normalized;
            if (facing.sqrMagnitude < .5f || (!ring && !CanPlaceInk(hit, facing))) return null;
            var root = new GameObject(ring ? "MyriadImprint" : "MyriadInk").transform;
            root.SetParent(hit.collider.transform, true);
            root.SetPositionAndRotation(hit.point + hit.normal * .037f, Quaternion.LookRotation(facing, hit.normal));
            float life = ring ? ImprintTime : MyriadGearRules.InkTime;
            UnityEngine.Object.Destroy(root.gameObject, life);
            var mark = MyriadGearMark.On(root, life, ring);
            if (ring)
            {
                mark.Ring("Imprint", BossRushFxBlend.Alpha, new Color(.69f,.205f,.07f,.68f), Radius - Width * .5f, Radius + Width * .5f);
                mark.Ring("ImprintRim", BossRushFxBlend.Additive, new Color(1f,.62f,.24f,.58f), Radius + Width * .5f - .11f, Radius + Width * .5f);
            }
            else
            {
                // 浅地上看墨，暗地上看线芯那道旧纸色。
                Vector3 tip = Vector3.forward * MyriadGearRules.InkLength;
                mark.Lines("Ink", BossRushFxBlend.Alpha, new Color(.052f,.043f,.041f,.95f), .27f, Vector3.zero, tip);
                mark.Lines("InkCore", BossRushFxBlend.Additive, new Color(.94f,.73f,.43f,.72f), .083f, Vector3.zero, tip);
            }
            return root;
        }

        static partial void CheckInk(Vector3 muzzle, Vector3 direction, ref bool aligned)
        {
            Vector3 local = ink.InverseTransformDirection(muzzle - ink.position);
            Vector3 dir = StormArmsCombat.Flat(ink.InverseTransformDirection(direction)).normalized;
            aligned = Mathf.Abs(local.y) < 2.5f && MyriadGearRules.AlongInk(local.z, local.x, dir.z, .6f, InkCos);
        }

        internal static bool CanUseTotem(Item item, CharacterMainControl who)
        {
            return item && !item.IsBeingDestroyed && who && who == player && item.PluggedIntoSlot != null &&
                item.GetRoot() == who.CharacterItem && Has(item.TypeID) && !SceneLoader.IsSceneLoading &&
                LevelManager.Instance && !LevelManager.Instance.IsBaseLevel &&
                (item.TypeID == BossRushItemIds.MyriadInkLine ||
                 (item.TypeID == BossRushItemIds.MyriadSwapDrum && Time.time >= swapReady));
        }

        private static bool SafeLanding(Vector3 point)
        {
            return Physics.Raycast(point + Vector3.up * .6f, Vector3.down, 1.3f,
                       GameplayDataSettings.Layers.groundLayerMask, QueryTriggerInteraction.Ignore) &&
                !Physics.CheckCapsule(point + Vector3.up * .37f, point + Vector3.up * 1.36f,
                       .33f, GameplayDataSettings.Layers.wallLayerMask, QueryTriggerInteraction.Ignore);
        }

        // 塔顶和围栏里的人照样照得见。两头走不通就不换，免得把自己关进去。没有寻路图的地方不拦。
        private static bool Linked(Vector3 a, Vector3 b)
        {
            var graph = AstarPath.active;
            if (!graph || graph.isScanning) return true;
            var walk = Pathfinding.NNConstraint.Walkable;
            var from = graph.GetNearest(a, walk).node;
            var to = graph.GetNearest(b, walk).node;
            return from == null || to == null || from.Area == to.Area;
        }

        // InputManager.AimTarget 的旧字段没有随瞄准更新。沿官方准星射线取最近的受击体，
        // 再从玩家所在位置校验视线，避免斜俯视相机绕过墙体。绝不搜寻准星附近的其他敌人。
        private static CharacterMainControl SwapTarget()
        {
            var input = LevelManager.Instance.InputManager;
            var rig = GameCamera.Instance;
            var camera = rig ? rig.renderCamera : null;
            if (!input || !camera || !camera.pixelRect.Contains(input.AimScreenPoint)) return null;
            Ray ray = camera.ScreenPointToRay(input.AimScreenPoint);
            int mask = GameplayDataSettings.Layers.damageReceiverLayerMask | LayerMask.GetMask("HeadCollider");
            RaycastHit hit;
            if (!Physics.Raycast(ray, out hit, camera.farClipPlane, mask, QueryTriggerInteraction.Collide)) return null;
            var receiver = hit.collider.GetComponentInParent<DamageReceiver>();
            if (receiver && receiver.health) return receiver.health.TryGetCharacter();
            var head = hit.collider.GetComponentInParent<HeadCollider>();
            return head ? head.GetComponentInParent<CharacterMainControl>() : null;
        }

        internal static void UseTotem(int id)
        {
            if (!Has(id)) return;
            if (id == BossRushItemIds.MyriadInkLine)
            {
                var mark = DrawMark(false);
                if (!mark)
                {
                    Duckov.UI.NotificationText.Push(L10n.T("这里放不下墨线。", "No room for an ink line here."));
                    return;
                }
                RemoveInk();
                ink = mark;
                inkUntil = Time.time + MyriadGearRules.InkTime;
                GearCue("E08", mark.position);
                return;
            }
            if (id == BossRushItemIds.MyriadSwapDrum && !TrySwap(id))
                MissedSwap();
        }

        internal static void MissedSwap()
        {
            if (player && player == CharacterMainControl.Main && player.Health && !player.Health.IsDead)
                Duckov.UI.NotificationText.Push(L10n.T("准星下没有能换位的敌人。", "No valid swap target in your sights."));
        }

        private static bool TrySwap(int id)
        {
            var enemy = SwapTarget();
            return TrySwapTo(id, enemy);
        }

        // 仅在换位会跳过远排的换边窗口时延后，锁定按下时的目标，落地前重验所有条件。
        internal static bool TrySwapTo(int id, CharacterMainControl enemy)
        {
            if (id != BossRushItemIds.MyriadSwapDrum || !player || player != CharacterMainControl.Main ||
                !player.Health || player.Health.IsDead || !Has(id)) return false;
            if (!enemy || !enemy.Health || enemy.Health.IsDead || enemy == player) return false;
            Vector3 a = player.transform.position, b = enemy.transform.position;
            if (!MyriadGearRules.CanSwap((a-b).sqrMagnitude,BestiaryWeaponTraits.IsBoss(enemy),
                Team.IsEnemy(player.Team,enemy.Team),!StormArmsCombat.Walled(a,b+Vector3.up),Time.time,swapReady) ||
                !SafeLanding(a) || !SafeLanding(b)) return false;
            var rooms = MyriadRoster.Live;
            if (rooms != null)
            {
                // 暗处的受击盒仍能被准星射线命中。按当前层脚点与原版迷雾复核，延迟换位落地前也走这里。
                float floor = MyriadWorld.Height(rooms.Current);
                if (Mathf.Abs(a.y-floor)>2f || Mathf.Abs(b.y-floor)>2f || enemy.Hidden ||
                    !rooms.CanExchange(a,b) || (FOW.FogOfWarWorld.instance &&
                    !FOW.FogOfWarWorld.TestPointVisibility(b+Vector3.up*.85f))) return false;
            }
            else if (!Linked(a, b)) return false;
            if (rooms != null && rooms.StageExchange(enemy, b)) return true;
            rooms?.CancelDoorApproach();
            enemy.SetPosition(a);
            player.SetPosition(b);
            swapReady = Time.time + MyriadGearRules.SwapCooldown;
            GearCue("E05", b);
            GearSeal(id,a,.8f,.45f);
            GearSeal(id,b,.8f,.45f);
            return true;
        }
    }

    // 原版 CA_UseItem 会收起正在用的武器并在结束时销毁无耐久物。已佩戴的两件主动图腾直接触发使用行为。
    [BossRushAlwaysOn("佩戴的换位鼓和墨斗跨图使用且不消耗图腾")]
    [HarmonyPatch(typeof(CharacterMainControl), nameof(CharacterMainControl.UseItem), new Type[] { typeof(Item) })]
    internal static class MyriadUseTotemPatch
    {
        [HarmonyPrefix]
        internal static bool Prefix(CharacterMainControl __instance, Item item)
        {
            if (!item || (item.TypeID != BossRushItemIds.MyriadInkLine && item.TypeID != BossRushItemIds.MyriadSwapDrum)) return true;
            if (MyriadItemRuntime.CanUseTotem(item, __instance)) item.Use(__instance, false);
            return false;
        }
    }

    [BossRushAlwaysOn("定音槌只在实际起手时敲响，近战也会打断纸衣甲脱战计时")]
    [HarmonyPatch(typeof(CA_Attack), "OnStart", new Type[] { })]
    internal static class MyriadMalletPatch
    {
        [HarmonyPostfix]
        internal static void Postfix(CA_Attack __instance, bool __result)
        {
            if (__result) MyriadItemRuntime.Swing(__instance.characterController);
        }
    }
}
