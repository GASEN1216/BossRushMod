using System;
using System.Collections.Generic;
using Duckov.UI;
using Duckov.Scenes;
using ItemStatsSystem;
using UnityEngine;

namespace BossRush
{
    // 一次出击只认一个场。沿途不查询场景树，路线在开局从已登记的可达位置选定。
    internal sealed class StormEyeJourney : IDisposable
    {
        private sealed class Eye
        {
            internal readonly Vector3[] Route = new Vector3[StormEyeRules.Points];
            internal Vector3 Center;
            internal Transform Wagon;
            internal BestiaryFxStormEye Visual;
            internal int Pin, NextPin, Stop = -1, Food;
            internal bool Greater, Tied, Fixed, Ended, Roof;
            internal float Radius { get { return StormEyeRules.Radius(StormEyeRules.Tier(Food), Greater); } }
            internal bool Covers(Vector3 at)
            {
                if (Ended || Mathf.Abs(at.y - Center.y) > 12f) return false;
                if (Roof)
                {
                    if (!AtRoof(at)) return false;
                    at = MyriadWorld.NearestCopy(at, Center);
                }
                float x = at.x - Center.x, z = at.z - Center.z;
                return x * x + z * z <= Radius * Radius;
            }
        }

        private static StormEyeJourney active;
        private readonly BestiaryRaid raid;
        private readonly Action<Vector3> crystallize;
        private readonly Eye[] eyes;
        private readonly bool roof;
        private readonly float began, duration;
        private float nextTick, nextCrystal;
        private Item kite;
        private Eye tether;
        private bool spent, cleared;
        internal bool Full { get; private set; }
        internal bool WasTethered { get { return spent; } }
        internal static bool Tethered { get { return active != null && active.tether != null; } }

        // 只落在檐上。上下层相差 12 米，不能沿用其他图的 12 米容差。
        private static bool AtRoof(Vector3 at)
        {
            return Mathf.Abs(at.y - MyriadWorld.Height(MyriadDeck.Eaves)) < 6f;
        }

        private static Vector3 RoofStop(Vector3 at)
        {
            at.y = MyriadWorld.Height(MyriadDeck.Eaves);
            return at;
        }

        internal StormEyeJourney(BestiaryRaid raid, BestiaryHabitats habitats, BestiaryRoster roster,
            CharacterMainControl player, BestiaryWeather weather, float now, Action<Vector3> plant)
        {
            this.raid = raid;
            roof = raid.Biome.Id == "Myriad";
            crystallize = plant;
            began = now;
            duration = weather == BestiaryWeather.Wet ? StormEyeRules.RainSeconds : StormEyeRules.ClearSeconds;
            nextCrystal = now + 22f;
            Vector3 dam;
            bool anchor = StormEyeRails.TryGetDamAnchor(out dam);
            bool greater = anchor || raid.Biome.Id == StormSurgeRuntime.TodayEyeId();
            var route = new List<Vector3>(16);
            for (int i = 0; i < habitats.Count; i++)
            {
                var nest = habitats.Center(i);
                if (!roof || AtRoof(nest)) route.Add(roof ? RoofStop(nest) : nest);
            }
            if (raid.Biome.Id == "Moonwatch")
            {
                foreach (var h in raid.Biome.Haunts) route.Add(new Vector3(h.X, h.Y, h.Z));
                route.Add(new Vector3(-5.5f, 3.15f, -408f));
                route.Add(dam);
            }
            else if (roof)
            {
                // 取已注册的真实屋顶和窝，禁止沿守备队位置把风眼引向鼓楼或廊间。
                foreach (var h in raid.Biome.Haunts)
                    if (AtRoof(new Vector3(h.X, h.Y, h.Z))) route.Add(RoofStop(new Vector3(h.X, h.Y, h.Z)));
            }
            else for (int i = 0; i < roster.Officials.Count; i++)
            {
                var c = roster.Officials[i];
                if (c != null && StormSurgeBuff.IsHead(c)) route.Add(c.transform.position);
            }
            Vector3 lair = raid.Lairs.Center(0);
            if (roof) lair = AtRoof(lair) ? RoofStop(lair) : Vector3.zero;
            if (lair != Vector3.zero) route.Add(lair);
            for (int i = 0; !roof && raid.Biome.Id != "Moonwatch" && i < roster.Points.Count && route.Count < 8; i++) route.Add(roster.Points[i].Position);
            // 避免从追踪者坐标重规划。没有登记点的访客图只在开场读一次出生点。
            if (route.Count == 0) route.Add(roof ? RoofStop(Vector3.zero) : player.transform.position);
            Eye primary = new Eye { Greater = greater, Roof = roof };
            if (anchor) primary.Route[0] = dam;
            bool station = true;
            if (raid.Biome.Id == "LastShift") primary.Route[1] = new Vector3(-9f, 0f, -47f);
            else if (raid.Biome.Id == "Tidegate") primary.Route[1] = new Vector3(4f, -1.22f, -50f);
            else if (raid.Biome.Id == "SkyIsland") primary.Route[1] = new Vector3(35f, 18f, 31f);
            else station = false;
            primary.Route[2] = lair;
            StormEyeRules.Route(primary.Route, route, raid.Seed, anchor, station, lair != Vector3.zero && !anchor,
                (a, b) => ((roof ? MyriadWorld.NearestCopy(a, b) : a) - b).sqrMagnitude);
            primary.Center = primary.Route[0];
            eyes = new Eye[weather == BestiaryWeather.Storm ? 2 : 1];
            eyes[0] = primary;
            if (eyes.Length == 2)
            {
                Eye other = eyes[1] = new Eye { Roof = roof };
                for (int i = 0; i < other.Route.Length; i++) other.Route[i] = primary.Route[other.Route.Length - 1 - i];
                other.Center = other.Route[0];
            }
            if (active != null) active.Dispose();
            active = this;
        }

