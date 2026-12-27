// ============================================================================
// BestiaryBossEncounters.cs - 三只 Boss 的地图遭遇（计划 6.11「放进地图」）：照蚀日花冠那一套，共用遭遇表与放置
// ============================================================================
// 龙裔遗族在零号区、焚天龙皇在风暴区、幽灵女巫在农场镇；表在 BossEncounterTable（每行场景名、圈心、门槛、在家概率、出没条件）。
// owner：BestiaryRuntimeModule（§4.15，不进宿主 partial）。每秒 Tick 判在不在、钉图钉；每帧 Frame 至多验一个候选点（花冠原节奏）。
// 一趟（一个 LevelManager）：
//   开图掷一次在家（30%），出没条件（岚潮后；女巫只在夜里；龙皇要本存档在地图里打倒过龙裔遗族）满足时记成「在」，之后这一趟都在；
//   在就从开图起把头目图钉钉在圈心（BossEncounterPins），玩家走进靠近带后按黄金角螺旋逐点验净空，一整轮没过先放宽一档，
//   放宽后仍不过、而且玩家确实在旁边（有候选落在靠近带里）才换备选圈心；找到就生成，成功后图钉挪到它身上，这一趟名额用掉。
//   生成走宿主原有的生成入口（同一只 Boss 的外形、技能、死亡处理），之前 Offer 一份地图版请求（BestiaryMapBossSpawn），
//   生成方法同步 Take：归属绑目标子场景、不进竞技场掉落登记与波次、死亡时走统一结算（BestiaryMapBossLoot）。
//   代际令牌：换关卡、出击状态没了就作废，在途的生成由生成方法自己判过期并回收。
// 只在正常官方出击里跑（OfficialRaidNow：没有任何 BossRush 模式、AfterInit 之后），百兽志出击状态没建立时不跑（夜里读它的时段）。
// 每帧成本：未在家 / 已用掉名额 / 等重试时一次 bool 与一次时间比较。
// ============================================================================

