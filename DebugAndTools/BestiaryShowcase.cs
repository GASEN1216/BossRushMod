#if BOSSRUSH_DEV
// ============================================================================
// BestiaryShowcase.cs - 百兽志外观陈列：把百兽志的敌人按可走空地排成方阵，只看样子（只在 Dev 构建里存在）
// ============================================================================
// owner 2026-12-02：「加上把所有百兽志的敌人刷出的按钮，根据可达空间自动排列展示预设，这样我方便看样子」。
// - 陈列的是假人，不是这一趟的百兽志怪：按家族克隆官方底模，走和正式刷怪同一套调参与外观（BestiaryActors.Tune / Adopt，
//   换装、羽色、毛色、机身色、体型），带身体的家族（巢穴主、事件）装同一个 BestiaryBody。造好后停官方 AI
//   （EclipseBloomBoss.StopVanillaAI）、无敌、不掉箱、解除距离休眠；不经 BestiaryRaid，不占这一趟的名额、掉落预算与图鉴计数，
//   所以能跨群系把九张图和全图共用的家族一次摆齐，也不要求百兽志这一趟开着：基地里也能摆（owner 2026-12-02「改，基地也能用」）。
//   测试台别的项照旧只走 DevSpawnFamily。
// - 排法：主角为原点、镜头朝向为前，一排排往前铺格子（每排 Columns 个，格距 Spacing），每格经
//   SpawnPositionHelper.TryResolveReachableFrom 吸到与主角 A* 连通的可走面；高差超过 MaxRise、离墙不到 WallClearance、
//   和已占的格子挤在一起的跳过顺延；往前 ForwardRows 排铺不满再翻到身后。每个群系另起一排，同群系的家族从左往右排。
// - 生命周期：持有物挂在当前场景里，换图随场景销毁；OnDestroy 撤身体、销毁角色（克隆随身份标记销毁）。再按一次先收起旧的。
//   测试台关面板时经 AddRestore 收起。
// - 原地动态：带自制身体的（巢穴主、赤月浆团、无人机、风痕、群飞）每帧按「原地待着」驱动 BestiaryBody.Frame，同正式那套动法。
// - 逐个拍照（owner 2026-12-02「所有百兽在玩家面前逐个刷出并截图……你可以方便得到每个预设真实的样子」）：Parade 一次只摆一只，
//   摆在当前镜头正前方（镜头中心射线打到的地面；打不到就镜头水平前方 ParadeDefault 米处往下找地），面朝镜头；
//   等 ParadeSettle 秒（外观、原地动态、血条就位），藏起测试台，帧末 ScreenCapture 存 JPG，收走这一只再摆下一只。
//   用的是玩家此刻的镜头（默认俯视、官方自由镜头或第一人称都行），截的就是屏幕上看到的。
//   图存 persistentDataPath/BossRushTestReports/bestiary-photos-<时间>/<序号>_<id>.jpg，另写 index.tsv（序号、id、名字、群系、文件、结果）。
// - 陈列出招（owner 2026-12-02「查看预设的时候让它们出招看看力量感？可以全部一起同时出招 / 逐个排队出招」）：
//   Perform(queue) 让陈列里每个有招式的假人放一次自己的招：预警圈、抛物飞行、区域淡出走正式同一套特效，
//   带自制身体的照正式那样喂蓄力进度、到点出手、落点补落地冲击（BestiaryHitFeel.PlayLanding，巢穴主重档）。
//   只演不打：不经习性层、不调 HitArea、不建伤害区域；一起出招时全部同时起手，排队时一只演完隔 PerformGap 秒再下一只。
// - 每只的位置、家族与没摆出来的原因写 Player.log（[Bestiary] SHOWCASE ...），测试台另记一行汇总；AI 只读文字。
// ============================================================================

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Duckov.Utilities;
using UnityEngine;

namespace BossRush
{
    internal sealed class BestiaryShowcase : MonoBehaviour
    {
        private const int Columns = 10, ForwardRows = 24, BackwardRows = 12;
        private const float Spacing = 3.5f, FirstRow = 6f, Snap = 1.2f, MaxRise = 4f, WallClearance = 0.5f;
        private const float ParadeSettle = 0.9f, ParadeDefault = 3.2f, ParadeRayMax = 60f, ParadeKeepOff = 1.5f;
        private const int PhotoQuality = 90;

        private struct Slot
        {
            internal BestiaryFamily Family;
            internal Vector3 Position;
            internal Vector3 Facing;
        }

        private sealed class Shown
        {
            internal string FamilyId;
            internal BestiaryFamily Family;
            internal CharacterMainControl Character;
            internal BestiaryBody Body;
            /// <summary>原地动态出过错就停在当前姿势（身体留着，收起时照常撤）。</summary>
            internal bool Still;
        }

