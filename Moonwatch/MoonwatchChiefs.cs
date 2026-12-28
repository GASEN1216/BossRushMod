using System;
using System.Collections.Generic;
using UnityEngine;
using Role = BossRush.MoonwatchCombatTuning.Role;

namespace BossRush
{
    internal sealed partial class MoonwatchSession
    {
        private sealed class Pattern
        {
            internal int Count;
            internal bool Second, Introduced, Climbing;
            internal float Order, StunnedUntil;
            internal float Next, Due;
            internal float? NormalSightAngle;
            internal Vector3 At, Aim, Origin;
            internal string Move, Field;
        }

        private readonly Dictionary<Post, Pattern> patterns = new Dictionary<Post, Pattern>();
        private Vector3 bagAt, burning, flareAt;
        private float bagUntil, lampUntil, flareUntil, hazardAt, nextTurn;
        private int tableDamage, bridgeDamage, bridgeFrame = -1, deckStep;
        private Post gongActor;
        private int strikes;
        private float gongDue, flipStart;
        private bool tableBroken, bridgeCut, gong;
        private Light flare;
        private Vector3 shove;
        private int moveCount;
        private readonly List<string> boards = new List<string>();
        private readonly Dictionary<string, Collider[]> timber = new Dictionary<string, Collider[]>();
        private float teaStarted = -1;
        private bool openingTea, teaPending;
        private Transform domeBase;
        private BossRushJsonValue domeLadder;

        private void BindNewScenery()
        {
            foreach (string id in navigation.States.MotionOrder)
                if (id.StartsWith("teahouse_board_", StringComparison.Ordinal)) boards.Add(id);
            boards.Sort(StringComparer.Ordinal);
            foreach (string key in navigation.States.Groups.Keys)
            {
                if (!key.StartsWith("outer.log_", StringComparison.Ordinal)) continue;
                var whole = root.transform.Find("States/" + key + "/whole/Collision");
                if (!whole) throw new FormatException(key);
                timber.Add(key, whole.GetComponentsInChildren<Collider>(true));
            }
            domeLadder = navigation.Hops.Find(h => h.GetString("dest", "") == "dome_ring" &&
                h.GetString("layer", "") == "main");
            if (domeLadder != null)
                domeBase = root.transform.Find("Markers/Interact/" + domeLadder.GetString("source", ""));
        }

        private void SweepLogs(Pattern swing)
        {
            // 实体的最近点需落在锯工本轮横扫的扇形内，不能用整堆中心代替。
            foreach (var pair in timber)
            {
                if (states.Current(pair.Key) != "whole") continue;
                foreach (var shape in pair.Value)
                {
                    if (!shape || !shape.enabled || shape.isTrigger || !shape.gameObject.activeInHierarchy) continue;
                    Vector3 point = swing.Origin + Vector3.up;
                    var delta = (shape is MeshCollider mesh && !mesh.convex ?
                        shape.bounds.ClosestPoint(point) : shape.ClosestPoint(point)) - point;
                    if (Mathf.Abs(delta.y) > 1) continue;
                    delta.y = 0;
                    if (delta.sqrMagnitude > 25 || Vector3.Dot(delta.normalized, swing.Aim) < .65f) continue;
                    ChangeField(pair.Key, "cut");
                    break;
                }
            }
        }

        private bool PickStep(Pattern attack)
        {
            if (states == null) return false;
            for (int i = 1; i <= 3; i++)
            {
                string key = "outer.quarry_" + i;
                if (states.Current(key) != "clear") continue;
                var site = i == 1 ? new Vector3(-183, 0, 120) :
                    i == 2 ? new Vector3(-181, 0, 133) : new Vector3(-199, 0, 136.25f);
                attack.Field = key;
                attack.At = ResolveFeet("main", site);
                return true;
            }
            if (states.Current("outer.quarry") != "clear") return false;
            attack.Field = "outer.quarry";
            attack.At = new Vector3(-187, 12, 120);
            return true;
        }

