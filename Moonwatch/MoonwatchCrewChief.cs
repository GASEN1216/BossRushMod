using System;
using System.Collections;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Duckov.UI.DialogueBubbles;
using Duckov.Utilities;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// COMPAT：望月川「合龙班」三位地盘头目的装配与招式（规则与五栏在 <see cref="MoonwatchCrewRules"/>）。
    /// 装配口径照天空岛头目（<see cref="SkyIslandBossForge.TryApply"/>）：名字与图标 → 专属捏脸 → 配专属装备 → 体型 → 专属掉落 → 招式；
    /// 只是档案在望月川自己这边，不登记进天空岛的档案表，也不发天空岛的击败事件（首杀手记那条线不接）。
    ///
    /// 招式期间暂停官方 AI（不走、不开枪），结束时由 <see cref="BossAIController.Resume"/> 重新认人。
    /// 每帧只在有波在走、有击退或顿帧要收的时候干活；其余按 <see cref="MoonwatchCrewRules.TickInterval"/> 节流。
    /// 只订自己身上的 Health 事件，OnDestroy 成对退订；圈、波、顿帧、体型在 OnDead / OnDisable / OnDestroy 里收回。
    /// </summary>
    internal sealed class MoonwatchCrewChief : MonoBehaviour
    {
        private const float HitStopSeconds = 0.12f;
        private const float BounceSeconds = 0.28f;
        private const float WaveWidth = 0.55f;
        private const float PuffEvery = 0.12f;

        // ====================================================================
        // 装配
        // ====================================================================

        /// <param name="inRiver">这一点是不是河槽里的面（望月川导航面铺进了河床，水面盖住地上的圈）；为 null 按不在河里。</param>
        internal static bool TryApply(CharacterMainControl created, MoonwatchCrewRules.Profile crew, SkyIslandBossContext context,
            Func<Vector3, bool> inRiver)
        {
            if (created == null || crew == null || context == null) return false;
            if (created.GetComponent<MoonwatchCrewChief>() != null) return true;
            SkyIslandBossProfile profile = crew.Boss;
            ApplyIdentity(created, crew);
            BossKillPace.Enroll(created);
            // 捏脸、配装、掉落都是可失败的装饰：坏了这一位照常参战，只是少一样。
            try { SkyIslandResidents.ApplyBattleFace(created, profile.FaceId); }
            catch (Exception e) { Debug.LogWarning("[MoonwatchCrew] 专属捏脸失败（照常参战）：" + profile.Id + " " + e.Message); }
            string reason;
            if (!SkyIslandBossForge.TryEquip(created, profile, out reason))
                Debug.LogWarning("[MoonwatchCrew] 配装失败，" + profile.Id + " 以无专属装备形态参战：" + reason);
            try
            {
                if (created.characterModel != null && !Mathf.Approximately(profile.Scale, 1f))
                    created.characterModel.transform.localScale = Vector3.one * profile.Scale;
            }
            catch (Exception e) { Debug.LogWarning("[MoonwatchCrew] 体型缩放失败：" + e.Message); }
            try
            {
                int seed = unchecked(Environment.TickCount ^ created.GetInstanceID() ^ SkyIslandLootTables.StableHash(profile.Id));
                created.gameObject.AddComponent<SkyIslandBossLoot>().Bind(created, profile, seed);
            }
            catch (Exception e) { Debug.LogWarning("[MoonwatchCrew] 专属掉落装配失败（官方掉落照常）：" + e.Message); }
            try { created.gameObject.AddComponent<MoonwatchCrewChief>().Bind(created, crew, context, inRiver); }
            catch (Exception e)
            {
                Debug.LogWarning("[MoonwatchCrew] 招式装配失败（只剩官方 AI）：" + e.Message);
                return false;
            }
            return true;
        }

        private static void ApplyIdentity(CharacterMainControl created, MoonwatchCrewRules.Profile crew)
        {
            try
            {
                LocalizationHelper.InjectLocalization(crew.Boss.NameKey, MoonwatchCrewRules.Name(crew));
                CharacterRandomPreset preset = created.characterPreset;
                if (preset == null) return;
                // 这是本次生成克隆出来的 preset（TidegatePresetOwner 持有），改它不污染官方角色池；击杀记在自己的键下。
                preset.nameKey = crew.Boss.NameKey;
                preset.showName = true;
                preset.showHealthBar = true;
                if (BossRushEagerReflectionCache.CharacterRandomPreset_CharacterIconType != null)
                    BossRushEagerReflectionCache.CharacterRandomPreset_CharacterIconType.SetValue(preset, CharacterIconTypes.boss);
            }
            catch (Exception e) { Debug.LogWarning("[MoonwatchCrew] 名字与图标失败：" + e.Message); }
        }

        // ====================================================================
        // 状态
        // ====================================================================

        private sealed class Wave
        {
            internal Vector3 Origin;
            internal float From, To, Speed, Started, Last, NextPuff;
            internal bool Spent;
            internal LineRenderer Line;
        }

        private CharacterMainControl boss;
        private Health health;
        private AICharacterController ai;
        // 出招停手：BossAIController.Pause 关 AI 组件、收枪，并暂停官方行为树（GraphOwner），按角色计数，
        // 和望月川道具的震晕叠在一起也不会被对方提前放开（BossAIPauseLease）。
        private BossAIController aiControl;
        private MoonwatchCrewRules.Profile crew;
        private SkyIslandBossContext context;
        private Func<Vector3, bool> inRiver;
        private int variant, moves;
        private float nextTick, nextMoveAt = -1f, engagedAt = -1f, hurtByPlayerAt = -100f;
        private bool subscribed, finished, busy, bracing, braceHit, resumePending;
        private bool secondPhase, hatEquipped, jacketEquipped, bagEquipped, hatAnnounced, jacketAnnounced, toolsAnnounced;
        private LineRenderer reachRing, coreRing, braceRing, counterRing;
        private readonly List<Wave> waves = new List<Wave>(2);
        private Vector3 knockDirection;
        private float knockUntil = -1f;
        private Animator stopped;
        private float stoppedSpeed, stopUntil = -1f;
        private float baseScale = 1f, squash, bounceAt = -1f;

        /// <summary>只读，给 Dev 探针：完整出过几招、正在不在招里、第几位。</summary>
        internal int Moves { get { return moves; } }
        internal bool Busy { get { return busy; } }
        internal int Variant { get { return variant; } }
        internal int WavesAlive { get { return waves.Count; } }

        private void Bind(CharacterMainControl character, MoonwatchCrewRules.Profile value, SkyIslandBossContext ctx, Func<Vector3, bool> river)
        {
            boss = character;
            inRiver = river;
            crew = value;
            context = ctx;
            variant = value.Variant;
            health = character.Health;
            if (health == null) throw new InvalidOperationException("合龙班缺少生命组件");
            baseScale = value.Boss.Scale > 0f ? value.Boss.Scale : 1f;
            ai = character.GetComponentInChildren<AICharacterController>(true);
            // 三位都穿整套行头，但各自只认自己那件的联动；配装失败没穿上的那件不算数（配装在这之前做完）。
            hatEquipped = !SkyIslandBossForge.PieceBroken(character.GetHelmatItem(), BossRushItemIds.MoonwatchCrewHardHat);
            jacketEquipped = !SkyIslandBossForge.PieceBroken(character.GetArmorItem(), BossRushItemIds.MoonwatchCrewJacket);
            bagEquipped = !SkyIslandBossForge.PieceBroken(SkyIslandBossProps.WornIn(character, "Backpack"), BossRushItemIds.MoonwatchCrewToolBag);
            try { aiControl = new BossAIController(character, "Moonwatch" + value.Boss.Id); }
            catch (Exception e)
            {
                aiControl = null;
                Debug.LogWarning("[MoonwatchCrew] AI 暂停控制不可用，出招时不停手：" + e.Message);
            }
            health.OnDeadEvent.AddListener(OnDead);
            health.OnHurtEvent.AddListener(OnHurt);
            subscribed = true;
        }

        private void Update()
        {
            if (finished || boss == null || health == null) return;
            float now = Time.time;
            if (knockUntil >= 0f || stopUntil >= 0f || bounceAt >= 0f) TickFeel(now);
            if (waves.Count > 0) TickWaves(now);
            if (now < nextTick) return;
            nextTick = now + MoonwatchCrewRules.TickInterval;
            if (Aborted()) return;
            TickGear();
            if (resumePending)
            {
                resumePending = false;
                ResumeAi();
                nextMoveAt = now + MoonwatchCrewRules.RetryDelay;
            }
            if (busy) return;
            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null || player.Health == null || player.Health.IsDead || !Engaged(player, now)) return;
            if (engagedAt < 0f)
            {
                engagedAt = now;
                nextMoveAt = now + MoonwatchCrewRules.FirstDelay;
                Say(IntroCn(), IntroEn(), 2.2f);
                return;
            }
            if (now < nextMoveAt) return;
            Vector3 offset = player.transform.position - boss.transform.position;
            float rise = offset.y;
            offset.y = 0f;
            if (!MoonwatchCrewRules.InReach(variant, offset.magnitude, rise)) return;
            // 站在河里不起夯：地上的圈画在水面底下看不见（望月川的导航面铺进了河床）。
            if (InWater(boss.transform.position)) return;
            StartCoroutine(MoonwatchCrewRules.BraceTurn(variant, moves) ? BraceRoutine(player) : RamRoutine(player));
        }

        /// <summary>官方 AI 认准了你，或者 10 秒内被你打过。</summary>
        private bool Engaged(CharacterMainControl player, float now)
        {
            if (now - hurtByPlayerAt < 10f) return true;
            return ai != null && ai.searchedEnemy != null && ai.searchedEnemy == player.mainDamageReceiver;
        }

        // ====================================================================
        // 夯地
        // ====================================================================

        private IEnumerator RamRoutine(CharacterMainControl player)
        {
            busy = true;
            PauseAi();
            Face(player);
            Vector3 origin = boss.transform.position;
            float reach = MoonwatchCrewRules.Reach(variant);
            bool inward = variant == MoonwatchCrewRules.Closer;
            float core = MoonwatchCrewRules.CoreRadius(jacketEquipped && JacketTorn());
            bool drawn = false;
            try
            {
                reachRing = SkyIslandBossForge.CreateGroundRing(context.Root, origin);
                if (inward) coreRing = SkyIslandBossForge.CreateGroundRing(context.Root, origin);
                drawn = true;
            }
            catch (Exception e) { Debug.LogWarning("[MoonwatchCrew] 夯地预警画不出来：" + e.Message); }
            // 没有预警就不砸（不许无预警伤人）。
            if (!drawn)
            {
                ReleaseRings();
                EndMove(false);
                yield break;
            }
            float windUp = MoonwatchCrewRules.WindUpFor(variant == MoonwatchCrewRules.Rammer && hatEquipped && HatBroken());
            float started = Time.time;
            int puffs = 0;
            while (Time.time - started < windUp)
            {
                if (Aborted()) { ReleaseRings(); EndMove(false); yield break; }
                float k = Mathf.Clamp01((Time.time - started) / windUp);
                SkyIslandBossForge.SetRing(reachRing, reach, k, MoonwatchCrewRules.WaveTint);
                if (coreRing != null) SkyIslandBossForge.SetRing(coreRing, core, 1f, MoonwatchCrewRules.CoreTint);
                SetSquash(k);
                // 蓄力时脚下两下扬尘：夯杵往下压的节拍。
                if (puffs < 2 && k >= (puffs + 1) * 0.35f)
                {
                    puffs++;
                    SkyIslandImpactFx.Puff(context.Root, origin, 0.6f, 6);
                }
                yield return null;
            }
            Slam(origin, 1.6f);
            SkyIslandBossForge.ReleaseRing(reachRing);
            reachRing = null;
            if (inward)
            {
                StartWave(origin, reach, core, MoonwatchCrewRules.Speed(variant, false));
                Say("收！", "Pull!", 1f);
            }
            else
            {
                StartWave(origin, MoonwatchCrewRules.WaveStart, reach, MoonwatchCrewRules.Speed(variant, secondPhase));
                Say(variant == MoonwatchCrewRules.Rammer ? "嘿——夯！" : "砸！", variant == MoonwatchCrewRules.Rammer ? "Hup — ram!" : "Down!", 1f);
            }
            float slamAt = Time.time;
            // 夯过半血：连夯，第二道晚一点出。合过半血：合完紧接着往外推一道。
            if (secondPhase && variant == MoonwatchCrewRules.Rammer)
            {
                while (Time.time - slamAt < MoonwatchCrewRules.DoubleRamGap && !Aborted()) yield return null;
                if (!Aborted())
                {
                    Slam(origin, 1.2f);
                    StartWave(origin, MoonwatchCrewRules.WaveStart, reach, MoonwatchCrewRules.Speed(variant, true));
                }
            }
            else if (secondPhase && inward)
            {
                float closing = MoonwatchCrewRules.WaveSeconds(reach, core, MoonwatchCrewRules.Speed(variant, false));
                while (Time.time - slamAt < closing && !Aborted()) yield return null;
                if (!Aborted())
                {
                    Slam(origin, 1.2f);
                    StartWave(origin, MoonwatchCrewRules.WaveStart, reach, MoonwatchCrewRules.Speed(variant, true));
                    Say("开！", "Open!", 1f);
                }
            }
            if (coreRing != null) { SkyIslandBossForge.ReleaseRing(coreRing); coreRing = null; }
            // 夯杵扎在地里：从砸下去那一刻算的硬直，期间不动、不开枪。
            while (Time.time - slamAt < MoonwatchCrewRules.Stuck && !Aborted()) yield return null;
            EndMove(!Aborted());
        }

        private void Slam(Vector3 origin, float flash)
        {
            try
            {
                SkyIslandImpactFx.Play(context.Root, origin, flash, MoonwatchCrewRules.WaveTint, 18, true);
                SkyIslandImpactFx.Shake(origin, SkyIslandImpactFx.BossShake);
            }
            catch (Exception e) { Debug.LogWarning("[MoonwatchCrew] 砸地表现失败：" + e.Message); }
            HitStop();
            squash = 0f;
            bounceAt = Time.time;
        }

        private void StartWave(Vector3 origin, float from, float to, float speed)
        {
            var wave = new Wave { Origin = origin, From = from, To = to, Speed = speed, Started = Time.time, Last = from };
            try
            {
                wave.Line = SkyIslandGroundRing.Create(context.Root, SkyIslandImpactFx.GroundLocal(context.Root, origin));
                wave.Line.gameObject.name = "MoonwatchCrewWave";
                SkyIslandGroundRing.SetShape(wave.Line, from, WaveWidth, MoonwatchCrewRules.WaveTint);
            }
            catch (Exception e)
            {
                // 画不出波就不放这道波：看不见的伤害比没有更坏。
                Debug.LogWarning("[MoonwatchCrew] 冲击波画不出来：" + e.Message);
                if (wave.Line != null) Destroy(wave.Line.gameObject);
                return;
            }
            if (!wave.Line.enabled)
            {
                Destroy(wave.Line.gameObject);
                return;
            }
            waves.Add(wave);
        }

        private void TickWaves(float now)
        {
            CharacterMainControl player = CharacterMainControl.Main;
            for (int i = waves.Count - 1; i >= 0; i--)
            {
                Wave wave = waves[i];
                float seconds = now - wave.Started;
                float radius = MoonwatchCrewRules.FrontRadius(wave.From, wave.To, wave.Speed, seconds);
                if (!wave.Spent && player != null && player.Health != null && !player.Health.IsDead && !finished)
                {
                    Vector3 offset = player.transform.position - wave.Origin;
                    float rise = offset.y;
                    offset.y = 0f;
                    if (MoonwatchCrewRules.Sweeps(wave.Last, radius, offset.magnitude) && MoonwatchCrewRules.Lands(rise, player.Dashing)
                        && !InWater(player.transform.position))
                    {
                        wave.Spent = true;
                        Vector3 push = wave.From > wave.To ? -offset : offset;
                        Hit(player, push, now);
                    }
                }
                wave.Last = radius;
                bool done = seconds >= MoonwatchCrewRules.WaveSeconds(wave.From, wave.To, wave.Speed);
                if (wave.Line != null)
                {
                    float fade = done ? 0f : 1f;
                    SkyIslandGroundRing.SetShape(wave.Line, radius, WaveWidth, new Color(MoonwatchCrewRules.WaveTint.r,
                        MoonwatchCrewRules.WaveTint.g, MoonwatchCrewRules.WaveTint.b, 0.95f * fade));
                }
                if (!done && now >= wave.NextPuff)
                {
                    // 波前贴地扬起一圈土：六个点，转着角度撒，看得出它在往哪走。
                    wave.NextPuff = now + PuffEvery;
                    float turn = seconds * 2.3f;
                    for (int k = 0; k < 6; k++)
                    {
                        float angle = turn + k * Mathf.PI / 3f;
                        Vector3 at = wave.Origin + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                        SkyIslandImpactFx.Puff(context.Root, at, 0.25f, 2);
                    }
                }
                if (!done) continue;
                if (wave.Line != null) Destroy(wave.Line.gameObject);
                waves.RemoveAt(i);
            }
        }

        private void Hit(CharacterMainControl player, Vector3 push, float now)
        {
            Health target = player.Health;
            if (target == null || target.IsDead || target.Invincible) return;
            Vector3 at = player.transform.position;
            target.Hurt(new DamageInfo(null)
            {
                damageType = DamageTypes.normal,
                damageValue = BestiaryAbilityRules.Geared(MoonwatchCrewRules.HitFraction, MoonwatchCrewRules.GearTier, 0f),
                ignoreDifficulty = true, damagePoint = at
            });
            push.y = 0f;
            if (push.sqrMagnitude > 0.0001f)
            {
                knockDirection = push.normalized;
                knockUntil = now + MoonwatchCrewRules.KnockSeconds;
            }
            SkyIslandImpactFx.Puff(context.Root, at, 0.5f, 8);
            SkyIslandImpactFx.Shake(at, SkyIslandImpactFx.ShatterShake);
        }

        // ====================================================================
        // 架杆（顶）
        // ====================================================================

        private IEnumerator BraceRoutine(CharacterMainControl player)
        {
            busy = true;
            PauseAi();
            Face(player);
            Vector3 feet = boss.transform.position;
            try { braceRing = SkyIslandBossForge.CreateGroundRing(context.Root, feet); }
            catch (Exception e)
            {
                Debug.LogWarning("[MoonwatchCrew] 架杆预警画不出来：" + e.Message);
                EndMove(false);
                yield break;
            }
            braceHit = false;
            bracing = true;
            Say("……稳住，稳住……", "...Steady... steady...", 1.4f);
            float hold = MoonwatchCrewRules.BraceFor(secondPhase);
            float started = Time.time;
            while (Time.time - started < hold && !braceHit)
            {
                if (Aborted()) { bracing = false; ReleaseRings(); EndMove(false); yield break; }
                float k = Mathf.Clamp01((Time.time - started) / hold);
                SkyIslandBossForge.SetRing(braceRing, MoonwatchCrewRules.BraceRingRadius, k, MoonwatchCrewRules.BraceTint);
                SetSquash(0.5f * k);
                yield return null;
            }
            bracing = false;
            SkyIslandBossForge.ReleaseRing(braceRing);
            braceRing = null;
            if (braceHit && !ToolsSpilled())
            {
                // 顶回来：亮圈落在你这一刻站的地方，到点在那儿砸一下。
                CharacterMainControl target = CharacterMainControl.Main;
                Vector3 spot = target != null ? target.transform.position : feet;
                try { counterRing = SkyIslandBossForge.CreateGroundRing(context.Root, spot); }
                catch (Exception e) { Debug.LogWarning("[MoonwatchCrew] 顶回预警画不出来：" + e.Message); }
                if (counterRing != null)
                {
                    Say("顶回去！", "Push back!", 1f);
                    float charged = Time.time;
                    while (Time.time - charged < MoonwatchCrewRules.CounterTelegraph && !Aborted())
                    {
                        SkyIslandBossForge.SetRing(counterRing, MoonwatchCrewRules.CounterRadius,
                            Mathf.Clamp01((Time.time - charged) / MoonwatchCrewRules.CounterTelegraph), MoonwatchCrewRules.WaveTint);
                        yield return null;
                    }
                    SkyIslandBossForge.ReleaseRing(counterRing);
                    counterRing = null;
                    if (Aborted()) { EndMove(false); yield break; }
                    Slam(spot, MoonwatchCrewRules.CounterRadius);
                    target = CharacterMainControl.Main;
                    if (target != null && target.Health != null && !target.Health.IsDead)
                    {
                        Vector3 offset = target.transform.position - spot;
                        float rise = offset.y;
                        offset.y = 0f;
                        if (offset.magnitude <= MoonwatchCrewRules.CounterRadius && MoonwatchCrewRules.Lands(rise, target.Dashing) && !InWater(target.transform.position))
                            Hit(target, offset.sqrMagnitude > 0.01f ? offset : target.transform.position - feet, Time.time);
                    }
                }
                SetSquash(0f);
                EndMove(!Aborted());
                yield break;
            }
            // 没挨枪就扑空栽倒；工具包散了以后挨了枪也是栽倒，只是短一些。
            float topple = braceHit ? MoonwatchCrewRules.ShortTopple : MoonwatchCrewRules.Topple;
            Say(braceHit ? "哎——" : "哎哟——", braceHit ? "Agh—" : "Whoa—!", 1.2f);
            SkyIslandImpactFx.Puff(context.Root, feet, 0.8f, 10);
            SkyIslandImpactFx.Shake(feet, SkyIslandImpactFx.ShatterShake);
            SetSquash(1f);
            float fell = Time.time;
            while (Time.time - fell < topple && !Aborted()) yield return null;
            squash = 0f;
            bounceAt = Time.time;
            EndMove(!Aborted());
        }

        private void OnHurt(DamageInfo damage)
        {
            if (finished || !SkyIslandBossForge.KilledByMainCharacter(damage)) return;
            hurtByPlayerAt = Time.time;
            if (bracing) braceHit = true;
        }

        // ====================================================================
        // 装备联动与血线
        // ====================================================================

        private bool HatBroken()
        {
            return boss == null || SkyIslandBossForge.PieceBroken(boss.GetHelmatItem(), BossRushItemIds.MoonwatchCrewHardHat);
        }

        private bool JacketTorn()
        {
            return boss == null || SkyIslandBossForge.PieceBroken(boss.GetArmorItem(), BossRushItemIds.MoonwatchCrewJacket);
        }

        /// <summary>工具包没有耐久：按血线算，打到一半散一地（口径同断风行囊）。</summary>
        private bool ToolsSpilled()
        {
            return variant == MoonwatchCrewRules.Brace && bagEquipped && health != null && health.MaxHealth > 0f &&
                health.CurrentHealth / health.MaxHealth < MoonwatchCrewRules.ToolsSpillBelow;
        }

        private void TickGear()
        {
            Vector3 at = boss.transform.position;
            if (!secondPhase && health.MaxHealth > 0f && health.CurrentHealth / health.MaxHealth <= MoonwatchCrewRules.SecondPhaseBelow)
            {
                secondPhase = true;
                SkyIslandImpactFx.PhaseBurst(context.Root, at, MoonwatchCrewRules.WaveTint);
                if (variant == MoonwatchCrewRules.Rammer) Say("一夯不实，再夯一遍！", "One pass won't set it. Again!", 2f);
                else if (variant == MoonwatchCrewRules.Closer) Say("合上了还得撑开，水才有路走。", "Close it, then open it — water needs a way out.", 2f);
            }
            if (variant == MoonwatchCrewRules.Rammer && hatEquipped && !hatAnnounced && HatBroken())
            {
                hatAnnounced = true;
                SkyIslandImpactFx.Shatter(context.Root, at + Vector3.up * 1.6f * baseScale, at, MoonwatchCrewRules.WaveTint);
                Say("帽子都给打烂了！", "You cracked my hat!", 1.6f);
            }
            if (variant == MoonwatchCrewRules.Closer && jacketEquipped && !jacketAnnounced && JacketTorn())
            {
                jacketAnnounced = true;
                SkyIslandImpactFx.Shatter(context.Root, at + Vector3.up * 1.1f * baseScale, at, MoonwatchCrewRules.CoreTint);
                Say("工装都撕烂了……", "You tore my coveralls...", 1.6f);
            }
            if (!toolsAnnounced && ToolsSpilled())
            {
                toolsAnnounced = true;
                SkyIslandImpactFx.Puff(context.Root, at, 1f, 12);
                Say("家伙什撒了一地……顶不住了。", "Tools all over the ground... can't hold it.", 2f);
            }
        }

        // ====================================================================
        // 手感：击退、顿帧、下蹲与回弹
        // ====================================================================

        private void TickFeel(float now)
        {
            if (knockUntil >= 0f)
            {
                CharacterMainControl player = CharacterMainControl.Main;
                if (now >= knockUntil || player == null || player.movementControl == null) knockUntil = -1f;
                else player.SetForceMoveVelocity(knockDirection * MoonwatchCrewRules.KnockSpeed);
            }
            if (stopUntil >= 0f && now >= stopUntil) ResumeAnimator();
            if (bounceAt >= 0f)
            {
                float k = (now - bounceAt) / BounceSeconds;
                if (k >= 1f) { bounceAt = -1f; ApplyScale(1f, 1f); }
                else
                {
                    // 砸下去那一下往上弹 6%，随后落回原样。
                    float overshoot = 0.06f * (1f - k) * (1f - k);
                    ApplyScale(1f + overshoot, 1f - overshoot * 0.5f);
                }
            }
        }

        /// <summary>蓄力下蹲：0 原样，1 压扁一成、横向撑开半成。</summary>
        private void SetSquash(float k)
        {
            squash = Mathf.Clamp01(k);
            bounceAt = -1f;
            ApplyScale(1f - 0.1f * squash, 1f + 0.05f * squash);
        }

        private void ApplyScale(float vertical, float lateral)
        {
            try
            {
                if (boss == null || boss.characterModel == null) return;
                boss.characterModel.transform.localScale = new Vector3(lateral, vertical, lateral) * baseScale;
            }
            catch (Exception)
            {
                // 纯表现：模型被官方换掉时下一帧再试。
            }
        }

        /// <summary>顿帧：只停这一位的 Animator，不碰全局时间（口径同百兽志 BestiaryHitFeel）。</summary>
        private void HitStop()
        {
            try
            {
                if (stopped != null || boss == null || boss.characterModel == null) return;
                Animator animator = null;
                CharacterAnimationControl_MagicBlend blend = boss.characterModel.GetComponent<CharacterAnimationControl_MagicBlend>();
                if (blend != null) animator = blend.animator;
                if (animator == null)
                {
                    CharacterAnimationControl basic = boss.characterModel.GetComponent<CharacterAnimationControl>();
                    if (basic != null) animator = basic.animator;
                }
                if (animator == null) return;
                stopped = animator;
                stoppedSpeed = animator.speed;
                animator.speed = 0f;
                stopUntil = Time.time + HitStopSeconds;
            }
            catch (Exception e) { Debug.LogWarning("[MoonwatchCrew] 顿帧失败：" + e.Message); }
        }

        private void ResumeAnimator()
        {
            if (stopped != null) stopped.speed = stoppedSpeed;
            stopped = null;
            stopUntil = -1f;
        }

        // ====================================================================
        // 收尾
        // ====================================================================

        private void Face(CharacterMainControl player)
        {
            try
            {
                boss.SetAimPoint(player.transform.position);
                boss.movementControl.ForceSetAimDirectionToAimPoint();
            }
            catch (Exception)
            {
                // 转不过身也照样出招：判定是圆的。
            }
        }

        private void PauseAi()
        {
            try { if (aiControl != null && !aiControl.IsPaused) aiControl.Pause(); }
            catch (Exception e) { Debug.LogWarning("[MoonwatchCrew] 出招停手失败：" + e.Message); }
        }

        private void ResumeAi()
        {
            try { if (aiControl != null && aiControl.IsPaused) aiControl.Resume(CharacterMainControl.Main); }
            catch (Exception e) { Debug.LogWarning("[MoonwatchCrew] 恢复失败：" + e.Message); }
        }

        private void EndMove(bool completed)
        {
            ReleaseRings();
            busy = false;
            bracing = false;
            // 半路收招（会话失效、被打断）时下蹲还没回弹：直接回原样；正在回弹的让它弹完。
            if (bounceAt < 0f) ApplyScale(1f, 1f);
            squash = 0f;
            if (finished || boss == null || health == null || health.IsDead) return;
            ResumeAi();
            if (completed) moves++;
            nextMoveAt = Time.time + (completed ? MoonwatchCrewRules.Cooldown : MoonwatchCrewRules.RetryDelay);
        }

        private void ReleaseRings()
        {
            SkyIslandBossForge.ReleaseRing(reachRing);
            SkyIslandBossForge.ReleaseRing(coreRing);
            SkyIslandBossForge.ReleaseRing(braceRing);
            SkyIslandBossForge.ReleaseRing(counterRing);
            reachRing = coreRing = braceRing = counterRing = null;
        }

        private void ClearWaves()
        {
            for (int i = 0; i < waves.Count; i++)
                if (waves[i].Line != null) Destroy(waves[i].Line.gameObject);
            waves.Clear();
        }

        /// <summary>
        /// 脚下是不是河槽：望月川的河水只是一张不带碰撞的水面，官方的 Water 层查不到，按会话导航面的河槽标记算。
        /// 在河里的人波扫过也不挨（圈和波都画在水面底下，看不见的不许打人）。
        /// </summary>
        private bool InWater(Vector3 feet)
        {
            try { return inRiver != null && inRiver(feet); }
            catch (Exception)
            {
                // 会话正在收尾、导航已释放：按不在河里。
                return false;
            }
        }

        private bool Aborted()
        {
            return finished || boss == null || health == null || health.IsDead || context == null ||
                (context.Valid != null && !context.Valid());
        }

        private void Say(string cn, string en, float seconds)
        {
            try
            {
                if (boss == null || !boss.gameObject.activeInHierarchy) return;
                DialogueBubblesManager.Show(L10n.T(cn, en), boss.transform, 2.2f * baseScale, false, false, -1f, seconds).Forget();
            }
            catch (Exception)
            {
                // 气泡是演出，漏一句不影响打。
            }
        }

        private string IntroCn()
        {
            return variant == MoonwatchCrewRules.Rammer ? "拌合站在打夯！闲人往后站——" :
                variant == MoonwatchCrewRules.Closer ? "两头往中间收——合龙！" : "顶住！管子要倒——";
        }

        private string IntroEn()
        {
            return variant == MoonwatchCrewRules.Rammer ? "Ramming in the yard! Stand back—" :
                variant == MoonwatchCrewRules.Closer ? "Both ends, pull in — we're closing!" : "Brace it! The pipe's going—";
        }

        private void OnDead(DamageInfo damage)
        {
            if (finished) return;
            Vector3 at = boss != null ? boss.transform.position : transform.position;
            Say(variant == MoonwatchCrewRules.Rammer ? "……坝底下的土，是我一夯一夯打实的。" :
                variant == MoonwatchCrewRules.Closer ? "……合龙那天，全村都来看了。" : "……筒仓还立着吧？",
                variant == MoonwatchCrewRules.Rammer ? "...I tamped every yard of earth under that dam." :
                variant == MoonwatchCrewRules.Closer ? "...The whole village came to watch the day we closed it." : "...Silo's still standing, right?", 2.4f);
            finished = true;
            ReleaseRings();
            ClearWaves();
            ResumeAnimator();
            ApplyScale(1f, 1f);
            knockUntil = bounceAt = -1f;
            busy = bracing = false;
            try { SkyIslandImpactFx.DefeatBurst(context != null ? context.Root : null, at, MoonwatchCrewRules.WaveTint); }
            catch (Exception e) { Debug.LogWarning("[MoonwatchCrew] 倒下表现失败：" + e.Message); }
        }

        private void OnDisable()
        {
            // 协程随停用一起停：收掉圈与波、还原体型与顿帧；重新启用后在节流里补一次恢复 AI。
            ReleaseRings();
            ClearWaves();
            ResumeAnimator();
            if (!finished) ApplyScale(1f, 1f);
            knockUntil = bounceAt = -1f;
            if (finished || !busy) return;
            busy = bracing = false;
            resumePending = true;
        }

        private void OnDestroy()
        {
            if (subscribed && health != null)
            {
                health.OnDeadEvent.RemoveListener(OnDead);
                health.OnHurtEvent.RemoveListener(OnHurt);
            }
            subscribed = false;
            finished = true;
            ReleaseRings();
            ClearWaves();
            ResumeAnimator();
            if (aiControl != null) aiControl.Cleanup();
            aiControl = null;
            context = null;
            inRiver = null;
            crew = null;
            boss = null;
            health = null;
            ai = null;
        }
    }
}
