using System;
using UnityEngine;

namespace BossRush
{
    // 五种 Boss 的实例级外观：石拳巨坦 / 猎人 / 连体尸 / 骨盾 / 毒菇。
    // 只有实物部件、体色和一层氛围，没有脚下光圈；招式的地面表现在 ZombieModeBossZoneArt，部件与碎块在 ZombieModeBossGear。
    // 只改这一只 Boss 的模型，不动碰撞体、装备槽或共享 preset；Update 里不扫组件、不新建东西。
    internal sealed class ZombieModeBossVisuals : MonoBehaviour
    {
        private const float DashSpeed = 14f;       // m/s；追猎平时追击远低于此，冲刺约 80 m/s
        private const float TeleportJump = 9f;     // 单帧位移超过它按解卡传送处理，不画拖尾、不算脚步
        private const float GestureSeconds = 1.35f;
        // Boss 尸体保留到最长的残留地面区结束：官方默认死后 0.5 s 销毁，腐蚀区 / 毒径 / 死亡毒云的
        // source 随之变空，伤害回退成玩家来源，玩家死在里面时死因显示「自己」（CR-2026-09-27-106）。
        private static readonly float CorpseKeepSeconds = Mathf.Max(ZombieModeTuning.CorruptorZoneDurationSeconds,
            Mathf.Max(ZombieModeTuning.CorruptorPoisonPathDurationSeconds, ZombieModeTuning.CorruptorDeathCloudDurationSeconds)) + 1f;

        private ModBehaviour owner;
        private ZombieModeBossInstance instance;
        private ZombieModeEnemyRuntimeMarker marker;
        private Transform head;
        private Transform body;
        private Transform rightHand;
        private Transform leftHand;
        private Transform budA;
        private Transform budB;
        private ZombieModeBossWard ward;
        private bool wardMissing;
        private ParticleSystem ambience;
        private TrailRenderer[] clawTrails = new TrailRenderer[0];
        private bool ambiencePaused;
        private float gesture = -1f;
        private float stride;
        private Vector3 lastPosition;
        private CharacterRandomPreset originalPreset;
        private CharacterRandomPreset displayPreset;

        private float bodyScale = 1f;  // 大块头丧尸的放大做在模型里面一层

        private float Scale { get { return transform.lossyScale.y * bodyScale; } }

        internal static void Attach(ModBehaviour owner, ZombieModeBossInstance instance)
        {
            if (instance == null || instance.Character == null || instance.Marker == null
                || instance.Marker.BossVisuals != null) return;
            GameObject root = new GameObject("ZombieMode_BossLook_" + instance.Kind);
            // 官方 Movement 只转 modelRoot；挂角色根节点会让氛围层不随 Boss 转身。
            Transform modelRoot = instance.Character.modelRoot;
            root.transform.SetParent(modelRoot != null ? modelRoot : instance.Character.transform, false);
            ZombieModeBossVisuals look = root.AddComponent<ZombieModeBossVisuals>();
            instance.Marker.BossVisuals = look;
            try { look.Initialize(owner, instance); }
            catch (Exception e)
            {
                Debug.LogWarning("[ZombieMode] Boss appearance failed: " + instance.Kind + " " + e.Message);
                Destroy(root);
            }
        }

        private void Initialize(ModBehaviour newOwner, ZombieModeBossInstance newInstance)
        {
            owner = newOwner;
            instance = newInstance;
            marker = instance.Marker;
            // 官方血条读 preset.showName / DisplayName / 图标。只改实例副本，名字与图鉴用同一组本地化键；
            // 致死一击前由 RestoreOfficialPreset 换回，官方击杀计数与任务仍记在原 preset 名下。
            originalPreset = instance.Character.characterPreset;
            if (originalPreset != null)
            {
                displayPreset = Instantiate(originalPreset);
                displayPreset.nameKey = "BossRush_ZombieMode_Boss_" + instance.Kind;
                displayPreset.showName = true;
                // 对齐龙裔 / 龙皇 / 幽灵女巫：名字左侧挂官方 Boss 图标，不然看起来和普通丧尸同级。
                if (BossRushEagerReflectionCache.CharacterRandomPreset_CharacterIconType != null)
                {
                    try
                    {
                        BossRushEagerReflectionCache.CharacterRandomPreset_CharacterIconType.SetValue(
                            displayPreset, CharacterIconTypes.boss);
                    }
                    catch (System.Exception e)
                    {
                        Debug.LogWarning("[ZombieMode] Boss health-bar icon failed: " + e.Message);
                    }
                }
                instance.Character.characterPreset = displayPreset;
            }
            KeepCorpseForResidualZones(instance.Character);
            lastPosition = transform.position;
            marker.VisualIdentityApplied = true;
            // 部件读不出来只少部件：血条名字与图标照常，错误照报。
            try { Dress(); }
            catch (Exception e)
            {
                ModBehaviour.CriticalLog("zombie-boss-gear-" + instance.Kind, "[ZombieMode] Boss gear failed: " + instance.Kind + " " + e.Message);
                TakeOff();
            }
        }

