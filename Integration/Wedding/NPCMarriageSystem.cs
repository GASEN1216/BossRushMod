// ============================================================================
// NPCMarriageSystem.cs - NPC结婚系统
// ============================================================================
// 模块说明：
//   处理“钻石戒指赠送成功 => 结婚”的完整流程：
//   1) 持久化记录配偶状态
//   2) 优先播放结婚过场视频（缺失时回退大对话）
//   3) 过场结束后显示爱心+纪念日期气泡
//   4) 尝试将配偶转移到婚礼教堂刷新点（找不到教堂则从当前地图移除）
//   5) 处理离婚流程（关系解除、心碎反馈、恢复普通地图刷新）
// ============================================================================

using System;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;
using Cysharp.Threading.Tasks;
using Dialogues;
using NodeCanvas.DialogueTrees;

namespace BossRush
{
    /// <summary>
    /// NPC结婚流程管理器
    /// </summary>
    public static class NPCMarriageSystem
    {
        private const float MARRIAGE_VIDEO_TIMEOUT_SECONDS = 120f;
        // 过场进出与回放跳过提示的节奏（UD-47）
        private const float MARRIAGE_VIDEO_FADE_IN_SECONDS = 0.5f;
        private const float MARRIAGE_VIDEO_REVEAL_SECONDS = 0.4f;
        private const float MARRIAGE_VIDEO_FADE_OUT_SECONDS = 0.6f;
        private const float MARRIAGE_SKIP_HINT_DELAY_SECONDS = 1f;
        private const float MARRIAGE_SKIP_HINT_FADE_SECONDS = 0.3f;
        private const int MARRIAGE_VIDEO_CANVAS_ORDER = BossRushUILayers.WeddingCutscene;
        private const float DIVORCE_RELOCATE_DELAY_SECONDS = 2.8f;
        private static GameObject marriageVideoInputToken;
        private static bool marriageVideoInputLocked = false;
        private static bool marriageVideoPreviousCursorVisible = false;
        private static CursorLockMode marriageVideoPreviousCursorLockState = CursorLockMode.Locked;

        // 只保留单调代际，不在静态字段里持有角色。新的关系操作使旧收尾失效。
        private static long operationGeneration;

        private sealed class MarriageOperation
        {
            internal ModBehaviour Host;
            internal CharacterMainControl Player;
            internal GameObject Npc;
            internal string NpcId;
            internal int Slot, SceneHandle;
            internal long Generation;
            internal bool Married;

            internal bool IsCurrent()
            {
                try
                {
                    if (Generation != operationGeneration || Host == null || Host != ModBehaviour.Instance
                        || Player == null || Player != CharacterMainControl.Main || Player.Health == null || Player.Health.IsDead
                        || Npc == null || SceneLoader.IsSceneLoading
                        || Slot != Saves.SavesSystem.CurrentSlot
                        || SceneHandle != UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle
                        || (!BossRushCoop.IsConnected && Host.GetSpouseInstance(NpcId) != Npc)) return false;
                    string spouse = AffinityManager.GetCurrentSpouseNpcId();
                    return Married
                        ? spouse == NpcId && AffinityManager.IsMarriedToPlayer(NpcId) && !AffinityManager.IsSpouseFollowingPlayer(NpcId)
                        : string.IsNullOrEmpty(spouse) && !AffinityManager.IsMarriedToPlayer(NpcId);
                }
                catch (Exception) { return false; }
            }
        }

        private static MarriageOperation BeginOperation(string npcId, Transform target, bool married)
        {
            long generation = ++operationGeneration;
            try
            {
                ModBehaviour host = ModBehaviour.Instance;
                GameObject npc = host == null ? null : host.GetSpouseInstance(npcId);
                if (npc == null || target == null || (target != npc.transform && !target.IsChildOf(npc.transform))) return null;
                var operation = new MarriageOperation
                {
                    Host = host, Player = CharacterMainControl.Main, Npc = npc, NpcId = npcId,
                    Slot = Saves.SavesSystem.CurrentSlot,
                    SceneHandle = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle,
                    Generation = generation, Married = married
                };
                return operation.IsCurrent() ? operation : null;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[Marriage] [WARNING] 无法建立婚姻收尾上下文: " + e.Message);
                return null;
            }
        }

        /// <summary>
        /// 钻石戒指赠送成功后的入口
        /// </summary>
        public static void HandleRingGiftAccepted(string npcId, Transform npcTransform, INPCController npcController)
        {
            if (string.IsNullOrEmpty(npcId)) return;

            string marriageDateTextCN = DateTime.Now.ToString("yyyy年M月d日");
            bool changed = AffinityManager.MarkMarriedToPlayer(npcId, marriageDateTextCN);
            if (!changed)
            {
                ModBehaviour.DevLog("[Marriage] 配偶状态未变化，跳过结婚过场: " + npcId);
                return;
            }

            MarriageOperation operation = BeginOperation(npcId, npcTransform, true);
            if (operation != null) RunMarriageSequenceAsync(operation, npcTransform, npcController, marriageDateTextCN).Forget();
        }

