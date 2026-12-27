// ============================================================================
// ZhurongRuntime.cs - 祝融喷火器的运行时 owner：持枪门控、弹种档、火焰表现、持续火声、命中燎火与撞墙溅火
// ============================================================================
// 火的朝向与官方出弹同一取法（准星优先），射程与 ZhurongCombat 同一算法，所以画面上的火和判定落在同一条线上。
// AGENTS §4.12：只有主角在手上拿着祝融时才建驱动（一个 GameObject + 火焰特效 + 火声发声体）；
// 换手、死亡、切图、关卡初始化、宿主清理立即撤掉。没拿着时所有入口第一行就返回。
// 订阅：
//   静态事件（手持变化 / 死亡 / 切图 / 关卡初始化）在 Subscribe / Unsubscribe 成对挂退，私有 bool 幂等（§4.6）；
//   枪上的两个实例事件（ItemAgent_Gun.OnShootEvent、ItemSetting_Gun.onHurtEnemyEvent）在绑定 / 解绑时成对挂退。
// 声音：开喷放一声点火 + 循环火声，松手停循环、放一声收尾。循环火声在响时，官方逐发枪声由 ZhurongPatches 静音；
// 音效文件缺失或官方音频入口不可用时 VoicesShots 返回 false，官方枪声照常响，不会变成哑枪。
// 手感（2026-11-29，喷火器不该有「哒哒哒」的枪感）：
//   - 官方每发一枪把枪模往后缩 0.2 米再弹回，每秒 9 发时喷口一直前后跳 10～20 厘米，火从一个抖动的位置喷出：
//     绑定时把这把枪的枪模后缩距离设成 0（只改这一件枪的实例，官方字段 _recoilDistance）；
//   - 官方每发一枪给镜头一下后坐冲击：ZhurongPatches 在这把枪出弹的那一帧跳过后坐类镜头冲击，
//     改由这里在开喷期间每隔 RumbleInterval 给一下方向随机的轻微冲击，是一层持续的低震而不是逐发的顿挫。
//   准星的后坐（官方 AddRecoil，每发一两个像素）是枪械数值，不在这里动。
// 联机：判定子弹是隐形的，队友那头看不到火。开喷期间每隔 PeerInterval 把方向、射程、扇面、弹速投影过去，松手再发一次；
//   队友的机器由 ZhurongPeerFlame 照着画（只有火，没有持续火声与低震）。单机不发、不建。
// ============================================================================

using System;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.Events;

namespace BossRush
{
    internal static class ZhurongRuntime
    {
        internal const string IgniteSound = "zhurong_ignite.wav";
        internal const string RoarLoopSound = "zhurong_roar_loop.wav";
        internal const string TailSound = "zhurong_tail.wav";

        private const float AmmoPollInterval = 0.25f;
        /// <summary>最后一发之后火还接着喷多久：射速 9 发/秒，两发间隔 0.11 秒，留一点余量不让火一闪一闪。</summary>
        private const float FiringGrace = 0.2f;
        /// <summary>开喷期间的持续低震：每隔多久给一下、每下多大（官方逐发后坐冲击是 0.07）。</summary>
        private const float RumbleInterval = 0.06f;
        private const float RumbleStrength = 0.02f;
        private const string RecoilDistanceField = "_recoilDistance";
        /// <summary>联机开喷期间多久给队友报一次火往哪喷。</summary>
        private const float PeerInterval = 0.15f;
        private static float nextPeerTime;

        private static FieldInfo recoilDistanceField;
        private static bool recoilDistanceFieldResolved;
        /// <summary>这把枪最近一次出弹的帧号：这一帧里的后坐类镜头冲击由持续低震代替。</summary>
        private static int shotShakeFrame = -1;
        private static bool rumbling;
        private static float nextRumbleTime;

        private static readonly Action shotHandler = OnShot;
        private static readonly UnityAction<DamageReceiver, DamageInfo> hurtHandler = OnHurtEnemy;