        private Eye Locate(Vector3 at)
        {
            // 两股风从相反方向经过同一位置时，按大风眼结算，避免受路线次序影响。
            Eye match = null;
            for (int i = 0; i < eyes.Length; i++)
            {
                Eye eye = eyes[i];
                if (!eye.Covers(at)) continue;
                if (eye.Greater) return eye;
                match = eye;
            }
            return match;
        }

        internal static bool Contains(Vector3 at) { return active != null && active.Locate(at) != null; }
        internal static ulong RooftopEyes(MyriadWorld world)
        {
            if (active == null || !active.roof || active.cleared || !MyriadWorld.OnRoof || world != MyriadWorld.Visit) return 0;
            ulong mask = 0;
            foreach (var eye in active.eyes)
            {
                if (eye.Ended) continue;
                var room = world.Find(MyriadDeck.Eaves, eye.Center);
                if (room != null) mask |= 1UL << room.Id;
            }
            return mask;
        }
        internal static bool GreaterAt(Vector3 at)
        {
            Eye e = active != null ? active.Locate(at) : null;
            return e != null && e.Greater;
        }

        internal static bool CanUse(Item item, CharacterMainControl main)
        {
            var field = active;
            if (main == null || item == null || field == null || field.cleared || field.raid.Level != LevelManager.Instance) return false;
            if (field.roof && (!MyriadWorld.OnRoof || !AtRoof(main.transform.position))) return false;
            if (field.tether != null) return ReferenceEquals(field.kite, item);
            return !field.spent && field.Locate(main.transform.position) != null;
        }

        internal static void Use(Item item, CharacterMainControl main)
        {
            if (!CanUse(item, main)) return;
            var field = active;
            var at = main.transform.position;
            if (field.tether == null)
            {
                field.spent = true;
                field.kite = item;
                LevelManager.OnEvacuated += field.Evacuated;
                field.tether = field.Locate(at);
                field.tether.Tied = true;
                field.RemoveNext(field.tether);
                NotificationText.Push(L10n.T("线系好了。再用一次，风眼就停在这里。", "Tethered. Use the kite again to anchor the eye."));
                return;
            }
            Eye eye = field.tether;
            eye.Fixed = true;
            eye.Tied = false;
            eye.Wagon = eye.Greater ? StormEyeRails.CarAt(at) : null;
            eye.Center = eye.Wagon != null ? eye.Wagon.position : field.roof ? RoofStop(at) : at;
            field.Consume();
            NotificationText.Push(eye.Wagon != null ? L10n.T("风眼随车走。", "The wagon tows the eye.") : L10n.T("风眼钉好了。", "Eye anchored."));
        }

        private void Evacuated(EvacuationInfo info)
        {
            BeforeDeparture(LevelManager.Instance);
        }

