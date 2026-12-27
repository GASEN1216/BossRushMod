// ============================================================================
// StormLordHost.cs - 把岚君请来：借一只官方角色管血条（StormShell），模型到齐才交给 StormLord
// ============================================================================
// 分帧准备六件模型、飘带和着色器，全部就绪后才借角色。
// 掉落不走尸体箱：角色倒在半空，箱子会挂在天上。断招掉岚晶，打死后四件里掉一件，都落在主角跟前。
// 它在的时候一直是雨天白昼的光，再罩一层冷青（StormLordWeather、StormLordChill），走了都还回去。
// ============================================================================

using System;
using ItemStatsSystem;
using Duckov.Weathers;
using Cysharp.Threading.Tasks;
using SodaCraft;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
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

        // 只在这趟会开风柱或玩家随身带铃时占用资源。背包在基地切图前读取，不把仓库里的铃算进去。
        internal static bool CanMeet()
        {
            if (StormEnvoyRules.LordDue(StormSurgeState.FlippedNow, StormEnvoyHost.Beaten())) return true;
            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null || player.CharacterItem == null) return false;
            foreach (var item in player.CharacterItem.GetAllChildren(true, true))
                if (item != null && item.TypeID == BossRushItemIds.StormBell) return true;
            return false;
        }

        // 在望月川读条内完成首个模型上传、蒙皮、角色工厂、骨架和材质初始化。
        // 待用对象只归这一趟持有。遇到资源问题不阻止进图，实际召唤仍会重试并检查所有资源。
        internal static async UniTask WarmAsync(Transform stage, Func<bool> current)
        {
            await SpawnAsync(stage, current, true);
        }

        private static async UniTask PrepareAsync(StormLordStandby standby, Func<bool> still)
        {
            StormShell shell = null;
            var parts = new StormLordBody.Parts();
            try
            {
                InjectLocalization();
                StormLordSound.Warm();
                await parts.PrepareAsync(still);
                var at = standby.transform.position + Vector3.up * 120f;
                shell = await StormShell.BorrowAsync(PresetName, NameKey, at, StormLordRules.Health, still, true);
                await UniTask.NextFrame();
                if (!still()) throw new OperationCanceledException();
                var body = new StormLordBody(shell.Boss, parts);
                parts = null;
                standby.Shell = shell;
                standby.Body = body;
                shell = null;
                body.SetHits(false);
                body.Root.gameObject.SetActive(false);
                await UniTask.NextFrame();
                if (!still()) throw new OperationCanceledException();
                body.Prime(at);
                standby.Arena = new StormLordArena(standby.transform);
            }
            finally
            {
                if (shell != null) shell.Discard();
                parts?.Dispose();
            }
        }

        internal static async UniTask<StormLord> SpawnAsync(Transform stage, Func<bool> isCurrent, bool prepareOnly = false)
        {
            if (spawning || StormLord.Active != null || stage == null) return null;
            spawning = true;
            LevelManager level = LevelManager.Instance;
            int scene = stage.gameObject.scene.handle;
            // 正式出场还要不在联机房间里（进图以后才开房的情形）：它的招只认这台机器上的主角。预备资源不受这条限制
            bool Still() => stage != null && (prepareOnly || level != null && level == LevelManager.Instance && !SceneLoader.IsSceneLoading && BossSignatureStrike.Available)
                && SceneManager.GetActiveScene().handle == scene && (isCurrent == null || isCurrent());
            StormLordStandby standby = null;
            try
            {
                if (!Still()) return null;
                standby = stage.GetComponent<StormLordStandby>() ?? stage.gameObject.AddComponent<StormLordStandby>();
                if (!standby.Prepared)
                {
                    standby.Clear();
                    await PrepareAsync(standby, Still);
                    await UniTask.NextFrame();
                }
                if (!Still() || standby == null || !standby.Prepared) return null;
                if (prepareOnly)
                {
                    // 由场景继续持有。进图与正式出场共用装配流程和异步状态机。
                    standby = null;
                    return null;
                }
                if (CharacterMainControl.Main == null) return null;
                StormShell shell = standby.Shell;
                shell.Activate(CharacterMainControl.Main.transform.position + Vector3.up * 30f);
                // 官方角色唤醒和血条、镜头、天气分帧处理。交接前最后一次检查原铃和所属场景。
                await UniTask.NextFrame();
                if (!Still() || standby == null || !standby.Prepared || CharacterMainControl.Main == null) return null;
                StormLord lord = StormLord.Begin(shell.Boss, shell.Preset, Broken, Shower, standby);
                lord.gameObject.AddComponent<StormLordWeather>();
                BossKillPace.Enroll(shell.Boss, 1f, StormLordRules.KillSeconds);
                shell.ShowHealth();
                ModBehaviour.DevLog("[StormLord] 岚君来了，生命 " + shell.Boss.Health.MaxHealth);
                return lord;
            }
            catch (Exception e)
            {
                if (!(e is OperationCanceledException))
                {
                    if (prepareOnly) Debug.LogWarning("[StormLord] 预备失败: " + e.Message);
                    else Debug.LogError("[StormLord] 岚君刷不出来: " + e.Message);
                }
                return null;
            }
            finally
            {
                spawning = false;
                if (standby != null) standby.Clear();
            }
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

    /// <summary>挂在望月川场景根上。使用前不登记首领、不接管镜头、天气或烟雾。</summary>
    internal sealed class StormLordStandby : MonoBehaviour
    {
        internal StormShell Shell;
        internal StormLordBody Body;
        internal StormLordArena Arena;
        internal bool Prepared => Shell != null && Shell.Boss != null && Shell.Boss.Health != null &&
            !Shell.Boss.Health.IsDead && Body != null && Body.Alive && Arena != null;

        internal void Clear()
        {
            Arena?.Close();
            Arena = null;
            Body?.Dispose();
            Body = null;
            Shell?.Discard();
            Shell = null;
        }

        private void OnDestroy() { Clear(); }
    }

    /// <summary>
    /// 岚君在的时候一直是雨天白昼的光，几点开打都一样；钟点照走，不动存档。
    /// 原来的天气和光照记着，它一走就还回去；换了图旧的天气管理器跟着没了，不用还。
    /// </summary>
    internal sealed class StormLordWeather : MonoBehaviour
    {
        private WeatherManager manager;
        private bool forced;
        private Weather value;
        private Action relight;
        private StormLordChill chill;

        /// <summary>它在场，光照定在白天：望月川的夜灯和月光也跟着收起来。</summary>
        internal static bool Daylight { get; private set; }

        private void Awake()
        {
            relight = RaidOfficialLighting.HoldDaylight(LevelConfig.Instance == null ? null : LevelConfig.Instance.timeOfDayConfig, Weather.Rainy);
            Daylight = relight != null;
            chill = StormLordChill.Open();
            if (!Daylight) Debug.LogWarning("[StormLord] 官方雨天光照取不到，天色照原来的钟点走");
            manager = WeatherManager.Instance;
            if (manager == null) return;
            forced = manager.ForceWeather;
            value = manager.ForceWeatherValue;
            manager.ForceWeather = true;
            manager.ForceWeatherValue = Weather.Rainy;
        }

        private void OnDestroy()
        {
            Daylight = false;
            if (relight != null) relight();
            relight = null;
            if (chill != null) chill.Leave();
            if (manager == null) return;
            manager.ForceWeather = forced;
            manager.ForceWeatherValue = value;
        }
    }

    /// <summary>
    /// 岚君带来的冷青天色：日光、天光和雾都压成青蓝，亮边带一点色散。数值照官方蓝光头目身边那圈冷光，
    /// 不带里面让人失温的那一项。官方头目的光环优先级是 99，这层压在上面，红光头目站在旁边也不变色。
    /// </summary>
    internal sealed class StormLordChill : MonoBehaviour
    {
        private const float Seconds = 2f;
        private Volume volume;
        private VolumeProfile look;
        private bool leaving;

        internal static StormLordChill Open()
        {
            var chill = new GameObject("BossRush_StormLordChill").AddComponent<StormLordChill>();
            chill.Paint();
            return chill;
        }

        /// <summary>岚君走了：慢慢散掉，散完自己收走。</summary>
        internal void Leave() { leaving = true; }

        private void Paint()
        {
            look = ScriptableObject.CreateInstance<VolumeProfile>();
            LightControl light = look.Add<LightControl>();
            light.enable.Override(true);
            light.skyColor.Override(new Color(0.4096f, 0.4625f, 0.4906f));
            light.equatorColor.Override(new Color(0.237f, 0.526f, 0.689f));
            light.groundColor.Override(new Color(0.193f, 0.611f, 1f));
            light.sunColor.Override(new Color(0.458f, 0.819f, 1f));
            light.fowColor.Override(new Color(0.3947f, 0.4352f, 0.4623f));
            light.sunIntensity.Override(0.6f);
            light.sunShadowHardness.Override(0.3f);
            light.SodaLightTint.Override(new Color(0.307f, 0.698f, 1f));
            SunFogTD fog = look.Add<SunFogTD>();
            fog.enable.Override(true);
            fog.fogColor.Override(new Color(0.242f, 0.705f, 0.9f));
            fog.sunColor.Override(new Color(1.149f, 2.802f, 3.637f));
            fog.clipPlanes.Override(new Vector2(29.52f, 95.54f));
            fog.sunPoint.Override(new Vector2(-2.63f, 1.23f));
            fog.sunSize.Override(1.85f);
            fog.sunPower.Override(1f);
            fog.sunAlphaGain.Override(0.001f);
            EdgeLight edge = look.Add<EdgeLight>();
            edge.edgeLightColor.Override(new Color(0.321f, 2.074f, 4f));
            look.Add<ChromaticAberration>().intensity.Override(0.25f);
            FilmGrain grain = look.Add<FilmGrain>();
            grain.intensity.Override(0.2f);
            grain.response.Override(0.3f);
            volume = gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 100f;
            volume.weight = 0f;
            volume.sharedProfile = look;
        }

        private void Update()
        {
            volume.weight = Mathf.MoveTowards(volume.weight, leaving ? 0f : 1f, Time.deltaTime / Seconds);
            if (leaving && volume.weight <= 0f) Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (look == null) return;
            foreach (VolumeComponent part in look.components) Destroy(part);
            Destroy(look);
        }
    }
}