        private static BestiaryShowcase current;

        private readonly List<Slot> slots = new List<Slot>();
        private readonly List<Shown> shown = new List<Shown>();
        private readonly List<string> failures = new List<string>();
        private int scene, next;
        private bool closed, parade;
        private string photoDir;
        private Action<bool> hideForShot;

        internal static BestiaryShowcase Current { get { return current; } }
        internal int Requested { get { return slots.Count; } }
        internal int Placed { get { return shown.Count; } }
        internal int Attempted { get { return next; } }
        internal bool Done { get { return next >= slots.Count; } }
        internal IList<string> Failures { get { return failures; } }
        internal bool IsParade { get { return parade; } }
        internal int Photos { get; private set; }
        internal string PhotoDir { get { return photoDir; } }

        /// <summary>
        /// 摆一批：先收起旧的，按可走空地排好格子，再逐只造。发起了返回 null，没发起返回原因。
        /// 排不下的家族记进 Failures（no_room），其余逐只造，Done 为真后读 Placed / Failures。
        /// </summary>
        internal static string Show(IList<BestiaryFamily> families)
        {
            Clear();
            int sceneIndex;
            string why = Prepare(out sceneIndex);
            if (why != null) return why;
            CharacterMainControl player = CharacterMainControl.Main;
            Vector3 anchor = player.transform.position;
            if (!SpawnPositionHelper.IsReachableAnchor(anchor)) return "主角不在可走面上（站到地上再按）";
            Vector3 forward = player.transform.forward;
            Camera camera = GameCamera.Instance != null ? GameCamera.Instance.renderCamera : Camera.main;
            if (camera != null) forward = camera.transform.forward;
            forward = Vector3.ProjectOnPlane(forward, Vector3.up);
            forward = forward.sqrMagnitude > 0.01f ? forward.normalized : Vector3.forward;

            var go = new GameObject("BossRush_BestiaryShowcase");
            BestiaryShowcase showcase = go.AddComponent<BestiaryShowcase>();
            current = showcase;
            showcase.scene = sceneIndex;
            showcase.Layout(families, anchor, forward);
            Debug.Log(BestiaryData.LogPrefix + "SHOWCASE_START families=" + families.Count + " slots=" + showcase.slots.Count
                + " no_room=" + showcase.failures.Count + " at=" + anchor.ToString("F1") + " scene=" + sceneIndex);
            showcase.Run();
            return null;
        }

        /// <summary>
        /// 不要求百兽志这一趟开着：基地、任意出击都能摆。Mod 图（角色建在场景包那张场景里）沿用子场景 -1；
        /// 其余放进主角所在的子场景，取不到时放进当前活动场景（基地）。
        /// </summary>
        private static string Prepare(out int sceneIndex)
        {
            sceneIndex = -1;
            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null || player.Health == null || player.Health.IsDead) return "没有活着的主角";
            if (LevelManager.Instance == null) return "不在关卡里（基地或出击里才能摆）";
            BestiaryRuntimeModule module = BestiaryRuntimeModule.Current;
            BestiaryRaid raid = module != null ? module.Raid : null;
            UnityEngine.SceneManagement.Scene? active = Duckov.Scenes.MultiSceneCore.ActiveSubScene;
            if (raid != null && raid.Biome.UsesHaunts) sceneIndex = -1;
            else if (active.HasValue && active.Value.IsValid()) sceneIndex = active.Value.buildIndex;
            else sceneIndex = UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex;
            return null;
        }