        private static bool isSubscribed;
        private static bool levelInitializing;
        private static CharacterMainControl owner;
        private static ItemAgent_Gun agent;
        private static ItemSetting_Gun hookedSetting;
        private static ZhurongFlameDriver driver;
        private static ZhurongFlameFx fx;
        private static float lastShotTime = -10f;
        private static bool firing;
        private static float nextAmmoPoll;
        private static object roarInstance;
        private static string roarSoundPath;
        private static bool soundReady;
        private static bool soundBroken;

        internal static void Subscribe()
        {
            if (isSubscribed) return;
            isSubscribed = true;
            levelInitializing = false;
            CharacterMainControl.OnMainCharacterChangeHoldItemAgentEvent += OnHoldChanged;
            Health.OnDead += OnAnyDead;
            SceneLoader.onStartedLoadingScene += OnSceneLoadingStarted;
            SceneLoader.onFinishedLoadingScene += OnSceneLoadingFinished;
            LevelManager.OnLevelBeginInitializing += OnLevelBeginInitializing;
            LevelManager.OnAfterLevelInitialized += OnAfterLevelInitialized;
            RefreshContext();
        }

        internal static void Unsubscribe()
        {
            if (isSubscribed)
            {
                isSubscribed = false;
                CharacterMainControl.OnMainCharacterChangeHoldItemAgentEvent -= OnHoldChanged;
                Health.OnDead -= OnAnyDead;
                SceneLoader.onStartedLoadingScene -= OnSceneLoadingStarted;
                SceneLoader.onFinishedLoadingScene -= OnSceneLoadingFinished;
                LevelManager.OnLevelBeginInitializing -= OnLevelBeginInitializing;
                LevelManager.OnAfterLevelInitialized -= OnAfterLevelInitialized;
            }
            ResetStaticCaches();
        }

        /// <summary>撤驱动、退订枪上的事件、清状态。切图 / 宿主清理都走这里。</summary>
        internal static void ResetStaticCaches()
        {
            Deactivate();
            levelInitializing = false;
            roarSoundPath = null;
            soundReady = false;
            soundBroken = false;
            recoilDistanceField = null;
            recoilDistanceFieldResolved = false;
            shotShakeFrame = -1;
            rumbling = false;
        }

        internal static void SetupForScene(bool refresh = true)
        {
            Deactivate();
            NewWeaponEquipState.MarkDirty();
            if (refresh) RefreshContext();
        }

        /// <summary>
        /// 这把枪的逐发枪声是否由持续火声代替（ZhurongPatches 的 PostShootSound 前置用）。
        /// 官方 TransToFire 先 PostShootSound、后发 OnShootEvent：开喷第一发在这里先把持续火声起起来，
        /// 拿到有效播放句柄才压官方枪声；起不来（空句柄、入口出错）这一发起就让官方枪声照响（CR-2026-11-29-006 复审）。
        /// </summary>
        internal static bool VoicesShots(ItemAgent_Gun gun)
        {
            if (gun == null || agent == null || !ReferenceEquals(gun, agent) || driver == null || !soundReady || soundBroken) return false;
            if (roarInstance == null && gun.muzzle != null) driver.transform.position = gun.muzzle.position;
            StartRoar();
            // 官方这次已经出弹；即使后续表现回调抛错，火声也能在宽限期耗尽时收掉。
            if (roarInstance != null) lastShotTime = Time.time;
            return roarInstance != null;
        }

        /// <summary>TransToFire 前置：主角手上这把祝融这一帧要出弹，这一帧的后坐类镜头冲击不给（由持续低震代替）。</summary>
        internal static void MarkShot(ItemAgent_Gun gun)
        {
            if (gun != null && driver != null && ReferenceEquals(gun, agent)) shotShakeFrame = Time.frameCount;
        }

