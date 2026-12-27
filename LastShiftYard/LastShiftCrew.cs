using System;
using System.Collections.Generic;
using Duckov.Utilities;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// 站场里不是拾荒者身形的两种岗位（2026-12-24 owner「确保不要都是拾荒者」）：轨检机与道钉工。人数一个不加，只把巡道工、检车员的一部分席位换给他们；
    /// 岗位怎么分在 <see cref="Crewed"/> 与 <see cref="SquadDefs"/>，招式各写在挂到角色上的组件里，表现池（甩锤的预警）归这里、随整趟收走。
    /// 官方预设查不到时岗位退回巡道工，不影响其余刷怪。
    /// </summary>
    internal sealed partial class LastShiftEnemies
    {
        /// <summary>流动巡逻每四席换一席成新身形。</summary>
        private const int CrewEvery = 4;
        /// <summary>一屏多一点：这么近的两个同岗不穿一样的。</summary>
        private const float SameScreen = 32f;
        private const int Sledge = 95;
        private const float CrawlerHealth = 60f, SpikerHealth = 100f;
        /// <summary>
        /// 轨检机那挺机枪打 7.5 折：子弹自带 2 点穿甲、一梭子又长又准，照原样打，穿 3 级甲的人要比挨原来那名检车员多疼四成。
        /// 折完，穿 3–6 级甲的人挨它和挨检车员差不多疼（2026-12-25 按官方预设的枪、弹、连射时长离线算过）。
        /// </summary>
        private const float CrawlerGun = .75f;
        /// <summary>轨检机短路时，多远以内、看得见的押运会被它咬上。</summary>
        private const float HaywireReach = 14f;
        /// <summary>
        /// 短路的机器换的官方 AI 互打系数（伤害乘「打人的 ÷ 挨打的」）：它咬押运只有一半疼，押运打它疼一倍。一台坏机器换一两个人、十几秒收场，不能替玩家清掉一整队；
        /// 打玩家、挨玩家的打不经过这一项。
        /// </summary>
        private const float HaywireClash = .5f;
        private static readonly Color BallastStone = new Color(.56f, .52f, .47f, 1f), BallastDust = new Color(.97f, .93f, .85f, .8f);

        private CharacterRandomPreset crawlerSource, spikerSource, bruteSource;
        private EnemyStrikeMarkPool crewMarks;
        private int roamSeats;

        internal static bool IsCrewPost(LastShiftPost post) { return post == LastShiftPost.Crawler || post == LastShiftPost.Spiker; }

        private void BuildCrew()
        {
            crawlerSource = EnemyBodyKit.Find(EnemyBodyKit.Crawler);
            spikerSource = EnemyBodyKit.Find(EnemyBodyKit.MeleeScav);
            bruteSource = EnemyBodyKit.Find(EnemyBodyKit.Brute);
            if (crawlerSource == null) Debug.LogWarning(LastShiftRaidScene.LogTag + " 找不到官方机器蛛预设，轨检机改由巡道工顶岗");
            if (spikerSource == null || bruteSource == null) Debug.LogWarning(LastShiftRaidScene.LogTag + " 找不到官方近战拾荒者或壮汉预设，道钉工改由巡道工顶岗");
            crewMarks = new EnemyStrikeMarkPool(world.Root.transform, world.TryGroundAt, BallastStone, BallastDust);
        }

        /// <summary>
        /// 会话在黑幕底下调（<see cref="LastShiftSession"/>，它占着随身件模型的租约）：模型读好，甩锤、封线、红灯点名各空走一遍。
        /// 各自兜住异常：没预热成只是头一回慢一点。一帧做完、不分帧：这时读条已经收了、画面全黑，分开只会让黑幕更长。
        /// </summary>
        internal static void PreloadCrew(Transform root)
        {
            LastShiftEnemyIdentity.Preload();
            EnemyStrikeMark.Preload();
            LastShiftChiefFx.Preload(root);
            LastShiftLeaderFx.Preload(root);
        }

        /// <summary>
        /// 流动巡逻里换几席出来：检车员换轨检机，巡道工换道钉工；固定岗、押运员与队长不动。
        /// 席位自己数，不用全场编号（守货岗四人一队把编号带着走，余数会连着重样）；同一种场上只走一名——他们走同一条线，两名会肩并肩停在一起。
        /// </summary>
        private LastShiftPost Crewed(LastShiftPost post, string duty)
        {
            LastShiftPost trade = post == LastShiftPost.Inspector ? LastShiftPost.Crawler : post == LastShiftPost.Walker ? LastShiftPost.Spiker : post;
            if (duty != null || trade == post || roamSeats++ % CrewEvery != 1) return post;
            foreach (Guard g in guards) if (g.Duty == null && g.Post == trade && Counts(g)) return post;
            foreach (Guard g in queue) if (g.Duty == null && g.Post == trade) return post;
            return Staffed(trade);
        }

        /// <summary>
        /// 这一名穿哪一身：从编号那一身起，一屏以内的同岗穿着的先避开，避不开再挑全场穿的人最少的。只在刷出来那一刻算一次。
        /// </summary>
        private int WearSeat(Guard fresh, Vector3 at)
        {
            int sets = LastShiftEnemyIdentity.Wears(fresh.Post), first = (fresh.Index & 0x7fffffff) % sets, best = first;
            if (sets > 1)
            {
                var worn = new int[sets];
                foreach (Guard g in guards)
                {
                    if (g == fresh || g.Post != fresh.Post || g.Wear < 0 || !IsAlive(g)) continue;
                    worn[g.Wear] += (g.Character.transform.position - at).sqrMagnitude < SameScreen * SameScreen ? 100 : 1;
                }
                for (int k = 1; k < sets; k++) if (worn[(first + k) % sets] < worn[best]) best = (first + k) % sets;
            }
            fresh.Wear = best;
            return best;
        }

        /// <summary>这个岗位的底模在不在；不在就由巡道工顶上。</summary>
        private LastShiftPost Staffed(LastShiftPost post)
        {
            if (post == LastShiftPost.Crawler && crawlerSource == null) return LastShiftPost.Walker;
            if (post == LastShiftPost.Spiker && (spikerSource == null || bruteSource == null)) return LastShiftPost.Walker;
            return post;
        }

        private CharacterRandomPreset CrewSource(LastShiftPost post)
        {
            return post == LastShiftPost.Crawler ? crawlerSource : post == LastShiftPost.Spiker ? spikerSource : null;
        }

        /// <summary>
        /// 底数写在这里，之后照普通岗位乘 <see cref="LastShiftCombatTuning"/>：
        /// 轨检机 60 血（成品 90，护甲 4），枪比拾荒者准不了多少（官方那台反应 0.15 秒、散布 0.35，太像炮台）；道钉工 100 血（成品 150），不穿甲。
        /// </summary>
        private void TuneCrew(CharacterRandomPreset clone, LastShiftPost post)
        {
            if (post == LastShiftPost.Crawler)
            {
                EnemyBodyKit.TameMachine(clone, scav ?? spikerSource);
                clone.health = CrawlerHealth;
                clone.damageMultiplier = CrawlerGun;
                clone.reactionTime = .55f;
                clone.shootDelay = .35f;
                clone.gunScatterMultiplier = .55f;
            }
            else if (post == LastShiftPost.Spiker)
            {
                EnemyBodyKit.SwapBody(clone, bruteSource);
                clone.health = SpikerHealth;
            }
        }

        private void BindCrew(Guard g)
        {
            if (g.Post == LastShiftPost.Crawler)
            {
                g.Character.gameObject.AddComponent<LastShiftCrawler>().Bind(g.Character, g.Ai, valid, () => Haywire(g));
                return;
            }
            // 大锤本来就在近战拾荒者的刀池里；这里钉死成大锤，也不随尸体多掉一把。
            try { EnemyOutfitKit.EquipFixedWeapon(g.Character, "MeleeWeapon", Sledge, "Item_HammerL", 0, true, false); }
            catch (Exception e) { Debug.LogWarning(LastShiftRaidScene.LogTag + " 道钉工没拿到大锤，沿用原来的近战武器：" + e.Message); }
            var spiker = g.Character.gameObject.AddComponent<LastShiftSpiker>();
            spiker.Bind(g.Character, g.Ai, crewMarks, text => Bark(g, text), valid);
            spikers.Add(spiker);
        }

        /// <summary>
        /// 轨检机短路了：换回机器蛛出厂的阵营，押运和玩家都成了它的敌人（不能用 <see cref="Teams.all"/>：官方那一队连自己都算敌人，它会一直搜到自己）。
        /// 先咬近处看得见的押运，最近的两个也掉头对付它；附近没有押运就接着打玩家。之后找谁打都归官方选敌。押运长不掺和：不能拿机器把他引开。
        /// </summary>
        private void Haywire(Guard machine)
        {
            if (closed || !IsAlive(machine) || machine.Ai == null) return;
            machine.Character.SetTeam(Teams.lab);
            // 短路前接的差事（警铃、车铃、蜂鸣器叫它去的地方）一并作废。
            machine.Lured = false; machine.BellUntil = -1f; machine.GoalKey = 0;
            // 克隆出来的预设只归它自己，改了不碰别的机器。
            if (machine.Character.characterPreset != null) machine.Character.characterPreset.aiCombatFactor = HaywireClash;
            Vector3 eye = machine.Character.transform.position + Vector3.up * .9f;
            Guard first = null, second = null;
            float near = HaywireReach * HaywireReach, next = near;
            foreach (Guard g in guards)
            {
                if (g == machine || g.Boss || !IsAlive(g) || g.Ai == null || g.Frozen || g.Suspended || !Team.IsEnemy(g.Character.Team, Teams.lab)) continue;
                Vector3 to = g.Character.transform.position + Vector3.up * .9f;
                float sqr = (to - eye).sqrMagnitude;
                if (sqr >= next || Physics.Linecast(eye, to, GameplayDataSettings.Layers.wallLayerMask, QueryTriggerInteraction.Ignore)) continue;
                if (sqr < near) { second = first; next = near; first = g; near = sqr; }
                else { second = g; next = sqr; }
            }
            Debug.Log(LastShiftRaidScene.LogTag + " CRAWLER_HAYWIRE id=" + machine.Id + " bites=" + (first != null ? first.Id : "player"));
            if (first == null) return;
            Turn(machine, first.Character);
            Turn(first, machine.Character);
            if (second != null) Turn(second, machine.Character);
            Guard voice = first.Post != LastShiftPost.Crawler ? first : second;
            // 两个都是机器就没人喊。
            if (voice != null && voice.Post != LastShiftPost.Crawler) Bark(voice, L10n.T("机器疯了！先打它！", "It's gone haywire! Shoot it!"));
        }

        /// <summary>短路的机器谁的话都不听：头目点名、压上、警铃、轨道车铃、试车蜂鸣器、来车跟车、封站搜站都跳过它，脱战后只走自己的线。</summary>
        private static bool OffLeash(Guard g) { return g.Post == LastShiftPost.Crawler && g.Character.Team == Teams.lab; }

        private static void Turn(Guard g, CharacterMainControl on)
        {
            if (on.mainDamageReceiver == null) return;
            g.Ai.searchedEnemy = on.mainDamageReceiver;
            g.Ai.SetNoticedToTarget(on.mainDamageReceiver);
            g.Ai.noticed = true;
        }

        private readonly List<LastShiftSpiker> spikers = new List<LastShiftSpiker>();
        private sealed class HammerView
        {
            internal int Id;
            internal float Start, Seen;
            internal EnemyStrikeMark Mark;
        }
        private readonly List<HammerView> hammerViews = new List<HammerView>();

        internal LastShiftSpiker.Warning[] CaptureHammers()
        {
            List<LastShiftSpiker.Warning> active = null;
            for (int i = spikers.Count - 1; i >= 0; i--)
            {
                LastShiftSpiker spiker = spikers[i];
                if (spiker == null) { spikers.RemoveAt(i); continue; }
                var warning = spiker.CaptureWarning(spiker.gameObject.GetInstanceID());
                if (warning == null) continue;
                if (active == null) active = new List<LastShiftSpiker.Warning>();
                active.Add(warning);
            }
            return active == null ? null : active.ToArray();
        }

        // 客机只画房主锁定的落点。收不到下一帧时也要能自己收掉预警。
        internal void ApplyHammers(LastShiftSpiker.Warning[] attacks)
        {
            if (!BossRushCoop.IsClient) return;
            if (attacks != null && attacks.Length <= 32)
            {
                foreach (var a in attacks)
                {
                    if (a == null || !(a.Length > .5f && a.Length <= LastShiftSpiker.Reach)
                        || !(a.Elapsed >= 0f && a.Elapsed <= LastShiftSpiker.Windup + LastShiftSpiker.Flight)
                        || !(a.Direction.sqrMagnitude > .98f && a.Direction.sqrMagnitude < 1.02f)
                        || !(a.Origin.sqrMagnitude < 100000000f)) continue;
                    HammerView view = null;
                    foreach (var v in hammerViews) if (v.Id == a.Id) { view = v; break; }
                    if (view == null)
                    {
                        if (a.Elapsed >= LastShiftSpiker.Windup) continue;
                        if (crewMarks == null) crewMarks = new EnemyStrikeMarkPool(world.Root.transform, world.TryGroundAt, BallastStone, BallastDust);
                        var mark = crewMarks.Rent();
                        if (mark == null) continue;
                        mark.Lane(a.Origin + a.Direction * .5f, a.Direction, a.Length - .5f, LastShiftSpiker.HalfWidth);
                        view = new HammerView { Id = a.Id, Mark = mark, Start = Time.time - a.Elapsed };
                        hammerViews.Add(view);
                    }
                    view.Start = Mathf.Min(view.Start, Time.time - a.Elapsed);
                    view.Seen = Time.time;
                }
            }
            for (int i = hammerViews.Count - 1; i >= 0; i--)
            {
                if (hammerViews[i].Seen == Time.time) continue;
                hammerViews[i].Mark.Withdraw();
                hammerViews.RemoveAt(i);
            }
        }

        internal void TickHammerWarnings()
        {
            for (int i = hammerViews.Count - 1; i >= 0; i--)
            {
                HammerView v = hammerViews[i];
                float k = (Time.time - v.Start) / LastShiftSpiker.Windup;
                if (k < 1f) v.Mark.Charge(k);
                else { v.Mark.Strike(); hammerViews.RemoveAt(i); }
            }
        }

        private void DisposeCrew()
        {
            spikers.Clear();
            hammerViews.Clear();
            if (crewMarks != null) crewMarks.Dispose();
            crewMarks = null;
        }
    }
}