        private void StartTea(bool open)
        {
            if (boards.Count == 0 || states.Current("outer.teahouse") != (open ? "shut" : "open")) return;
            teaStarted = elapsed;
            openingTea = open;
            foreach (string id in boards)
            {
                states.StartMotion("outer.teahouse", id);
                states.Blend(id, "open", "shut", open ? 1 : 0);     // 上回合到一半就停的门板还留在半道上，先摆回起手的样子
            }
        }

        private bool InArena(Post boss)
        {
            return boss.Alive && region == "main" && surface == "main" && boss.Surface == "main" &&
                world.InsideTea(player.transform.position) && world.InsideTea(boss.Actor.transform.position);
        }

        private void TickTea()
        {
            if (boards.Count == 0) return;
            Post boss;
            if (!chiefs.TryGetValue("zuodihu", out boss)) return;
            if (teaStarted < 0)
            {
                if (boss.Dead) StartTea(true);
                else if (teaPending && InArena(boss))
                {
                    teaPending = false;
                    StartTea(false);
                    sounds.Play("tea_doors", boss.Actor.transform);
                }
                return;
            }
            // 远处触发半血或合板时有人离开，不能把双方隔在门内外。
            if (!openingTea && !InArena(boss))
            {
                foreach (string id in boards) states.EndMotion("outer.teahouse", id);
                teaStarted = -1;
                teaPending = !boss.Dead;
                return;
            }
            for (int i = 0; i < boards.Count; i++)
            {
                float step = (elapsed - teaStarted - .12f * i) / .45f;
                if (step < 0 || step > 1.5f) continue;                      // 还没轮到的、已经到位的不动
                step = Mathf.SmoothStep(0, 1, step);
                states.Blend(boards[i], "open", "shut", openingTea ? 1 - step : step);
            }
            if (elapsed - teaStarted < .45f + .12f * (boards.Count - 1)) return;
            ChangeField("outer.teahouse", openingTea ? "open" : "shut");
            foreach (string id in boards) states.EndMotion("outer.teahouse", id);
            teaStarted = -1;
        }

        private bool ApproachDome(Post p, Pattern attack)
        {
            if (!domeBase || p.Surface == "dome_ring") { attack.Climbing = false; return false; }
            Vector3 at = domeBase.position;
            if ((p.Actor.transform.position - at).sqrMagnitude <= 2.72f)
            {
                if (attack.Move != "ladder")
                {
                    p.AI.StopMove();
                    attack.Move = "ladder";
                    attack.Due = elapsed + domeLadder.GetFloat("seconds", 2);
                }
                if (elapsed < attack.Due) return true;
                Vector3 top;
                if (!TryLanding("dome_ring", ResolveFeet("dome_ring", navigation.LandingCell(domeLadder)), out top))
                    return true;
                LandPost(p, "dome_ring", top);
                attack.Climbing = false;
                attack.Move = null;
                nextTurn = elapsed + 15;
                if (Sees(p, player.transform.position)) p.AI.SetNoticedToTarget(player.mainDamageReceiver);
                return true;
            }
            attack.Move = null;
            if (elapsed < attack.Order || p.AI.WaitingForPathResult()) return true;
            attack.Order = elapsed + 1.5f;
            p.AI.searchedEnemy = null;
            p.AI.patrolPosition = at;
            p.AI.MoveToPos(at);
            return true;
        }