        /// <summary>CameraShaker.Shake 前置用：这一帧祝融出过弹、而且这一下不是持续低震自己发的。</summary>
        internal static bool SuppressesShotShake
        {
            get { return !rumbling && shotShakeFrame == Time.frameCount && driver != null; }
        }

        private static string SoundPath(string file)
        {
            return NewWeaponSfx.ResolvePath(file) ?? string.Empty;
        }

        // ------------------------------------------------------------------
        // 绑定
        // ------------------------------------------------------------------

        private static void RefreshContext()
        {
            try
            {
                CharacterMainControl player = CharacterMainControl.Main;
                ItemAgent_Gun held = IsUsableOwner(player) ? player.GetGun() : null;
                if (held == null || !ZhurongCombat.IsZhurong(held.Item)) { Deactivate(); return; }
                if (ReferenceEquals(owner, player) && ReferenceEquals(agent, held) && driver != null) return;
                Deactivate();
                Bind(player, held);
            }
            catch (Exception e)
            {
                Deactivate();
                ModBehaviour.DevLog(ZhurongConfig.LogPrefix + " 持枪绑定失败: " + e.Message);
            }
        }

        private static bool IsUsableOwner(CharacterMainControl player)
        {
            return isSubscribed && !levelInitializing && !SceneLoader.IsSceneLoading
                && player != null && player.IsMainCharacter && player.Health != null && !player.Health.IsDead
                && NewWeaponEquipState.IsHolding(ZhurongConfig.TypeId);
        }

        private static void Bind(CharacterMainControl player, ItemAgent_Gun gun)
        {
            owner = player;
            agent = gun;
            agent.OnShootEvent += shotHandler;
            hookedSetting = gun.GunItemSetting;
            // 官方 onHurtEnemyEvent 是序列化字段，正常不为空；为空时官方也不会触发，命中燎火跳过即可
            if (hookedSetting != null && hookedSetting.onHurtEnemyEvent != null) hookedSetting.onHurtEnemyEvent.AddListener(hurtHandler);
            lastShotTime = -10f;
            firing = false;
            nextAmmoPoll = 0f;

            GameObject go = new GameObject("Zhurong_Runtime");
            driver = go.AddComponent<ZhurongFlameDriver>();
            fx = ZhurongFlameFx.Create(go.transform);
            // 手持外观和焚天龙铳同一套：枪身挂带火 AK-47 的烟、火星与暖光（按实例幂等，枪模型随枪销毁）
            DragonBreathWeaponConfig.TryAddFireEffectsToGraphic(gun.gameObject);
            DisableVisualRecoil(gun);
            // 只在绑定时查一次文件：逐发枪声的静音判断每秒要问 9 次，不能每次都碰磁盘
            roarSoundPath = SoundPath(RoarLoopSound);
            soundReady = BossRushOfficialAudio.HasPostCustomSfx && File.Exists(roarSoundPath);
            soundBroken = false;
            ApplyAmmoProfileNow();
        }

        /// <summary>
        /// 枪模不再逐发后缩：官方 ItemAgent_Gun._recoilDistance（默认 0.2 米）只影响枪模的本地位移，改的是这一件枪的手持实例。
        /// 读不到字段（官方改名）就保持原样，只是喷口还会跟着抖。
        /// </summary>
        private static void DisableVisualRecoil(ItemAgent_Gun gun)
        {
            try
            {
                if (!recoilDistanceFieldResolved)
                {
                    recoilDistanceFieldResolved = true;
                    recoilDistanceField = typeof(ItemAgent_Gun).GetField(RecoilDistanceField, BindingFlags.Instance | BindingFlags.NonPublic);
                    if (recoilDistanceField == null || recoilDistanceField.FieldType != typeof(float))
                    {
                        recoilDistanceField = null;
                        ModBehaviour.DevLog(ZhurongConfig.LogPrefix + " [WARNING] 找不到官方枪模后缩字段，喷口会跟着逐发后缩");
                    }
                }
                if (recoilDistanceField != null && gun != null) recoilDistanceField.SetValue(gun, 0f);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(ZhurongConfig.LogPrefix + " [WARNING] 关枪模后缩失败: " + e.Message);
            }
        }

