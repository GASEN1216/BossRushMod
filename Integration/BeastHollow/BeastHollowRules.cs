// ============================================================================
// BeastHollowRules.cs - 百兽厅的几条规矩：什么算去过、哪一段坏了不连累别的、横幅和说话不撞在一起
// ============================================================================
// 不碰 Unity，离线回归 tests/fixtures/BeastHollowRules 直接编这一份来跑。
// ============================================================================

using System;

namespace BossRush
{
    /// <summary>这一趟去成了没有。人真的站进厅里才算；搭到一半缺了东西是没去成，切图、倒下是中断，三样各说各的。</summary>
    internal sealed class HollowVisit
    {
        internal const string BuildFailed = "build_failed";
        private readonly Action arrived, returned, missed;
        private bool ended;
        internal bool Arrived { get; private set; }

        internal HollowVisit(Action arrived, Action returned, Action missed)
        {
            this.arrived = arrived;
            this.returned = returned;
            this.missed = missed;
        }

        /// <summary>人已经站进厅里、画面还黑着时叫一次。</summary>
        internal void Arrive()
        {
            if (Arrived || ended) return;
            Arrived = true;
            if (arrived != null) arrived();
        }

        /// <summary>收场时叫一次。</summary>
        internal void End(string reason)
        {
            if (ended) return;
            ended = true;
            Action last = Arrived ? returned : reason == BuildFailed ? missed : null;
            if (last != null) last();
        }
    }

    /// <summary>每帧挨着跑的几段。哪一段抛了异常就停掉那一段、记一笔，别的照跑。</summary>
    internal sealed class HollowSteps
    {
        private readonly string[] names;
        private readonly Action[] steps;
        private readonly bool[] halted;
        private readonly Action<string, Exception> report;

        internal HollowSteps(string[] names, Action[] steps, Action<string, Exception> report)
        {
            if (names.Length != steps.Length) throw new ArgumentException("名字和步骤对不上");
            this.names = names;
            this.steps = steps;
            this.report = report;
            halted = new bool[steps.Length];
        }

        internal bool Halted(int i) { return halted[i]; }

        /// <summary>跑一段；停掉了或这次抛了返回 false。</summary>
        internal bool Run(int i)
        {
            if (halted[i]) return false;
            try
            {
                steps[i]();
                return true;
            }
            catch (Exception e)
            {
                halted[i] = true;
                report(names[i], e);
                return false;
            }
        }
    }

    /// <summary>画面上方一次只有一句：地名横幅和考古学家的话，谁先出来，另一个等它完。</summary>
    internal sealed class HollowVoice
    {
        private float until = float.MinValue;
        private int open;
        /// <summary>他有一句气泡还挂着。</summary>
        internal bool Talking { get { return open > 0; } }
        internal bool Quiet(float now) { return open == 0 && now >= until; }
        internal void Speak(float now, float seconds) { until = Math.Max(until, now + seconds); }
        /// <summary>气泡说多久估不准：一个字至少占一帧，机器慢一句就拖长。开口记一笔，收了再还，另留半秒给它淡出。</summary>
        internal void Begin() { open++; }
        internal void End(float now) { open--; Speak(now, 0.5f); }
    }
}