        private void WatchScenery()
        {
            lowerRung = root.transform.Find("Markers/Interact/ladder-canopy-a");
            upperRung = root.transform.Find("Markers/Interact/ladder-canopy-b");
            if (states == null) return;
            BindNewScenery();
            Transform table = root.transform.Find("States/outer.table/cover");
            if (table)
                foreach (var shape in table.GetComponentsInChildren<Collider>(true))
                    MoonwatchSceneryHit.Attach(shape, hit =>
                    {
                        if (IsReady && hit.damageValue > 0 && states.Current("outer.table") == "cover") tableDamage++;
                    });
            Transform bridge = root.transform.Find("States/outer.rope/whole");
            if (bridge)
                foreach (var shape in bridge.GetComponentsInChildren<Collider>(true))
                    MoonwatchSceneryHit.Attach(shape, hit =>
                    {
                        // 设计是玩家打绳结三枪。套索站在桥上开枪会先打中身前的护绳，霰弹一枪五颗弹丸，
                        // 所以只认主角的伤害，同一帧只算一枪。
                        if (!IsReady || hit.damageValue <= 0 || bridgeCut || !hit.fromCharacter ||
                            !hit.fromCharacter.IsMainCharacter || bridgeFrame == Time.frameCount) return;
                        bridgeFrame = Time.frameCount;
                        bridgeDamage++;
                    });
        }

        private void ChangeField(string group, string value)
        {
            if (states == null || states.Current(group) == null) return;
            states.Switch(group, value, FloodPhase == "peak", Wet, closedDoors);
            map?.Invalidate();
        }

        private void TurnTable()
        {
            if (states == null || states.Current("outer.table") != "standing" || !states.HasMotion("table")) return;
            ChangeField("outer.table", "cover");
            states.Pose("table", "cover");
            states.EndMotion("outer.table", "table");
            var table = states.Mover("table");
            sounds.Play("table_flip", table);
            show?.Cue("zuodihu_teahouse", 2, table.position);
        }

        private void TickBreakables()
        {
            if (states == null) return;
            if (!tableBroken && tableDamage >= 5)
            {
                tableBroken = true;
                var table = states.Mover("table");
                ChangeField("outer.table", "broken");
                sounds.Play("table_break", table);
                splinters = show?.Cue("zuodihu_teahouse", 3, table.position);
                shatterOrigin = table.position;
                shatterTime = 0;
                table.gameObject.SetActive(false);
            }
            if (!bridgeCut && bridgeDamage >= 3)
            {
                bridgeCut = true;
                ChangeField("outer.rope", "cut");
                snapTime = 0;
                var span = root.transform.Find("States/outer.rope/cut");
                sounds.Play("bridge_snap", span);
                var fall = new Vector3(-105, 12.6f, -230);
                frays = show?.Cue("lasso_snare", 4, fall);
                snapOrigin = fall;
                Post leader;
                Vector3 floor;
                if (chiefs.TryGetValue("taosuo", out leader) && leader.Alive && leader.AI &&
                    leader.Surface == "canopy" && BelowBridge(leader.Actor.transform.position, out floor))
                {
                    LandPost(leader, "main", floor);
                    Pattern a;
                    if (patterns.TryGetValue(leader, out a))
                    {
                        a.StunnedUntil = elapsed + 3;
                        a.Climbing = false;
                        a.Move = null;
                    }
                    ReleaseHoist();
                    show?.Act(leader.Actor, "boss_taosuo", "fall_stun");
                    MoonwatchRuntimeModule.Gear?.Tools.Hold(leader.Actor, 3, true);
                }
                if (region == "main" && surface == "canopy" && BelowBridge(player.transform.position, out floor))
                {
                    ReleaseHoist();
                    player.SetPosition(floor);
                    surface = "main";
                }
            }
        }

        // 官方搜索从眼高 1.5m 向脚下量三维夹角，近身豁免也算斜距。
        // 只在同层无遮挡的贴身范围放宽视角。索敌、阵营、射线与目标选择仍交给官方搜索。
        private void UpdateCloseSight(Post p, Pattern attack, Vector3 feet)
        {
            if (p.Id != "jinlaba" && p.Id != "wangshu" && p.Id != "baitouweng") return;
            if (region == p.Region && surface == p.Surface && !p.InDust && !attack.Climbing &&
                elapsed >= attack.StunnedUntil && (feet - p.Actor.transform.position).sqrMagnitude <= 2.5f * 2.5f &&
                Sees(p, feet))
            {
                if (!attack.NormalSightAngle.HasValue) attack.NormalSightAngle = p.AI.sightAngle;
                // SearchEnemyAround 夜间会再乘一次夜视系数。
                float night = Mathf.Lerp(TimeOfDayController.NightViewAngleFactor, 1f, p.Actor.NightVisionAbility);
                p.AI.sightAngle = 360f / Mathf.Max(.1f, night);
            }
            else if (attack.NormalSightAngle.HasValue)
            {
                p.AI.sightAngle = attack.NormalSightAngle.Value;
                attack.NormalSightAngle = null;
            }
        }