        private static void Deactivate()
        {
            ItemAgent_Gun oldAgent = agent;
            ItemSetting_Gun oldSetting = hookedSetting;
            ZhurongFlameDriver oldDriver = driver;
            ZhurongFlameFx oldFx = fx;
            owner = null;
            agent = null;
            hookedSetting = null;
            driver = null;
            fx = null;
            firing = false;
            lastShotTime = -10f;

            try { if (oldAgent != null) oldAgent.OnShootEvent -= shotHandler; }
            catch (Exception e) { ModBehaviour.DevLog(ZhurongConfig.LogPrefix + " [WARNING] 退订开火事件失败: " + e.Message); }
            try { if (oldSetting != null && oldSetting.onHurtEnemyEvent != null) oldSetting.onHurtEnemyEvent.RemoveListener(hurtHandler); }
            catch (Exception e) { ModBehaviour.DevLog(ZhurongConfig.LogPrefix + " [WARNING] 退订命中事件失败: " + e.Message); }

            StopRoar(false);
            if (oldFx != null) oldFx.Release();
            if (oldDriver != null)
            {
                oldDriver.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(oldDriver.gameObject);
            }
        }

        internal static void OnDriverDestroyed(ZhurongFlameDriver source)
        {
            if (!ReferenceEquals(source, driver)) return;
            driver = null;
            Deactivate();
        }

        // ------------------------------------------------------------------
        // 事件
        // ------------------------------------------------------------------

        private static void OnHoldChanged(CharacterMainControl player, DuckovItemAgent held)
        {
            NewWeaponEquipState.MarkDirty();
            RefreshContext();
        }

        private static void OnAnyDead(Health health, DamageInfo info)
        {
            if (health != null && health.IsMainCharacterHealth) Deactivate();
        }

        private static void OnSceneLoadingStarted(SceneLoadingContext context) { Deactivate(); }
        private static void OnSceneLoadingFinished(SceneLoadingContext context) { NewWeaponEquipState.MarkDirty(); RefreshContext(); }
        private static void OnLevelBeginInitializing() { levelInitializing = true; Deactivate(); }
        private static void OnAfterLevelInitialized() { levelInitializing = false; NewWeaponEquipState.MarkDirty(); RefreshContext(); }

        private static void OnShot()
        {
            if (driver == null || agent == null) return;
            lastShotTime = Time.time;
            if (firing) return;
            firing = true;
            nextPeerTime = 0f;
            try
            {
                Vector3 muzzle;
                Vector3 aim;
                if (ReadMuzzle(out muzzle, out aim) && fx != null) fx.PlayIgnite(muzzle, aim);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(ZhurongConfig.LogPrefix + " 开喷表现失败: " + e.Message);
            }
        }

        private static void OnHurtEnemy(DamageReceiver receiver, DamageInfo info)
        {
            if (fx == null || driver == null) return;
            try
            {
                fx.PlayHit(info.damagePoint);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(ZhurongConfig.LogPrefix + " 命中燎火失败: " + e.Message);
            }
        }

        /// <summary>官方火焰弹撞墙（ZhurongFlameImpact 转发）：主角拿着祝融时在撞墙点溅一簇火，否则什么都不画。</summary>
        internal static void OnFlameImpact(Vector3 point, Vector3 normal)
        {
            if (fx == null || driver == null) return;
            fx.PlaySplash(point, normal);
        }

        // ------------------------------------------------------------------
        // 每帧
        // ------------------------------------------------------------------

