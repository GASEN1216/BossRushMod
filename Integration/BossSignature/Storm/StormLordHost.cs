// ============================================================================
// StormLordHost.cs - 把岚君请来：借一只官方角色管血条（StormShell），模型到齐才交给 StormLord
// ============================================================================
// 五件模型和飘带缺一件都不刷（StormLordBody.Attach 抛异常），不拿别的东西顶替。
// 掉落不走尸体箱：角色倒在半空，箱子会挂在天上。断招掉岚晶，打死后四件里掉一件，都落在主角跟前。
// 它在的时候一直下雨（StormLordWeather），走了把天气还回去。
// ============================================================================

using System;
using Duckov.Weathers;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRush
{
    internal static class StormLordHost
    {
        internal const string PresetName = "BossRush_StormLord", NameKey = "BossRush_StormLord";
        /// <summary>打死后落下来的岚晶；断它一招掉几块。</summary>
        internal const int Crystals = 20, BreakCrystals = 3;
        private static readonly int[] Prizes = { BossRushItemIds.Moonwatcher, BossRushItemIds.MoonsquallHelm, BossRushItemIds.MoonsquallArmor, BossRushItemIds.DragonSpine };   // 按 StormLordPrize 排
        private static bool spawning;

        internal static string DisplayName { get { return L10n.T("岚君", "The Stormlord"); } }

        internal static void InjectLocalization()
        {
            LocalizationHelper.InjectLocalization(NameKey, DisplayName);
        }

        /// <summary>就在主角这张望月川里把它叫来（风柱、召岚铃都走这里）。</summary>
        internal static UniTask<StormLord> SpawnHereAsync(Func<bool> isCurrent)
        {
            return SpawnAsync(Stage(), isCurrent);
        }

        /// <summary>望月川场景的根；不在望月川就是空。</summary>
        internal static Transform Stage()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (!scene.isLoaded || !MoonwatchRaidScene.IsScene(scene)) continue;
                foreach (GameObject root in scene.GetRootGameObjects())
                    if (root.name == MoonwatchRaidScene.WorldRootName) return root.transform;
            }
            return null;
        }

        /// <summary>
        /// stage 是望月川场景的根（甩下来的大件从那里抄），isCurrent 问「还在不在这一趟里」。主角站在哪，它就飞到哪。
        /// 刷不出来返回 null，原因写日志。
        /// </summary>
        internal static async UniTask<StormLord> SpawnAsync(Transform stage, Func<bool> isCurrent)
        {
            if (spawning || StormLord.Active != null) return null;
            spawning = true;
            StormShell shell = null;
            int scene = SceneManager.GetActiveScene().handle;
            Func<bool> still = () => !SceneLoader.IsSceneLoading && SceneManager.GetActiveScene().handle == scene && (isCurrent == null || isCurrent());
            try
            {
                InjectLocalization();
                CharacterMainControl player = CharacterMainControl.Main;
                if (player == null) throw new OperationCanceledException();
                shell = await StormShell.BorrowAsync(PresetName, NameKey, player.transform.position + Vector3.up * 30f, StormLordRules.Health, still);
                StormLord lord = StormLord.Begin(shell.Boss, shell.Preset, stage, Broken, Shower);
                lord.gameObject.AddComponent<StormLordWeather>();
                BossKillPace.Enroll(shell.Boss, 1f, StormLordRules.KillSeconds);
                shell.ShowHealth();
                ModBehaviour.DevLog("[StormLord] 岚君来了，生命 " + shell.Boss.Health.MaxHealth);
                return lord;
            }
            catch (Exception e)
            {
                if (shell != null) shell.Discard();
                if (!(e is OperationCanceledException)) Debug.LogError("[StormLord] 岚君刷不出来: " + e.Message);
                return null;
            }
            finally { spawning = false; }
        }

        /// <summary>断一招掉几块岚晶。</summary>
        private static void Broken(StormLord lord, Vector3 at)
        {
            BestiaryDrops.DropStack(BestiaryItemIds.StormCrystal, BreakCrystals, at + Vector3.up * 0.5f);
        }

        /// <summary>打死了：四件里随机掉一件，最后打在哪一处，那一处的机会大些；再加一堆岚晶。</summary>
        private static void Shower(StormLord lord, Vector3 at)
        {
            Vector3 up = at + Vector3.up * 0.5f;
            BestiaryDrops.DropStack(Prizes[(int)StormLordRules.PrizeOf(lord.LastPart, UnityEngine.Random.value)], 1, up);
            BestiaryDrops.DropStack(BestiaryItemIds.StormCrystal, Crystals, up);
            try
            {
                BestiaryFxInkBanner.Show(lord.FirstKill
                    ? L10n.T("乌云散开，这一回照进望月川水面的，是真的月亮。", "The storm clouds part. This time, the moon shining on Moonwatch's water is real.")
                    : L10n.T("风铃余音散尽，云龙重归高天。", "The Storm Bell's echo fades, and the storm dragon dissolves back into the high clouds."));
            }
            catch (Exception e) { ModBehaviour.DevLog("[StormLord] [WARNING] 收场横幅失败: " + e.Message); }
        }
    }

    /// <summary>岚君在的时候一直下雨。原来是什么天气记着，它一走就还回去；换了图旧的天气管理器跟着没了，不用还。</summary>
    internal sealed class StormLordWeather : MonoBehaviour
    {
        private WeatherManager manager;
        private bool forced;
        private Weather value;

        private void Awake()
        {
            manager = WeatherManager.Instance;
            if (manager == null) return;
            forced = manager.ForceWeather;
            value = manager.ForceWeatherValue;
            manager.ForceWeather = true;
            manager.ForceWeatherValue = Weather.Rainy;
        }

        private void OnDestroy()
        {
            if (manager == null) return;
            manager.ForceWeather = forced;
            manager.ForceWeatherValue = value;
        }
    }
}