        private void TickChiefs()
        {
            TickBreakables();
            if (teaStarted < 0) TickTea();
            if (strikes > 0 && elapsed >= gongDue)
            {
                if (!gongActor.Alive) strikes = 0;
                else
                {
                    var bell = gongActor.Actor;
                    show?.Prop(bell, "gong", "struck", bell.transform.position, 2);
                    show?.Cue("zuodihu_teahouse", 1, bell.transform.position);
                    sounds.Play("gong", bell.transform);
                    if (strikes == 3) Rally(Role.Gang, bell.transform.position, 3, 40);
                    strikes--;
                    gongDue += 1;
                }
            }
            Vector3 feet = player.transform.position;
            foreach (var pair in chiefs)
            {
                var p = pair.Value;
                if (p.Number == 49 || !p.Alive || p.Sleeping || !p.AI || Civilian(p)) continue;
                Pattern attack;
                if (!patterns.TryGetValue(p, out attack))
                {
                    attack = new Pattern();
                    patterns[p] = attack;
                }
                UpdateCloseSight(p, attack, feet);
                if (p.Id == "taosuo") HoldRail(p);
                if (region != "main" || p.Region != region) continue;
                if (p.Id == "tashao" && (!MoonwatchFieldRules.GateRoad(feet.x, feet.z) || elapsed < towerBlind))
                {
                    if (p.AI.searchedEnemy == player.mainDamageReceiver) p.AI.searchedEnemy = null;
                    attack.Move = null;
                    continue;
                }
                if (elapsed < attack.StunnedUntil || (attack.Climbing && (p.Id == "wangshu" ? ApproachDome(p, attack) : ApproachSpan(p, attack)))) continue;
                if (attack.Move != null && elapsed >= attack.Due) ResolveMove(p, attack, feet);
                float range = (feet - p.Actor.transform.position).sqrMagnitude;
                if (range > 1600) continue;
                bool engaged = p.AI.searchedEnemy || (p.Id == "feimao" && range <= 144 && !world.Sheltered(feet));
                // 白头翁扬灰会主动丢锁。开窑只看半血，登场和攻击仍须有目标。
                if (!engaged && p.Id != "baitouweng") continue;
                if (p.Id == "feimao" && attack.Move == null && leaper == null && !ReachEaves(p, feet)) continue;
                if (engaged && !attack.Introduced)
                {
                    attack.Introduced = true;
                    attack.Next = elapsed + 1.5f;
                    switch (p.Id)
                    {
                        case "baitouweng": Shout(p, L10n.T("哪来的陌生脚印？踩进我的窑场里，鞋底可别想干净着出去。",
                            "Whose strange tracks are these? Step into my kiln yard and your soles aren't leaving clean.")); break;
                        case "taosuo": Shout(p, L10n.T("又来一只没挂牌的——正好，六号重栏还缺个看门的。",
                            "Another untagged stray — good, Pen 6 is short one more.")); break;
                        case "jinlaba": Shout(p, L10n.T("哪一团的？没挂团牌不准进馆——地下库房闲人免进，站住！",
                            "Which tour group are you with? No tag, no entry — staff only near the vault stairs, halt!")); break;
                        case "wangshu": Shout(p, ((Zones?.Current.Notes ?? 0) & 32) != 0 ?
                            L10n.T("你下过井底了吧？别动观测台，我只差一个月就凑够二十年！",
                                "You've been down the shaft, haven't you? Stay away from the bench — one more month and I'll have twenty years!") :
                            L10n.T("坐标对上了。观测台禁区，退后！", "Coordinates locked. Restricted observatory deck — step back!")); break;
                    }
                }
                if (!attack.Second && p.Actor.Health.CurrentHealth <= .5f * p.Actor.Health.MaxHealth)
                {
                    attack.Second = true;
                    NextPhase(p);
                    if (attack.Climbing) continue;
                }
                if (engaged && elapsed >= attack.Next && attack.Move == null) BeginMove(p, attack, feet);
            }
            if (region != "main") return;
            if (nextTurn > 0 && states != null && elapsed >= nextTurn && states.HasMotion("dome"))
            {
                nextTurn = elapsed + 15;
                deckStep = (deckStep + 1) % 8;
                // v0.5 的 turn 仅为半圈，开缝是它的子件，不能每格重放一次世界姿态。
                if (!domeOpen && states.HasMotion("dome_slit"))
                {
                    domeClosing = false;
                    domeStart = elapsed;
                    domeOpen = true;
                }
                var dome = states.Mover("dome");
                Quaternion old = dome.rotation;
                dome.rotation = Quaternion.AngleAxis(-45 * deckStep, Vector3.up);
                if (states.HasMotion("dome_slit"))
                {
                    var slit = states.Mover("dome_slit");
                    var change = dome.rotation * Quaternion.Inverse(old);
                    slit.SetPositionAndRotation(dome.position + change * (slit.position - dome.position), change * slit.rotation);
                }
                Physics.SyncTransforms();
                sounds.Play("dome", beamControl);
            }
            if (elapsed < hazardAt) return;
            hazardAt = elapsed + 1;
            if (lampUntil > elapsed && (feet - burning).sqrMagnitude <= 9 ||
                kilnOpen && InKiln(feet))
                Impact(playerHealth, .06f, feet);
        }