        internal static void Tick(ZhurongFlameDriver source)
        {
            if (!ReferenceEquals(source, driver)) return;
            try
            {
                if (owner == null || agent == null || !ReferenceEquals(owner, CharacterMainControl.Main)
                    || !ReferenceEquals(owner.GetGun(), agent) || !IsUsableOwner(owner))
                {
                    RefreshContext();
                    return;
                }

                float now = Time.time;
                if (now >= nextAmmoPoll)
                {
                    nextAmmoPoll = now + AmmoPollInterval;
                    ApplyAmmoProfileNow();
                }

                Vector3 muzzle;
                Vector3 aim;
                bool hasMuzzle = ReadMuzzle(out muzzle, out aim);
                if ((firing || roarInstance != null) && (now - lastShotTime > FiringGrace || agent.IsReloading()))
                {
                    firing = false;
                    StopRoar(hasMuzzle);
                    if (hasMuzzle && fx != null) fx.PlayCutoff(muzzle, aim);
                    if (BossRushCoop.IsConnected) ZhurongPeerFlame.PlayStream(owner, aim, 0f, 0f, 0f, false, false);
                }

                if (!hasMuzzle) return;
                driver.transform.position = muzzle;
                if (fx == null) return;
                ZhurongAmmoProfile profile = ZhurongConfig.ProfileFor(agent.BulletItem != null ? agent.BulletItem.TypeID : 0);
                // 与 ZhurongCombat.AdjustStream 同一套射程（含官方给主角加的 0.4 米）：画面喷多远，判定就打多远
                float range = ZhurongCombat.StreamReach(agent, profile);
                // 判定铺开的范围 = 官方排股的中心线扇面 + 每股的随机摆动（官方逐发散布），画面按同一个范围画，读实时值，重铸散布后也对得上
                float halfAngle = (agent.ShotAngle + agent.CurrentScatter) * 0.5f;
                // 判定子弹的实际弹速（官方 ShootOneBullet 同一取法：枪的弹速 × 持枪人的弹速倍数），火头按它算到达时间
                float flameSpeed = agent.BulletSpeed * owner.GunBulletSpeedMultiplier;
                fx.Update(muzzle, aim, firing, profile.Molten, range, halfAngle, owner.transform.position.y, flameSpeed);
                if (firing) Rumble(now, aim);
                if (firing && now >= nextPeerTime && BossRushCoop.IsConnected)
                {
                    nextPeerTime = now + PeerInterval;
                    ZhurongPeerFlame.PlayStream(owner, aim, range, halfAngle, flameSpeed, profile.Molten, true);
                }
            }
            catch (Exception e)
            {
                Deactivate();
                ModBehaviour.DevLog(ZhurongConfig.LogPrefix + " 每帧更新失败: " + e.Message);
            }
        }

        /// <summary>开喷期间的持续低震：方向随机、略偏向后方，比官方逐发后坐冲击轻得多、密得多。</summary>
        private static void Rumble(float now, Vector3 aim)
        {
            if (now < nextRumbleTime) return;
            nextRumbleTime = now + RumbleInterval;
            Vector2 jitter = UnityEngine.Random.insideUnitCircle;
            Vector3 kick = (new Vector3(jitter.x, 0f, jitter.y) - aim * 0.5f) * RumbleStrength;
            rumbling = true;
            try
            {
                CameraShaker.Shake(kick, CameraShaker.CameraShakeTypes.recoil);
            }
            catch
            {
                // 宿主防崩：镜头冲击失败不能连累火焰表现（Tick 的 catch 会整个撤驱动）
            }
            finally
            {
                rumbling = false;
            }
        }

        private static void ApplyAmmoProfileNow()
        {
            if (agent == null) return;
            ZhurongCombat.ApplyAmmoProfile(agent.Item, ZhurongCombat.ResolveLoadedBulletType(agent.GunItemSetting));
        }

