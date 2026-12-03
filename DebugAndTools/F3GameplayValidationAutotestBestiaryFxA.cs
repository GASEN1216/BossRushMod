#if BOSSRUSH_DEV
// ============================================================================
// F3GameplayValidationAutotestBestiaryFxA.cs - 百兽志全自动验收里特效复审 FX-A「已有通用特效换手绘图」的用例（Dev 构建）
// ============================================================================
// 只量同一帧、一次同步特效调用新建的粒子、线和灯，核预算、手绘贴图与调用耗时。
// 场景的相机、天气或角色都能改变整屏像素，起 / 峰 / 收截图交给 owner 核可见程度、色相和白闪。
// ============================================================================

using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class F3GameplayValidationRunner
    {
        /// <summary>fxa_fx 演在主角前方多远（米）。</summary>
        private const float BestiaryFxAAhead = 3f;
        /// <summary>特效造成的单帧耗时上限（毫秒，计划 6.13 预算表，与登记表 budget.frameMs 同数）。</summary>
        private const double BestiaryFxAFrameMs = 2.0;

        /// <summary>
        /// 通用一次性特效：粒子上限之和与灯数，和 Assets/Data/BestiaryFxManifest.json 的 particles / lights 同数
        /// （BestiaryFxManifestGuard 逐条比对）。
        /// </summary>
        private static readonly BestiaryFxAFxBudget[] BestiaryFxAFxBudgets =
        {
            new BestiaryFxAFxBudget("impact", 48, 1),
            new BestiaryFxAFxBudget("hit_puff", 12, 0),
            new BestiaryFxAFxBudget("emerge", 30, 0),
            new BestiaryFxAFxBudget("whistle", 20, 1),
            new BestiaryFxAFxBudget("blink", 30, 0),
            new BestiaryFxAFxBudget("spill", 30, 0),
            new BestiaryFxAFxBudget("beam", 2, 1),
            new BestiaryFxAFxBudget("rush_dust", 16, 0),
            new BestiaryFxAFxBudget("frenzy_flare", 40, 1),
            new BestiaryFxAFxBudget("splash", 12, 0),
            new BestiaryFxAFxBudget("puff", 4, 0),
        };

        private struct BestiaryFxAFxBudget
        {
            internal readonly string Id;
            internal readonly int Particles, Lights;

            internal BestiaryFxAFxBudget(string id, int particles, int lights)
            {
                Id = id;
                Particles = particles;
                Lights = lights;
            }
        }

        private sealed class BestiaryFxAShot
        {
            internal int Bursts, Lines, Particles, Lights, HandDrawn;
            internal double SpawnMs;
            internal float Born;
            internal BestiaryFxStyle Style;
        }

        private AutotestRun _bestiaryFxARun;
        private readonly Dictionary<string, BestiaryFxAShot> _bestiaryFxA = new Dictionary<string, BestiaryFxAShot>(StringComparer.Ordinal);

        private void BestiaryFxAOwn()
        {
            if (ReferenceEquals(_bestiaryFxARun, _autotest)) return;
            _bestiaryFxARun = _autotest;
            _bestiaryFxA.Clear();
        }

        /// <summary>不写风格时用哪一种：挑会用上手绘图的（火 → 余烬、墨 → 墨点、泥 → 泥点、扬尘 → 尘团；冲击环 / 号令环 → 笔刷环）。</summary>
        private static BestiaryFxStyle BestiaryFxADefaultStyle(string fxId)
        {
            switch (fxId)
            {
                case "impact": case "frenzy_flare": return BestiaryFxStyle.Fire;
                case "emerge": case "splash": return BestiaryFxStyle.Mud;
                case "rush_dust": case "puff": return BestiaryFxStyle.Dust;
                case "beam": return BestiaryFxStyle.Flare;
                default: return BestiaryFxStyle.Ink;
            }
        }

        /// <summary>没有粒子贴图、不要求手绘图的特效（光线是 LineRenderer）。</summary>
        private static bool BestiaryFxAProcedural(string fxId)
        {
            return fxId == "beam";
        }

        /// <summary>在主角前方同步触发一次，只读取同一调用新建的组件。</summary>
        private IEnumerator BestiaryFxAPlay(F3AutotestStepRecord record, string id, string styleArg)
        {
            string label = "action:fxa_fx:" + id, gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            BestiaryFxAOwn();
            BestiaryFxStyle style = BestiaryFxADefaultStyle(id);
            if (!string.IsNullOrEmpty(styleArg))
            {
                bool parsed = true;
                try { style = (BestiaryFxStyle)Enum.Parse(typeof(BestiaryFxStyle), styleArg, false); }
                catch (Exception) { parsed = false; }
                if (!parsed) { AutotestFail(record, label, "bad_style", styleArg, true); yield break; }
            }
            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null) { AutotestFail(record, label, "no_player", null, true); yield break; }
            Vector3 forward, at;
            if (!BestiaryTryFxStage(record, player, BestiaryFxAAhead, out forward, out at))
            { AutotestFail(record, label, "no_clear_fx_ground", id, true); yield break; }
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            var systems = new HashSet<int>();
            foreach (ParticleSystem ps in UnityEngine.Object.FindObjectsOfType<ParticleSystem>())
                if (ps != null) systems.Add(ps.GetInstanceID());
            var lines = new HashSet<int>();
            foreach (LineRenderer line in UnityEngine.Object.FindObjectsOfType<LineRenderer>())
                if (line != null) lines.Add(line.GetInstanceID());
            var lights = new HashSet<int>();
            foreach (Light light in UnityEngine.Object.FindObjectsOfType<Light>())
                if (light != null) lights.Add(light.GetInstanceID());
            var watch = System.Diagnostics.Stopwatch.StartNew();
            switch (id)
            {
                case "impact": BestiaryAbilityFx.Impact(at, style, 2.5f); break;
                case "hit_puff": BestiaryAbilityFx.HitPuff(at + Vector3.up, style); break;
                case "emerge": BestiaryAbilityFx.Emerge(at, style); break;
                case "whistle": BestiaryAbilityFx.Whistle(at, 6f, style); break;
                case "blink": BestiaryAbilityFx.Blink(at - right * 1.5f, at + right * 1.5f, style); break;
                case "spill": BestiaryAbilityFx.Spill(at); break;
                case "beam": BestiaryAbilityFx.Beam(player.transform.position + Vector3.up, at + Vector3.up, style); break;
                case "rush_dust": BestiaryAbilityFx.RushDust(at, forward, style); break;
                case "frenzy_flare": BestiaryAbilityFx.FrenzyFlare(at, style); break;
                case "splash": BestiaryAbilityFx.Splash(at, style); break;
                case "puff": BestiaryAbilityFx.Puff(at + Vector3.up, style); break;
                default: AutotestFail(record, label, "fx_not_in_fxa_table", id, true); yield break;
            }
            watch.Stop();
            var atlas = new HashSet<int>();
            for (int i = 1; i <= BestiaryFxAtlas.Count; i++)
            {
                Texture t = BestiaryFxAtlas.TextureOf((BestiaryFxTex)i);
                if (t != null) atlas.Add(t.GetInstanceID());
            }
            var shot = new BestiaryFxAShot { Style = style, SpawnMs = watch.Elapsed.TotalMilliseconds, Born = Time.time };
            foreach (LineRenderer line in UnityEngine.Object.FindObjectsOfType<LineRenderer>())
                if (line != null && line.enabled && line.positionCount >= 2 && !lines.Contains(line.GetInstanceID())) shot.Lines++;
            foreach (ParticleSystem ps in UnityEngine.Object.FindObjectsOfType<ParticleSystem>())
            {
                if (ps == null || systems.Contains(ps.GetInstanceID())) continue;
                shot.Particles += ps.main.maxParticles;
                ParticleSystemRenderer r = ps.GetComponent<ParticleSystemRenderer>();
                if (r == null || !r.enabled || !ps.emission.enabled || ps.emission.burstCount == 0) continue;
                shot.Bursts++;
                Material m = r.sharedMaterial;
                Texture tex = m != null ? m.mainTexture : null;
                if (tex != null && atlas.Contains(tex.GetInstanceID())) shot.HandDrawn++;
            }
            foreach (Light light in UnityEngine.Object.FindObjectsOfType<Light>())
                if (light != null && !lights.Contains(light.GetInstanceID())) shot.Lights++;
            _bestiaryFxA[id] = shot;
            record.Notes.Add("fxa_fx:" + id + ",style=" + style + ",bursts=" + shot.Bursts + ",particles=" + shot.Particles + ",lights=" + shot.Lights
                + ",lines=" + shot.Lines + ",hand_drawn=" + shot.HandDrawn + ",spawn_ms=" + shot.SpawnMs.ToString("0.###"));
            yield break;
        }

        private static bool BestiaryFxAHasSequence(F3AutotestStep step, int i)
        {
            if (i + 5 >= step.Actions.Count) return false;
            string prefix = "shot:fxa_" + Arg(F3AutotestJudges.ArgsOf(step.Actions[i]), 0) + "_";
            return step.Actions[i + 1] == prefix + "start:world" && step.Actions[i + 3] == prefix + "peak:world"
                && step.Actions[i + 5] == prefix + "end:world" && F3AutotestJudges.VerbOf(step.Actions[i + 2]) == "wait_real"
                && F3AutotestJudges.VerbOf(step.Actions[i + 4]) == "wait_real";
        }

        // 一次演出的三帧先取像，再编码和等待判图。否则第一张的磁盘工作和停表会把光束等短效果的峰值推到熄灭后。
        private IEnumerator BestiaryFxACapturePhases(F3AutotestStepRecord record, F3AutotestStep step, int i, string id)
        {
            float peak = ArgFloat(F3AutotestJudges.ArgsOf(step.Actions[i + 2]), 0, 0.15f);
            float end = peak + ArgFloat(F3AutotestJudges.ArgsOf(step.Actions[i + 4]), 0, 0.7f);
            var times = new[] { 0.025f, peak, end };
            var frames = new Texture2D[times.Length];
            var stamps = new long[times.Length];
            var bench = BestiaryTestBench.Find(_host);
            var guide = BestiaryTestGuide.Find(_host);
            if (bench != null) bench.HideForShot(true);
            try
            {
                for (int phase = 0; phase < frames.Length; phase++)
                {
                    while (!ShouldAbort() && Time.time - _bestiaryFxA[id].Born < times[phase]) yield return null;
                    if (ShouldAbort()) yield break;
                    if (guide != null) guide.HideForAutotestCapture();
                    yield return new WaitForEndOfFrame();
                    string overlay;
                    if (!EnsureAutotestOverlaysHidden(out overlay))
                    { AutotestFail(record, "shot:fxa_" + id, "overlay_visible", overlay, true); yield break; }
                    stamps[phase] = AutotestStepElapsedMs(record);
                    frames[phase] = ScreenCapture.CaptureScreenshotAsTexture();
                    if (frames[phase] == null)
                    { AutotestFail(record, "shot:fxa_" + id, "render_frame_missing", null, true); yield break; }
                    record.Notes.Add("fx_frame:" + id + ",phase=" + phase + ",age_ms=" + Mathf.RoundToInt((Time.time - _bestiaryFxA[id].Born) * 1000f));
                }
                for (int phase = 0; phase < frames.Length; phase++)
                {
                    string name = Arg(F3AutotestJudges.ArgsOf(step.Actions[i + 1 + 2 * phase]), 0);
                    yield return CaptureAutotestShot(record, name, "world", null, null, null, frames[phase], stamps[phase]);
                }
            }
            finally
            {
                foreach (Texture2D frame in frames) if (frame != null) UnityEngine.Object.Destroy(frame);
                if (bench != null) bench.HideForShot(false);
            }
            if (_benchSegment != null && !ShouldAbort()) yield return AutotestBenchEyes(record, step.Title, step, i + 5);
        }

        /// <summary>EvaluateBestiaryAutotestAssert 转进来的 FX-A 断言。</summary>
        private F3AutotestAssertion EvaluateBestiaryFxAAssert(string label, string[] args)
        {
            return BestiaryFxAAssertFx(label, Arg(args, 1));
        }

        /// <summary>fxa_fx:&lt;特效 id&gt;：预算、手绘图与调用耗时。画面由 owner 核对。</summary>
        private F3AutotestAssertion BestiaryFxAAssertFx(string label, string id)
        {
            BestiaryFxAFxBudget budget = default(BestiaryFxAFxBudget);
            bool known = false;
            for (int i = 0; i < BestiaryFxAFxBudgets.Length; i++)
                if (BestiaryFxAFxBudgets[i].Id == id) { budget = BestiaryFxAFxBudgets[i]; known = true; }
            BestiaryFxAShot shot;
            if (!known) return AutotestAssertion(label, "FAIL", "fx_not_in_fxa_table", id);
            if (!ReferenceEquals(_bestiaryFxARun, _autotest) || !_bestiaryFxA.TryGetValue(id, out shot))
                return AutotestAssertion(label, "FAIL", "fx_not_played", id);
            bool procedural = BestiaryFxAProcedural(id);
            string metrics = "fx=" + id + ",style=" + shot.Style + ",bursts=" + shot.Bursts + ",lines=" + shot.Lines
                + ",particles=" + shot.Particles + "(max " + budget.Particles + "),lights=" + shot.Lights + "(max " + budget.Lights
                + "),hand_drawn=" + shot.HandDrawn + ",spawn_ms=" + shot.SpawnMs.ToString("0.###") + ",visual=owner_review";
            string why = F3AutotestJudges.FxSpawnIssue(shot.Bursts, shot.Lines, shot.Particles, shot.Lights, shot.HandDrawn, shot.SpawnMs,
                budget.Particles, budget.Lights, BestiaryFxAFrameMs, procedural);
            return AutotestBool(label, why == null, why, metrics);
        }
    }
}
#endif
