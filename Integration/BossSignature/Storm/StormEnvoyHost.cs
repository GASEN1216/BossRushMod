// ============================================================================
// StormEnvoyHost.cs - 岚使的场子、名字、出场和掉落；岚君自己来的那一次也在这里管
// ============================================================================
// 岚潮以后，潮闸镇、末班编组站、天空岛各藏着一只岚使：这一趟清干净一处岚眼，它就在自己的场子里等着，地图上多一枚图钉。
// 三只都打倒过，下一趟望月川的水面上立起一道风柱，走近了岚君睁眼；打赢过它以后改摇召岚铃（StormBell）。
// 打倒过谁记在百兽志的击杀数里（BestiaryLedger.RecordKill），不另开存档字段。
// ============================================================================

using System;
using Cysharp.Threading.Tasks;
using Saves;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRush
{
    /// <summary>一只岚使在哪张图、睡在哪、脸朝哪。</summary>
    internal sealed class StormEnvoyDen
    {
        internal readonly StormEnvoyKind Kind;
        internal readonly string Biome, NameKey, NameCN, NameEN, ClueCN, ClueEN;
        internal readonly Vector3 At;
        internal readonly float Yaw;
        internal readonly int Weapon, Token;

        internal StormEnvoyDen(StormEnvoyKind kind, string biome, string nameKey, string nameCN, string nameEN, Vector3 at, float yaw, int weapon, int token, string clueCN, string clueEN)
        {
            Kind = kind;
            Biome = biome;
            NameKey = nameKey;
            NameCN = nameCN;
            NameEN = nameEN;
            At = at;
            Yaw = yaw;
            Weapon = weapon;
            Token = token;
            ClueCN = clueCN;
            ClueEN = clueEN;
        }

        internal string Id { get { return StormEnvoyRules.Ids[(int)Kind]; } }
    }

    internal static class StormEnvoyHost
    {
        /// <summary>坐标都在隔离副本里按导航网格与墙体射线取的开阔处；开图时再贴一次真实地面。</summary>
        private static readonly StormEnvoyDen[] Dens =
        {
            new StormEnvoyDen(StormEnvoyKind.Anchor, "Tidegate", "BossRush_StormEnvoy_Anchor", "沉锚", "Sunken Anchor", new Vector3(-37.6f, 0.75f, -38f), 180f, BossRushItemIds.AnchorChainCannon, BossRushItemIds.EnvoyTokenTide,
                "码头那边有铁链在响。", "Chains are rattling down by the dock."),
            new StormEnvoyDen(StormEnvoyKind.Derail, "LastShift", "BossRush_StormEnvoy_Derail", "脱轨", "Derailed", new Vector3(-12f, -0.1f, 23f), 180f, BossRushItemIds.SpikeRepeater, BossRushItemIds.EnvoyTokenIron,
                "有趟时刻表上没有的车拉了一声笛。", "A whistle. That train isn't on the timetable."),
            new StormEnvoyDen(StormEnvoyKind.Longsail, "SkyIsland", "BossRush_StormEnvoy_Longsail", "长帆", "Longsail", new Vector3(-164f, 16f, 64f), 180f, BossRushItemIds.Sailblade, BossRushItemIds.EnvoyTokenCloud,
                "风里有帆布抖开的声音。", "Somewhere in the wind, canvas snaps open."),
        };
        internal const string LordId = "mw_stormlord", LordBiome = "Moonwatch";
        private static bool spawning;

        internal static StormEnvoyDen DenIn(string biome)
        {
            for (int i = 0; i < Dens.Length; i++) if (string.Equals(Dens[i].Biome, biome, StringComparison.Ordinal)) return Dens[i];
            return null;
        }

        internal static StormEnvoyDen DenOf(StormEnvoyKind kind) { return kind == StormEnvoyKind.None ? null : Dens[(int)kind]; }

        /// <summary>图鉴里这几只的立绘在 Assets/ui/Codex/codex_portrait_…png，正式版从 production_icons 取。</summary>
        internal static bool OwnKey(string nameKey)
        {
            if (nameKey == StormLordHost.NameKey) return true;
            for (int i = 0; i < Dens.Length; i++) if (Dens[i].NameKey == nameKey) return true;
            return false;
        }

        /// <summary>图鉴里显示的名字；不是这几只就返回 null。</summary>
        internal static string DisplayName(string nameKey)
        {
            if (nameKey == StormLordHost.NameKey) return StormLordHost.DisplayName;
            for (int i = 0; i < Dens.Length; i++) if (Dens[i].NameKey == nameKey) return L10n.T(Dens[i].NameCN, Dens[i].NameEN);
            return null;
        }

        internal static void InjectLocalization()
        {
            for (int i = 0; i < Dens.Length; i++) LocalizationHelper.InjectLocalization(Dens[i].NameKey, L10n.T(Dens[i].NameCN, Dens[i].NameEN));
            StormLordHost.InjectLocalization();
        }

        /// <summary>打倒过谁：一位一只，第四位是岚君。</summary>
        internal static int Beaten()
        {
            int mask = 0;
            for (int i = 0; i < Dens.Length; i++) if (BestiaryLedger.Kills(Dens[i].Id) > 0) mask = StormEnvoyRules.Mark(mask, Dens[i].Kind);
            return BestiaryLedger.Kills(LordId) > 0 ? mask | StormEnvoyRules.LordBeaten : mask;
        }

        /// <summary>确认死亡就把当前出击的击杀入队，地图掉落仍由收场演出发放。</summary>
        internal static bool RecordDefeat(string id, int slot)
        {
            bool first = false;
            try
            {
                if (slot < 0 || SavesSystem.CurrentSlot != slot) return false;
                first = BestiaryLedger.Kills(id) <= 0;
                StormStoryRuntimeModule.PrepareForStormProgress();
                if (BestiaryLedger.RecordKill(id, false, BestiarySlot.Common))
                    StormStoryRuntimeModule.NotifyStormProgress();
            }
            catch (Exception e) { ModBehaviour.DevLog("[StormEnvoy] [WARNING] 击杀记账失败: " + e.Message); }
            return first;
        }

        /// <summary>把这只岚使放进它的场子里睡着。刷不出来返回 null，原因写日志。</summary>
        internal static async UniTask<StormEnvoy> SpawnAsync(StormEnvoyDen den, Vector3 home, float yaw, Func<bool> isCurrent, ModBehaviour owner = null)
        {
            if (den == null || spawning || StormEnvoy.Active != null) return null;
            spawning = true;
            StormShell shell = null;
            int scene = SceneManager.GetActiveScene().handle;
            Func<bool> still = () => !SceneLoader.IsSceneLoading && SceneManager.GetActiveScene().handle == scene && (isCurrent == null || isCurrent());
            try
            {
                InjectLocalization();
                shell = await StormShell.BorrowAsync(den.NameKey, den.NameKey, home, StormEnvoyRules.Health, still);
                StormEnvoy envoy = StormEnvoy.Begin(shell.Boss, shell.Preset, den.Kind, home, yaw, Broken, (boss, point) => Beat(boss, point, owner));
                BossKillPace.Enroll(shell.Boss, 1f, StormEnvoyRules.KillSeconds);
                shell.ShowHealth();
                ModBehaviour.DevLog("[StormEnvoy] " + den.NameCN + "来了，生命 " + shell.Boss.Health.MaxHealth + " 位置 " + home);
                return envoy;
            }
            catch (Exception e)
            {
                if (shell != null) shell.Discard();
                if (!(e is OperationCanceledException)) Debug.LogError("[StormEnvoy] " + den.NameCN + "刷不出来: " + e.Message);
                return null;
            }
            finally { spawning = false; }
        }

        // ---------------- 掉落 ----------------

        /// <summary>断一招掉几块岚晶。</summary>
        private static void Broken(StormEnvoy envoy, Vector3 at)
        {
            BestiaryDrops.DropStack(BestiaryItemIds.StormCrystal, StormEnvoyRules.BreakCrystals, at + Vector3.up * 0.5f);
        }

        /// <summary>打死了：它自己的那把兵器、信物和岚晶。</summary>
        private static void Beat(StormEnvoy envoy, Vector3 at, ModBehaviour owner)
        {
            StormEnvoyDen den = DenOf(envoy.Kind);
            Vector3 up = Vector3.up * 0.5f;
            BestiaryDrops.DropStack(den.Weapon, 1, at + up);
            BestiaryDrops.DropStack(den.Token, 1, at + up);
            BestiaryDrops.DropStack(BestiaryItemIds.StormCrystal, StormEnvoyRules.Crystals, at + up);
            // 初胜必出，复战八分之一。孵化与蛋的发放沿用遗种巢的启用条件。
            if (envoy.FirstKill || UnityEngine.Random.value < .125f)
            {
                try
                {
                    if (owner != null && PetNestDropService.TryDropEgg(owner, den.NameKey, at + up))
                        BestiaryAbilityFx.BlueprintWisp(at);
                }
                catch (Exception e) { ModBehaviour.DevLog("[StormEnvoy] 留蛋失败 " + e.Message); }
            }
            if (!envoy.FirstKill) return;
            try
            {
                int mask = Beaten() & StormEnvoyRules.AllBeaten;
                int count = ((mask & 1) != 0 ? 1 : 0) + ((mask & 2) != 0 ? 1 : 0) + ((mask & 4) != 0 ? 1 : 0);
                if (count >= 3)
                    BestiaryFxInkBanner.Show(L10n.T("三风俱散——望月川的坝顶，此刻一定起了风柱。", "All three winds have broken—a wind column must now rise over Moonwatch Dam."));
                else if (count == 2)
                    BestiaryFxInkBanner.Show(L10n.T("又一阵旧风散了，只剩最后一处还在云下作响。", "Another old wind scatters; only one still howls beneath the clouds."));
                else
                    BestiaryFxInkBanner.Show(L10n.T("旧物归寂，余风却仍扯着罗盘往北偏去。", "The relic falls still, yet the stray wind still tugs the compass north."));
            }
            catch (Exception e) { ModBehaviour.DevLog("[StormEnvoy] [WARNING] 击败横幅失败: " + e.Message); }
        }
    }
}