        /// <summary>
        /// 离婚入口：解除关系 + 心碎反馈 + 恢复普通地图刷新
        /// </summary>
        public static void HandleDivorceRequested(string npcId, Transform npcTransform, INPCController npcController)
        {
            if (string.IsNullOrEmpty(npcId)) return;

            string spouseNpcId = AffinityManager.GetCurrentSpouseNpcId();
            if (string.IsNullOrEmpty(spouseNpcId) || spouseNpcId != npcId)
            {
                ModBehaviour.DevLog("[Marriage] [WARNING] 非当前配偶，拒绝离婚请求: " + npcId);
                try
                {
                    if (npcController != null)
                    {
                        npcController.EndDialogueWithStay(1f, false);
                    }
                }
                catch { }
                return;
            }

            bool divorced = AffinityManager.DivorceFromPlayer(npcId, resetAffinityToZero: true);
            if (!divorced)
            {
                ModBehaviour.DevLog("[Marriage] [WARNING] 离婚状态未变化: " + npcId);
                try
                {
                    if (npcController != null)
                    {
                        npcController.EndDialogueWithStay(1f, false);
                    }
                }
                catch { }
                return;
            }

            CoopNpcWorld.DeferLocalSpouseRelease(DIVORCE_RELOCATE_DELAY_SECONDS);
            MarriageOperation operation = BeginOperation(npcId, npcTransform, false);
            if (operation == null) return;

            try
            {
                INPCController controller = npcController;
                if (controller == null && npcTransform != null)
                {
                    controller = npcTransform.GetComponent<INPCController>();
                }

                if (controller != null)
                {
                    controller.ShowBrokenHeartBubble();
                    controller.EndDialogueWithStay(DIVORCE_RELOCATE_DELAY_SECONDS + 0.4f, false);
                }

                if (npcTransform != null)
                {
                    string text = NPCDialogueSystem.GetPersonaLineOrDefault(
                        npcId,
                        "marriage_divorce",
                        "……好，我明白了。往后各走各的。",
                        "...I understand. We go our own ways from here.");
                    NPCDialogueSystem.ShowDialogue(npcId, npcTransform, text, 4.5f);
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[Marriage] [WARNING] 离婚反馈显示失败: " + e.Message);
            }

            RunDivorceFinalizeAsync(operation).Forget();
        }

        /// <summary>
        /// 重播结婚过场（由婚礼教堂"回忆当天"交互触发）
        /// 仅播放视频或文字过场，不修改任何婚姻状态
        /// </summary>
        public static void ReplayMarriageScene(string npcId)
        {
            ReplayMarriageSceneAsync(npcId).Forget();
        }

        /// <summary>
        /// 异步重播结婚过场
        /// </summary>
        private static async UniTaskVoid ReplayMarriageSceneAsync(string npcId)
        {
            try
            {
                ModBehaviour.DevLog("[Marriage] 回忆当天：开始重播结婚过场, npcId=" + npcId);

                // 回放允许按 Esc 跳过（第一次结婚的过场仍不可跳过，见 RunMarriageSequenceAsync）
                bool playedVideo = await PlayMarriageVideoCutsceneAsync(npcId, null, true);
                if (!playedVideo)
                {
                    Transform npcTransform = null;
                    ModBehaviour mod = ModBehaviour.Instance;
                    if (mod != null)
                    {
                        npcTransform = mod.GetWeddingNpcTransform();
                    }

                    if (npcTransform != null)
                    {
                        var actor = ResolveDialogueActor(npcId, npcTransform);
                        if (actor != null)
                        {
                            string[][] cutsceneDialogues = BuildMarriageCutsceneDialogues(npcId);
                            string keyPrefix = "BossRush_MarriageReplay_" + npcId + "_" + DateTime.Now.ToString("yyyyMMddHHmmss");
                            await DialogueManager.ShowDialogueSequenceBilingual(actor, cutsceneDialogues, keyPrefix);
                        }
                        else
                        {
                            ModBehaviour.DevLog("[Marriage] 回忆当天：未找到 DialogueActor");
                        }
                    }
                    else
                    {
                        ModBehaviour.DevLog("[Marriage] 回忆当天：未找到配偶 Transform，跳过文字过场");
                    }
                }

                ModBehaviour.DevLog("[Marriage] 回忆当天：过场播放完毕");
            }
            catch (OperationCanceledException)
            {
                // 共享对话已回收本次会话，不能再强行关闭后继会话。
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[Marriage] 回忆当天异常: " + e.Message);
                DialogueManager.ForceEndDialogue();
            }
        }

        /// <summary>
        /// 执行结婚过场与后续反馈
        /// </summary>
        private static async UniTaskVoid RunMarriageSequenceAsync(
            MarriageOperation operation,
            Transform npcTransform,
            INPCController npcController,
            string marriageDateTextCN)
        {
            string npcId = operation.NpcId;
            try
            {
                if (!operation.IsCurrent()) return;
                // 进入对话态，避免过场期间NPC乱跑
                if (npcController != null)
                {
                    npcController.StartDialogue();
                }

                bool playedVideo = await PlayMarriageVideoCutsceneAsync(npcId, operation.IsCurrent);
                if (!operation.IsCurrent()) return;
                if (!playedVideo)
                {
                    var actor = ResolveDialogueActor(npcId, npcTransform);
                    if (actor != null)
                    {
                        string[][] cutsceneDialogues = BuildMarriageCutsceneDialogues(npcId);
                        string keyPrefix = "BossRush_MarriageCutscene_" + npcId + "_" + DateTime.Now.ToString("yyyyMMddHHmmss");
                        await DialogueManager.ShowDialogueSequenceBilingual(actor, cutsceneDialogues, keyPrefix,
                            operation.Npc.GetCancellationTokenOnDestroy());
                    }
                    else
                    {
                        ModBehaviour.DevLog("[Marriage] [WARNING] 未找到可用的 DialogueActor，跳过过场: " + npcId);
                    }
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[Marriage] [ERROR] 结婚过场异常: " + e.Message);
                if (operation.IsCurrent()) DialogueManager.ForceEndDialogue();
            }
            finally
            {
                if (operation.IsCurrent())
                {
                    ShowMarriageFeedback(npcId, npcTransform, npcController, marriageDateTextCN);
                    // 等待后再次复核；旧场景/旧关系的收尾不得动当前 registry。
                    await UniTask.Delay(TimeSpan.FromSeconds(DIVORCE_RELOCATE_DELAY_SECONDS));
                    RelocateOrDespawnMarriedNpc(operation);
                }
            }
        }

        /// <summary>
        /// 播放结婚过场视频（全屏播放，自然结束或超时退出）
        /// 视频文件位置：
        /// 1) Assets/cutscenes/marriage_{npcId}.mp4
        /// 2) Assets/cutscenes/marriage.mp4
        ///
        /// 2026-09-23 审美审查 UD-47（owner 拍板）：
        /// - 进场先 0.5 秒 SmoothStep 淡到黑，淡完且视频 Prepare 好了才同时开播画面与音频，画面再 0.4 秒从黑底里淡出；
        ///   旧版同一帧建好黑底，视频还在 Prepare，画面一帧切黑。
        /// - 出场 0.6 秒 SmoothStep 淡回游戏再销毁（音频跟着压下去）；旧版结束时 Destroy 一帧切回。
        /// - 第一次结婚仍不可跳过；「回忆当天」回放（skippable）1 秒后右下角淡入「按 Esc 跳过」，
        ///   按 Esc 跳过时连单独播放的音频一起淡出并停掉。
        /// 淡入淡出走 unscaled 时间，暂停菜单开着时停推进。
        /// </summary>
        /// <returns>播放过视频（含回放中途跳过）返回 true；没有视频或播放失败返回 false</returns>
        private static async UniTask<bool> PlayMarriageVideoCutsceneAsync(string npcId, Func<bool> valid = null, bool skippable = false)
        {
            if (valid != null && !valid()) return false;
            string videoPath = DiamondRingConfig.GetMarriageVideoPath(npcId);
            if (string.IsNullOrEmpty(videoPath) || !File.Exists(videoPath))
            {
                ModBehaviour.DevLog("[Marriage] 未找到结婚视频文件，回退文字过场");
                return false;
            }

            GameObject root = null;
            RenderTexture renderTexture = null;
            VideoPlayer videoPlayer = null;
            RawImage rawImage = null;
            CanvasGroup rootGroup = null;
            TMPro.TextMeshProUGUI skipHint = null;
            object audioHandle = null;

            bool finished = false;
            bool prepared = false;
            bool started = false;
            bool skipped = false;
            string errorMessage = null;
            bool inputLocked = false;

            VideoPlayer.EventHandler onPrepared = null;
            VideoPlayer.EventHandler onFinished = null;
            VideoPlayer.ErrorEventHandler onError = null;

            try
            {
                inputLocked = BeginMarriageVideoInputLock();

                root = new GameObject("BossRush_MarriageVideoCutscene");
                UnityEngine.Object.DontDestroyOnLoad(root);

                Canvas canvas = root.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = MARRIAGE_VIDEO_CANVAS_ORDER;

                CanvasScaler scaler = root.AddComponent<CanvasScaler>();
                ZombieModeUIHelper.ConfigureCanvasScaler(scaler);
                root.AddComponent<GraphicRaycaster>();
                // 整个过场一起淡入淡出：第一帧全透明，不再一帧切黑。
                rootGroup = root.AddComponent<CanvasGroup>();
                rootGroup.alpha = 0f;

                GameObject bgObj = new GameObject("Background");
                bgObj.transform.SetParent(root.transform, false);
                RectTransform bgRt = bgObj.AddComponent<RectTransform>();
                StretchToFullScreen(bgRt);
                Image bgImage = bgObj.AddComponent<Image>();
                bgImage.color = Color.black;

                GameObject videoObj = new GameObject("Video");
                videoObj.transform.SetParent(root.transform, false);
                RectTransform videoRt = videoObj.AddComponent<RectTransform>();
                StretchToFullScreen(videoRt);
                rawImage = videoObj.AddComponent<RawImage>();
                // 开播前 RenderTexture 内容未定义：画面先透明，开播后从黑底里淡出来。
                rawImage.color = new Color(1f, 1f, 1f, 0f);

                if (skippable)
                {
                    skipHint = CreateSkipHint(root.transform);
                }

                int width = Mathf.Clamp(Screen.width, 1, 1920);
                int height = Mathf.Clamp(Screen.height, 1, 1080);
                renderTexture = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32);
                renderTexture.Create();
                rawImage.texture = renderTexture;

                videoPlayer = root.AddComponent<VideoPlayer>();
                videoPlayer.playOnAwake = false;
                videoPlayer.source = VideoSource.Url;
                videoPlayer.url = videoPath;
                videoPlayer.renderMode = VideoRenderMode.RenderTexture;
                videoPlayer.targetTexture = renderTexture;
                videoPlayer.audioOutputMode = VideoAudioOutputMode.None;
                videoPlayer.isLooping = false;
                videoPlayer.skipOnDrop = true;
                videoPlayer.waitForFirstFrame = true;
                videoPlayer.aspectRatio = VideoAspectRatio.FitInside;

                string audioPath = FindMarriageAudioPath(videoPath);
                ModBehaviour.DevLog("[Marriage] 音频文件路径: " + (audioPath ?? "null"));

                // 只记下「准备好了」：真正开播放到淡到黑之后，画面与音频同一帧起。
                onPrepared = delegate(VideoPlayer vp)
                {
                    prepared = true;
                };
                onFinished = delegate(VideoPlayer vp)
                {
                    finished = true;
                };
                onError = delegate(VideoPlayer vp, string msg)
                {
                    errorMessage = msg;
                    finished = true;
                };

                videoPlayer.prepareCompleted += onPrepared;
                videoPlayer.loopPointReached += onFinished;
                videoPlayer.errorReceived += onError;
                videoPlayer.Prepare();

                ModBehaviour.DevLog("[Marriage] 开始播放结婚视频: " + videoPath);

                float elapsed = 0f;
                float fadeIn = 0f;
                float reveal = 0f;
                float hintTimer = 0f;
                while (!finished && elapsed < MARRIAGE_VIDEO_TIMEOUT_SECONDS)
                {
                    await UniTask.Yield(PlayerLoopTiming.Update);
                    if (valid != null && !valid()) return false;
                    float deltaTime = Time.unscaledDeltaTime;
                    elapsed += deltaTime;
                    if (BossRushUI.IsGamePaused())
                    {
                        continue;
                    }

                    fadeIn = Mathf.Min(1f, fadeIn + deltaTime / MARRIAGE_VIDEO_FADE_IN_SECONDS);
                    rootGroup.alpha = BossRushUI.SmoothStep(fadeIn);

                    if (!started && prepared && fadeIn >= 1f)
                    {
                        started = true;
                        if (!string.IsNullOrEmpty(audioPath))
                        {
                            audioHandle = MarriageCutsceneAudio.Play(audioPath);
                            ModBehaviour.DevLog("[Marriage] 播放过场音频: " + audioPath + (audioHandle != null ? "" : "（未取得句柄，跳过时无法停止）"));
                        }
                        try { videoPlayer.Play(); }
                        catch (Exception e) { ModBehaviour.DevLog("[Marriage] [WARNING] 开播结婚视频异常: " + e.Message); }
                    }

                    if (started && reveal < 1f)
                    {
                        reveal = Mathf.Min(1f, reveal + deltaTime / MARRIAGE_VIDEO_REVEAL_SECONDS);
                        rawImage.color = new Color(1f, 1f, 1f, BossRushUI.SmoothStep(reveal));
                    }

                    if (skipHint != null)
                    {
                        hintTimer += deltaTime;
                        skipHint.alpha = BossRushUI.SmoothStep((hintTimer - MARRIAGE_SKIP_HINT_DELAY_SECONDS) / MARRIAGE_SKIP_HINT_FADE_SECONDS);
                        if (Input.GetKeyDown(KeyCode.Escape))
                        {
                            skipped = true;
                            ModBehaviour.DevLog("[Marriage] 回忆当天：玩家按 Esc 跳过过场");
                            break;
                        }
                    }
                }

                if (elapsed >= MARRIAGE_VIDEO_TIMEOUT_SECONDS)
                {
                    ModBehaviour.DevLog("[Marriage] [WARNING] 结婚视频播放超时，强制结束");
                }

                // 出场：淡回游戏（音频跟着压下去），淡完由 finally 销毁。
                float fadeOut = 0f;
                float fromAlpha = rootGroup.alpha;
                while (fadeOut < 1f)
                {
                    await UniTask.Yield(PlayerLoopTiming.Update);
                    if (valid != null && !valid()) return false;
                    if (BossRushUI.IsGamePaused())
                    {
                        continue;
                    }
                    fadeOut = Mathf.Min(1f, fadeOut + Time.unscaledDeltaTime / MARRIAGE_VIDEO_FADE_OUT_SECONDS);
                    float remain = 1f - BossRushUI.SmoothStep(fadeOut);
                    rootGroup.alpha = fromAlpha * remain;
                    MarriageCutsceneAudio.SetVolume(audioHandle, remain);
                }

                if (!string.IsNullOrEmpty(errorMessage))
                {
                    ModBehaviour.DevLog("[Marriage] [WARNING] 结婚视频播放错误: " + errorMessage);
                    return false;
                }

                return started || skipped;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[Marriage] [WARNING] 播放结婚视频失败: " + e.Message);
                return false;
            }
            finally
            {
                // 跳过、超时、失效、异常都要把单独播放的音频停掉（自然播完时它已结束，停一次无害）。
                MarriageCutsceneAudio.Stop(audioHandle);

                if (inputLocked)
                {
                    EndMarriageVideoInputLock();
                }

                if (videoPlayer != null)
                {
                    try
                    {
                        if (onPrepared != null) videoPlayer.prepareCompleted -= onPrepared;
                        if (onFinished != null) videoPlayer.loopPointReached -= onFinished;
                        if (onError != null) videoPlayer.errorReceived -= onError;
                        videoPlayer.Stop();
                        videoPlayer.targetTexture = null;
                    }
                    catch { }
                }

                if (rawImage != null)
                {
                    try { rawImage.texture = null; } catch { }
                }

                if (renderTexture != null)
                {
                    try
                    {
                        if (renderTexture.IsCreated()) renderTexture.Release();
                        UnityEngine.Object.Destroy(renderTexture);
                    }
                    catch { }
                }

                if (root != null)
                {
                    UnityEngine.Object.Destroy(root);
                }
            }
        }

        /// <summary>回放专用的「按 Esc 跳过」：右下角 16 号次级字，带描边（压在视频画面上），初始透明、1 秒后淡入。</summary>
        private static TMPro.TextMeshProUGUI CreateSkipHint(Transform parent)
        {
            GameObject hintObj = ZombieModeUIHelper.CreateRect("SkipHint", parent,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-48f, 36f), new Vector2(420f, 28f), new Vector2(1f, 0f));
            TMPro.TextMeshProUGUI hint = ZombieModeUIHelper.CreateTMPText(hintObj,
                L10n.T("按 Esc 跳过", "Press Esc to skip"), 16f, TMPro.TextAlignmentOptions.BottomRight, BossRushHudColors.TextSecondary);
            hint.enableAutoSizing = false;
            hint.enableWordWrapping = false;
            hint.margin = Vector4.zero;
            BossRushUIKit.ApplyWorldTextOutline(hint);
            hint.alpha = 0f;
            return hint;
        }