        // 回转窑斜着躺。窑膛里的火和烫脚的范围都按窑身量，24 米长、4 米宽。
        private static readonly Vector3 KilnHeart = new Vector3(-87.65f, 7.5f, 65.08f), KilnWay = new Vector3(.975f, 0, .222f);
        private Transform kilnFire;

        private static bool InKiln(Vector3 feet)
        {
            float x = feet.x - KilnHeart.x, z = feet.z - KilnHeart.z;
            return Mathf.Abs(x * KilnWay.x + z * KilnWay.z) < 12 && Mathf.Abs(z * KilnWay.x - x * KilnWay.z) < 2 && Mathf.Abs(feet.y - KilnHeart.y) < 2;
        }

        private void NextPhase(Post p)
        {
            switch (p.Id)
            {
                case "baitouweng":
                    show?.Act(p.Actor, "captain", "pull_switch");
                    kilnOpen = true;
                    Shout(p, L10n.T("窑门开了——踩碎了这把灰，我看你怎么往外跑！", "The kiln's open — try running once your boots catch that hot ash!"));
                    if (!kilnFire)
                    {
                        kilnFire = new GameObject("KilnFire").transform;
                        kilnFire.SetParent(root.transform, false);
                        kilnFire.SetPositionAndRotation(KilnHeart, Quaternion.LookRotation(KilnWay));
                    }
                    show?.Loop("baitouweng_kiln", 1, kilnFire);
                    p.AI.MoveToPos(new Vector3(-77, 7.5f, 64));
                    break;
                case "taosuo":
                    Shout(p, L10n.T("小崽子们长本事了，敢跟看栏的抢活？", "You little brats grew teeth — trying to take the keeper's job?"));
                    if (!bridgeCut && lowerRung && upperRung && navigation.Count("canopy") > 0)
                    {
                        var phase = patterns[p];
                        phase.Climbing = true;
                        phase.Move = null;
                        ApproachSpan(p, phase);
                    }
                    break;
                case "zuodihu":
                    Shout(p, L10n.T("敬酒不吃！给我把这条街堵死了，看你往哪儿钻！", "Take the hard way, then! Seal off the street and see where you crawl!"));
                    teaPending = boards.Count != 0;
                    if (!teaPending) sounds.Play("tea_doors", p.Actor.transform);
                    sounds.Play("stage_opera", p.Actor.transform);
                    break;
                case "jinlaba":
                    show?.Act(p.Actor, "captain", "pull_switch");
                    Shout(p, L10n.T("闭馆时间到了！全馆拉闸，请滞留游客原地别动！", "Closing time! Kill the hall breakers — all stragglers hold where you are!"));
                    sounds.Play("blackout", p.Actor.transform);
                    blackout = elapsed + 30;
                    break;
                case "wangshu":
                    Shout(p, L10n.T("转穹顶！激光对准坝顶——十九年零十一个月的基线，差一寸也不行！", "Rotate the dome! Lock laser on the crest — nineteen years and eleven months on this baseline, not one inch off!"));
                    if (domeBase)
                    {
                        var climb = patterns[p];
                        climb.Climbing = true;
                        climb.Move = null;
                        ApproachDome(p, climb);
                        break;
                    }
                    nextTurn = elapsed;
                    if (beamControl) p.AI.MoveToPos(beamControl.position);
                    break;
            }
        }

