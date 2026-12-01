#if BOSSRUSH_DEV
// ============================================================================
// F3GameplayValidationAutotestBestiaryFxA.cs - 百兽志全自动验收里特效复审 FX-A「已有通用特效换手绘图」的用例（Dev 构建）
// ============================================================================
// 由 F3GameplayValidationAutotestBestiary.cs 的动词 / 断言分派转进来（步骤 id BEST_AUTO_FXA_，清单 M_BESTIARY_80）：
//   动词
//     fxa_fx:<特效 id>[:<风格>]   先截一帧起手前的画面（只采样、不存图），再在主角前方 3 米演一次 BestiaryAbilityFx 的一次性特效
//                                  （风格不写用 BestiaryFxADefaultStyle 那一种：挑的都是会用上手绘图的风格），计这一下调用花的毫秒；
//                                  同一帧前后比对新出现的粒子与灯，并数新粒子里有几处的贴图是手绘特效图集（BestiaryFxAtlas）里的图。
//                                  返回前只等 0.05 秒，紧跟的 shot 就是「起」那一帧
//     fxa_peak:<特效 id>          紧跟「峰」那张截图再采一帧，与起手前那帧比（像素探针，判据 F3AutotestJudges.JudgeFxFrame）
//   断言（只读）
//     fxa_fx:<特效 id>            这一次有粒子爆发；粒子上限之和与灯数不超过特效登记表（BestiaryFxManifest.json）写的数
//                                  （预算表 BestiaryFxAFxBudgets，BestiaryFxManifestGuard 第 10 条逐条比对）；除了没有粒子贴图的光线（beam），
//                                  至少一处用的是手绘图（换图真的生效，没退回程序贴图）；演这一下的调用不超过登记表 budget.frameMs（2 毫秒）；
//                                  像素探针：画面上看得见、新变近白的点不超过采样的 6%（没有整屏白闪）、有颜色的变化点里蓝紫品红不超过 15%
// 计划 6.13 第 2 道门：起、峰、收三张截图由步骤里的 shot / wait_real 排、tools/autotest_review.py 拼；像素探针与帧耗时在这里核。
// 第 3 道门 owner 看图（M_BESTIARY_80）。写入纪律：两个动词第一句过 AutotestWriteAllowed；断言只读。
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
        /// <summary>像素探针每隔几个像素采一个点（横竖都是）。</summary>
        private const int BestiaryFxAStride = 4;
        /// <summary>像素探针门槛：看得见（变化点占采样）、白闪（新近白点占采样）、色板外色相（占有颜色的变化点）。</summary>
        private const double BestiaryFxAChangedMin = 0.0005, BestiaryFxABrightMax = 0.06, BestiaryFxAForbiddenMax = 0.15;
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

        /// <summary>一帧采样（sRGB 字节 r,g,b 平铺）；取不到时 Error 写原因。</summary>
        private sealed class BestiaryFxAFrame
        {
            internal byte[] Rgb;
            internal string Error;
        }

        /// <summary>一次 fxa_fx 的读数：新出现的粒子系统数、粒子上限之和、灯数、用手绘图的粒子系统数、调用耗时与两帧采样。</summary>
        private sealed class BestiaryFxAShot
        {
            internal int Bursts, Particles, Lights, HandDrawn;
            internal double SpawnMs;
            internal BestiaryFxStyle Style;
            internal BestiaryFxAFrame Before, Peak;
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

        /// <summary>帧末采一帧：遮挡层没收掉就等（最多 2 秒），截屏后隔 BestiaryFxAStride 采样、马上销毁整张截图。</summary>
        private IEnumerator BestiaryFxACapture(BestiaryFxAFrame frame)
        {
            string blocking = null;
            float until = Time.realtimeSinceStartup + 2f;
            while (!EnsureAutotestOverlaysHidden(out blocking) && Time.realtimeSinceStartup < until) yield return null;
            if (blocking != null) { frame.Error = "overlay_visible:" + blocking; yield break; }
            yield return new WaitForEndOfFrame();
            Texture2D texture = null;
            try
            {
                texture = ScreenCapture.CaptureScreenshotAsTexture();
                Color32[] pixels = texture.GetPixels32();
                int w = texture.width / BestiaryFxAStride, h = texture.height / BestiaryFxAStride;
                var rgb = new byte[w * h * 3];
                for (int y = 0; y < h; y++)
                {
                    int row = y * BestiaryFxAStride * texture.width;
                    for (int x = 0; x < w; x++)
                    {
                        Color32 c = pixels[row + x * BestiaryFxAStride];
                        int k = (y * w + x) * 3;
                        rgb[k] = c.r;
                        rgb[k + 1] = c.g;
                        rgb[k + 2] = c.b;
                    }
                }
                frame.Rgb = rgb;
            }
            catch (Exception e)
            {
                frame.Error = "capture_failed:" + e.GetType().Name;
            }
            finally
            {
                if (texture != null) UnityEngine.Object.Destroy(texture);
            }
        }

        /// <summary>fxa_fx:&lt;特效 id&gt;[:&lt;风格&gt;]：采起手前一帧，在主角前方演一次并计时，同一帧前后比对新出现的粒子与灯，数手绘图。</summary>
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
            var before = new BestiaryFxAFrame();
            yield return BestiaryFxACapture(before);
            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null) { AutotestFail(record, label, "no_player", null, true); yield break; }
            Vector3 forward = player.transform.forward;
            forward.y = 0f;
            forward = forward.sqrMagnitude > 0.01f ? forward.normalized : Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            Vector3 at = player.transform.position + forward * BestiaryFxAAhead;
            var systems = new HashSet<int>();
            foreach (ParticleSystem ps in UnityEngine.Object.FindObjectsOfType<ParticleSystem>())
                if (ps != null) systems.Add(ps.GetInstanceID());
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
            var shot = new BestiaryFxAShot { Style = style, SpawnMs = watch.Elapsed.TotalMilliseconds, Before = before };
            foreach (ParticleSystem ps in UnityEngine.Object.FindObjectsOfType<ParticleSystem>())
            {
                if (ps == null || systems.Contains(ps.GetInstanceID())) continue;
                shot.Bursts++;
                shot.Particles += ps.main.maxParticles;
                ParticleSystemRenderer r = ps.GetComponent<ParticleSystemRenderer>();
                Material m = r != null ? r.sharedMaterial : null;
                Texture tex = m != null ? m.mainTexture : null;
                if (tex != null && atlas.Contains(tex.GetInstanceID())) shot.HandDrawn++;
            }
            foreach (Light light in UnityEngine.Object.FindObjectsOfType<Light>())
                if (light != null && !lights.Contains(light.GetInstanceID())) shot.Lights++;
            _bestiaryFxA[id] = shot;
            record.Notes.Add("fxa_fx:" + id + ",style=" + style + ",bursts=" + shot.Bursts + ",particles=" + shot.Particles + ",lights=" + shot.Lights
                + ",hand_drawn=" + shot.HandDrawn + ",spawn_ms=" + shot.SpawnMs.ToString("0.###") + ",before=" + (before.Rgb != null ? "ok" : before.Error));
            yield return WaitAutotestReal(0.05f);
        }

        /// <summary>fxa_peak:&lt;特效 id&gt;：紧跟「峰」那张截图再采一帧，留给断言与起手前那帧比。</summary>
        private IEnumerator BestiaryFxAPeak(F3AutotestStepRecord record, string id)
        {
            string label = "action:fxa_peak:" + id, gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            BestiaryFxAShot shot;
            if (!ReferenceEquals(_bestiaryFxARun, _autotest) || !_bestiaryFxA.TryGetValue(id, out shot))
            {
                AutotestFail(record, label, "fx_not_played", id, true);
                yield break;
            }
            var peak = new BestiaryFxAFrame();
            yield return BestiaryFxACapture(peak);
            shot.Peak = peak;
            record.Notes.Add("fxa_peak:" + id + "," + (peak.Rgb != null ? "samples=" + peak.Rgb.Length / 3 : peak.Error));
        }

        /// <summary>EvaluateBestiaryAutotestAssert 转进来的 FX-A 断言。</summary>
        private F3AutotestAssertion EvaluateBestiaryFxAAssert(string label, string[] args)
        {
            return BestiaryFxAAssertFx(label, Arg(args, 1));
        }

        /// <summary>fxa_fx:&lt;特效 id&gt;：预算、手绘图、调用耗时与像素探针（见文件头）。</summary>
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
            string pixel, pixelMetrics, pixelReason;
            if (shot.Peak == null)
            {
                pixel = "SKIP";
                pixelMetrics = "mode=fx_frame,peak=not_sampled";
                pixelReason = "fx_peak_not_sampled";
            }
            else
            {
                pixel = F3AutotestJudges.JudgeFxFrame(shot.Before != null ? shot.Before.Rgb : null, shot.Peak.Rgb, BestiaryFxAChangedMin, BestiaryFxABrightMax,
                    BestiaryFxAForbiddenMax, out pixelMetrics, out pixelReason);
                if (pixel == "SKIP")
                {
                    string error = shot.Before != null && shot.Before.Error != null ? shot.Before.Error : shot.Peak.Error;
                    if (error != null) pixelReason = error;
                }
            }
            string metrics = "fx=" + id + ",style=" + shot.Style + ",bursts=" + shot.Bursts + ",particles=" + shot.Particles + "(max " + budget.Particles
                + "),lights=" + shot.Lights + "(max " + budget.Lights + "),hand_drawn=" + shot.HandDrawn + (procedural ? "(not required)" : "(min 1)")
                + ",spawn_ms=" + shot.SpawnMs.ToString("0.###") + "(max " + BestiaryFxAFrameMs.ToString("0.#") + ")," + pixelMetrics;
            string why = shot.Bursts == 0 ? "fx_no_burst"
                : shot.Particles > budget.Particles ? "fx_over_particle_budget"
                : shot.Lights > budget.Lights ? "fx_over_light_budget"
                : !procedural && shot.HandDrawn == 0 ? "fx_no_hand_drawn_texture"
                : shot.SpawnMs > BestiaryFxAFrameMs ? "fx_spawn_over_frame_budget"
                : pixel == "FAIL" ? pixelReason : null;
            if (why == null && pixel == "SKIP") return AutotestAssertion(label, "SKIP", pixelReason, metrics);
            return AutotestBool(label, why == null, why, metrics);
        }
    }
}
#endif
