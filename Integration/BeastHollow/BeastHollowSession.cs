// ============================================================================
// BeastHollowSession.cs - 地底百兽厅的一次进出：卷入、搭景、同行、回基地
// ============================================================================
// 只从考古学家的对话进出。不切官方场景：厅搭在基地外面 2048 米处，人传过去，出来时整个撤掉，不写存档。
// 收场只有一个口子 Close：切图、基地卸载、主角倒下、走出界、考古学家不见了都从这里走，每一步各自兜住异常。
// ============================================================================

using System;
using System.Collections;
using System.Reflection;
using Cysharp.Threading.Tasks;
using Duckov.UI.DialogueBubbles;
using Duckov.Utilities;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRush
{
    internal sealed class BeastHollowSession : MonoBehaviour
    {
        internal static BeastHollowSession Current { get; private set; }

        private static readonly FieldInfo RecoveryHistoryField = AccessTools.Field(typeof(PlayerPositionBackupManager), "backups");

        private CharacterMainControl player, guide;
        private Health playerHealth;
        private Scene entryScene;
        private Vector3 playerHome, guideHome;
        private PlayerPositionBackupManager recoveryManager;
        private object baseRecoveryHistory;
        private BeastHollowWarp warp;
        private BeastHollowScenery scenery;
        private BeastHollowExhibits exhibits;
        private BeastHollowLife life;
        private BeastHollowGuide escort;
        private BeastHollowSecrets secrets;
        private BeastHollowMap map;
        internal HollowAmbience Ambience { get; private set; }
        private GameCamera visitCamera;
        private float homeFov;
        private Color homeBackground;
        private CameraClearFlags homeClear;
        private Action<bool> closing;
        private bool moved, closed, subscribed, been;

        /// <summary>人已经站在厅里，可以走动、可以和考古学家说回去。</summary>
        internal bool Ready { get; private set; }
        internal bool Leaving { get; private set; }
        internal BeastHollowExhibits Exhibits { get { return exhibits; } }
        internal BeastHollowScenery Scenery { get { return scenery; } }

        /// <summary>带着考古学家进厅。onClosed(进去过没有) 在收场后叫一次。</summary>
        internal static BeastHollowSession Enter(CharacterMainControl guide, bool been, Action<bool> onClosed)
        {
            CharacterMainControl main = CharacterMainControl.Main;
            if (Current != null || guide == null || main == null || main.Health == null || main.Health.IsDead || SceneLoader.IsSceneLoading) return null;
            BeastHollowSession session = new GameObject("BossRush_BeastHollowSession").AddComponent<BeastHollowSession>();
            Current = session;
            session.player = main;
            session.playerHealth = main.Health;
            session.guide = guide;
            session.entryScene = main.gameObject.scene;
            session.closing = onClosed;
            session.been = been;
            session.Subscribe();
            session.StartCoroutine(session.Guarded(session.Arrive()));
            return session;
        }

        /// <summary>和考古学家说过「回去」之后。</summary>
        internal void Leave()
        {
            if (closed || !Ready || Leaving) return;
            Leaving = true;
            StartCoroutine(Guarded(Depart()));
        }

        private IEnumerator Guarded(IEnumerator steps)
        {
            while (!closed)
            {
                object current;
                try
                {
                    if (!steps.MoveNext()) yield break;
                    current = steps.Current;
                }
                catch (Exception e)
                {
                    Debug.LogError(BestiaryData.LogPrefix + "百兽厅没搭成：" + e);
                    Close("build_failed");
                    yield break;
                }
                yield return current;
            }
        }

        private IEnumerator Arrive()
        {
            InputManager.DisableInput(gameObject);
            warp = new BeastHollowWarp();
            BossRushOfficialAudio.Post("Char/Voice/PlayerQuak", player.gameObject);
            for (IEnumerator step = warp.In(); step.MoveNext();) yield return step.Current;
            playerHome = player.transform.position;
            guideHome = guide.transform.position;
            var layers = GameplayDataSettings.Layers;
            scenery = new BeastHollowScenery(FirstLayer(layers.groundLayerMask.value), FirstLayer(layers.wallLayerMask.value));
            for (IEnumerator step = scenery.Build(); step.MoveNext();) yield return step.Current;
            exhibits = new BeastHollowExhibits(scenery, entryScene.buildIndex);
            life = new BeastHollowLife(scenery, exhibits.KnownCount, exhibits.Spots.Count);
            yield return null;
            IsolateRecoveryHistory();
            moved = true;
            player.SetPosition(scenery.World(scenery.PlayerSpawn) + Vector3.up * 0.1f);
            if (recoveryManager != null) recoveryManager.BackupCurrentPos();
            guide.SetPosition(scenery.World(scenery.GuideSpawn) + Vector3.up * 0.1f);
            visitCamera = GameCamera.Instance;
            if (visitCamera != null)
            {
                homeFov = visitCamera.defaultFOV;
                visitCamera.defaultFOV = 20f;
                Camera lens = visitCamera.renderCamera;
                homeBackground = lens.backgroundColor;
                homeClear = lens.clearFlags;
                lens.clearFlags = CameraClearFlags.SolidColor;
                lens.backgroundColor = new Color32(16, 16, 20, 255);
                GameCamera.OnCameraPosUpdate += FrameVisit;
            }
            escort = new BeastHollowGuide(guide, player, scenery, exhibits);
            secrets = new BeastHollowSecrets(player, scenery);
            Ambience = new HollowAmbience(scenery, exhibits.Spots.Count > 0 && exhibits.KnownCount == exhibits.Spots.Count);
            // 地图接不上不拦人：厅照常逛，按 M 还是基地那张。
            try { map = new BeastHollowMap(scenery, exhibits); }
            catch (Exception e) { Debug.LogWarning(BestiaryData.LogPrefix + "百兽厅地图没接上：" + e.Message); }
            for (int i = 0; i < 20; i++) yield return null;
            for (IEnumerator step = warp.Out(); step.MoveNext();) yield return step.Current;
            InputManager.ActiveInput(gameObject);
            Ready = true;
            string[] hello = ArchaeologistText.HollowArrival(been);
            for (int i = 0; i < hello.Length && !closed && guide != null; i++)
            {
                DialogueBubblesManager.Show(hello[i], guide.transform, -1f, false, false, -1f, 3.2f).Forget();
                yield return new WaitForSeconds(3.6f);
            }
        }

        private IEnumerator Depart()
        {
            InputManager.DisableInput(gameObject);
            for (IEnumerator step = warp.In(); step.MoveNext();) yield return step.Current;
            Ready = false;
            SendHome();
            for (int i = 0; i < 20; i++) yield return null;
            for (IEnumerator step = warp.Out(); step.MoveNext();) yield return step.Current;
            Close("left");
        }

        private void Update()
        {
            if (closed) return;
            if (player == null || guide == null || player != CharacterMainControl.Main) { Close("owner_lost"); return; }
            if (!moved) return;
            float now = Time.time, dt = Time.deltaTime;
            exhibits.Tick(player.transform.position, now, dt);
            life.Tick(player.transform.position, now, dt);
            if (!Ready) return;
            if (!Leaving && !BeastHollowScenery.Inside(scenery.Local(player.transform.position))) { Close("out_of_bounds"); return; }
            escort.Tick(now);
            secrets.Tick(now);
            if (Ambience.Enabled) Ambience.Tick(scenery.Local(player.transform.position), now);
        }

        private void SendHome()
        {
            GameCamera.OnCameraPosUpdate -= FrameVisit;
            if (visitCamera != null)
            {
                visitCamera.defaultFOV = homeFov;
                visitCamera.UpdateFov(0f);
                visitCamera.renderCamera.backgroundColor = homeBackground;
                visitCamera.renderCamera.clearFlags = homeClear;
                visitCamera = null;
            }
            if (!moved || !entryScene.isLoaded) return;
            moved = false;
            if (escort != null) escort.Dispose();
            if (player != null) player.SetPosition(playerHome);
            RestoreRecoveryHistory();
            if (guide != null) guide.SetPosition(guideHome);
        }

        private void IsolateRecoveryHistory()
        {
            LevelManager level = LevelManager.Instance;
            PlayerPositionBackupManager manager = level == null ? null : level.GetComponentInChildren<PlayerPositionBackupManager>();
            if (manager == null) return;

            // 百兽厅和基地共用同一官方场景。保留基地的历史，用一张独立的表让厅内也能正常脱困。
            if (RecoveryHistoryField == null) throw new MissingFieldException(nameof(PlayerPositionBackupManager), "backups");
            object history = RecoveryHistoryField.GetValue(manager);
            if (!(history is IList)) throw new InvalidOperationException("官方脱困位置记录尚未就绪");
            RecoveryHistoryField.SetValue(manager, Activator.CreateInstance(RecoveryHistoryField.FieldType));
            recoveryManager = manager;
            baseRecoveryHistory = history;
        }

        private void RestoreRecoveryHistory()
        {
            if (recoveryManager != null) RecoveryHistoryField.SetValue(recoveryManager, baseRecoveryHistory);
            recoveryManager = null;
            baseRecoveryHistory = null;
        }

        // 使用官方跟随相机。营地向头骨前看，沿颈椎离开时平滑交回玩家原有的瞄准偏移。
        private void FrameVisit(GameCamera camera, CharacterMainControl target)
        {
            if (camera != visitCamera || target != player || !moved) return;
            float weight = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(43f, 55f, -scenery.Local(player.transform.position).z));
            weight *= 1f - player.AdsValue;
            if (weight <= 0f) return;
            CameraArm arm = camera.mianCameraArm;
            arm.pitchRoot.localRotation = Quaternion.Euler(arm.pitch, arm.yaw + 14f * weight, 0f);
            float lead = 7.6f * Mathf.Min(1f, camera.renderCamera.aspect / 1.5f);
            Vector3 focus = player.transform.position + Vector3.up * 0.6f + scenery.Direction(Vector3.forward) * lead;
            camera.transform.position = Vector3.Lerp(camera.transform.position, focus, weight);
        }

        // ---------------- 收场 ----------------

        private void Subscribe()
        {
            SceneLoader.onStartedLoadingScene += OnStartedLoading;
            SceneManager.sceneUnloaded += OnSceneUnloaded;
            playerHealth.OnDeadEvent.AddListener(OnPlayerDied);
            subscribed = true;
        }

        private void OnStartedLoading(SceneLoadingContext context) { Close("scene_loading"); }
        private void OnSceneUnloaded(Scene scene) { if (scene.handle == entryScene.handle) Close("scene_unloaded"); }
        private void OnPlayerDied(DamageInfo damage) { Close("player_dead"); }
        private void OnDestroy() { Close("destroyed"); }

        internal void Close(string reason)
        {
            if (closed) return;
            closed = true;
            Ready = false;
            bool visited = scenery != null;
            StopAllCoroutines();
            if (subscribed)
            {
                subscribed = false;
                SceneLoader.onStartedLoadingScene -= OnStartedLoading;
                SceneManager.sceneUnloaded -= OnSceneUnloaded;
                if (playerHealth != null) playerHealth.OnDeadEvent.RemoveListener(OnPlayerDied);
            }
            Safe("home", SendHome);
            Safe("recovery", RestoreRecoveryHistory);
            Safe("input", delegate { InputManager.ActiveInput(gameObject); });
            Safe("guide", delegate { if (escort != null) escort.Dispose(); });
            Safe("secrets", delegate { if (secrets != null) secrets.Dispose(); });
            Safe("map", delegate { if (map != null) map.Dispose(); });
            Safe("ambience", delegate { if (Ambience != null) Ambience.Set(false); });
            Safe("exhibits", delegate { if (exhibits != null) exhibits.Dispose(); });
            Safe("scenery", delegate { if (scenery != null) scenery.Dispose(); });
            Safe("warp", delegate { if (warp != null) warp.Dispose(); });
            if (Current == this) Current = null;
            Debug.Log(BestiaryData.LogPrefix + "HOLLOW_CLOSED " + reason);
            Action<bool> callback = closing;
            closing = null;
            Safe("callback", delegate { if (callback != null) callback(visited); });
            Destroy(gameObject);
        }

        private static void Safe(string step, Action action)
        {
            try { action(); }
            catch (Exception e) { Debug.LogWarning(BestiaryData.LogPrefix + "百兽厅收场 " + step + "：" + e.Message); }
        }

        private static int FirstLayer(int mask)
        {
            for (int i = 0; i < 32; i++) if ((mask & (1 << i)) != 0) return i;
            throw new InvalidOperationException("游戏地面 / 墙体碰撞层未就绪");
        }
    }
}