        private void BeginMove(Post p, Pattern a, Vector3 feet)
        {
            bool odd = a.Count++ % 2 == 1;
            a.Next = elapsed + (a.Second ? 5 : 8);
            a.At = feet;
            a.Origin = p.Actor.transform.position;
            Vector3 axis = feet - a.Origin;
            axis.y = 0;
            a.Aim = axis.sqrMagnitude > .01f ? axis.normalized : p.Actor.transform.forward;
            float delay;
            switch (p.Id)
            {
                case "baitouweng":
                    if (axis.magnitude < 4)
                    {
                        a.Move = "shovel";
                        delay = .8f;
                        Fan("lasso_sawyer", a);
                    }
                    else
                    {
                        a.Move = "ash";
                        delay = 1;
                        show?.Act(p.Actor, "boss_baitouweng", "throw_bag");
                        ThrowProp(p, "mw_cement_sack", .6f, .4f, feet);
                    }
                    break;
                case "baopo":
                    if (!PickStep(a)) return;
                    a.Move = "quarry";
                    delay = 2;
                    show?.Cue("blaster", 1, a.At);
                    sounds.Play("quarry_fuse", p.Actor.transform);
                    show?.Act(p.Actor, "boss_baoposhou", "plant_charge");
                    ThrowProp(p, "mw_dynamite_bundle", .8f, 1.2f, a.At);
                    break;
                case "taosuo":
                    delay = 1;
                    if (odd)
                    {
                        a.Move = "lamp";
                        show?.Cue("lasso_snare", 1, feet);
                    }
                    else
                    {
                        a.Move = "lasso";
                        show?.Act(p.Actor, "boss_taosuo", "lasso_spin", 1);
                        show?.Prop(p.Actor, "lasso_rope", "spin", feet, 1);
                        show?.Cue("lasso_snare", 1, feet);
                        sounds.Play("lasso_spin", p.Actor.transform);
                    }
                    break;
                case "jugong":
                    if (axis.sqrMagnitude > 25)
                    {
                        a.Move = "wood";
                        delay = 1;
                        ThrowProp(p, "mw_wood_chunk", .3f, .7f, feet);
                        break;
                    }
                    a.Move = "saw";
                    delay = 1;
                    Fan("lasso_sawyer", a);
                    show?.Act(p.Actor, "boss_jugong", "saw_ready", 1);
                    break;
                case "zuodihu":
                    if (!gong)
                    {
                        gong = true;
                        gongActor = p;
                        strikes = 3;
                        gongDue = elapsed + .5f;
                        show?.Act(p.Actor, "boss_zuodihu", "strike_gong", 3);
                    }
                    else if (states != null && states.Current("outer.table") == "standing")
                    {
                        show?.Act(p.Actor, "boss_zuodihu", "flip_table");
                        flipStart = elapsed + .4f;
                    }
                    return;
                case "feimao":
                    if (p.Surface != "roofs" || axis.sqrMagnitude > 144 || leaper != null) return;
                    // 扑不到就不预告，屋檐死角照旧是躲飞猫的地方。
                    Vector3 landing;
                    if (!PlanPounce(p, feet, out landing)) return;
                    a.At = landing;
                    a.Move = "pounce";
                    delay = 1.5f;
                    roofWarnings = 3;
                    roofAt = elapsed;
                    roofWalker = p;
                    break;
                case "jinlaba":
                    if (odd)
                    {
                        sounds.Play("queue_whistle", p.Actor.transform);
                        Rally(Role.Museum, a.Origin + a.Aim * 2, 2, 6);
                        return;
                    }
                    a.Move = "horn";
                    delay = .8f;
                    sounds.Play("megaphone", p.Actor.transform);
                    Fan("jinlaba_megaphone", a);
                    show?.Act(p.Actor, "boss_jinlaba", "megaphone_shout");
                    break;
                case "wangshu":
                    if (odd)
                    {
                        show?.Act(p.Actor, "boss_wangshu", "throw_flare");
                        ThrowProp(p, "mw_road_flare", .5f, .7f, feet);
                        show?.Cue("wangshu_flare", 2, feet, 12);
                        sounds.Play("flare", p.Actor.transform);
                        flareUntil = elapsed + 12;
                        flareAt = feet;
                        if (flare) Destroy(flare.gameObject);
                        var lamp = new GameObject("StationFlare");
                        lamp.transform.SetParent(root.transform, false);
                        lamp.transform.position = feet + Vector3.up * 2;
                        flare = lamp.AddComponent<Light>();
                        flare.range = 10;
                        flare.intensity = 4;
                        sounds.Play("flare_burn", lamp.transform);
                        Destroy(lamp, 12);
                        Rally(Role.Observatory, feet, 3, 12);
                        return;
                    }
                    a.Move = "mark";
                    delay = 1.5f;
                    sounds.Play("mark", p.Actor.transform);
                    show?.Cue("wangshu_mark", 0, feet, 1.6f);
                    break;
                case "tashao":
                    if (!MoonwatchFieldRules.GateRoad(feet.x, feet.z) || elapsed < towerBlind) return;
                    delay = 1;
                    a.Move = "glint";
                    show?.Cue("wangshu_mark", 0, a.Origin, 1);
                    break;
                default: return;
            }
            a.Due = elapsed + delay;
            moveCount++;
        }

