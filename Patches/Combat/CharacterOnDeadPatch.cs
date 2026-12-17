// ============================================================================
// CharacterOnDeadPatch.cs - 角色死亡前缀 Patch
// ============================================================================
// 说明：在角色死亡时处理额外追加掉落（霜之哀伤蓝色 Boss、噬魂挽歌）
// Mode G 门控（加法分支）：Mode G run-scoped 额外死亡掉落抑制注册表命中时
// 跳过两个 handler；查询默认 false、no-throw、异常 fail-open=false。
// 百兽志岚潮（P6）：加官方 OnDead 的 DamageInfo dmgInfo 参数，转一行给 StormSurgeRuntime.OnCharacterDead 判翻转。
// 百兽志成员死亡按本趟配额和库存结算，在官方建尸体箱之前。
// 百兽志地图版 Boss（P10）：紧接着一行 BestiaryMapBossLoot.OnCharacterDead，专属掉落统一结算与每日上限（建尸体箱之前改角色物品）。
// 百兽志偷东西（P11）：主角倒下时一行转给 BestiaryLostItems.OnCharacterDead，在官方 LevelManager 记遗体（CharacterDieTask）之前送回失物。
// 断界戟挑飞落地：第一行转给 FenHuangComboManager，把死在半空的挑飞目标放回地面，再由官方与 BossRush 建箱。
// ============================================================================

using System;
using HarmonyLib;

namespace BossRush
{
    [HarmonyPatch(typeof(CharacterMainControl), "OnDead")]
    public static class BossRushCharacterOnDeadPatch
    {
        // 限频告警：抑制查询异常时最多每 5 秒打一条，热路径零分配
        private static float _lastSuppressionQueryFaultLogTime = -1000f;
        private const float SuppressionQueryFaultLogIntervalSeconds = 5f;

        // dmgInfo 是官方 private void OnDead(DamageInfo dmgInfo) 的同名参数（Harmony 按名字注入）；默认值只给夹具直接调 Prefix(c) 用。
        [HarmonyPrefix]
        public static void Prefix(CharacterMainControl __instance, DamageInfo dmgInfo = default(DamageInfo))
        {
            // 断界戟挑飞的目标死在半空时先放回地面：官方尸体箱、BossRush 奖励箱和下面各处额外掉落都读尸体坐标。
            // 排在所有早返之前，没有挑飞中的目标时 O(1) 返回。
            FenHuangComboManager.SettleAirborneTargetBeforeDeathLoot(__instance);
            // 花冠沿官方底模计数；专属掉落由实例 owner 准备，不能再叠底模 Boss 的额外掉落。
            if (EclipseBloomAbilityController.RestoreOfficialPresetBeforeDeath(__instance))
            {
                RaidTierLootRuntime.OnCharacterDead(__instance, forceBoss: true);
                return;
            }
            // 沙暴召唤物仍执行官方死亡流程，但不进入任何额外战利品处理。
            // 唯一 preset 身份覆盖异步创建期间，组件身份覆盖生成完成之后。
            if (SandstormChampionMinionMarker.IsSummonedMinion(__instance))
                return;
            // 百兽志 P6 岚潮翻转判据：名字键不是风暴区口口口口时 O(1) 返回，不影响下面的掉落 handler。
            StormSurgeRuntime.OnCharacterDead(__instance, dmgInfo);
            // 百兽志 P10 地图版 Boss 专属掉落统一结算：没有地图版 Boss 时一次计数早返；女巫额外掉落 handler 看到地图版会让路。
            BestiaryMapBossLoot.OnCharacterDead(__instance);
            // 百兽志 P11：主角倒下时把小偷摸走的失物送回背包（不是主角、没有在外的失物都 O(1) 返回）。
            BestiaryLostItems.OnCharacterDead(__instance);
            BestiaryDrops.OnCharacterDead(__instance, dmgInfo);
            RaidTierLootRuntime.OnCharacterDead(__instance);

            // Mode G 额外死亡掉落抑制（加法分支）：
            // 先读静态 bool 快速早返，未激活时不建集合、不分配；
            // 激活后再做 staging preset/已登记 Character 引用身份 O(1) 查询。
            // 任何异常 fail-open=false（让原两个 handler 继续），绝不能打断宿主 OnDead。
            // Mode H 使用同形的引用身份查询（设计提案 §19.5）：clone preset 在创建调用之前登记，
            // 角色引用在创建返回后补登记；命中后同样只跳过本 Mod 的两个额外掉落 handler。
            if (IsModeGSuppressionArmed() || ModeHDeathSuppressionRegistry.IsSuppressionArmed
                || PetNestDeathSuppressionRegistry.IsSuppressionArmed)
            {
                bool suppressed = false;
                try
                {
                    Health deadHealth = null;
                    try
                    {
                        deadHealth = __instance != null ? __instance.Health : null;
                    }
                    catch
                    {
                        deadHealth = null;
                    }

                    suppressed = ModeGRuntimeGates.IsModeGOnDeadSuppressionActive(deadHealth)
                        || ModeHDeathSuppressionRegistry.IsModeHOnDeadSuppressionActive(deadHealth)
                        || PetNestDeathSuppressionRegistry.IsPetNestOnDeadSuppressionActive(deadHealth);
                }
                catch (Exception suppressionQueryEx)
                {
                    suppressed = false;
                    LogSuppressionQueryFaultLimited(suppressionQueryEx);
                }

                if (suppressed)
                {
                    // 命中 Mode G / Mode H 的 staging preset/已登记 Character 身份，
                    // 或遗种巢随从身份（随从倒下不是战利品事件）：
                    // 整段跳过霜之哀伤、女巫镰刀与冰霜/雷霆套装三个额外掉落 handler；
                    // 原版 CharacterMainControl.OnDead 与 Health.OnDead 继续执行
                    return;
                }
            }

            FrostmourneBlueBossDropHandler.TryHandleBlueBossDeath(__instance);
            PhantomWitchScytheBossDropHandler.TryHandlePhantomWitchDeath(__instance);
            // 冰霜/雷霆套装：风暴区 Boss 掉雷霆、「???」Boss 掉冰霜。挂在这里而不是奖励箱协程里，
            // 是为了让原版地图击杀同样能掉——奖励箱协程只覆盖 BossRush 场次。
            SetBonusBossDropHandler.TryHandleSetBonusBossDeath(__instance);
            // P0 五把新武器：五个官方 Boss 各掉一把，同样挂在 OnDead 前缀上，原版地图击杀也生效。
            NewWeaponBossDropHandler.TryHandleNewWeaponBossDeath(__instance);
        }

        /// <summary>
        /// 静态抑制开关快速早返（no-throw；异常视为未激活）。
        /// </summary>
        private static bool IsModeGSuppressionArmed()
        {
            try
            {
                return ModeGRuntimeGates.IsModeGSuppressionActive;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// 限频打印抑制查询异常（5 秒一条，避免热路径日志风暴）。
        /// </summary>
        private static void LogSuppressionQueryFaultLimited(Exception ex)
        {
            try
            {
                float now = UnityEngine.Time.unscaledTime;
                if (now - _lastSuppressionQueryFaultLogTime >= SuppressionQueryFaultLogIntervalSeconds)
                {
                    _lastSuppressionQueryFaultLogTime = now;
                    ModBehaviour.DevLog("[ModeG] [WARNING] OnDead 抑制查询异常，fail-open=false 继续原 handler: " + ex.Message);
                }
            }
            catch { }
        }
    }
}