        /// <summary>
        /// 过场音频：与 ModBehaviour.PlaySoundEffect 同一条官方路径（AudioManager.PostCustomSFX，挂在玩家身上），
        /// 但留住返回的 FMOD EventInstance，回放跳过时能压音量并停掉（STOP_MODE.ALLOWFADEOUT，按事件自带的淡出停，不硬切）。
        /// 编译清单没有 FMOD 引用，PostCustomSFX 与 EventInstance 的 setVolume / stop 都经 BossRushOfficialAudio 反射，
        /// 只在过场开始与淡出的那几帧调用。任何一步失败都静默降级（音频不是关键路径）。
        /// </summary>
        private static class MarriageCutsceneAudio
        {
            internal static object Play(string filePath)
            {
                try
                {
                    if (!BossRushOfficialAudio.HasPostCustomSfx)
                    {
                        return null;
                    }
                    GameObject target = null;
                    CharacterMainControl main = CharacterMainControl.Main;
                    if (main != null && main.gameObject.activeInHierarchy)
                    {
                        target = main.gameObject;
                    }
                    // 返回 EventInstance?：有值时装箱成 EventInstance，没有时为 null。
                    object instance;
                    Exception error;
                    if (!BossRushOfficialAudio.TryPostCustomSfx(filePath, target, false, out instance, out error)) throw error;
                    return instance;
                }
                catch (Exception e)
                {
                    ModBehaviour.DevLog("[Marriage] [WARNING] 播放过场音频失败: " + e.Message);
                    return null;
                }
            }