        private void Dress()
        {
            CharacterModel model = instance.Character.characterModel;
            ZombieModeBossGear.Body(model, SkinColor(instance.Kind));
            bodyScale = model.CustomFace.transform.localScale.y;
            string kit = KitName(instance.Kind);
            body = ZombieModeBossGear.Wear(instance.Character, model.ArmorSocket, kit + "_body");
            head = ZombieModeBossGear.Wear(instance.Character, model.HelmatSocket, kit + "_head");
            switch (instance.Kind)
            {
                case ZombieModeBossKind.Titan:
                case ZombieModeBossKind.Hunter:
                    rightHand = ZombieModeBossGear.Wear(instance.Character, model.CustomFace.righthandSocket, kit + "_rhand");
                    leftHand = ZombieModeBossGear.Wear(instance.Character, model.CustomFace.leftHandSocket, kit + "_lhand");
                    break;
                case ZombieModeBossKind.Splitter:
                    budA = ZombieModeBossGear.Wear(instance.Character, model.ArmorSocket, kit + "_bud_a");
                    budB = ZombieModeBossGear.Wear(instance.Character, model.ArmorSocket, kit + "_bud_b");
                    break;
            }
            CreateAmbience();
            ZombieModeBossZoneArt.Preload(instance.Kind);
            if (instance.Kind == ZombieModeBossKind.Hunter)
                clawTrails = new[] { CreateClawTrail(rightHand), CreateClawTrail(leftHand) };
            Arrive();
        }

        internal static string KitName(ZombieModeBossKind kind)
        {
            switch (kind)
            {
                case ZombieModeBossKind.Titan: return "titan";
                case ZombieModeBossKind.Hunter: return "hunter";
                case ZombieModeBossKind.Splitter: return "splitter";
                case ZombieModeBossKind.Shielder: return "shielder";
                default: return "corruptor";
            }
        }

        private static Color SkinColor(ZombieModeBossKind kind)
        {
            switch (kind)
            {
                case ZombieModeBossKind.Titan: return new Color(0.60f, 0.57f, 0.52f, 1f);
                case ZombieModeBossKind.Hunter: return new Color(0.68f, 0.28f, 0.21f, 1f);
                case ZombieModeBossKind.Splitter: return new Color(0.56f, 0.63f, 0.33f, 1f);
                case ZombieModeBossKind.Shielder: return new Color(0.88f, 0.80f, 0.63f, 1f);
                default: return new Color(0.50f, 0.60f, 0.39f, 1f);
            }
        }

        /// <summary>这种 Boss 身上会崩下来的东西。</summary>
        private static string ChunkName(ZombieModeBossKind kind)
        {
            switch (kind)
            {
                case ZombieModeBossKind.Titan: return "chunk_rock";
                case ZombieModeBossKind.Hunter: return "chunk_cloth";
                case ZombieModeBossKind.Splitter: return "chunk_flesh";
                case ZombieModeBossKind.Shielder: return "chunk_bone";
                default: return "chunk_tumor";
            }
        }

        /// <summary>技能起手：身上的部件先动（见 Update），不再往脚下放光圈。</summary>
        internal static void Pulse(ZombieModeEnemyRuntimeMarker marker)
        {
            if (marker == null || marker.BossVisuals == null) return;
            marker.BossVisuals.gesture = 0f;
        }

        /// <summary>
        /// 致死一击扣血前调用（ZombieModeDamageRuntime）：官方 CharacterMainControl.OnDead 按
        /// characterPreset.nameKey 写击杀计数与击杀任务进度，那一刻必须是原 preset，不能是显示用副本。
        /// </summary>
        internal static void RestoreOfficialPreset(ZombieModeEnemyRuntimeMarker marker)
        {
            ZombieModeBossVisuals look = marker != null ? marker.BossVisuals : null;
            if (look == null || look.instance == null || look.instance.Character == null) return;
            if (look.originalPreset != null && look.instance.Character.characterPreset == look.displayPreset)
                look.instance.Character.characterPreset = look.originalPreset;
        }

