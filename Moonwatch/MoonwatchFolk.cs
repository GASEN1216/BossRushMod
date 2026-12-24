using System;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// 三件串在野外小事上的委托：替山货郎供三座土地庙、藏在高秆丛里替灰鼠听三段闲话、夜里替老板娘点亮景区五盏月亮灯。
    /// 供过哪座、听过哪段、点过哪盏都进 MoonwatchZones，分几趟做也算数。敌人的闲话不接委托也听得见。
    /// </summary>
    internal sealed partial class MoonwatchSession
    {
        private const int ShrineErrand = 17, GossipErrand = 18, LampErrand = 19;
        private const int ShrinesWanted = 3, GossipWanted = 3;
        /// <summary>离多近听得见、要听多久、两段之间歇多久。</summary>
        private const float EarReach = 15f, EarSeconds = 2.5f, EarRest = 20f;

        private sealed class Gossip
        {
            internal readonly string Zh, En, ReplyZh, ReplyEn;
            internal Gossip(string zh, string en, string replyZh = null, string replyEn = null)
            {
                Zh = zh; En = en; ReplyZh = replyZh; ReplyEn = replyEn;
            }
        }

        // 灰鼠要听的三段，按次序说。
        private static readonly Gossip[] Secrets =
        {
            new Gossip("坐地虎说，下月份子翻倍。", "Racketeer says dues double next month.",
                "孙婆那摊也算？……算。", "Granny Sun's stall too? ...Hers too."),
            new Gossip("套索昨晚又送来一车肉，没挂牌。", "Lasso sent another cartload of meat last night. No tags.",
                "没挂牌你还吃？", "No tags, and you ate it?"),
            new Gossip("上头又来问坝顶那盏「假月亮」了。", "They're asking about that fake moon lamp on the dam again.",
                "大灯泡是我换的，问我呗。", "I changed the bulb myself. Should've asked me.")
        };

        private static readonly Gossip[] Chatter =
        {
            new Gossip("鞋里又进水了。", "Water in my boots again."),
            new Gossip("谁把我那半包烟摸走了？", "Who lifted my half pack of smokes?"),
            new Gossip("今天又是萝卜。", "Radish again today."),
            new Gossip("那边响了一下……算了，野猪。", "Something moved over there... never mind, boar."),
            new Gossip("再站半个钟头，我就坐着站。", "Half an hour more and I'm standing guard sitting down."),
            new Gossip("我妈问我在外头干什么，我说看水库。", "My mum asked what I do out here. I told her I watch a reservoir.")
        };

        private static readonly Gossip[] WindColumnChatter =
        {
            new Gossip("坝顶水面立着根风柱，看一眼脊背都发凉。", "There's a wind column standing on the water by the dam. Gives me the chills."),
            new Gossip("雨下成这样，岭上那盏灯倒越发亮了。", "Even in rain this thick, the lamp up on the ridge only glows brighter."),
            new Gossip("云里像有东西在盯着山腰，昨晚狗都不叫了。", "Something in the clouds keeps watching the ridge. Even the dogs stopped barking last night.")
        };

        private static readonly Gossip[] CalmMoonChatter =
        {
            new Gossip("云散了，昨晚水库里映的像是真月亮。", "The clouds parted. The moon on the reservoir last night looked like the real one."),
            new Gossip("风一停，大坝底下倒清净得叫人不习惯。", "Now the wind's stopped, it's almost too quiet beneath the dam."),
            new Gossip("老观测员昨晚没戴目镜，站窗边看了一宿。", "The old observer took his goggles off and stared out the window all night.")
        };

        private static readonly Gossip[] LampLitChatter =
        {
            new Gossip("石板路那五盏灯全亮着，夜里走起来脚底下踏实。", "All five lamps along the flagstones are lit. Feels steadier walking at night."),
            new Gossip("山谷好多年没在夜里亮成这样了。", "The valley hasn't been this bright at night in years.")
        };

        private static Gossip PickAmbientChatter(int seed)
        {
            int beaten = StormEnvoyHost.Beaten();
            if ((beaten & StormEnvoyRules.LordBeaten) != 0)
                return CalmMoonChatter[seed % CalmMoonChatter.Length];
            if ((beaten & StormEnvoyRules.AllBeaten) == StormEnvoyRules.AllBeaten)
                return WindColumnChatter[seed % WindColumnChatter.Length];
            if (TourLit != 0 && SkyIslandNight.IsNight(SkyIslandLighting.ClockHours()))
                return LampLitChatter[seed % LampLitChatter.Length];
            return null;
        }

        private readonly HashSet<Post> overheard = new HashSet<Post>();
        private Post talker;
        private float listened, quietUntil, replyAt;
        private string reply;
        private int chatterNext;

        private void BindFolk()
        {
            for (int i = 0; i < Shrines.Length; i++)
            {
                int bit = 1 << i;
                string id = Shrines[i];
                Pin("POI/" + id, "Shrine" + i, () => L10n.T("土地庙", "Shrine"),
                    () => Pending(ShrineErrand) && (Zones.Current.Shrines & bit) == 0 && !visitedSites.Contains(id));
            }
            foreach (string id in new[] { "guard/field-103", "guard/field-121", "guard/field-142" })
                Pin("Spawn/" + id, "Gossip", () => L10n.T("常有人在这儿扯闲话", "People stop to talk here"), () => Pending(GossipErrand));
            for (int i = 0; i < MoonwatchNightLamps.Tour.Length; i++)
            {
                int bit = 1 << i;
                var spot = new GameObject("Watch_TourLamp" + i).transform;
                spot.SetParent(root.transform, false);
                spot.position = MoonwatchNightLamps.Tour[i];
                Func<bool> active = () => IsReady && region == "main" && Pending(LampErrand) && (Zones.Current.TourLamps & bit) == 0 &&
                    SkyIslandNight.IsNight(SkyIslandLighting.ClockHours());
                Func<string> title = () => L10n.T("把灯拧亮", "Twist the lamp on");
                errands.Add(new TaskSite { Spot = spot, Name = title, Active = active });
                MoonwatchDevices.Bind(spot, 1, title, active, () => LightTour(bit, spot));
            }
        }

        private void Pin(string path, string key, Func<string> title, Func<bool> test)
        {
            var mark = root.transform.Find("Markers/" + path);
            if (!mark) { Debug.LogWarning("[Moonwatch] 缺少现场点 " + path); return; }
            var point = new GameObject("Watch_" + key).transform;
            point.SetParent(mark, false);
            errands.Add(new TaskSite { Spot = point, Name = title, Active = () => IsReady && region == "main" && test() });
        }

        /// <summary>供过的庙记一座；够三座就能回去交差。</summary>
        private bool CountShrine(string id)
        {
            int bit = 1 << Array.IndexOf(Shrines, id);
            if (!Pending(ShrineErrand) || bit <= 0 || (Zones.Current.Shrines & bit) != 0) return false;
            if (!Zones.Change(d =>
            {
                d.Shrines |= bit;
                if (MoonwatchStory.Count(d.Shrines) >= ShrinesWanted) d.Goals |= 1 << ShrineErrand;
            })) return false;
            map?.Invalidate();
            int done = Mathf.Min(ShrinesWanted, MoonwatchStory.Count(Zones.Current.Shrines));
            Status(done == ShrinesWanted
                ? L10n.T("三座都供上了。供台底下压着张旧红纸，写着「风调雨顺」。", "That makes three. Under the ledge lies an old slip of red paper asking for kind weather.")
                : string.Format(L10n.T("香灰落了一截。（{0}/{1}）", "A length of ash drops from the incense. ({0}/{1})"), done, ShrinesWanted), false);
            return true;
        }

        private void LightTour(int bit, Transform spot)
        {
            if (!Zones.Change(d =>
            {
                d.TourLamps |= bit;
                if (d.TourLamps == (1 << MoonwatchNightLamps.Tour.Length) - 1) d.Goals |= 1 << LampErrand;
            })) return;
            sounds.Play("lamp_click", spot);
            map?.Invalidate();
            int done = MoonwatchStory.Count(Zones.Current.TourLamps);
            Status(done == MoonwatchNightLamps.Tour.Length
                ? L10n.T("五盏全亮了，石板路一直照到馆门口。", "All five are lit. The flagstones shine all the way to the museum door.")
                : string.Format(L10n.T("灯丝红了一会儿才亮。（{0}/{1}）", "The filament glows red a while before it catches. ({0}/{1})"), done, MoonwatchNightLamps.Tour.Length), false);
        }

        /// <summary>哪几盏夜游灯能亮：点过的，或者委托办完以后全部。</summary>
        private static int TourLit
        {
            get { return Zones == null ? 0 : Zones.Completed(LampErrand) ? ~0 : Zones.Current.TourLamps; }
        }

        // 藏好了，近处又有没起疑的人，就听得见他们说话。每个人只说一回。
        private void Eavesdrop(float dt, Vector3 feet)
        {
            if (reply != null && elapsed >= replyAt)
            {
                Shout(talker, reply);
                reply = null;
            }
            if (elapsed < quietUntil) return;
            if (hide == null || !hide.Hidden) { listened = 0f; return; }
            Post near = null;
            float best = EarReach * EarReach;
            foreach (var p in posts)
            {
                if (!p.Alive || p.Boss != null || p.Region != "main" || p.Sleeping || p.Resting || p.Napping || p.Alerted || !p.AI || p.AI.searchedEnemy || overheard.Contains(p)) continue;
                float gap = (p.Actor.transform.position - feet).sqrMagnitude;
                if (gap < best) { best = gap; near = p; }
            }
            if (near == null || near != talker) { talker = near; listened = 0f; }
            if (near == null || (listened += dt) < EarSeconds) return;
            listened = 0f;
            quietUntil = elapsed + EarRest;
            overheard.Add(near);
            Gossip line = null;
            if (Pending(GossipErrand))
            {
                int heard = MoonwatchStory.Count(Zones.Current.Gossip), bit = 1 << heard;
                if (heard < GossipWanted && Zones.Change(d =>
                {
                    d.Gossip |= bit;
                    if (MoonwatchStory.Count(d.Gossip) >= GossipWanted) d.Goals |= 1 << GossipErrand;
                }))
                {
                    line = Secrets[heard];
                    quietUntil = elapsed + 6f;
                    map?.Invalidate();
                    Status(string.Format(L10n.T("记下一段。（{0}/{1}）", "One more to remember. ({0}/{1})"), heard + 1, GossipWanted), false);
                }
            }
            bool secret = line != null;
            if (line == null && UnityEngine.Random.value < 0.35f) line = PickAmbientChatter(chatterNext);
            if (line == null) line = Chatter[chatterNext++ % Chatter.Length];
            else if (!secret) chatterNext++;
            Shout(near, L10n.T(line.Zh, line.En));
            if (line.ReplyZh == null) return;
            reply = L10n.T(line.ReplyZh, line.ReplyEn);
            replyAt = elapsed + 2.6f;
        }
    }
}
