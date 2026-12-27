using System;
using ItemStatsSystem;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// 钻进高秆庄稼、茶垄和芦苇里藏身：脚下是高秆格、没在跑、刚才没开枪，敌人要走得很近才看得见主角。
    /// 只在主角的 VisableDistanceFactor 上挂一条乘算修饰（官方 AIMainBrain.DoSearch 用它乘搜敌距离，1.5 m 内照样看见），
    /// 不改任何 AI 的参数；跑起来、开枪、出了丛子立刻摘。退图时摘掉并退订。
    /// </summary>
    internal sealed class MoonwatchHide : IDisposable
    {
        /// <summary>藏好之后被看见的距离剩多少。守卫视距多在 18–26 m，乘完约 6–9 m。</summary>
        internal const float Seen = .35f;
        /// <summary>进丛子后站稳的时间，和开过枪以后重新藏住的时间。</summary>
        internal const float Settle = .5f, Exposed = 3f;
        /// <summary>在丛子里每走这么远沙沙响一声。</summary>
        private const float Rustle = 1.5f;

        private readonly CharacterMainControl player;
        private readonly MoonwatchGear.Adjustment sight = new MoonwatchGear.Adjustment();
        private float ready;
        private Vector3 lastStep;
        private bool inside, disposed;

        /// <summary>乘在本图自带的岗哨目视距离上（那套不走官方搜敌）。</summary>
        internal float Factor { get; private set; }
        internal bool Hidden { get { return Factor < 1f; } }

        internal MoonwatchHide(CharacterMainControl who)
        {
            Factor = 1f;
            player = who;
            player.OnShootEvent += Fired;
        }

        private void Fired(DuckovItemAgent weapon) { ready = Mathf.Max(ready, Time.time + Exposed); }

        /// <returns>这一帧踩响了叶子。</returns>
        internal bool Tick(bool covered)
        {
            Vector3 at = player.transform.position;
            if (covered && !inside) { ready = Mathf.Max(ready, Time.time + Settle); lastStep = at; }
            inside = covered;
            bool hidden = covered && !player.Running && Time.time >= ready;
            if (hidden != Hidden)
            {
                Factor = hidden ? Seen : 1f;
                sight.Apply(player.CharacterItem, "VisableDistanceFactor", Seen - 1f, hidden);
            }
            if (!covered || (at - lastStep).sqrMagnitude < Rustle * Rustle) return false;
            lastStep = at;
            return true;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            Factor = 1f;
            sight.Remove();
            if (player) player.OnShootEvent -= Fired;
        }
    }
}