        /// <summary>
        /// Boss 死亡结算时调用（静态 Health.OnDead，晚于写击杀计数的实例 OnDeadEvent）：身上的部件崩碎落地，只是表现、不带判定。
        /// 击杀计数已记在原 preset 名下，这里再把显示副本挂回尸体：残留地面区以尸体为伤害来源，
        /// 官方结算页的死因读 fromCharacter.characterPreset.DisplayName，显示的就是这只 Boss 的名字。
        /// </summary>
        internal static void PlayDeath(ZombieModeEnemyRuntimeMarker marker)
        {
            ZombieModeBossVisuals look = marker != null ? marker.BossVisuals : null;
            if (look == null) return;
            if (look.displayPreset != null && look.instance != null && look.instance.Character != null)
                look.instance.Character.characterPreset = look.displayPreset;
            Vector3 feet = look.transform.position;
            float scale = look.Scale;
            look.TakeOff();
            ZombieModeBossGear.Debris(ChunkName(look.instance.Kind), feet, 0.7f * scale, 26, 0.35f * scale, 6.5f, 1.1f * scale);
            ZombieModeBossZoneArt.DustWall(feet, 2.4f * scale);
            ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxWarDrum, feet);
        }

        private void Update()
        {
            if (owner == null || marker == null || marker.RemovedFromRuntime || marker.DeathSettled
                || owner.ZombieModeCurrentRunId != marker.RunId || !owner.IsZombieModeActive
                || instance.Character == null || instance.Character.Health == null || instance.Character.Health.IsDead)
            {
                TakeOff();
                gameObject.SetActive(false);
                return;
            }
            bool paused = owner.IsZombieModeRuntimePaused();
            if (ambience != null && ambiencePaused != paused)
            {
                if (paused) ambience.Pause(false); else ambience.Play(false);
                ambiencePaused = paused;
            }
            if (paused) return;

            float delta = Time.unscaledDeltaTime;
            Vector3 position = transform.position;
            float moved = (position - lastPosition).magnitude;
            lastPosition = position;
            if (moved > TeleportJump) moved = 0f;
            ZombieModeHunterState hunter = instance.SkillState as ZombieModeHunterState;
            for (int i = 0; i < clawTrails.Length; i++)
                clawTrails[i].emitting = moved > DashSpeed * delta || (hunter != null && hunter.FrenzyActive && moved > 2f * delta);
            if (instance.Kind == ZombieModeBossKind.Titan) Stomp(moved);
            Guard();
            Split();
            if (gesture >= 0f) Gesture(delta);
        }

        // ---------------- 各 Boss 的动作 ----------------

        /// <summary>巨坦每一步都扬一点尘。</summary>
        private void Stomp(float moved)
        {
            stride += moved;
            if (stride < 1.9f) return;
            stride = 0f;
            BossRushFxKit.PlayBurst(transform.position + Vector3.up * 0.1f, BossRushFxKit.Dust(StepDust, 5));
        }

        private static readonly Color StepDust = new Color(0.50f, 0.43f, 0.34f, 0.45f);

        /// <summary>巨坦硬化、护盾统御开盾期间，身周立着石块 / 骨板；盾没了就散架。</summary>
        private void Guard()
        {
            ZombieModeTitanState titan = instance.SkillState as ZombieModeTitanState;
            bool guarded = titan != null ? titan.DamageReductionActive
                : instance.Kind == ZombieModeBossKind.Shielder && marker.AllyShield != null && marker.AllyShield.IsShieldActive();
            if (!guarded) wardMissing = false;
            if (guarded && ward == null && !wardMissing)
            {
                ward = titan != null
                    ? ZombieModeBossWard.Raise(instance.Character, "ward_rock", "chunk_rock", 7, 0.92f * Scale, 0.95f * Scale)
                    : ZombieModeBossWard.Raise(instance.Character, "ward_plank", "chunk_bone", 6, 1.05f * Scale, 1.6f * Scale);
                wardMissing = ward == null;  // 建不出来这一轮就不再试，别每帧重来
            }
            else if (!guarded && ward != null)
            {
                ward.Drop();
                ward = null;
            }
        }