        // 官方撤离可以先存背包，再卸载地图。切图、阵亡也要赶在角色快照和掉箱前收线。
        internal static void BeforeDeparture(LevelManager level)
        {
            StormEyeJourney field = active;
            if (field == null || field.tether == null || level == null || level != LevelManager.Instance || field.raid.Level != level) return;
            field.tether.Tied = false;
            field.tether.Fixed = true;
            try { field.Consume(); }
            catch (Exception error) { Debug.LogWarning(BestiaryData.LogPrefix + "离场收线失败 " + error.Message); }
        }

        private void Consume()
        {
            if (tether != null) LevelManager.OnEvacuated -= Evacuated;
            Item item = kite;
            kite = null;
            tether = null;
            if (item != null && !item.IsBeingDestroyed) item.DestroyTree();
        }

        internal void Feed(Vector3 at)
        {
            Eye eye = Locate(at);
            if (eye == null || eye.Food >= 6) return;
            eye.Food++;
            if (eye.Food == 6)
            {
                eye.Greater = true;
                Full = true;
                NotificationText.Push(L10n.T("风眼已满。听，有东西在回应。", "The eye is full. Something answers."));
            }
        }

        // 只影响跨越风墙的直射，保留持续伤害、范围伤害与近身攻击的原始结算。
        internal static void ApplyWindWall(DamageReceiver receiver, ref DamageInfo hit)
        {
            if (active == null || receiver == null || hit.fromWeaponItemID <= 0 || hit.isFromBuffOrEffect ||
                hit.isExplosion || !(hit.damageValue > 0f) || hit.fromCharacter == null || receiver.health == null) return;
            CharacterMainControl victim = receiver.health.TryGetCharacter();
            if (victim == null) return;
            Vector3 a = hit.fromCharacter.transform.position, b = victim.transform.position;
            if ((a - b).sqrMagnitude <= 25f) return;
            ItemMetaData weapon = ItemAssetsCollection.GetMetaData(hit.fromWeaponItemID);
            if (weapon.id <= 0 || weapon.tags == null) return;
            bool gun = false;
            for (int t = 0; t < weapon.tags.Length; t++)
                if (weapon.tags[t] != null && weapon.tags[t].name == "Gun") { gun = true; break; }
            if (!gun) return;
            for (int i = 0; i < active.eyes.Length; i++)
            {
                Eye eye = active.eyes[i];
                if (eye.Covers(a) == eye.Covers(b)) continue;
                hit.damageValue *= StormEyeRules.WallFactor;
                return;
            }
        }

