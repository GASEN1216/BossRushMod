using System;
using System.Collections.Generic;
using UnityEngine;
using Role = BossRush.MoonwatchCombatTuning.Role;

namespace BossRush
{
    internal sealed partial class MoonwatchSession
    {
        private readonly Dictionary<string, Post> chiefs = new Dictionary<string, Post>();
        internal bool OpenedUnseen { get { return noTracks; } }
        internal bool TookUntouched { get { return tookTreasure; } }
        internal bool PaidProtection { get { return paidOnce; } }
        private bool kilnAtStart, kilnOpen;
        private int shift;

        private void PrepareValley()
        {
            shift = rng.Next(2) == 0 ? 2 : -2;
            // 每趟只抽一次。白头翁后来拉杆只改变窑火，不重排守备或启动破碎机。
            kilnAtStart = rng.Next(100) < 40;
            kilnOpen = kilnAtStart;
            int original = posts.Count;
            for (int i = 0; i < original; i++)
            {
                Post p = posts[i];
                if (p.Boss != null) { chiefs.Add(p.Id, p); continue; }
                int field;
                if (!p.Id.StartsWith("field-", StringComparison.Ordinal) || !int.TryParse(p.Id.Substring(6), out field)) continue;
                if (field >= 27 && field <= 35) p.Role = Role.Ash;
                else if (field >= 60 && field <= 66) p.Role = Role.Poacher;
                else if (field >= 118 && field <= 122) p.Role = Role.VisitorGuard;
                else if (field >= 142 && field <= 150) p.Role = Role.Observatory;
                else continue;
                p.Field = field;
                int total = GroupSize(field);
                for (int j = 1; j < total; j++) AddWatch(p.Id + "_" + j, p.Home, p.Role, field, j);
            }
            for (int i = 0; i < 4; i++)
                for (int j = 0; j < 2; j++)
                    AddWatch("museum_" + i + "_" + j, new Vector3(407, 9.54f, -253 + i * 14),
                        Role.Museum, 123, j + 1);
            int back = rng.Next(3);
            for (int i = 0; i < back; i++)
                AddWatch("security_" + i, new Vector3(431, 9.54f, -253), Role.Museum, 124, i + 1);
            BindValleyDevices();
        }

        private int GroupSize(int field)
        {
            int more = Event == MoonwatchEvent.Moon ? 2 : 0;
            switch (field)
            {
                case 27: case 30: case 120: case 121: case 145: case 146: case 147: case 149: return 2;
                case 29: return kilnAtStart ? 4 : 3;
                case 31: case 142: return 3;
                case 33: return rng.Next(3,5) - (kilnAtStart ? 1 : 0);
                case 34: case 64: case 150: return rng.Next(2,4);
                case 35: case 66: return rng.Next(1,3);
                case 60: return 5;
                case 61: return rng.Next(3,5) + shift;
                case 62: return rng.Next(3,5) - shift;
                case 118: return 4;
                case 119: return 2;
                case 122: return rng.Next(2,5);
                case 143: return rng.Next(3,5) + more;
                case 144: return rng.Next(5,8) + more;
                case 148: return rng.Next(3,6);
                default: return 1;
            }
        }

        private void AddWatch(string id, Vector3 at, Role job, int group, int index)
        {
            for (int j = 0; j < 16; j++)
            {
                float angle = index * 2.4f + j * .8f;
                var offset = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * (1.55f + .36f * (j / 2));
                Vector3 floor;
                if (!TryLanding("main", at + offset, out floor)) continue;
                bool free = true;
                foreach (var p in posts)
                    if ((floor - p.Home).sqrMagnitude < 1.5f) { free = false; break; }
                if (!free) continue;
                RegisterPost(new Post { Id = id, Field = group, Region = "main", Role = job, Home = floor });
                return;
            }
            ModBehaviour.DevLog("[Moonwatch] 岗位附近找不到空位 " + id);
        }

        private static string PatrolSource(Post p)
        {
            switch (p.Field)
            {
                case 27: case 30: case 65: case 118: case 146: case 147: return "EnemyPreset_Scav_low_ak74";
                case 31: case 32: case 33: case 35: case 60: case 62: case 63: case 66:
                case 119: case 121: case 122: return "EnemyPreset_Scav_low";
                case 34: return p.Id == "field-34" ? "EnemyPreset_Scav_Melee" : "EnemyPreset_Scav";
                default: return null;
            }
        }

        private void Rouse(Post p)
        {
            if (!p.Napping) return;
            p.Napping = false;
            Wake(p);
            if (p.Alive) MoonwatchRuntimeModule.Gear?.Tools.Hold(p.Actor, 1.5f, true);
        }

        private void Rally(Role role, Vector3 point, int count, float stay)
        {
            var ready = posts.FindAll(p => p.Role == role && !p.Dead && !p.Recalled && !p.Busy &&
                !p.Siege && p.March == null && (!p.Issued || p.Alive && !p.AI.searchedEnemy));
            ready.Sort((a, b) => (a.Home - point).sqrMagnitude.CompareTo((b.Home - point).sqrMagnitude));
            for (int i = 0; i < count && i < ready.Count; i++)
            {
                Post p = ready[i];
                if (p.Sleeping) SetSleep(p, false);
                Rouse(p);
                p.Recalled = true;
                p.March = new Route { Id = "duty", Points = new[] { point + Vector3.right * (i % 3 - 1) }, Wait = new float[1] };
                p.SearchEnds = elapsed + stay;
            }
        }
    }
}