using System;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRush
{
    internal sealed class BestiaryBossEncounters
    {
        private readonly ModBehaviour owner;
        private LevelManager level;
        private Scene levelScene;
        private BossEncounterSite site;
        private Scene target;
        private CharacterMainControl boss;
        private bool rolled, home, present, armed, spawning, consumed, relaxed, pinned;
        private int anchor, candidate, inBandRound, generation;
        private float retryAt;

        /// <summary>开图掷点；离线夹具可换成定值。</summary>
        internal Func<float> Roll = () => UnityEngine.Random.value;

        internal BestiaryBossEncounters(ModBehaviour owner)
        {
            this.owner = owner;
        }

        internal BossEncounterSite Site { get { return site; } }
        internal CharacterMainControl Boss { get { return boss; } }

        /// <summary>图钉文字：Boss 名的本地化键（中英双语已注入）。</summary>
        internal static string LabelOf(string bossId)
        {
            if (bossId == MapBossIds.DragonDescendant) return DragonDescendantConfig.BOSS_NAME_KEY;
            if (bossId == MapBossIds.DragonKing) return DragonKingConfig.BossNameKey;
            if (bossId == MapBossIds.PhantomWitch) return PhantomWitchConfig.BossNameKey;
            if (bossId == MapBossIds.EclipseBloom) return EclipseBloomBoss.NameKey;
            return bossId;
        }

        private static BossEncounterSite SiteFor(string sceneName)
        {
            BossEncounterSite[] sites = BossEncounterTable.MapBosses;
            for (int i = 0; i < sites.Length; i++)
                if (string.Equals(sites[i].MainSceneName, sceneName, StringComparison.Ordinal)
                    || string.Equals(sites[i].SceneName, sceneName, StringComparison.Ordinal)) return sites[i];
            return null;
        }

        /// <summary>关卡 owner 换了就整份重置（同一关卡的主 / 子场景切换不算）。</summary>
        private bool Refresh()
        {
            Scene current;
            if (!EclipseBloomEncounterPlacement.TryGetLevelOwnerScene(out current))
            {
                if (level != null) Reset(null, default(Scene));
                return false;
            }
            if (level != LevelManager.Instance || levelScene.handle != current.handle) Reset(LevelManager.Instance, current);
            return true;
        }

        private void Reset(LevelManager nextLevel, Scene nextScene)
        {
            generation++;
            if (site != null) BossEncounterPins.Clear(site.BossId);
            level = nextLevel;
            levelScene = nextScene;
            site = nextLevel != null ? SiteFor(nextScene.name) : null;
            target = default(Scene);
            boss = null;
            rolled = home = present = armed = spawning = consumed = relaxed = pinned = false;
            anchor = candidate = inBandRound = 0;
            retryAt = 0f;
#if BOSSRUSH_DEV
            devHomePinObserved = false;
#endif
        }

        /// <summary>每秒（BestiaryRuntimeModule.Tick）：判在不在、钉圈心图钉、开放每帧找点。</summary>
        internal void Tick(BestiaryRuntimeModule module, BestiaryRaid raid, CharacterMainControl player)
        {
            if (!Refresh() || site == null) return;
            armed = false;
            if (consumed || module == null || raid == null || player == null || !module.OfficialRaidNow()) return;
            // 拆分版：龙裔、龙皇、幽灵女巫是竞技场的 Boss，竞技场包没生效时百兽志地图上不刷（交集：百兽志 + 竞技场）
            if (!BossRushPacks.IsOn(BossRushPackIds.Arena)) return;
            Scene scene;
            if (!BossEncounterPlacement.TryGetSiteScene(site, out scene)) return;
            if (!rolled)
            {
                rolled = true;
                home = BossEncounterRules.RollHome(site, Roll());
            }
            bool wasPresent = present;
            BestiarySaveData save = BestiaryLedger.Data;
            present = BossEncounterRules.Present(site, home, StormSurgeState.AfterFlip, raid.AtNightNow,
                save != null && save.DescendantSlainInMap, ForceHome);
            if (!present)
            {
                if (wasPresent)
                {
                    // 女巫未现身就到了白天：撤销圈心图钉和在途生成，下一次入夜沿用本趟的掷点。
                    generation++;
                    spawning = pinned = false;
                    BossEncounterPins.Clear(site.BossId);
                }
                return;
            }
            if (!wasPresent)
                Debug.Log(BestiaryData.LogPrefix + "MAP_BOSS_PRESENT id=" + site.BossId + " home=" + home + " forced=" + ForceHome);
            if (spawning) return;
            target = scene;
            if (!pinned || !BossEncounterPins.Has(site.BossId))
            {
                pinned = BossEncounterPins.Home(site.BossId, LabelOf(site.BossId),
                    BossEncounterPlacement.AnchorPosition(site, anchor, player.transform.position.y), scene);
            }
            armed = true;
        }

        /// <summary>每帧（BestiaryRuntimeModule.OnUpdate）：至多验一个候选点，找到就生成。</summary>
        internal void Frame()
        {
            if (!armed || spawning || consumed || Time.unscaledTime < retryAt) return;
            if (SceneLoader.IsSceneLoading || EclipseBloomEncounterPlacement.IsLoadingSubScene || !LevelManager.AfterInit) return;
            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null || player.Health == null || player.Health.IsDead) return;
            if (!EclipseBloomEncounterPlacement.IsCurrent(target, levelScene, level)) { armed = false; return; }
            Vector3 position;
            bool inBand;
            bool found = BossEncounterPlacement.TryResolveCandidate(site, anchor, candidate, player.transform.position, relaxed,
                out position, out inBand);
            if (inBand) inBandRound++;
            candidate = (candidate + 1) % site.SpiralCount;
            // 一帧最多验证一个位置；一轮失败后放宽一档（或换备选圈心）并退避，等待导航或玩家位置变化。
            retryAt = Time.unscaledTime + (candidate == 0 ? BossEncounterRules.RoundRetrySeconds : BossEncounterRules.CandidateRetrySeconds);
            if (!found && candidate == 0) EndRound();
            if (!found) return;
            Begin(position);
        }

        private void EndRound()
        {
            if (BossEncounterRules.ShouldRotateAnchor(site, relaxed, inBandRound))
            {
                anchor = (anchor + 1) % site.AnchorCount;
                relaxed = false;
                BossEncounterPins.Clear(site.BossId);
                CharacterMainControl player = CharacterMainControl.Main;
                pinned = BossEncounterPins.Home(site.BossId, LabelOf(site.BossId),
                    BossEncounterPlacement.AnchorPosition(site, anchor, player != null ? player.transform.position.y : 0f), target);
                ModBehaviour.DevLog("[Bestiary] " + site.BossId + " 圈心放宽后仍无合格点，换到备选圈心 #" + anchor);
            }
            else
            {
                relaxed = true;
            }
            inBandRound = 0;
        }

        private void Begin(Vector3 position)
        {
            spawning = true;
            armed = false;
            int token = ++generation;
            Spawn(token, position, site.BossId, target).Forget();
        }

        private bool Live(int token)
        {
            return token == generation && spawning && BestiaryRuntimeModule.Current != null;
        }

        private async UniTask Spawn(int token, Vector3 position, string bossId, Scene scene)
        {
            CharacterMainControl created = null;
            try
            {
                var request = new BestiaryMapBossSpawn(bossId, scene, levelScene, level, () => Live(token));
                UniTask<CharacterMainControl> task;
                BestiaryMapBossSpawn.Offer(request);
                try { task = Invoke(bossId, position); }
                finally { BestiaryMapBossSpawn.Withdraw(); }
                created = await task;
            }
            catch (Exception e)
            {
                Debug.LogWarning(BestiaryData.LogPrefix + "地图 Boss 生成失败 id=" + bossId + "：" + e.Message);
            }
            // 拿到的不是地图版（请求没被接住）：不能把竞技场版留在地图里。
            if (created != null && BestiaryMapBoss.MarkOf(created) == null)
            {
                Debug.LogWarning(BestiaryData.LogPrefix + "地图 Boss 没接住地图版请求，回收 id=" + bossId);
                UnityEngine.Object.Destroy(created.gameObject);
                created = null;
            }
            if (token != generation)
            {
                if (created != null && (created.Health == null || !created.Health.IsDead)) UnityEngine.Object.Destroy(created.gameObject);
                return;
            }
            spawning = false;
            if (created == null)
            {
                retryAt = Time.unscaledTime + BossEncounterRules.SpawnFailRetrySeconds;
                return;
            }
#if BOSSRUSH_DEV
            // Boss 可能比 Dev 用例先生成并移动。保存真正登记的固定图钉，随后仍由生产入口换成跟随图钉。
            Vector3 homePin;
            if (BossEncounterPins.DevReadPublishedPin(bossId, scene, null, out homePin))
            {
                devHomePin = homePin;
                devHomePinObserved = true;
            }
#endif
            boss = created;
            consumed = true;
            BossEncounterPins.OnBoss(bossId, LabelOf(bossId), created);
            BestiaryAbilityFx.PlayBossEntrance(bossId, created.transform.position, created.transform.forward);
            ShowWildEntranceBubble(bossId, created);
            Debug.Log(BestiaryData.LogPrefix + "MAP_BOSS_SPAWN id=" + bossId + " at=" + position + " anchor=" + anchor
                + " scene=" + scene.name + " life=" + StormSurgeBuff.BaseValueOf(created, StormSurgeBuff.StatHealth));
        }

        private static void ShowWildEntranceBubble(string bossId, CharacterMainControl created)
        {
            if (created == null) return;
            string line = null;
            if (bossId == MapBossIds.DragonDescendant)
                line = L10n.T("……灰还没凉，又来一个送柴的？", "...The ash isn't even cold, and more kindling walks in?");
            else if (bossId == MapBossIds.DragonKing)
                line = L10n.T("你身上……有那小子的灰味。", "You reek... of that whelp's ash.");
            else if (bossId == MapBossIds.PhantomWitch)
                line = L10n.T("麦子都低头了，你怎么还不睡？", "Even the wheat bows down. Why are you still awake?");
            if (string.IsNullOrEmpty(line)) return;
            BossSignatureTell.Say(created, line, 3.2f);
        }

        private UniTask<CharacterMainControl> Invoke(string bossId, Vector3 position)
        {
            if (owner == null) return UniTask.FromResult<CharacterMainControl>(null);
            if (bossId == MapBossIds.DragonDescendant)
                return owner.SpawnDragonDescendant(position, false, false, false, true, null);
            if (bossId == MapBossIds.DragonKing)
                return owner.SpawnDragonKing(position, false, false, true, null);
            if (bossId == MapBossIds.PhantomWitch)
                return owner.SpawnPhantomWitch(position, false, false, PhantomWitchDeathPresentation.Standard, 1f, true, null);
            return UniTask.FromResult<CharacterMainControl>(null);
        }

        /// <summary>出击结束、模块卸载：作废在途生成。场上的 Boss 归各自的子场景，随场景回收。</summary>
        internal void Dispose()
        {
            Reset(null, default(Scene));
        }

#if BOSSRUSH_DEV
        private bool devHomePinObserved;
        private Vector3 devHomePin;

        internal bool DevReadHomePin(out Vector3 position)
        {
            position = Vector3.zero;
            if (site == null) return false;
            if (!consumed) return BossEncounterPins.DevReadPublishedPin(site.BossId, target, null, out position);
            position = devHomePin;
            return devHomePinObserved;
        }

        /// <summary>F3：强制「在家」（跳过掷骰与时段 / 前置，仍要岚潮后）。只在内存。</summary>
        internal static bool DevForceHome;
        private static bool ForceHome { get { return DevForceHome; } }

        /// <summary>
        /// F3：在玩家前方 meters 米处直接生成（跳过圈心与净空检查，仍要这一趟在、仍走地图版请求）。
        /// again 为真时上一只已经倒下也再放一只（验「当天第二次打倒」，名额照样用掉）。
        /// </summary>
        internal bool DevSpawnNear(float meters, bool again, out string error)
        {
            error = null;
            CharacterMainControl player = CharacterMainControl.Main;
            if (site == null) { error = "not_a_boss_map"; return false; }
            if (spawning) { error = "spawning"; return false; }
            if (consumed && !(again && (boss == null || boss.Health == null || boss.Health.IsDead))) { error = "already_spawned"; return false; }
            if (!present || !target.IsValid()) { error = "not_present"; return false; }
            if (player == null) { error = "no_player"; return false; }
            Vector3 at = player.transform.position, forward = player.transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
            forward.Normalize();
            for (int i = 0; i < 8; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, i * 45f, 0f) * forward, position;
                if (!SpawnPositionHelper.TryResolveReachableFrom(at + dir * meters, at, 3f, SpawnPositionHelper.DefaultLiftOffset, out position)) continue;
                consumed = false;
                boss = null;
                Begin(position);
                return true;
            }
            error = "no_reachable_point";
            return false;
        }

        internal string DevDescribe()
        {
            if (site == null) return "site=none";
            return "site=" + site.BossId + " rolled=" + rolled + " home=" + home + " present=" + present + " armed=" + armed
                + " spawning=" + spawning + " consumed=" + consumed + " anchor=" + anchor + " candidate=" + candidate
                + " relaxed=" + relaxed + " pinned=" + pinned + " boss=" + (boss != null);
        }

        internal bool DevPresent { get { return present; } }
        internal bool DevConsumed { get { return consumed; } }
#else
        private static bool ForceHome { get { return false; } }
#endif
    }
}