        internal void Tick(float now, CharacterMainControl player)
        {
            if (cleared || now < nextTick) return;
            nextTick = now + 0.25f;
            float progress;
            int index = StormEyeRules.Segment(now - began, duration, out progress);
            if (player == null || player.Health == null || player.Health.IsDead ||
                raid.Level != LevelManager.Instance) { Dispose(); return; }
            if (index < 0) { EndJourney(true); return; }
            if (tether != null && (kite == null || kite.IsBeingDestroyed || kite.GetRoot() != player.CharacterItem))
            {
                tether.Tied = false;
                tether.Fixed = true;
                Consume();
            }
            Vector3 main = player.transform.position;
            bool present = !roof || MyriadWorld.OnRoof && AtRoof(main);
            int scene = player.gameObject.scene.buildIndex;
            bool plant = now >= nextCrystal;
            if (plant) nextCrystal = now + 45f;
            for (int i = 0; i < eyes.Length; i++)
            {
                Eye e = eyes[i];
                if (e.Ended) continue;
                int next = Mathf.Min(index + 1, e.Route.Length - 1);
                if (roof) e.Center = MyriadWorld.NearestCopy(e.Center, main);
                if (e.Tied)
                {
                    if (present) e.Center = Vector3.MoveTowards(e.Center, roof ? RoofStop(main) : main, 3.5f);
                }
                else if (e.Fixed)
                {
                    if (e.Wagon != null && e.Wagon.gameObject.activeInHierarchy) e.Center = e.Wagon.position;
                    else e.Wagon = null;
                }
                else if (roof)
                {
                    Vector3 start = e.Route[index], end = MyriadWorld.NearestCopy(e.Route[next], start);
                    e.Center = MyriadWorld.NearestCopy(Vector3.Lerp(start, end, progress), main);
                }
                else e.Center = Vector3.Lerp(e.Route[index], e.Route[next], progress);
                if (!present)
                {
                    // 寿命与路线照常前进。下层绝不显示空中的风墙，也不拖着岚鸢跟人下井。
                    if (e.Visual != null && e.Visual.gameObject.activeSelf) e.Visual.gameObject.SetActive(false);
                    if (e.Pin != 0) { raid.Pins.Remove(e.Pin); e.Pin = 0; }
                    RemoveNext(e);
                    e.Stop = -1;
                    continue;
                }
                if (e.Pin == 0) e.Pin = raid.Pins.PinAt(e.Center, scene, BestiaryLocalization.PinRouteEye, BestiaryPinStyle.Storm);
                else raid.Pins.MoveEye(e.Pin, e.Center);
                if (index != e.Stop)
                {
                    e.Stop = index;
                    RemoveNext(e);
                    if (!e.Tied && !e.Fixed && index != next)
                        e.NextPin = raid.Pins.PinAt(e.Route[next], scene, BestiaryLocalization.PinRouteNext, BestiaryPinStyle.Rare);
                }
                if (plant) crystallize(e.Center);
                if (e.Visual == null) e.Visual = BestiaryFxStormEye.Create();
                if (roof && e.Visual != null && !e.Visual.gameObject.activeSelf) e.Visual.gameObject.SetActive(true);
                if (e.Visual != null) e.Visual.Move(e.Center, e.Radius, e.Greater, e.Tied, e.Fixed, player.transform);
            }
            if (!present) return;
            if (tether != null && eyes.Length == 2)
            {
                Eye other = tether == eyes[0] ? eyes[1] : eyes[0];
                Vector3 near = roof ? MyriadWorld.NearestCopy(other.Center, tether.Center) : other.Center;
                if (!other.Ended && (near - tether.Center).sqrMagnitude < 81f)
                {
                    tether.Greater = true;
                    tether.Food = Mathf.Min(6, tether.Food + other.Food);
                    Full |= tether.Food >= 6;
                    End(other);
                    NotificationText.Push(L10n.T("两股风合成了大风眼。", "The winds have merged into a greater eye."));
                }
            }
            Eye lead = EyeNear(main);
            StormEyeRails.Tick(lead.Center, lead.Radius, lead.Greater);
            if (raid.Biome.Id == "SkyIsland") lead = EyeNear(StormEyeIslands.WindBridge);
            else if (raid.Biome.Id == "Tidegate") lead = EyeNear(StormEyeIslands.Shipwreck);
            StormEyeIslands.Tick(lead.Center, lead.Radius, lead.Greater);
        }

        // 暴风时两眼都能长大。按覆盖目标的余量选一次，远方那股风不能收掉脚下的桥。
        private Eye EyeNear(Vector3 at)
        {
            Eye first = eyes[0];
            if (eyes.Length == 1 || eyes[1].Ended) return first;
            Eye second = eyes[1];
            if (first.Ended) return second;
            if (!first.Greater) return second.Greater ? second : first;
            if (!second.Greater) return first;
            Vector3 a = at - first.Center, b = at - second.Center;
            a.y = b.y = 0f;
            return a.magnitude - first.Radius <= b.magnitude - second.Radius ? first : second;
        }

        private void RemoveNext(Eye e)
        {
            if (e.NextPin != 0) raid.Pins.Remove(e.NextPin);
            e.NextPin = 0;
        }
        private void End(Eye e)
        {
            e.Ended = true;
            RemoveNext(e);
            if (e.Pin != 0) raid.Pins.Remove(e.Pin);
            e.Pin = 0;
            if (e.Visual != null) UnityEngine.Object.Destroy(e.Visual.gameObject);
        }
        public void Dispose() { EndJourney(false); }

        private void EndJourney(bool expired)
        {
            if (cleared) return;
            cleared = true;
            for (int i = 0; i < eyes.Length; i++) End(eyes[i]);
            if (!ReferenceEquals(active, this)) return;
            active = null;
            StormEyeRails.Clear();
            // 自然消散时给玩家留出返回岸边的时间。出击结束则立即收桥、恢复潮位。
            try
            {
                if (expired) StormEyeIslands.Clear();
                else StormEyeIslands.EndRaid();
            }
            finally { Consume(); }
        }
    }
}
