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
        private BeastHollowStorm storm;
        private HollowDragon dragon;
        private BeastHollowFx fx;
        private BeastHollowGuide escort;
        private BeastHollowSecrets secrets;
        private BeastHollowMap map;
        internal HollowAmbience Ambience { get; private set; }
        private GameCamera visitCamera;
        private Camera visitLens;
        private Transform visitPitchRoot;
        private Vector3 homeFocusOffset, homeLensOffset;
        private Quaternion homePitchRotation, homeLensRotation;
        private Color homeBackground;
        private CameraClearFlags homeClear;
        private HollowVisit visit;
        private readonly HollowVoice voice = new HollowVoice();
        // 每帧挨着跑的几段，次序同 Prepare 里的表。
        private const int SceneSteps = 4, Escort = 4, Oddities = 5, Names = 6, Sound = 7;
        private HollowSteps steps;
        private Vector3 tickAt;
        private float tickNow, tickDt;
        private bool moved, closed, subscribed, been;

        /// <summary>人已经站在厅里，可以走动、可以和考古学家说回去。</summary>
        internal bool Ready { get; private set; }
        internal bool Leaving { get; private set; }
        internal BeastHollowExhibits Exhibits { get { return exhibits; } }
        internal BeastHollowScenery Scenery { get { return scenery; } }
        internal BeastHollowStorm Storm { get { return storm; } }

        /// <summary>带着考古学家进厅。visit 说站进厅里、回来、没去成时各做什么。</summary>
        internal static BeastHollowSession Enter(CharacterMainControl guide, bool been, HollowVisit visit)
        {
            CharacterMainControl main = CharacterMainControl.Main;
            if (Current != null || guide == null || main == null || main.Health == null || main.Health.IsDead || SceneLoader.IsSceneLoading) return null;
            BeastHollowSession session = new GameObject("BossRush_BeastHollowSession").AddComponent<BeastHollowSession>();
            Current = session;
            session.player = main;
            session.playerHealth = main.Health;
            session.guide = guide;
            session.entryScene = main.gameObject.scene;
            session.visit = visit;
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
            exhibits.StopBuilding();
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
                    Close(HollowVisit.BuildFailed);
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
            dragon = new HollowDragon(scenery);
            dragon.LoadAsync().Forget();
            for (IEnumerator step = scenery.Build(); step.MoveNext();) yield return step.Current;
            exhibits = new BeastHollowExhibits(scenery, entryScene.buildIndex);
            life = new BeastHollowLife(scenery, exhibits.KnownCount, exhibits.Spots.Count);
            fx = new BeastHollowFx(scenery, exhibits, player, guide);
            yield return null;
            storm = new BeastHollowStorm(scenery, exhibits.Shadow, dragon);
            for (IEnumerator step = storm.Build(); step.MoveNext();) yield return step.Current;
            yield return null;
            Prepare();
            IsolateRecoveryHistory();
            moved = true;
            BeginCameraVisit();
            player.SetPosition(scenery.World(scenery.PlayerSpawn) + Vector3.up * 0.1f);
            if (recoveryManager != null) recoveryManager.BackupCurrentPos();
            guide.SetPosition(scenery.World(scenery.GuideSpawn) + Vector3.up * 0.1f);
            escort = new BeastHollowGuide(guide, player, scenery, exhibits, storm, voice,
                at => !steps.Halted(Names) && fx.Naming(at));
            secrets = new BeastHollowSecrets(player, scenery);
            Ambience = new HollowAmbience(scenery, exhibits.Spots.Count > 0 && exhibits.KnownCount == exhibits.Spots.Count);
            // 地图接不上不拦人：厅照常逛，按 M 还是基地那张。
            try { map = new BeastHollowMap(scenery, exhibits, storm); }
            catch (Exception e) { Debug.LogWarning(BestiaryData.LogPrefix + "百兽厅地图没接上：" + e.Message); }
            // 人已经站在厅里。记到访要当场写盘，趁画面还黑着写。
            Safe("visit", delegate { if (visit != null) visit.Arrive(); });
            for (int i = 0; i < 20; i++) yield return null;
            for (IEnumerator step = warp.Out(); step.MoveNext();) yield return step.Current;
            InputManager.ActiveInput(gameObject);
            Ready = true;
            // 长句蹦得快些，一句连停带淡 6 秒里说完；机器慢会拖长，下一句和地名横幅都等它真的收掉。
            const float each = 6f;
            string[] hello = ArchaeologistText.HollowArrival(been);
            for (int i = 0; i < hello.Length && !closed && guide != null; i++)
            {
                // 正和他聊着就等聊完再说，横幅和点评也跟着等；聊完是要回去的，就不说了。
                // 选了「回去」，对话框关掉后隔三帧才动身，所以要连着四帧没有对话才往下走；聊过的再多停半秒。
                bool talked = false;
                int calm = 0;
                for (float still = 0f; calm < 4 || talked && still < 0.5f; still += Time.deltaTime)
                {
                    bool busy = DialogueManager.IsDialogueActive;
                    if (busy)
                    {
                        voice.Speak(Time.time, 1f);
                        talked = true;
                        still = 0f;
                    }
                    calm = busy ? 0 : calm + 1;
                    yield return null;
                }
                if (closed || Leaving || guide == null) yield break;
                voice.Speak(Time.time, (hello.Length - i) * each);
                BeastHollowGuide.Say(voice, hello[i], guide.transform, Mathf.Max(10f, hello[i].Length / 1.7f), 3.2f).Forget();
                yield return new WaitForSeconds(each);
                while (voice.Talking) yield return null;
            }
        }

        private IEnumerator Depart()
        {
            InputManager.DisableInput(gameObject);
            for (IEnumerator step = warp.In(); step.MoveNext();) yield return step.Current;
            Ready = false;
            SendHome();
            // 趁画面黑着收厅：拧开时基地就是平常的光，一万多个挡墙盒子也不会拖到人能动的那一帧才拆。
            TearDown();
            for (int i = 0; i < 20; i++) yield return null;
            for (IEnumerator step = warp.Out(); step.MoveNext();) yield return step.Current;
            Close("left");
        }

        private void Prepare()
        {
            steps = new HollowSteps(
                new[] { "展品", "布景", "岚使", "特效", "同行", "怪事", "地名", "环境声" },
                new Action[]
                {
                    () => exhibits.Tick(tickAt, tickNow, tickDt),
                    () => life.Tick(tickAt, tickNow, tickDt),
                    () => storm.Tick(tickAt, tickNow, tickDt),
                    () => fx.Tick(tickAt, tickNow, tickDt),
                    () => escort.Tick(tickNow),
                    () => secrets.Tick(tickNow),
                    () => fx.Announce(tickAt, tickNow, voice),
                    () => Ambience.Tick(scenery.Local(tickAt), tickNow)
                },
                (name, e) => Debug.LogWarning(BestiaryData.LogPrefix + "百兽厅的「" + name + "」停了：" + e));
        }

        private void Update()
        {
            if (closed) return;
            if (player == null || guide == null || player != CharacterMainControl.Main) { Close("owner_lost"); return; }
            if (!moved) return;
            tickAt = player.transform.position;
            tickNow = Time.time;
            tickDt = Time.deltaTime;
            for (int i = 0; i < SceneSteps; i++) steps.Run(i);
            if (!Ready) return;
            if (!Leaving && !BeastHollowScenery.Inside(scenery.Local(tickAt))) { Close("out_of_bounds"); return; }
            // 出厅要靠跟他说话：他走不动了就直接送人回去。
            if (!steps.Run(Escort)) { Close("guide_failed"); return; }
            steps.Run(Oddities);
            if (!Leaving) steps.Run(Names);
            if (Ambience.Enabled) steps.Run(Sound);
        }

        private void SendHome()
        {
            if (!moved) return;
            moved = false;
            GameCamera.OnCameraPosUpdate -= FrameVisit;
            Safe("guide", delegate { if (escort != null) escort.Dispose(); });
            if (entryScene.isLoaded && player != null) Safe("player", () => player.SetPosition(playerHome));
            // 先把人放回基地再同步跟随镜头。强制退出可能没有下一帧，也不经过黑屏等待。
            Safe("camera", EndCameraVisit);
            Safe("recovery", RestoreRecoveryHistory);
            if (entryScene.isLoaded && guide != null) guide.SetPosition(guideHome);
        }

        private void BeginCameraVisit()
        {
            GameCamera camera = GameCamera.Instance;
            if (camera == null || camera.renderCamera == null) return;
            visitCamera = camera;
            visitLens = camera.renderCamera;
            homeBackground = visitLens.backgroundColor;
            homeClear = visitLens.clearFlags;
            visitLens.clearFlags = CameraClearFlags.SolidColor;
            visitLens.backgroundColor = new Color32(16, 16, 20, 255);

            // 保留当前镜头控制器的视场角。场景中的实际值可能与 GameCamera 字段初值不同。
            if (!UsesNativeFollow(camera)) return;
            visitPitchRoot = camera.mianCameraArm.pitchRoot;
            if (visitPitchRoot == null) return;
            homePitchRotation = visitPitchRoot.localRotation;
            homeFocusOffset = camera.transform.position - player.transform.position;
            homeLensOffset = visitLens.transform.position - camera.transform.position;
            homeLensRotation = visitLens.transform.rotation;
            GameCamera.OnCameraPosUpdate += FrameVisit;
        }

        private void EndCameraVisit()
        {
            if (visitLens != null)
            {
                visitLens.backgroundColor = homeBackground;
                visitLens.clearFlags = homeClear;
            }
            GameCamera camera = visitCamera;
            visitCamera = null;
            if (visitPitchRoot == null || visitLens == null || !UsesNativeFollow(camera) ||
                camera.mianCameraArm.pitchRoot != visitPitchRoot || camera.renderCamera != visitLens) return;
            visitPitchRoot.localRotation = homePitchRotation;
            if (!entryScene.isLoaded || player == null || camera != GameCamera.Instance || camera.target != player) return;

            // ForceSyncPos 会在相机冻结期间沿用原位置，先还原基地的跟随点和实际渲染镜头。
            Vector3 focus = player.transform.position + homeFocusOffset;
            camera.transform.position = focus;
            visitLens.transform.SetPositionAndRotation(focus + homeLensOffset, homeLensRotation);
            camera.ForceSyncPos();
        }

        private static bool UsesNativeFollow(GameCamera camera)
        {
            // 越肩模组关闭原版镜头组件后，仍可能触发 OnCameraPosUpdate。
            return camera != null && camera.isActiveAndEnabled &&
                camera.mianCameraArm != null && camera.mianCameraArm.isActiveAndEnabled &&
                camera.brain != null && camera.brain.isActiveAndEnabled &&
                camera.mainVCam != null && camera.mainVCam.isActiveAndEnabled;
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
            if (!moved || camera != visitCamera || target != player || player == null || visitPitchRoot == null ||
                visitLens == null || !UsesNativeFollow(camera) || camera.renderCamera != visitLens) return;
            CameraArm arm = camera.mianCameraArm;
            if (arm.pitchRoot != visitPitchRoot) return;
            float weight = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(43f, 55f, -scenery.Local(player.transform.position).z));
            weight *= 1f - player.AdsValue;
            if (weight <= 0f) return;
            visitPitchRoot.localRotation = Quaternion.Euler(arm.pitch, arm.yaw + 14f * weight, 0f);
            float lead = 7.6f * Mathf.Min(1f, visitLens.aspect / 1.5f);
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
            TearDown();
            Safe("warp", delegate { if (warp != null) warp.Dispose(); });
            if (Current == this) Current = null;
            Debug.Log(BestiaryData.LogPrefix + "HOLLOW_CLOSED " + reason);
            Safe("callback", delegate { if (visit != null) visit.End(reason); });
            Destroy(gameObject);
        }

        /// <summary>厅里的东西全部收掉。每样都能收两回：正常回程先在黑幕里收，收场时再过一遍。</summary>
        private void TearDown()
        {
            Safe("guide", delegate { if (escort != null) escort.Dispose(); });
            Safe("secrets", delegate { if (secrets != null) secrets.Dispose(); });
            Safe("map", delegate { if (map != null) map.Dispose(); });
            Safe("ambience", delegate { if (Ambience != null) Ambience.Set(false); });
            Safe("fx", delegate { if (fx != null) fx.Dispose(); });
            Safe("storm", delegate { if (storm != null) storm.Dispose(); });
            Safe("dragon", delegate { if (dragon != null) dragon.Dispose(); });
            Safe("exhibits", delegate { if (exhibits != null) exhibits.Dispose(); });
            Safe("scenery", delegate { if (scenery != null) scenery.Dispose(); });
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
