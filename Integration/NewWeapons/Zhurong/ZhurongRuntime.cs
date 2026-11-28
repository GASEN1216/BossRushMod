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
// ============================================================================

using System;
using System.IO;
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
            soundReady = false;
            soundBroken = false;
        }

        internal static void SetupForScene()
        {
            Deactivate();
            NewWeaponEquipState.MarkDirty();
            RefreshContext();
        }

        /// <summary>这把枪的逐发枪声是否由持续火声代替（ZhurongPatches 的 PostShootSound 前置用）。</summary>
        internal static bool VoicesShots(ItemAgent_Gun gun)
        {
            return gun != null && agent != null && ReferenceEquals(gun, agent) && driver != null && soundReady && !soundBroken;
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
            // 只在绑定时查一次文件：逐发枪声的静音判断每秒要问 9 次，不能每次都碰磁盘
            soundReady = BossRushOfficialAudio.HasPostCustomSfx && File.Exists(SoundPath(RoarLoopSound));
            ApplyAmmoProfileNow();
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
            try
            {
                Vector3 muzzle;
                Vector3 aim;
                if (ReadMuzzle(out muzzle, out aim) && fx != null) fx.PlayIgnite(muzzle, aim);
                StartRoar();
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
                if (firing && (now - lastShotTime > FiringGrace || agent.IsReloading()))
                {
                    firing = false;
                    StopRoar(hasMuzzle);
                    if (hasMuzzle && fx != null) fx.PlayCutoff(muzzle, aim);
                }

                if (!hasMuzzle) return;
                driver.transform.position = muzzle;
                if (fx == null) return;
                ZhurongAmmoProfile profile = ZhurongConfig.ProfileFor(agent.BulletItem != null ? agent.BulletItem.TypeID : 0);
                // 与 ZhurongCombat.AdjustStream 同一套射程：画面喷多远，判定就打多远
                float range = agent.BulletDistance * profile.Range / ZhurongConfig.SmallProfile.Range;
                if (agent.IsInAds) range *= ZhurongConfig.AdsRangeMultiplier;
                // 判定铺开的范围 = 官方排股的中心线扇面 + 每股的随机摆动（官方逐发散布），画面按同一个范围画，读实时值，重铸散布后也对得上
                float halfAngle = (agent.ShotAngle + agent.CurrentScatter) * 0.5f;
                fx.Update(muzzle, aim, firing, profile.Molten, range, halfAngle, owner.transform.position.y);
            }
            catch (Exception e)
            {
                Deactivate();
                ModBehaviour.DevLog(ZhurongConfig.LogPrefix + " 每帧更新失败: " + e.Message);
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
            if (soundBroken || driver == null || roarInstance != null) return;
            try
            {
                PlayOneShot(IgniteSound);
                string path = SoundPath(RoarLoopSound);
                if (!File.Exists(path)) return;
                object instance;
                Exception error;
                if (!BossRushOfficialAudio.TryPostCustomSfx(path, driver.gameObject, true, out instance, out error))
                {
                    if (error != null) throw error;
                    soundBroken = true;
                    return;
                }
                roarInstance = instance;
            }
            catch (Exception e)
            {
                soundBroken = true;
                roarInstance = null;
                ModBehaviour.DevLog(ZhurongConfig.LogPrefix + " [WARNING] 火声不可用，改用官方枪声: " + e.Message);
            }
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
}