        private void Fan(string name, Pattern a)
        {
            var fx = show?.Cue(name, 1, a.Origin);
            if (!fx) return;
            fx.transform.rotation = Quaternion.LookRotation(a.Aim);
            fx.transform.localScale = Vector3.one * (name == "lasso_sawyer" ? 5 : 8);
        }

        private void ResolveMove(Post p, Pattern a, Vector3 feet)
        {
            string move = a.Move;
            a.Move = null;
            Vector3 vec = feet - a.Origin;
            vec.y = 0;
            float miss = (feet - a.At).sqrMagnitude;
            bool inFan = Vector3.Dot(vec.normalized, a.Aim) >= .65f;
            switch (move)
            {
                case "ash":
                    bagAt = a.At;
                    bagUntil = elapsed + 8;
                    sounds.Play("cement_bag", p.Actor.transform);
                    show?.Cue("baitouweng_ashbag", 0, bagAt, 8.5f);
                    break;
                case "quarry":
                    ChangeField(a.Field, "collapsed");
                    rockTime = 0;
                    sounds.Play("quarry_collapse", p.Actor.transform);
                    gravel = show?.Cue("blaster", 2, a.At, 8.5f);
                    rockOrigin = a.At;
                    if (miss < 25) Impact(playerHealth, .22f, feet);
                    break;
                case "lamp":
                    burning = a.At;
                    lampUntil = elapsed + 6;
                    sounds.Play("lamp_fire", p.Actor.transform);
                    show?.Cue("baitouweng_kiln", 2, a.At, 6);
                    break;
                case "lasso":
                    show?.Act(p.Actor, "boss_taosuo", "lasso_throw");
                    show?.Prop(p.Actor, "lasso_rope", "throw", a.At, .5f);
                    a.Move = "snare";
                    a.Due = elapsed + .25f;
                    break;
                case "snare":
                    if (player.Dashing || riding || hoistBlock || miss > 2.25f || !Sees(p, feet)) break;
                    show?.Cue("lasso_snare", 2, feet);
                    if (a.Second && !bridgeCut && p.Surface != "main")
                    {
                        if (!StartHoist(p)) break;
                        show?.Act(p.Actor, "boss_taosuo", "lasso_hoist");
                        show?.Prop(p.Actor, "lasso_rope", "hoist", feet, 2.1f);
                        sounds.Play("lasso_hoist", p.Actor.transform);
                        show?.Cue("lasso_snare", 3, feet);
                    }
                    else
                    {
                        shove = -a.Aim * Mathf.Max(0, vec.magnitude - 1);
                        show?.Act(p.Actor, "boss_taosuo", "lasso_yank");
                        show?.Prop(p.Actor, "lasso_rope", "yank", feet, .6f);
                        sounds.Play("lasso_yank", p.Actor.transform);
                        Strike(playerHealth, .1f, feet);
                    }
                    break;
                case "pounce":
                    StartPounce(p, a.At);
                    break;
                case "wood":
                    if (!player.Dashing && miss < 2.25f && Sees(p, feet)) Strike(playerHealth, .12f, feet);
                    break;
                case "shovel":
                case "saw":
                case "horn":
                    bool horn = move == "horn";
                    if (!horn) sounds.Play(move == "saw" ? "saw_sweep" : "shovel", p.Actor.transform);
                    if (move == "saw")
                    {
                        show?.Act(p.Actor, "boss_jugong", "saw_sweep");
                        SweepLogs(a);
                    }
                    var wave = show?.Cue(horn ? "jinlaba_megaphone" : "lasso_sawyer", 2, a.Origin);
                    if (wave) wave.transform.rotation = Quaternion.LookRotation(a.Aim);
                    if (!inFan || vec.magnitude > (horn ? 8 : 5) || !Sees(p, feet)) break;
                    shove = a.Aim * (horn ? 3 : 2);
                    if (horn) MoonwatchRuntimeModule.Gear?.Tools.Hold(player, 1, false);
                    else Strike(playerHealth, .18f, feet);
                    break;
                case "mark":
                case "glint":
                    if (!player.Dashing && miss <= 1.44f && Sees(p, feet)) Strike(playerHealth, .22f, feet);
                    break;
            }
        }

        private void TickShove(float dt)
        {
            if (dt <= 0) return;
            TickHoist(dt);
            TickPounce(dt);
            TickThrownProps(dt);
            if (region != "main" || riding || hoistBlock) { shove = Vector3.zero; return; }
            if (shove.sqrMagnitude < .001f) return;
            Vector3 feet = player.transform.position;
            Vector3 step = Vector3.ClampMagnitude(shove, Mathf.Min(.4f, dt * 10));
            Vector3 now;
            if (TryLanding(surface, feet + step, out now) && (now - feet).sqrMagnitude <= .36f &&
                !Physics.Linecast(feet + Vector3.up, now + Vector3.up, 1 << MoonwatchWorld.WallLayer))
            {
                player.SetPosition(now);
                shove -= step;
            }
            else shove = Vector3.zero;
        }
    }
}
