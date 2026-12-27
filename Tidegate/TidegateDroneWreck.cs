using System;
using System.Collections.Generic;
using Duckov.Utilities;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// 打爆的巡检无人机栽下来：机身拖着墨烟、越转越快地往它最后看的方向滑出三米多，落点一开始就画出来；
    /// 落地炸开，谁站在圈里炸谁——它自己人也一样，可以把它打落在警卫头上。落进深水只溅一片水花。
    /// 残骸闷烧几秒后沉下去。搜刮用的尸体箱照官方留在原地，与这里无关。
    /// 机身是把官方网格照原样抄一份（不复制脚本、武器与挂件，也就不会重复还租约）；挂在本图世界根下，离图一起收走。
    /// </summary>
    internal sealed class TidegateDroneWreck : MonoBehaviour
    {
        internal const float FallSeconds = 1.45f, Radius = 2.2f, Damage = 28f;
        private const float Slide = 3.5f, HullHeight = 1.17f, SmolderSeconds = 6f, SinkSeconds = 1.6f;
        /// <summary>官方音效：引擎熄火（散架那声由官方死亡演出放），砸地时铁壳撞瘪。</summary>
        private const string StallCue = "SFX/Special/MotorBike/motorbike_stop", CrashCue = "SFX/Combat/Hit/hit_mech_crit";
        private enum Phase { Fall, Smolder, Sink }

        private Phase phase;
        private Vector3 from, target, slide, side, looseSpeed;
        private Quaternion upright;
        private Transform hull, loose;
        private ParticleSystem smoke, sparks;
        private SpriteRenderer glow;
        private BestiaryFxTelegraph warning;
        private Func<bool> valid;
        private float startedAt, yaw, lost;
        private bool water;

        /// <summary>
        /// 进图读条时调：在地底下把起坠和落地各走一遍就销毁，材质、贴图和代码编译都落在读条里，头一台栽下来那一帧不再现做。
        /// 不放官方音效、不震屏、碰不到人。没预热成只是头一回慢一点，绝不能连累刷怪，所以整段兜住。
        /// </summary>
        internal static void Preload()
        {
            GameObject root = null;
            try
            {
                Vector3 nowhere = Vector3.down * 500f;
                root = new GameObject("TidegateDroneWreck");
                root.transform.position = nowhere;
                var wreck = root.AddComponent<TidegateDroneWreck>();
                wreck.enabled = false;
                wreck.hull = new GameObject("Hull").transform;
                wreck.hull.SetParent(root.transform, false);
                wreck.CopyHull(wreck.hull);
                wreck.from = wreck.target = nowhere;
                wreck.slide = Vector3.forward;
                wreck.side = Vector3.right;
                wreck.upright = Quaternion.identity;
                wreck.warning = BestiaryFxTelegraph.Create(nowhere, Radius, BestiaryFxStyle.Fire);
                wreck.BuildTrail();
                Kindle(nowhere);
                wreck.Step(0f, .02f);
                if (wreck.warning != null) { wreck.warning.Fire(); wreck.warning = null; }
                BestiaryFxRingWave.Launch(nowhere, BestiaryHitFx.ImpactHeavy, BestiaryFxStyle.Slam);
                wreck.Settle();
            }
            catch (Exception e) { ModBehaviour.DevLog(TidegateRaidScene.LogTag + " 无人机坠落没预热成：" + e.Message); }
            finally { if (root != null) Destroy(root); }
        }

        /// <summary>角色还没被官方关掉之前调（死亡事件里）。画不出机身或预警就不炸：不许无预警伤人。</summary>
        internal static void Drop(CharacterMainControl drone, TidegateTide tide, Func<bool> stillValid)
        {
            if (!BossRushCoop.HasWorldAuthority || stillValid == null || !stillValid()) return;
            if (drone == null || drone.characterModel == null) return;
            GameObject root = null;
            try
            {
                Transform body = drone.characterModel.transform.Find("Drone");
                if (body == null) throw new InvalidOperationException("官方无人机层级变了");
                root = new GameObject("TidegateDroneWreck");
                root.transform.SetParent(drone.transform.parent, false);
                root.transform.position = drone.transform.position + Vector3.up * HullHeight;
                var wreck = root.AddComponent<TidegateDroneWreck>();
                wreck.valid = stillValid;
                wreck.Begin(body, drone.transform.position, drone.characterModel.transform.forward, tide);
            }
            catch (Exception e)
            {
                if (root != null) Destroy(root);
                Debug.LogWarning(TidegateRaidScene.LogTag + " 无人机坠落演出不可用（只掉落、不爆炸）：" + e.Message);
            }
        }

        private void Begin(Transform body, Vector3 feet, Vector3 forward, TidegateTide tide)
        {
            hull = new GameObject("Hull").transform;
            hull.SetParent(transform, false);
            if (CopyHull(body) == 0) throw new InvalidOperationException("机身没有可抄的网格");
            upright = hull.rotation;
            forward.y = 0f;
            slide = forward.sqrMagnitude > .01f ? forward.normalized : Vector3.forward;
            side = Vector3.Cross(Vector3.up, slide);
            float reach = Slide;
            RaycastHit hit;
            // 球要比机身的胶囊（0.3）细：贴着墙倒下时一开始就和墙叠着的话，物理引擎当没这面墙，残骸会滑到墙后面去。
            if (Physics.SphereCast(feet + Vector3.up * .8f, .25f, slide, out hit, Slide, GameplayDataSettings.Layers.wallLayerMask, QueryTriggerInteraction.Ignore))
                reach = Mathf.Max(0f, hit.distance - .3f);
            from = transform.position;
            target = feet + slide * reach;
            if (Physics.Raycast(target + Vector3.up * 1.2f, Vector3.down, out hit, 5f, GameplayDataSettings.Layers.groundLayerMask, QueryTriggerInteraction.Ignore)) target.y = hit.point.y;
            water = tide != null && tide.IsDeepAt(target);
            if (water) target.y = tide.WaterLevelAt(target);
            BuildTrail();
            Vector3 at = transform.position;
            Kindle(at);
            looseSpeed = side * 2.6f - slide * 1.2f + Vector3.up * 4.6f;
            startedAt = Time.time;
            StartWarning();
            EnemyStrikeMark.Cue(StallCue, at);
        }

        private void StartWarning()
        {
            if (water) return;
            Vector3 at = target + Vector3.up * .02f;
            warning = BestiaryFxTelegraph.Create(at, Radius, BestiaryFxStyle.Fire);
            if (warning == null) throw new InvalidOperationException("落点预警不可用");
            // 死亡后 AI 已可能注销，直接投影固定落点。客机只回放倒计时，落地表现由 Fire 转发。
            if (BossRushCoop.IsHost) BestiaryFxTelegraph.PlayTimed(at, Radius, (int)BestiaryFxStyle.Fire, FallSeconds);
        }

        /// <summary>起坠那一下：一闪、几点火星、一口墨烟。</summary>
        private static void Kindle(Vector3 at)
        {
            ArenaTrialsFx.Flash(at, BestiaryFxShared.EmberGold, 3.2f, 6f, .35f);
            BestiaryAbilityFx.HitPuff(at, BestiaryFxStyle.Spark);
            BestiaryAbilityFx.Puff(at, BestiaryFxStyle.Ink);
        }

        private void BuildTrail()
        {
            BestiaryFxEmitSpec s = BestiaryAbilityFx.Spec(BossRushParticleShape.GlowDot, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft,
                BestiaryFxShared.A(BestiaryFxShared.Ink, .72f), BestiaryFxShared.A(BestiaryFxShared.WarmGrey, .42f));
            s.Tex = BestiaryFxTex.MistPuff; s.World = true; s.FadeIn = .12f; s.Area = .18f; s.Height = 0f; s.Rate = 26f; s.Life = 1.5f;
            s.SizeMin = .45f; s.SizeMax = .85f; s.GrowFrom = .6f; s.GrowTo = 2.1f; s.Rise = .9f; s.Drift = .25f; s.Spin = 40f;
            smoke = BestiaryAbilityFx.Emitter(transform, "Smoke", s);
            BestiaryFxEmitSpec e = BestiaryAbilityFx.Spec(BossRushParticleShape.GlowDot, BossRushFxBlend.Additive, BossRushFxKit.GainBright,
                BestiaryFxShared.GoldWhite, BestiaryFxShared.EmberGold);
            e.Tex = BestiaryFxTex.Ember; e.World = true; e.Area = .22f; e.Height = 0f; e.Rate = 22f; e.Life = .7f; e.SizeMin = .06f; e.SizeMax = .15f;
            e.Gravity = .5f; e.Rise = .6f; e.Drift = .9f;
            sparks = BestiaryAbilityFx.Emitter(transform, "Sparks", e);
        }

        private void Update()
        {
            try { Step(Time.time - startedAt, Time.deltaTime); }
            catch (Exception e)
            {
                Debug.LogWarning(TidegateRaidScene.LogTag + " 无人机坠落演出中断：" + e.Message);
                Destroy(gameObject);
            }
        }

        private void Step(float age, float dt)
        {
            if (loose != null) TickLoose(dt);
            switch (phase)
            {
                case Phase.Fall:
                {
                    float u = Mathf.Clamp01(age / FallSeconds);
                    // 先往上一蹿，再越坠越快；左右打两个摆。
                    Vector3 at = Vector3.Lerp(from, target + Vector3.up * .2f, u);
                    at.y = Mathf.Lerp(from.y, target.y + .2f, u * u) + Mathf.Sin(Mathf.Clamp01(u * 2.4f) * Mathf.PI) * .42f;
                    transform.position = at + side * (Mathf.Sin(u * Mathf.PI * 3f) * .34f * (1f - u));
                    yaw += dt * Mathf.Lerp(140f, 900f, u * u);
                    hull.rotation = Quaternion.AngleAxis(Mathf.Lerp(0f, 58f, u) + Mathf.Sin(age * 17f) * 7f * u, side) * Quaternion.AngleAxis(yaw, Vector3.up) * upright;
                    if (warning != null) warning.SetProgress(u);
                    if (u >= 1f) Land();
                    return;
                }
                case Phase.Smolder:
                    if (glow != null) ArenaTrialsFx.Tint(glow, BestiaryFxShared.EmberGold, (.30f + .10f * Mathf.PerlinNoise(age * 3f, .5f)) * (1f - age / SmolderSeconds));
                    if (age < SmolderSeconds) return;
                    phase = Phase.Sink;
                    startedAt = Time.time;
                    BestiaryFxShared.StopEmitting(smoke);
                    BestiaryFxShared.StopEmitting(sparks);
                    return;
                default:
                    hull.position += Vector3.down * (dt * (water ? .8f : .45f));
                    if (age >= SinkSeconds) Destroy(gameObject);
                    return;
            }
        }

        private void Land()
        {
            startedAt = Time.time;
            transform.position = target;
            hull.localPosition = Vector3.up * .16f;
            hull.rotation = Quaternion.AngleAxis(34f, side) * Quaternion.AngleAxis(yaw, Vector3.up) * upright;
            if (water)
            {
                phase = Phase.Sink;
                BestiaryAbilityFx.Splash(target, BestiaryFxStyle.Water);
                BestiaryFxShared.StopEmitting(smoke);
                BestiaryFxShared.StopEmitting(sparks);
                return;
            }
            phase = Phase.Smolder;
            if (warning != null) { warning.Fire(); warning = null; }
            EnemyStrikeMark.Crash(target, Radius * .7f, CrashCue, .8f);
            Settle();
            Blast();
        }

        /// <summary>落地以后闷烧：贴地一团余烬光，烟和火星放稀。</summary>
        private void Settle()
        {
            glow = ArenaTrialsFx.FlatSoft(transform, "Glow", BossRushFxBlend.Additive, BossRushFxKit.GainSoft);
            if (glow != null) ArenaTrialsFx.SetRadius(glow, .9f, ArenaTrialsFx.SoftRadius);
            if (smoke != null) ArenaTrialsFx.SetRate(smoke, 6f);
            if (sparks != null) ArenaTrialsFx.SetRate(sparks, 2.5f);
        }

        /// <summary>
        /// 不走官方 CreateExplosion：它量遮挡时把两端都压到世界高度 0.5 米，水厂台面在 2 米，墙会漏、地下的墙脚反而会挡。
        /// 这里按真实高度量；翻滚中不算，与官方爆炸同一口径。没有攻击者（那台机器已经不在了），被砸的警卫不会记到谁头上。
        /// </summary>
        private void Blast()
        {
            // 坠落途中可能已经离图或失去房主权限。
            if (!BossRushCoop.HasWorldAuthority || valid == null || !valid()) return;
            Vector3 heart = target + Vector3.up * .5f;
            var around = new Collider[16];
            var hurt = new List<Health>(4);
            int count = Physics.OverlapSphereNonAlloc(heart, Radius, around, GameplayDataSettings.Layers.damageReceiverLayerMask, QueryTriggerInteraction.Collide);
            for (int i = 0; i < count; i++)
            {
                DamageReceiver receiver;
                if (around[i] == null || !around[i].TryGetComponent(out receiver) || receiver.health == null || receiver.health.IsDead || hurt.Contains(receiver.health)) continue;
                hurt.Add(receiver.health);
                CharacterMainControl who = receiver.health.TryGetCharacter();
                if (who != null && who.Dashing) continue;
                // 画多大就炸多大：按脚下位置量，只是身子擦到圈边的不算。
                Vector3 apart = receiver.transform.position - target;
                if (apart.x * apart.x + apart.z * apart.z > (Radius + .1f) * (Radius + .1f)) continue;
                Vector3 at = receiver.transform.position + Vector3.up * .6f;
                if (Physics.Linecast(heart, at, GameplayDataSettings.Layers.wallLayerMask, QueryTriggerInteraction.Ignore)) continue;
                receiver.Hurt(new DamageInfo(null)
                {
                    damageValue = Damage, isExplosion = true, fromWeaponItemID = 0, toDamageReceiver = receiver, damagePoint = at, damageNormal = (at - heart).normalized,
                });
            }
        }

        /// <summary>抄网格：机身与桨叶是普通网格，机臂是一副蒙皮网格（骨头照当前姿势抄成静止的空物体）。插槽里的枪和挂件不抄。返回抄了几块。</summary>
        private int CopyHull(Transform body)
        {
            int copied = 0;
            foreach (MeshRenderer part in body.GetComponentsInChildren<MeshRenderer>(false))
            {
                MeshFilter filter = part.GetComponent<MeshFilter>();
                if (filter == null || filter.sharedMesh == null || !part.enabled || !OwnPart(part.transform, body)) continue;
                Transform copy = Copy(part.transform, hull);
                copy.gameObject.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                copy.gameObject.AddComponent<MeshRenderer>().sharedMaterials = part.sharedMaterials;
                if (loose == null && part.name.StartsWith("Fan", StringComparison.Ordinal)) loose = copy;
                copied++;
            }
            foreach (SkinnedMeshRenderer part in body.GetComponentsInChildren<SkinnedMeshRenderer>(false))
            {
                if (part.sharedMesh == null || !part.enabled) continue;
                Transform[] bones = part.bones;
                var still = new Transform[bones.Length];
                for (int i = 0; i < bones.Length; i++) still[i] = bones[i] != null ? Copy(bones[i], hull) : null;
                Transform copy = Copy(part.transform, hull);
                var skin = copy.gameObject.AddComponent<SkinnedMeshRenderer>();
                skin.sharedMesh = part.sharedMesh;
                skin.sharedMaterials = part.sharedMaterials;
                skin.bones = still;
                skin.rootBone = part.rootBone != null ? Copy(part.rootBone, hull) : null;
                skin.localBounds = part.localBounds;
                copied++;
            }
            // 一片桨叶先崩飞：摘出来单独走抛物线。
            if (loose != null) loose.SetParent(transform.parent, true);
            return copied;
        }

        private static Transform Copy(Transform source, Transform parent)
        {
            Transform copy = new GameObject(source.name).transform;
            copy.SetParent(parent, false);
            copy.SetPositionAndRotation(source.position, source.rotation);
            copy.localScale = source.lossyScale;
            return copy;
        }

        /// <summary>挂在插槽（名字都以 Socket 结尾）底下的是枪和挂件，灯球是官方的光晕件，都不算机身。</summary>
        private static bool OwnPart(Transform part, Transform body)
        {
            for (Transform t = part; t != null && t != body; t = t.parent)
                if (t.name.EndsWith("Socket", StringComparison.Ordinal) || t.name == "SodaPointLight") return false;
            return true;
        }

        private void TickLoose(float dt)
        {
            lost += dt;
            looseSpeed += Vector3.down * (12f * dt);
            loose.position += looseSpeed * dt;
            loose.Rotate(0f, 1300f * dt, 0f, Space.World);
            if (lost < 1.4f && loose.position.y > target.y - .3f) return;
            Destroy(loose.gameObject);
            loose = null;
        }

        private void OnDestroy()
        {
            if (warning != null) warning.Cancel();
            if (loose != null) Destroy(loose.gameObject);
        }
    }
}