        /// <summary>
        /// 龙口位置与火喷的方向。方向与官方 TransToFire 取法一致：能动、而且准星比龙口离身体远时朝准星打，否则沿枪口朝向。
        /// 只用枪口朝向的话，角色转身跟不上鼠标的那几帧里，画面上的火会和真打出去的火偏开好几度。
        /// </summary>
        private static bool ReadMuzzle(out Vector3 muzzle, out Vector3 aim)
        {
            Transform socket = agent != null ? agent.muzzle : null;
            if (socket == null)
            {
                muzzle = Vector3.zero;
                aim = Vector3.forward;
                return false;
            }
            muzzle = socket.position;
            aim = socket.forward;
            if (owner != null && owner.CharacterMoveability > 0.5f)
            {
                Vector3 aimPoint = owner.GetCurrentAimPoint();
                Vector3 body = owner.transform.position;
                float aimDistance = Vector2.Distance(new Vector2(body.x, body.z), new Vector2(aimPoint.x, aimPoint.z));
                float muzzleDistance = Vector2.Distance(new Vector2(body.x, body.z), new Vector2(muzzle.x, muzzle.z));
                Vector3 toAim = aimPoint - muzzle;
                if (aimDistance > muzzleDistance + 0.1f && toAim.sqrMagnitude > 0.0001f) aim = toAim.normalized;
            }
            return true;
        }

        // ------------------------------------------------------------------
        // 声音
        // ------------------------------------------------------------------

        private static void StartRoar()
        {
            if (!soundReady || soundBroken || driver == null || roarInstance != null) return;
            try
            {
                object instance;
                Exception error;
                if (!BossRushOfficialAudio.TryPostCustomSfx(roarSoundPath, driver.gameObject, true, out instance, out error))
                {
                    if (error != null) throw error;
                    soundBroken = true;
                    return;
                }
                // 官方 PostCustomSFX 在 AudioManager 没就绪、发声体失活或建不出循环事件时正常返回空句柄：
                // 这时火声没起来，逐发枪声也不能再压，改回官方枪声（CR-2026-11-29-006）
                if (instance == null)
                {
                    soundBroken = true;
                    ModBehaviour.DevLog(ZhurongConfig.LogPrefix + " [WARNING] 火声没有播放句柄，改用官方枪声");
                    return;
                }
                roarInstance = instance;
            }
            catch (Exception e)
            {
                soundBroken = true;
                roarInstance = null;
                ModBehaviour.DevLog(ZhurongConfig.LogPrefix + " [WARNING] 火声不可用，改用官方枪声: " + e.Message);
                return;
            }
            try { PlayOneShot(IgniteSound); }
            catch (Exception e) { ModBehaviour.DevLog(ZhurongConfig.LogPrefix + " [WARNING] 点火声音不可用: " + e.Message); }
        }

        private static void StopRoar(bool playTail)
        {
            object instance = roarInstance;
            roarInstance = null;
            if (instance == null) return;
            try
            {
                Exception error;
                if (!BossRushOfficialAudio.TryStopEvent(instance, out error) && error != null) throw error;
                if (playTail) PlayOneShot(TailSound);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(ZhurongConfig.LogPrefix + " [WARNING] 火声停止失败: " + e.Message);
            }
        }

        private static void PlayOneShot(string file)
        {
            if (driver == null) return;
            string path = SoundPath(file);
            if (!File.Exists(path)) return;
            object ignored;
            Exception error;
            if (!BossRushOfficialAudio.TryPostCustomSfx(path, driver.gameObject, false, out ignored, out error) && error != null) throw error;
        }
    }

    internal sealed class ZhurongFlameDriver : MonoBehaviour
    {
        private void Update() { ZhurongRuntime.Tick(this); }
        private void OnDestroy() { ZhurongRuntime.OnDriverDestroyed(this); }
    }

