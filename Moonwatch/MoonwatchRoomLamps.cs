using System;
using System.Collections.Generic;
using UnityEngine;
using Room = BossRush.MoonwatchRoomTable.Room;

namespace BossRush
{
    /// <summary>
    /// 主图屋里的灯（灯位在 <see cref="MoonwatchRoomTable"/>）：走进哪一间，哪一间慢慢亮起来，出门再暗掉。
    /// 外头的太阳和月光进不了屋，没有这几盏灯，屋里日夜都是一片灰蓝，墙和地分不开。
    /// 坝区的楼跟主闸走：没合闸只有电池灯那点亮，合了闸才全亮；停电和放映时整间不亮。
    /// </summary>
    internal sealed class MoonwatchRoomLamps : IDisposable
    {
        private const float FadeSeconds = .4f, OnBattery = .5f, NightLift = .2f;
        /// <summary>一屏的半对角线加余量；长屋子那一头的灯画面里看不到，不点。</summary>
        private const float ViewReach = 26f, StoreyHeight = 1.6f;

        private sealed class Lit
        {
            internal int Row;
            internal MoonwatchGlow[] Lamps;
            internal float Share, Target;
        }

        private readonly List<Lit> lit = new List<Lit>(2);
        private readonly MoonwatchWorld world;
        private readonly Transform root;
        private Vector3 eye;

        internal MoonwatchRoomLamps(MoonwatchWorld owner, Transform parent)
        {
            world = owner;
            root = parent;
        }

        /// <summary>分区灯光刷新时调用（换层当帧，平时每 0.25 秒一次）。<paramref name="open"/> 为假：在副图里、停着电或正在放映。</summary>
        internal void Enter(Vector3 at, bool open, bool powered, float night)
        {
            eye = at;
            foreach (var one in lit) one.Target = 0f;
            int here = open ? Find(at) : -1;
            if (here < 0) return;
            Room room = MoonwatchRoomTable.Rows[here];
            Lit mine = null;
            foreach (var one in lit) if (one.Row == here) mine = one;
            if (mine == null)
            {
                mine = new Lit { Row = here, Lamps = new MoonwatchGlow[room.Lamps.Length] };
                for (int i = 0; i < room.Lamps.Length; i++)
                    mine.Lamps[i] = new MoonwatchGlow(world, root, "MoonwatchRoomLamp",
                        new Vector3(room.Lamps[i].x, room.Floor + MoonwatchRoomTable.Height, room.Lamps[i].y), room.Radius);
                lit.Add(mine);
            }
            mine.Target = (room.Mains && !powered ? OnBattery : 1f) * (1f + NightLift * night);
        }

        private int Find(Vector3 at)
        {
            var rows = MoonwatchRoomTable.Rows;
            for (int i = 0; i < rows.Length; i++)
                if (at.x >= rows[i].West && at.x <= rows[i].East && at.z >= rows[i].South && at.z <= rows[i].North &&
                    Mathf.Abs(at.y - rows[i].Floor) < StoreyHeight && (!rows[i].Roofed || world.Sheltered(at))) return i;
            return -1;
        }

        /// <summary>每帧调用：只碰亮着的那一两间，没有就直接返回。</summary>
        internal void Tick(float step)
        {
            for (int i = lit.Count - 1; i >= 0; i--)
            {
                Lit one = lit[i];
                one.Share = Mathf.MoveTowards(one.Share, one.Target, step / FadeSeconds);
                if (one.Share <= 0f && one.Target <= 0f)
                {
                    foreach (var lamp in one.Lamps) lamp.Dispose();
                    lit.RemoveAt(i);
                    continue;
                }
                Room room = MoonwatchRoomTable.Rows[one.Row];
                float reach = ViewReach + room.Radius;
                for (int k = 0; k < one.Lamps.Length; k++)
                {
                    float x = room.Lamps[k].x - eye.x, z = room.Lamps[k].y - eye.z;
                    if (x * x + z * z > reach * reach) one.Lamps[k].Hide();
                    else one.Lamps[k].Set(room.Rgb * one.Share);
                }
            }
        }

        /// <summary>只读诊断：隔离实机用文字核对。</summary>
        internal string Describe()
        {
            string text = "rooms=" + lit.Count;
            foreach (var one in lit) text += " " + MoonwatchRoomTable.Rows[one.Row].Id + ":" + one.Lamps.Length + "x" + one.Share.ToString("F2");
            return text;
        }

        public void Dispose()
        {
            foreach (var one in lit)
                foreach (var lamp in one.Lamps) lamp.Dispose();
            lit.Clear();
        }
    }
}