            internal static void SetVolume(object handle, float volume)
            {
                // FMOD 句柄已失效（事件已自然结束并回收）时静默跳过
                Exception error;
                BossRushOfficialAudio.TrySetEventVolume(handle, Mathf.Clamp01(volume), out error);
            }

            internal static void Stop(object handle)
            {
                // 句柄失效或 FMOD 未就绪时静默跳过，过场收尾不能因为停音频抛异常
                Exception error;
                BossRushOfficialAudio.TryStopEvent(handle, out error);
            }
        }

        private static bool BeginMarriageVideoInputLock()
        {
            if (marriageVideoInputLocked)
            {
                return true;
            }

            bool previousCursorVisible = Cursor.visible;
            CursorLockMode previousCursorLockState = Cursor.lockState;

            try
            {
                if (marriageVideoInputToken == null)
                {
                    marriageVideoInputToken = new GameObject("BossRush_MarriageVideoInputToken");
                    UnityEngine.Object.DontDestroyOnLoad(marriageVideoInputToken);
                }

                InputManager.DisableInput(marriageVideoInputToken);
                marriageVideoPreviousCursorVisible = previousCursorVisible;
                marriageVideoPreviousCursorLockState = previousCursorLockState;
                Cursor.visible = false;
                Cursor.lockState = CursorLockMode.Locked;
                marriageVideoInputLocked = true;
                return true;
            }
            catch (Exception e)
            {
                try
                {
                    Cursor.visible = previousCursorVisible;
                    Cursor.lockState = previousCursorLockState;
                }
                catch { }

                ModBehaviour.DevLog("[Marriage] [WARNING] 锁定结婚过场输入失败: " + e.Message);
                return false;
            }
        }