    /// <summary>
    /// 队友手里那把祝融的火：挂在他的代理角色上，只管画，不碰伤害。收到第一包才建；
    /// 换手、倒下、代理失活或销毁（切图、断线）、几秒没再喷就撤，断包时火自己停。
    /// </summary>
    internal sealed class ZhurongPeerFlame : MonoBehaviour
    {
        /// <summary>多久没续包就当他松手了（持枪者每 0.15 秒续一包）。</summary>
        private const float SilenceSeconds = 0.45f;
        /// <summary>停喷后喷口的小火留多久再撤，点射时不用反复重建。</summary>
        private const float KeepSeconds = 3f;
        private const float MostRange = 40f;
        /// <summary>两包之间火转向新方向的速度（弧度 / 秒）。</summary>
        private const float TurnSpeed = 14f;

        private CharacterMainControl shooter;
        private ZhurongFlameFx fx;
        private Vector3 aim;
        private Vector3 targetAim;
        private float range, halfAngle, flameSpeed;
        private bool molten, streaming, firing;
        private float lastHeard;

        /// <summary>
        /// 持枪者本机调用时不画，只由表现投影（BossRushCoopFxRuntimeModule）转发；在队友机器上回放时才真的画。
        /// </summary>
        internal static void PlayStream(CharacterMainControl shooter, Vector3 aim, float range, float halfAngle, float flameSpeed, bool molten, bool on)
        {
            if (!BossRushCoopFxRuntimeModule.Replaying) return;
            if (shooter == null || shooter.IsMainCharacter || !shooter.gameObject.activeInHierarchy || !BossRushCoop.IsPlayer(shooter)) return;
            ZhurongPeerFlame flame = shooter.GetComponent<ZhurongPeerFlame>();
            if (!on)
            {
                if (flame != null) flame.streaming = false;
                return;
            }
            if (!(aim.sqrMagnitude > 0.01f) || !(range > 0f) || !(halfAngle >= 0f) || !(flameSpeed > 0f) || !HoldsZhurong(shooter)) return;
            if (flame == null)
            {
                flame = shooter.gameObject.AddComponent<ZhurongPeerFlame>();
                flame.shooter = shooter;
                flame.aim = aim.normalized;
            }
            flame.targetAim = aim.normalized;
            flame.range = Mathf.Min(range, MostRange);
            flame.halfAngle = halfAngle;
            flame.flameSpeed = flameSpeed;
            flame.molten = molten;
            flame.streaming = true;
            flame.lastHeard = Time.time;
        }

        private static bool HoldsZhurong(CharacterMainControl who)
        {
            ItemAgent_Gun gun = who.GetGun();
            return gun != null && ZhurongCombat.IsZhurong(gun.Item) && gun.muzzle != null;
        }

        private void Update()
        {
            try
            {
                float now = Time.time;
                if (shooter == null || now - lastHeard > KeepSeconds || shooter.Health == null || shooter.Health.IsDead || !HoldsZhurong(shooter))
                {
                    Destroy(this);
                    return;
                }
                if (fx == null) fx = ZhurongFlameFx.Create(null);
                if (fx == null)
                {
                    Destroy(this);
                    return;
                }
                Vector3 muzzle = shooter.GetGun().muzzle.position;
                bool on = streaming && now - lastHeard <= SilenceSeconds;
                // 新开一次喷直接对准，喷着的时候才平滑转过去
                aim = firing ? Vector3.RotateTowards(aim, targetAim, TurnSpeed * Time.deltaTime, 0f) : targetAim;
                if (on && !firing) fx.PlayIgnite(muzzle, aim);
                else if (!on && firing) fx.PlayCutoff(muzzle, aim);
                firing = on;
                fx.Update(muzzle, aim, on, molten, range, halfAngle, shooter.transform.position.y, flameSpeed);
            }
            catch (Exception e)
            {
                Destroy(this);
                ModBehaviour.DevLog(ZhurongConfig.LogPrefix + " 队友的火画不出来: " + e.Message);
            }
        }

        /// <summary>代理失活、销毁与自撤都走这里：停发射，已喷出去的火走完寿命。</summary>
        private void OnDisable()
        {
            ZhurongFlameFx old = fx;
            fx = null;
            firing = streaming = false;
            if (old != null) old.Release();
        }
    }
}