        /// <summary>血量掉到分裂线时，肩上、背上长的那颗头挣脱下来。</summary>
        private void Split()
        {
            ZombieModeSplitterState splitter = instance.SkillState as ZombieModeSplitterState;
            if (splitter == null) return;
            if (splitter.FirstSplitTriggered) Burst(ref budA);
            if (splitter.SecondSplitTriggered) Burst(ref budB);
        }

        private static readonly Color Pus = new Color(0.44f, 0.33f, 0.11f, 1f);

        private void Burst(ref Transform bud)
        {
            if (bud == null) return;
            Vector3 feet = transform.position;
            ZombieModeBossGear.Debris("chunk_flesh", feet, 0.8f * Scale, 14, 0.2f * Scale, 5f, 0.9f * Scale);
            ZombieModeBossZoneArt.Splash(feet, 1.1f * Scale, Pus);
            ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxWarDrum, feet);
            Destroy(bud.gameObject);
            bud = null;
        }

        /// <summary>
        /// 起手动作：慢慢蓄起、重重落下。巨坦举拳砸地，落拳时刻与震地预警同为 1 秒；
        /// 追猎收爪再撕出去；连体尸与毒菇的瘤子鼓起来；护盾统御把大盾往前一顿。
        /// </summary>
        private void Gesture(float delta)
        {
            gesture += delta;
            float strike = ZombieModeTuning.TitanShockwaveStartupSeconds;
            if (instance.Kind == ZombieModeBossKind.Hunter) strike = ZombieModeTuning.HunterDashStartupSeconds;
            float windup = BossRushUI.SmoothStep(Mathf.Clamp01(gesture / (strike * 0.8f)));
            float release = Mathf.Clamp01((gesture - strike * 0.86f) / (strike * 0.14f));
            float hold = windup * (1f - release * release);
            float settle = gesture >= GestureSeconds ? 0f : 1f;
            hold *= settle;
            switch (instance.Kind)
            {
                case ZombieModeBossKind.Titan:
                    Lift(rightHand, Vector3.up * (hold * 0.95f * Scale));
                    Lift(leftHand, Vector3.up * (hold * 0.95f * Scale));
                    break;
                case ZombieModeBossKind.Hunter:
                    Vector3 rear = transform.forward * (-0.30f * hold * Scale) + Vector3.up * (0.22f * hold * Scale);
                    Lift(rightHand, rear);
                    Lift(leftHand, rear);
                    break;
                case ZombieModeBossKind.Shielder:
                    Lift(body, transform.forward * (0.16f * hold * Scale));
                    break;
                default:
                    if (body == null) break;
                    Vector3 swell = Vector3.one * (1f + 0.14f * hold);
                    body.localScale = swell;
                    if (budA != null) budA.localScale = swell;
                    if (budB != null) budB.localScale = swell;
                    break;
            }
            if (gesture >= GestureSeconds) gesture = -1f;
        }

        /// <summary>部件相对插槽的世界位移；零就贴回插槽。</summary>
        private static void Lift(Transform part, Vector3 offset)
        {
            if (part != null && part.parent != null) part.position = part.parent.position + offset;
        }

        // ---------------- 出场与氛围 ----------------

        private void Arrive()
        {
            Vector3 feet = transform.position;
            ZombieModeBossGear.Debris(ChunkName(instance.Kind), feet, 0.1f, 14, 0.6f * Scale, 5.5f, 0.8f * Scale);
            ZombieModeBossZoneArt.DustWall(feet, 2f * Scale);
        }

        /// <summary>每种至多一层：巨坦石缝里的余烬、连体尸淌下的脓、毒菇脚边的孢雾。追猎与护盾统御没有。</summary>
        private void CreateAmbience()
        {
            BestiaryFxEmitSpec spec;
            switch (instance.Kind)
            {
                case ZombieModeBossKind.Titan:
                    spec = BestiaryAbilityFx.Spec(BossRushParticleShape.GlowDot, BossRushFxBlend.Additive, BossRushFxKit.GainBright,
                        BestiaryAbilityFx.HotCore, BestiaryAbilityFx.A(ArenaTrialsFx.Ember, 0.8f));
                    spec.Tex = BestiaryFxTex.Ash2x2;
                    spec.Area = 0.5f * Scale; spec.Height = 0.75f; spec.Rate = 3.5f; spec.SizeMin = 0.16f; spec.SizeMax = 0.30f;
                    spec.Life = 1.5f; spec.Rise = 0.9f; spec.Drift = 0.25f; spec.Spin = 60f; spec.GrowTo = 0.3f; spec.World = true;
                    break;
                case ZombieModeBossKind.Splitter:
                    spec = BestiaryAbilityFx.Spec(BossRushParticleShape.GlowDot, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft,
                        new Color(0.78f, 0.52f, 0.20f, 0.95f), new Color(0.62f, 0.38f, 0.14f, 0.9f));
                    spec.Tex = BestiaryFxTex.InkDrops2x2;
                    spec.Area = 0.32f * Scale; spec.Thickness = 0.1f; spec.Height = 0.55f; spec.Rate = 4f; spec.SizeMin = 0.16f; spec.SizeMax = 0.28f;
                    spec.Life = 0.6f; spec.Gravity = 0.8f; spec.World = true;
                    break;
                case ZombieModeBossKind.Corruptor:
                    spec = BestiaryAbilityFx.Spec(BossRushParticleShape.Wisp, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft,
                        new Color(0.58f, 0.60f, 0.38f, 0.08f), new Color(0.58f, 0.60f, 0.38f, 0.18f));
                    spec.Tex = BestiaryFxTex.MistPuff;
                    spec.FadeIn = 0.35f; spec.Area = 0.45f * Scale; spec.Height = 0.2f; spec.Rate = 3f; spec.SizeMin = 0.9f; spec.SizeMax = 1.5f;
                    spec.Life = 2.2f; spec.Rise = 0.25f; spec.Drift = 0.15f; spec.Spin = 14f; spec.GrowFrom = 0.6f; spec.GrowTo = 1.2f; spec.World = true;
                    break;
                default:
                    return;
            }
            ambience = BestiaryAbilityFx.Emitter(transform, "Ambience", spec);
        }

        /// <summary>追猎爪尖的血痕：只在冲刺和狂暴奔跑时拉出来。</summary>
        private TrailRenderer CreateClawTrail(Transform hand)
        {
            GameObject tip = new GameObject("ClawTrail");
            tip.transform.SetParent(transform, false);
            tip.transform.position = hand.position + transform.forward * 0.3f * Scale;
            tip.transform.SetParent(hand, true);
            TrailRenderer trail = tip.AddComponent<TrailRenderer>();
            trail.sharedMaterial = BossRushFxKit.GetShapeMaterial(BossRushParticleShape.TrailStrip, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft);
            trail.time = 0.42f;
            trail.minVertexDistance = 0.2f;
            trail.widthCurve = AnimationCurve.EaseInOut(0f, 1f, 1f, 0.1f);
            trail.widthMultiplier = 0.34f * Scale;
            trail.startColor = new Color(0.52f, 0.12f, 0.08f, 0.85f);
            trail.endColor = new Color(0.22f, 0.04f, 0.03f, 0f);
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.emitting = false;
            return trail;
        }

        private static void KeepCorpseForResidualZones(CharacterMainControl character)
        {
            System.Reflection.FieldInfo field = BossRushEagerReflectionCache.Health_DeadDestroyDelay;
            if (field == null || character == null || character.Health == null) return;
            try
            {
                float current = (float)field.GetValue(character.Health);
                if (current < CorpseKeepSeconds) field.SetValue(character.Health, CorpseKeepSeconds);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[ZombieMode] Boss corpse lifetime failed: " + e.Message);
            }
        }

        /// <summary>摘掉全部部件（死亡、清场、换局）。部件挂在角色插槽上，不随本物体一起消失。</summary>
        private void TakeOff()
        {
            if (ward != null) Destroy(ward.gameObject);
            ward = null;
            Drop(ref head);
            Drop(ref body);
            Drop(ref rightHand);
            Drop(ref leftHand);
            Drop(ref budA);
            Drop(ref budB);
            clawTrails = new TrailRenderer[0];
            gesture = -1f;
        }

        private static void Drop(ref Transform part)
        {
            if (part != null) Destroy(part.gameObject);
            part = null;
        }

        private void OnDestroy()
        {
            TakeOff();
            if (marker != null && marker.BossVisuals == this) marker.BossVisuals = null;
            if (instance != null && instance.Character != null && instance.Character.characterPreset == displayPreset)
                instance.Character.characterPreset = originalPreset;
            if (displayPreset != null) Destroy(displayPreset);
        }
    }
}