        private static void EndMarriageVideoInputLock()
        {
            if (!marriageVideoInputLocked)
            {
                return;
            }

            try
            {
                if (marriageVideoInputToken != null)
                {
                    InputManager.ActiveInput(marriageVideoInputToken);
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[Marriage] [WARNING] 恢复结婚过场输入失败: " + e.Message);
            }
            finally
            {
                marriageVideoInputLocked = false;

                try
                {
                    Cursor.visible = marriageVideoPreviousCursorVisible;
                    Cursor.lockState = marriageVideoPreviousCursorLockState;
                }
                catch { }
            }
        }

        private static void StretchToFullScreen(RectTransform rectTransform)
        {
            if (rectTransform == null) return;
            rectTransform.anchorMin = Vector2.zero;
            rectTransform.anchorMax = Vector2.one;
            rectTransform.offsetMin = Vector2.zero;
            rectTransform.offsetMax = Vector2.zero;
            rectTransform.pivot = new Vector2(0.5f, 0.5f);
        }

        /// <summary>
        /// 查找与视频同名的音频文件（优先 .mp3/.ogg/.wav，找不到则回退 .mp4 让 FMOD 尝试解码）
        /// </summary>
        private static string FindMarriageAudioPath(string videoPath)
        {
            if (string.IsNullOrEmpty(videoPath)) return null;

            try
            {
                string dir = Path.GetDirectoryName(videoPath);
                string baseName = Path.GetFileNameWithoutExtension(videoPath);
                if (string.IsNullOrEmpty(dir) || string.IsNullOrEmpty(baseName)) return videoPath;

                string[] audioExts = { ".mp3", ".ogg", ".wav", ".flac" };
                foreach (string ext in audioExts)
                {
                    string candidate = Path.Combine(dir, baseName + ext);
                    if (File.Exists(candidate))
                    {
                        ModBehaviour.DevLog("[Marriage] 找到独立音频文件: " + candidate);
                        return candidate;
                    }
                }
            }
            catch { }

            return videoPath;
        }

        /// <summary>
        /// 获取/创建结婚过场需要的对话Actor
        /// </summary>
        private static IDialogueActor ResolveDialogueActor(string npcId, Transform npcTransform)
        {
            if (npcTransform == null) return null;

            string npcName = AffinityManager.GetNPCConfig(npcId)?.DisplayName ?? npcId;
            var existing = npcTransform.GetComponent<DuckovDialogueActor>();
            if (existing != null)
            {
                DialogueActorFactory.RefreshPresentation(existing, npcName, npcName);
                return existing;
            }

            return DialogueActorFactory.CreateBilingual(
                npcTransform.gameObject,
                "marriage_" + npcId,
                npcName,
                npcName,
                new Vector3(0f, 2f, 0f));
        }

        /// <summary>
        /// 结婚过场文案（双语）
        /// </summary>
        private static string[][] BuildMarriageCutsceneDialogues(string npcId)
        {
            PermanentDuckNpcAffinityConfig permanentConfig = AffinityManager.GetNPCConfig(npcId) as PermanentDuckNpcAffinityConfig;
            if (permanentConfig != null)
            {
                string[][] dataLines = permanentConfig.GetWeddingCutsceneDialogues();
                if (dataLines != null && dataLines.Length > 0)
                {
                    return dataLines;
                }
            }

            switch (npcId)
            {
                case NurseAffinityConfig.NPC_ID:
                    return new string[][]
                    {
                        new string[] { "（羽织停下手里的纱布，盯着戒盒看了半晌。）这是拿给我的？", "(Yu Zhi sets down her gauze and stares at the ring box for a long moment.) Is this really for me?" },
                        new string[] { "我平时嘴上不饶人，药房又冷，你确定要跟我凑一块儿？", "I snap at people, and the dispensary's always freezing. You're sure about this?" },
                        new string[] { "行了……别笑。既然你自己选的，往后受伤不许瞒我。", "Alright... quit grinning. You chose this, so no hiding wounds from me from now on." },
                        new string[] { "这枚我收着。今晚那盏灯，我给你留久一点。", "I'll keep it. I'll leave that lamp lit a little longer for you tonight." }
                    };
                case "sky_qinghe":
                    return new string[][]
                    {
                        new string[] { "等一下——我先把草帽摘了，手上的泥也还没洗干净呢。", "Wait—let me take off my straw hat first. My hands still have soil on them." },
                        new string[] { "（她擦干净手指接过戒指，指尖轻轻一颤。）真给我戴上呀？", "(She wipes her fingers clean and takes the ring, hands trembling slightly.) Really putting this on me?" },
                        new string[] { "田头空着的那一垄，往后就不只种青穗和蔬菜了。", "That empty row at the edge of the field won't just hold greens anymore." },
                        new string[] { "风再大我也赶不跑的。走，咱回家烧饭去。", "Not even the worst wind could blow me away now. Come on, let's go cook dinner." }
                    };
                case "sky_weibai":
                    return new string[][]
                    {
                        new string[] { "（苇白赶紧放下锉刀，拿袖口揩了揩指尖的铜粉。）等、等等，我手脏着呢。", "(Weibai drops her file and wipes brass dust off her fingers on her sleeve.) W-wait, my hands are filthy." },
                        new string[] { "这串戒圈比我磨过的所有风铃都要亮……也沉多了。", "This band gleams brighter than any chime I've ever filed... and feels heavier too." },
                        new string[] { "我把咱俩的名字早刻在铜片上了，现在可算名正言顺了。", "I carved both our names on that brass sheet ages ago. Guess it's official now." },
                        new string[] { "以后东边的铃不用等了，门边那盏灯我一直给你点着。", "No need to wait for the east chimes anymore. The lamp by the door stays lit for you." }
                    };
                case "sky_fuzhou":
                    return new string[][]
                    {
                        new string[] { "（浮舟低头看着戒指，顺手把缆绳在桩上又绕紧了半圈。）", "(Fuzhou looks down at the ring, quietly taking another half-turn with the mooring rope around the post.)" },
                        new string[] { "名册最后一栏写着你的名字，以后也不用只站在码头边等了。", "Your name is in that last column of the ledger. Now I won't just be waiting from the pier." },
                        new string[] { "海上的风浪大，可家里这根绳既然拴住了，我就不松手。", "Seas run rough out here, but now that this line is tied, I'm not letting go." },
                        new string[] { "走多远都没关系，你那一格的勾，我亲手打一辈子。", "Sail as far as you like. I'll tick that box beside your name for life." }
                    };
                case "sky_miantai":
                    return new string[][]
                    {
                        new string[] { "手伸出来……这次不是包扎，是换我给你戴上吗？", "Hold out your hand... Not a bandage this time—you want me to wear this?" },
                        new string[] { "（眠苔把药臼挪到一边，指腹轻轻摩挲着戒环。）倒比我想得还要合手。", "(Miantai pushes the mortar aside and traces the band gently.) Fits better than I thought." },
                        new string[] { "师父说过，等我连人带伤一起惦记，才算出师。", "My teacher said I'd only finish training when I cared about a person, not just their wounds." },
                        new string[] { "往后药我照分，饭你也得照吃。就这么说定了。", "I'll keep sorting the remedies, and you'd better keep eating properly. Deal." }
                    };
                case "sky_zheling":
                    return new string[][]
                    {
                        new string[] { "（折翎凝视着指环沉默了片刻，将配刀慢慢靠在了墙角。）", "(Zheling gazes at the ring in silence for a moment, then leans his blade carefully against the wall.)" },
                        new string[] { "我原以为这把刀这辈子只配拿来挡路，没想到还有人肯接住我。", "I thought this blade was only meant to bar the road. Never figured anyone would stand beside me." },
                        new string[] { "灯有人守，路也有人走……往后，我只守你一个。", "The lamps are tended, the lanes are walked... from now on, you're the only one I guard." },
                        new string[] { "有你在的地方，就是我能回的家。", "Wherever you are, that's home enough for me." }
                    };
                case "sky_bellkeeper":
                    return new string[][]
                    {
                        new string[] { "（他看着戒指，指尖轻轻停在盒沿上。）", "(He looks at the ring, fingertips resting lightly on the rim of the box.)" },
                        new string[] { "（他把铜牌翻到背面，认真写了很久。）", "(He turns the brass plate over and writes for a long while.)" },
                        new string[] { "（铜牌上只有一行字：你的名字，我刻在自己旁边了。）", "(The plate reads one line: Your name is carved beside mine.)" },
                        new string[] { "（他轻轻握住你的手，敲响了身旁的小钟。）", "(He takes your hand and strikes the bell beside him once, softly.)" }
                    };
                case GoblinAffinityConfig.NPC_ID:
                    return new string[][]
                    {
                        new string[] { "这……这颗比叮当砧子上最亮的矿石还亮。真是给叮当的？", "Th-this shines brighter than any ore on Dingdang's anvil. Really for Dingdang?" },
                        new string[] { "（叮当把锤子搁在脚边，小心翼翼攥住你的袖口。）", "(Dingdang sets the hammer down and carefully catches your sleeve.)" },
                        new string[] { "往后这间屋子……叮当给你留最好那块垫脚板。", "From now on, this place... Dingdang's saving you the best spot by the forge." },
                        new string[] { "叮当愿意！这次不用刻，叮当是自己想笑。", "Dingdang says yes! Not carved this time—Dingdang really wants to smile." }
                    };
                case "tidegate_zhabo":
                    return new string[][]
                    {
                        new string[] { "这么大岁数了，还接这玩意儿？", "Handing me one of these at my age?" },
                        new string[] { "（闸伯在裤腿上蹭了蹭手心的水渍，接过戒指。）", "(Old Zha wipes his damp palms on his trousers and takes the ring.)" },
                        new string[] { "往后潮大潮小，闸房里多双筷子就是了。", "High tide or low, there's a second pair of chopsticks in the sluice house now." },
                        new string[] { "行，这趟船我跟你搭了。", "Alright. I'm riding this boat with you." }
                    };
                default:
                    return new string[][]
                    {
                        new string[] { "这枚戒指……真是送给我的？", "This ring... really for me?" },
                        new string[] { "你这么认真，我都不知道手往哪儿放了。", "You're so serious I don't even know what to do with my hands." },
                        new string[] { "从今天起，风里雨里，算咱们一块儿走。", "From today on, rain or shine, we walk it together." },
                        new string[] { "行，我愿意。", "Alright. I do." }
                    };
            }
        }

        /// <summary>
        /// 过场结束后的爱心与纪念气泡
        /// </summary>
        private static void ShowMarriageFeedback(string npcId, Transform npcTransform, INPCController npcController, string marriageDateTextCN)
        {
            try
            {
                INPCController controller = npcController;
                if (controller == null && npcTransform != null)
                {
                    controller = npcTransform.GetComponent<INPCController>();
                }

                if (controller != null)
                {
                    controller.ShowLoveHeartBubble();
                    controller.EndDialogueWithStay(3f, false);
                }

                if (npcTransform != null)
                {
                    string dateCn = string.IsNullOrEmpty(marriageDateTextCN)
                        ? DateTime.Now.ToString("yyyy年M月d日")
                        : marriageDateTextCN;
                    string dateEn = DateTime.Now.ToString("MMMM d, yyyy");
                    string personaBubble = NPCDialogueSystem.GetPersonaLine(npcId, "marriage_bubble_date");
                    string bubbleText = !string.IsNullOrEmpty(personaBubble)
                        ? personaBubble.Replace("{date}", L10n.T(dateCn, dateEn))
                        : L10n.T(
                            dateCn + "，这个日子我会记着。",
                            dateEn + ", I'll remember this day.");
                    NPCDialogueSystem.ShowDialogue(npcId, npcTransform, bubbleText, 4f);
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[Marriage] [WARNING] 显示结婚反馈失败: " + e.Message);
            }
        }

        /// <summary>
        /// 将已婚NPC转移到婚礼教堂；若当前场景无教堂则先移除该NPC
        /// </summary>
        private static void RelocateOrDespawnMarriedNpc(MarriageOperation operation)
        {
            try
            {
                if (!operation.IsCurrent()) return;
                string npcId = operation.NpcId;
                ModBehaviour mod = operation.Host;

                Transform weddingNpc = mod.TrySpawnMarriedNpcAtWeddingPoint();
                // 公共居民仍供其他人的个人剧情使用；本人婚后实体由独立 owner factory 迁居。
                if (BossRushCoop.IsConnected) return;
                if (weddingNpc != null)
                {
                    ModBehaviour.DevLog("[Marriage] 已将配偶转移到婚礼教堂: " + npcId);
                    return;
                }

                // 当前场景无婚礼教堂时，移除配偶；后续仅在教堂刷新
                if (npcId == GoblinAffinityConfig.NPC_ID)
                {
                    mod.DestroyGoblinNPC();
                }
                else if (npcId == NurseAffinityConfig.NPC_ID)
                {
                    mod.DestroyNurseNPC();
                }
                else if (PermanentDuckNpcRegistry.IsPermanentDuckNpc(npcId))
                {
                    CharacterMainControl duckNpc = PermanentDuckNpcRegistry.GetInstance(npcId);
                    if (duckNpc != null)
                    {
                        DuckNpcSpawner.Despawn(duckNpc);
                    }
                    PermanentDuckNpcRegistry.UnregisterInstance(npcId);
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[Marriage] [WARNING] 配偶转移失败: " + e.Message);
            }
        }

        /// <summary>
        /// 离婚后延迟执行NPC回收/重刷，给心碎反馈留展示时间
        /// </summary>
        private static async UniTaskVoid RunDivorceFinalizeAsync(MarriageOperation operation)
        {
            try
            {
                await UniTask.Delay(TimeSpan.FromSeconds(DIVORCE_RELOCATE_DELAY_SECONDS));
                if (!operation.IsCurrent()) return;
                operation.Host.HandleDivorceNpcRelocation(operation.NpcId);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[Marriage] [WARNING] 离婚后NPC重定位失败: " + e.Message);
            }
        }
    }
    // 建造资格每次由当前槽决定；资源注册仍保留，以恢复旧档中已经放置的教堂。
    [HarmonyLib.HarmonyPatch(typeof(Duckov.Buildings.BuildingInfo), "RequirementsSatisfied")]
    [BossRushAlwaysOn("天空岛等包的居民也能结婚，婚礼系统共用")]
    internal static class WeddingBuildingRequirementsPatch
    {
        [HarmonyLib.HarmonyPostfix]
        private static void Postfix(Duckov.Buildings.BuildingInfo __instance, ref bool __result)
        {
            if (__instance.id == "wedding_chapel" && __instance.prefabName == "WeddingChapel")
                __result = __result && AffinityManager.CanWrite && AffinityManager.HasAnyNPCEverReachedMaxLevel();
        }
    }

    internal static class WeddingBuildingRuntimePolicy
    {
        internal static bool IsPlacedSceneObject(GameObject candidate, GameObject template)
        {
            if (candidate == null || ReferenceEquals(candidate, template)) return false;
            var scene = candidate.scene;
            if (!scene.IsValid() || !scene.isLoaded) return false;
            var mainScene = Duckov.Scenes.MultiSceneCore.MainScene;
            return scene == UnityEngine.SceneManagement.SceneManager.GetActiveScene()
                || (mainScene.HasValue && scene == mainScene.Value);
        }
    }

}