        /// <summary>
        /// 逐个拍照：一次只摆一只在当前镜头正前方，等它就位后截屏、收走，再下一只。发起了返回 null，没发起返回原因。
        /// hide 由测试台给（截图那一帧藏起面板与提示）；Done 为真后读 Photos / Failures / PhotoDir。
        /// </summary>
        internal static string Parade(IList<BestiaryFamily> families, Action<bool> hide)
        {
            Clear();
            int sceneIndex;
            string why = Prepare(out sceneIndex);
            if (why != null) return why;
            string dir;
            try
            {
                dir = Path.Combine(Application.persistentDataPath, "BossRushTestReports", "bestiary-photos-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
                Directory.CreateDirectory(dir);
            }
            catch (Exception e) { return "建不了截图目录：" + e.Message; }
            var go = new GameObject("BossRush_BestiaryParade");
            BestiaryShowcase showcase = go.AddComponent<BestiaryShowcase>();
            current = showcase;
            showcase.scene = sceneIndex;
            showcase.parade = true;
            showcase.photoDir = dir;
            showcase.hideForShot = hide;
            foreach (BestiaryFamily f in families) showcase.slots.Add(new Slot { Family = f });
            Debug.Log(BestiaryData.LogPrefix + "PARADE_START families=" + families.Count + " dir=" + dir + " scene=" + sceneIndex);
            showcase.StartCoroutine(showcase.ParadeRoutine());
            return null;
        }

        /// <summary>收起当前这批（幂等）。</summary>
        internal static void Clear()
        {
            BestiaryShowcase old = current;
            current = null;
            if (old != null) Destroy(old.gameObject);
        }

        internal string Summary()
        {
            var sb = new StringBuilder();
            if (parade)
            {
                sb.Append("拍了 ").Append(Photos).Append('/').Append(slots.Count).Append(" 张，在 ").Append(photoDir);
                if (failures.Count > 0) sb.Append("；没拍成：").Append(string.Join("、", failures.ToArray()));
                return sb.ToString();
            }
            sb.Append("摆出 ").Append(shown.Count).Append('/').Append(slots.Count + CountNoRoom());
            if (failures.Count > 0) sb.Append("；没摆出：").Append(string.Join("、", failures.ToArray()));
            return sb.ToString();
        }

        private int CountNoRoom()
        {
            int n = 0;
            foreach (string f in failures) if (f.EndsWith("(no_room)", StringComparison.Ordinal)) n++;
            return n;
        }

        // ---------------- 排格子 ----------------

        private void Layout(IList<BestiaryFamily> families, Vector3 anchor, Vector3 forward)
        {
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            int wall = GameplayDataSettings.Layers.wallLayerMask;
            var taken = new List<Vector3>();
            var row = new List<Vector3>();
            int rowIndex = -1, cursor = 0;
            string biome = null;
            foreach (BestiaryFamily family in families)
            {
                // 每个群系另起一排（这一排一只都没摆的不用换）。
                if (biome != null && !string.Equals(family.Biome, biome, StringComparison.Ordinal) && cursor > 0) cursor = row.Count;
                biome = family.Biome;
                while (cursor >= row.Count)
                {
                    if (++rowIndex >= ForwardRows + BackwardRows) break;
                    Row(rowIndex, anchor, forward, right, wall, taken, row);
                    cursor = 0;
                }
                if (cursor >= row.Count)
                {
                    failures.Add(family.NameCN + "(no_room)");
                    continue;
                }
                Vector3 at = row[cursor++];
                Vector3 facing = anchor - at;
                facing.y = 0f;
                slots.Add(new Slot { Family = family, Position = at, Facing = facing.sqrMagnitude > 0.01f ? facing.normalized : -forward });
            }
        }

        /// <summary>第 index 排（前 ForwardRows 排在主角前方，之后翻到身后）里走得到的格子，从左往右。</summary>
        private static void Row(int index, Vector3 anchor, Vector3 forward, Vector3 right, int wall, List<Vector3> taken, List<Vector3> row)
        {
            row.Clear();
            float depth = index < ForwardRows ? FirstRow + index * Spacing : -(FirstRow + (index - ForwardRows) * Spacing);
            float min = Spacing * 0.6f;
            for (int c = 0; c < Columns; c++)
            {
                float side = (c - (Columns - 1) * 0.5f) * Spacing;
                Vector3 raw = anchor + forward * depth + right * side;
                Vector3 at;
                if (!SpawnPositionHelper.TryResolveReachableFrom(raw, anchor, Snap, 0f, out at)) continue;
                if (Mathf.Abs(at.y - anchor.y) > MaxRise) continue;
                if (Physics.CheckSphere(at + Vector3.up * 1.1f, WallClearance, wall, QueryTriggerInteraction.Ignore)) continue;
                bool crowded = false;
                foreach (Vector3 t in taken) if ((t - at).sqrMagnitude < min * min) { crowded = true; break; }
                if (crowded) continue;
                taken.Add(at);
                row.Add(at);
            }
        }

        // ---------------- 逐个拍照 ----------------

        private IEnumerator ParadeRoutine()
        {
            var index = new StringBuilder("seq\tid\tname\tbiome\tfile\tresult\n");
            while (!closed && next < slots.Count)
            {
                Slot slot = slots[next];
                string why = null, file = string.Empty;
                Vector3 at, facing;
                if (!ParadeSpot(out at, out facing)) why = "no_spot";
                else
                {
                    slot.Position = at;
                    slot.Facing = facing;
                    bool done = false;
                    MakeInto(slot, r => { why = r; done = true; });
                    while (!done && !closed) yield return null;
                }
                if (closed) yield break;
                if (why == null)
                {
                    float until = Time.realtimeSinceStartup + ParadeSettle;
                    while (!closed && Time.realtimeSinceStartup < until) yield return null;
                    if (closed) yield break;
                    if (hideForShot != null) hideForShot(true);
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    file = (next + 1).ToString("000") + "_" + slot.Family.Id + ".jpg";
                    why = Capture(Path.Combine(photoDir, file));
                    if (hideForShot != null) hideForShot(false);
                    if (why == null) Photos++;
                    else file = string.Empty;
                    RemoveNewest();
                }
                if (why != null)
                {
                    failures.Add(slot.Family.NameCN + "(" + why + ")");
                    Debug.LogWarning(BestiaryData.LogPrefix + "PARADE_FAIL family=" + slot.Family.Id + " reason=" + why);
                }
                index.Append(next + 1).Append('\t').Append(slot.Family.Id).Append('\t').Append(slot.Family.NameCN).Append('\t')
                    .Append(slot.Family.Biome).Append('\t').Append(file).Append('\t').Append(why ?? "ok").Append('\n');
                next++;
            }
            try { File.WriteAllText(Path.Combine(photoDir, "index.tsv"), index.ToString(), new UTF8Encoding(false)); }
            catch (Exception e) { Debug.LogWarning(BestiaryData.LogPrefix + "PARADE index.tsv 写不了：" + e.Message); }
            Debug.Log(BestiaryData.LogPrefix + "PARADE_DONE " + Summary());
        }

        /// <summary>当前镜头正前方的落点：镜头中心射线打到的地面；打不到（平视、望天）就镜头水平前方 ParadeDefault 米处往下找地。面朝镜头。</summary>
        private static bool ParadeSpot(out Vector3 at, out Vector3 facing)
        {
            at = facing = Vector3.zero;
            Camera camera = Camera.main;
            if (camera == null || !camera.isActiveAndEnabled) camera = GameCamera.Instance != null ? GameCamera.Instance.renderCamera : null;
            if (camera == null) return false;
            Transform c = camera.transform;
            int ground = GameplayDataSettings.Layers.groundLayerMask;
            RaycastHit hit;
            Vector3 flat = Vector3.ProjectOnPlane(c.forward, Vector3.up);
            flat = flat.sqrMagnitude > 0.01f ? flat.normalized : Vector3.forward;
            if (Physics.Raycast(c.position, c.forward, out hit, ParadeRayMax, ground, QueryTriggerInteraction.Ignore)) at = hit.point;
            else if (Physics.Raycast(c.position + flat * ParadeDefault + Vector3.up * 3f, Vector3.down, out hit, 20f, ground, QueryTriggerInteraction.Ignore)) at = hit.point;
            else return false;
            // 别刷进主角身体里（俯视镜头的中心常常就是主角脚下）。
            CharacterMainControl player = CharacterMainControl.Main;
            if (player != null)
            {
                Vector3 off = at - player.transform.position;
                off.y = 0f;
                if (off.sqrMagnitude < ParadeKeepOff * ParadeKeepOff)
                {
                    Vector3 shifted = at + flat * ParadeKeepOff * 1.5f;
                    if (Physics.Raycast(shifted + Vector3.up * 3f, Vector3.down, out hit, 20f, ground, QueryTriggerInteraction.Ignore)) at = hit.point;
                }
            }
            facing = c.position - at;
            facing.y = 0f;
            facing = facing.sqrMagnitude > 0.01f ? facing.normalized : -flat;
            return true;
        }

        private static string Capture(string path)
        {
            Texture2D texture = null;
            try
            {
                texture = ScreenCapture.CaptureScreenshotAsTexture();
                if (texture == null) return "capture_failed";
                File.WriteAllBytes(path, texture.EncodeToJPG(PhotoQuality));
                return null;
            }
            catch (Exception e) { return "capture: " + e.Message; }
            finally { if (texture != null) Destroy(texture); }
        }

        private async void MakeInto(Slot slot, Action<string> done)
        {
            string result;
            try { result = await Make(slot); }
            catch (Exception e) { result = "exception: " + e.Message; }
            done(result);
        }

        /// <summary>拍完收走最新摆的那一只（撤身体、销毁角色，同 OnDestroy）。</summary>
        private void RemoveNewest()
        {
            if (shown.Count == 0) return;
            Shown s = shown[shown.Count - 1];
            shown.RemoveAt(shown.Count - 1);
            try { if (s.Body != null) s.Body.Dispose(); }
            catch (Exception e) { Debug.LogWarning(BestiaryData.LogPrefix + "PARADE 撤身体失败 " + s.FamilyId + "：" + e.Message); }
            if (s.Character != null) { s.Character.gameObject.SetActive(false); Destroy(s.Character.gameObject); }
        }

        // ---------------- 逐只造 ----------------

        private async void Run()
        {
            while (!closed && next < slots.Count)
            {
                Slot slot = slots[next];
                string why = null;
                try { why = await Make(slot); }
                catch (Exception e) { why = "exception: " + e.Message; }
                if (closed) return;
                next++;
                if (why != null)
                {
                    failures.Add(slot.Family.NameCN + "(" + why + ")");
                    Debug.LogWarning(BestiaryData.LogPrefix + "SHOWCASE_FAIL family=" + slot.Family.Id + " reason=" + why);
                }
            }
            if (!closed) Debug.Log(BestiaryData.LogPrefix + "SHOWCASE_DONE " + Summary());
        }

        private async Cysharp.Threading.Tasks.UniTask<string> Make(Slot slot)
        {
            BestiaryFamily family = slot.Family;
            CharacterRandomPreset source = null;
            foreach (string name in family.Bases)
            {
                source = BestiaryData.OfficialPreset(name);
                if (source != null) break;
            }
            if (source == null) return "no_base";
            CharacterRandomPreset clone = Instantiate(source);
            CharacterMainControl created = null;
            bool kept = false;
            try
            {
                clone.name = source.name + "(Clone) BossRush_BestiaryShowcase_" + family.Id;
                clone.setActiveByPlayerDistance = false;
                clone.dropBoxOnDead = false;
                BestiaryActors.Tune(clone, family);
                created = await clone.CreateCharacterAsync(slot.Position, slot.Facing, scene, null, false);
                if (closed) return "closed";
                if (created == null || created.Health == null) return "create_failed";
                SpawnedEnemyActivationHelper.ReleaseFromPlayerDistanceSleep(created);
                BestiaryMember member = BestiaryActors.Adopt(created, family);
                if (member == null) return "adopt_failed";
                EclipseBloomBoss.StopVanillaAI(created);
                created.Health.SetInvincible(true);
                var entry = new Shown { FamilyId = family.Id, Family = family, Character = created };
                if (family.Body != BestiaryBodyKind.None)
                {
                    string reason;
                    entry.Body = BestiaryBody.Attach(created, family, out reason);
                    if (entry.Body == null) return "body: " + reason;
                }
                member.Preset = clone;
                clone = null;
                shown.Add(entry);
                kept = true;
                int props = BestiaryProps.DevAttached(created, family);
                int official = BestiaryProps.DevOfficialUnderGear(created, family);
                int wrongSlots = BestiaryProps.DevOutfitMismatches(created, family);
                if (!BestiaryGuideJudges.PropsMatch(family.Props.Count, props, official, wrongSlots))
                    failures.Add(family.Id + "(props=" + props + "/" + family.Props.Count + ",official=" + official + ",wrong_slots=" + wrongSlots + ")");
                Debug.Log(BestiaryData.LogPrefix + "SHOWCASE family=" + family.Id + " biome=" + family.Biome + " base=" + source.name
                    + " at=" + slot.Position.ToString("F1") + " appearance=" + (BestiaryAppearance.Has(family) ? (BestiaryAppearance.DevMatches(created.characterModel, family) ? "ok" : "mismatch") : "none")
                    + " props=" + props + "/" + family.Props.Count
                    + " officialUnderGear=" + official + " wrongSlots=" + wrongSlots);
                return null;
            }
            finally
            {
                if (!kept && created != null) { created.gameObject.SetActive(false); Destroy(created.gameObject); }
                if (clone != null) Destroy(clone, created != null ? 0.1f : 0f);
            }
        }

        /// <summary>
        /// 原地动态（owner 2026-12-02「补上原地动态」）：自制身体平时由巢穴 / 事件每帧驱动，陈列的假人不归它们管，
        /// 这里按「原地待着」（moving=false、离目标 0）驱动同一个 BestiaryBody.Frame：浆团原地慢跳、长虫原地扭、漂浮的浮、叠层的晃，
        /// 钻地的留在地面上。返回的前进比例不用（假人不走）。没有身体的只数是 0，每帧 O(陈列只数)。
        /// </summary>
        private void Update()
        {
            if (closed) return;
            float now = Time.time, dt = Time.deltaTime;
            if (performQueue >= 0 || demos.Count > 0) FrameDemos(now);
            for (int i = 0; i < shown.Count; i++)
            {
                BestiaryBody body = shown[i].Body;
                if (body == null || shown[i].Still || !body.Alive || shown[i].Character == null) continue;
                try { body.Frame(now, dt, false, 0f); }
                catch (Exception e)
                {
                    shown[i].Still = true;
                    Debug.LogWarning(BestiaryData.LogPrefix + "SHOWCASE 原地动态停了 " + shown[i].FamilyId + "：" + e.Message);
                }
            }
        }

        // ---------------- 陈列出招 ----------------

        private const float PerformGap = 0.8f, PerformLobDistance = 5f, PerformTargetDistance = 3.5f, PerformFieldSeconds = 2.5f;

        private sealed class Demo
        {
            internal Shown Who;
            internal BestiaryAbility A;
            internal Vector3 From, To;
            internal float Start, End;
            internal BestiaryFxTelegraph Telegraph;
            internal BestiaryFxLob Lob;
            internal BestiaryFxShield Shield;
        }

        private readonly List<Demo> demos = new List<Demo>();
        /// <summary>排队出招：下一个轮到 shown 里第几只；-1 = 不在排队。</summary>
        private int performQueue = -1;
        private float performNextAt;
        internal int PerformErrors { get; private set; }
        internal int Performed { get; private set; }
        internal int PerformTotal { get; private set; }
        internal string PerformingName { get; private set; }
        internal bool Performing { get { return performQueue >= 0 || demos.Count > 0; } }

        private static BestiaryAbility DemoAbility(BestiaryFamily family)
        {
            return family != null ? BestiaryAbilityRules.Find(family.Ability) : null;
        }

        /// <summary>陈列出招：queue 为真时逐个排队，否则全部一起。发起了返回 null，没发起返回原因。</summary>
        internal static string Perform(bool queue)
        {
            BestiaryShowcase s = current;
            if (s == null) return "先摆外观陈列再出招";
            if (s.parade) return "逐个拍照时不演出招";
            if (!s.Done) return "还在摆（" + s.Attempted + "/" + s.Requested + "），摆完再出招";
            s.StopDemos();
            int total = 0;
            foreach (Shown x in s.shown)
            {
                if (x.Character == null || DemoAbility(x.Family) == null) return "陈列成员或招式缺失：" + x.FamilyId;
                total++;
            }
            if (total == 0) return "陈列里没有可演示的家族招式";
            s.PerformTotal = total;
            s.Performed = 0;
            s.PerformErrors = 0;
            float now = Time.time;
            if (queue)
            {
                s.performQueue = 0;
                s.performNextAt = now;
            }
            else foreach (Shown x in s.shown) s.TryBegin(x, now);
            Debug.Log(BestiaryData.LogPrefix + "SHOWCASE_PERFORM_START mode=" + (queue ? "queue" : "all") + " total=" + total + " placed=" + s.shown.Count);
            return null;
        }

        /// <summary>停下正在演的出招（幂等）；陈列本身留着。</summary>
        internal static void StopPerform()
        {
            if (current != null) current.StopDemos();
        }

        internal string PerformSummary()
        {
            return "演了 " + Performed + "/" + PerformTotal + " 只（陈列 " + shown.Count + " 只），错误 " + PerformErrors;
        }

        private bool TryBegin(Shown x, float now)
        {
            int first = demos.Count;
            try
            {
                if (Begin(x, now)) return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning(BestiaryData.LogPrefix + "SHOWCASE 起手出错 " + x.FamilyId + "：" + e.Message);
            }
            while (demos.Count > first)
            {
                int last = demos.Count - 1;
                Cancel(demos[last]);
                demos.RemoveAt(last);
            }
            PerformErrors++;
            return false;
        }

        /// <summary>这一只起手：落点按招式的中心取（自己脚下 / 面前），抛物往面前扔；多段落招按正式的错开时间与偏移。</summary>
        private bool Begin(Shown x, float now)
        {
            BestiaryAbility a = DemoAbility(x.Family);
            if (a == null || x.Character == null) return false;
            Vector3 pos = x.Character.transform.position;
            Vector3 forward = Vector3.ProjectOnPlane(x.Character.transform.forward, Vector3.up);
            forward = forward.sqrMagnitude > 0.01f ? forward.normalized : Vector3.forward;
            bool lob = a.Kind == BestiaryAbilityKind.Lob || a.Kind == BestiaryAbilityKind.Flare;
            bool targeted = lob || a.Kind == BestiaryAbilityKind.Strike || a.Kind == BestiaryAbilityKind.Field;
            if (a.Kind == BestiaryAbilityKind.Command)
            {
                BestiaryAbilityFx.Whistle(pos, a.Radius, a.Style);
                targeted = a.Area > 0f;
            }
            Vector3 center = lob ? pos + forward * PerformLobDistance
                : a.Center == BestiaryStrikeCenter.Self ? pos
                : a.Center == BestiaryStrikeCenter.Target ? pos + forward * PerformTargetDistance
                : pos + forward * (a.Radius * 0.9f);
            int count = lob || !targeted ? 1 : Mathf.Max(1, a.Count);
            for (int k = 0; k < count; k++)
            {
                float dx, dz;
                BestiaryAbilityRules.StaggerOffset(0, Performed, k, out dx, out dz);
                Vector3 to = Ground(new Vector3(center.x + dx, center.y, center.z + dz));
                var d = new Demo { Who = x, A = a, From = pos, To = to, Start = now };
                if (!targeted)
                {
                    d.To = Ground(pos + forward * PerformTargetDistance);
                    d.End = now + Mathf.Clamp(a.Warn > 0f ? a.Warn : a.Duration, 0.45f, 2.5f);
                    demos.Add(d);
                    BeginGesture(d, forward);
                    continue;
                }
                if (lob)
                {
                    d.From = pos + Vector3.up * 1.3f;
                    d.End = now + BestiaryAbilityRules.LobFlight(Vector3.Distance(pos, to), a.Velocity);
                    d.Lob = BestiaryFxLob.Create(d.From, a.Style);
                }
                else d.End = now + Mathf.Max(0.05f, a.Warn) + k * BestiaryAbilityRules.StaggerSeconds;
                d.Telegraph = BestiaryFxTelegraph.Create(to, a.Kind == BestiaryAbilityKind.Command ? a.Area : a.Radius, a.Style);
                demos.Add(d);
            }
            if (lob && x.Body != null && x.Body.Alive) x.Body.Strike(now);   // 抛物：出手那一下甩
            Performed++;
            PerformingName = x.Family.NameCN;
            Debug.Log(BestiaryData.LogPrefix + "SHOWCASE_PERFORM family=" + x.FamilyId + " ability=" + a.Id + " kind=" + a.Kind
                + " count=" + count + " body=" + (x.Body != null ? x.Body.Kind.ToString() : "none"));
            return true;
        }

        // 使用玩法同款表现，命中目标用假人面前的空地；不注册战斗状态、命中或掉落。
        private static void BeginGesture(Demo d, Vector3 forward)
        {
            BestiaryAbility a = d.A;
            switch (a.Kind)
            {
                case BestiaryAbilityKind.OnHit: BestiaryAbilityFx.HitPuff(d.To + Vector3.up, a.Style); break;
                case BestiaryAbilityKind.Aura:
                    BestiaryFxField aura = BestiaryFxField.Create(d.From, a.Radius, a.Style);
                    if (aura != null) aura.FadeGroundMark(d.End - d.Start);
                    break;
                case BestiaryAbilityKind.Rush: BestiaryAbilityFx.RushDust(d.From, forward, a.Style); break;
                case BestiaryAbilityKind.Frenzy: BestiaryAbilityFx.FrenzyFlare(d.From, a.Style); break;
                case BestiaryAbilityKind.Guard:
                case BestiaryAbilityKind.Shield:
                    d.Shield = BestiaryFxShield.Create(d.From, 1.1f, a.Style);
                    if (d.Shield != null) d.Shield.Hit(d.From + forward + Vector3.up);
                    break;
                case BestiaryAbilityKind.Alarm:
                    if (a.Style == BestiaryFxStyle.Flare) BestiaryAbilityFx.Beam(d.From + Vector3.up, d.To + Vector3.up, a.Style);
                    else BestiaryAbilityFx.Whistle(d.From, a.Radius > 0f ? a.Radius : BestiaryEcologyRules.CallRadius, a.Style);
                    break;
                case BestiaryAbilityKind.Blink: BestiaryAbilityFx.Blink(d.From, d.To, a.Style); break;
                case BestiaryAbilityKind.Ambush: BestiaryAbilityFx.Emerge(d.From, a.Style); break;
                case BestiaryAbilityKind.Spill: BestiaryAbilityFx.Spill(d.From); break;
            }
        }

        /// <summary>落点贴地（假人站在坡上、台阶边时圈别悬空）。</summary>
        private static Vector3 Ground(Vector3 at)
        {
            RaycastHit hit;
            return Physics.Raycast(at + Vector3.up * 3f, Vector3.down, out hit, 8f, GameplayDataSettings.Layers.groundLayerMask, QueryTriggerInteraction.Ignore)
                ? hit.point : at;
        }

        private void FrameDemos(float now)
        {
            if (performQueue >= 0 && demos.Count == 0 && now >= performNextAt)
            {
                while (performQueue < shown.Count && !TryBegin(shown[performQueue++], now)) { }
                if (demos.Count == 0)
                {
                    performQueue = -1;
                    PerformingName = null;
                    Debug.Log(BestiaryData.LogPrefix + "SHOWCASE_PERFORM_DONE " + PerformSummary());
                    return;
                }
            }
            bool hadDemos = demos.Count > 0;
            for (int i = demos.Count - 1; i >= 0; i--)
            {
                Demo d = demos[i];
                try
                {
                    float span = d.End - d.Start;
                    float p = span > 0f ? Mathf.Clamp01((now - d.Start) / span) : 1f;
                    BestiaryBody body = d.Who.Body;
                    if (d.Lob != null)
                    {
                        float x, y, z;
                        BestiaryAbilityRules.LobPoint(d.From.x, d.From.y, d.From.z, d.To.x, d.To.y, d.To.z, p, out x, out y, out z);
                        d.Lob.SetPosition(new Vector3(x, y, z));
                    }
                    else if (body != null && body.Alive) body.Windup(p, now);
                    if (d.Telegraph != null) d.Telegraph.SetProgress(p);
                    if (now < d.End) continue;
                    demos.RemoveAt(i);
                    Resolve(d, now);
                }
                catch (Exception e)
                {
                    PerformErrors++;
                    demos.Remove(d);
                    Cancel(d);
                    Debug.LogWarning(BestiaryData.LogPrefix + "SHOWCASE 出招演示出错 " + d.Who.FamilyId + "：" + e.Message);
                }
            }
            if (demos.Count > 0) return;
            if (performQueue >= 0)
            {
                if (hadDemos) performNextAt = now + PerformGap;
            }
            else if (PerformingName != null)
            {
                PerformingName = null;
                Debug.Log(BestiaryData.LogPrefix + "SHOWCASE_PERFORM_DONE " + PerformSummary());
            }
        }

        /// <summary>到点：区域型在落点放一块淡出的区域；落招与抛物爆在落点，带自制身体的出手一甩并补落地冲击。只演不打。</summary>
        private static void Resolve(Demo d, float now)
        {
            BestiaryAbility a = d.A;
            BestiaryBody body = d.Who.Body;
            if (a.Kind != BestiaryAbilityKind.Strike && a.Kind != BestiaryAbilityKind.Field
                && a.Kind != BestiaryAbilityKind.Lob && a.Kind != BestiaryAbilityKind.Flare && !(a.Kind == BestiaryAbilityKind.Command && a.Area > 0f))
            {
                if (d.Shield != null) d.Shield.Break();
                if (a.Kind == BestiaryAbilityKind.Rush) BestiaryAbilityFx.Impact(d.To, a.Style, a.Radius);
                if (body != null && body.Alive) body.Strike(now);
                return;
            }
            if (d.Lob != null) d.Lob.Land();
            if (d.Lob == null && body != null && body.Alive) body.Strike(now);
            if (a.Kind == BestiaryAbilityKind.Field || a.Kind == BestiaryAbilityKind.Flare || a.Kind == BestiaryAbilityKind.Command || (a.Kind == BestiaryAbilityKind.Lob && a.Then == BestiaryLobThen.Field))
            {
                if (d.Telegraph != null) d.Telegraph.Cancel();
                BestiaryFxField field = BestiaryFxField.Create(d.To, a.Kind == BestiaryAbilityKind.Command ? a.Area : a.Radius, a.Style);
                if (field != null) field.FadeGroundMark(PerformFieldSeconds);
                return;
            }
            if (d.Telegraph != null) d.Telegraph.Fire();
            else BestiaryAbilityFx.Impact(d.To, a.Style, a.Radius);
            if (body != null) BestiaryHitFeel.PlayLanding(d.To, a.Radius, a.Style, d.Who.Family.Slot == BestiarySlot.Lair, now);
        }

        private static void Cancel(Demo d)
        {
            try
            {
                if (d.Telegraph != null) d.Telegraph.Cancel();
                if (d.Lob != null) d.Lob.Cancel();
                if (d.Shield != null) d.Shield.Cancel();
            }
            catch (Exception) { }
        }

        private void StopDemos()
        {
            foreach (Demo d in demos) Cancel(d);
            demos.Clear();
            performQueue = -1;
            PerformingName = null;
        }

        private void OnDestroy()
        {
            closed = true;
            StopDemos();
            if (hideForShot != null)
            {
                try { hideForShot(false); }
                catch (Exception e) { Debug.LogWarning(BestiaryData.LogPrefix + "SHOWCASE 恢复截图隐藏失败：" + e.Message); }
            }
            if (ReferenceEquals(current, this)) current = null;
            foreach (Shown s in shown)
            {
                try { if (s.Body != null) s.Body.Dispose(); }
                catch (Exception e) { Debug.LogWarning(BestiaryData.LogPrefix + "SHOWCASE 撤身体失败 " + s.FamilyId + "：" + e.Message); }
                if (s.Character != null) { s.Character.gameObject.SetActive(false); Destroy(s.Character.gameObject); }
            }
            shown.Clear();
        }
    }
}
#endif
