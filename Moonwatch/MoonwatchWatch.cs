using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Duckov.UI.DialogueBubbles;
using Duckov.Utilities;
using UnityEngine;
using Role = BossRush.MoonwatchCombatTuning.Role;
using GuardRule = BossRush.MoonwatchGuardRules;

namespace BossRush
{
    internal sealed partial class MoonwatchSession
    {
        private sealed class Station
        {
            internal readonly List<Post> Members = new List<Post>();
            internal Vector3 At;
            internal bool Answered;
            internal int Area;
        }

        private readonly Station[] stations = new Station[12];
        private readonly HashSet<int> alarms = new HashSet<int>();
        private float rollAt = 300, answerBy;
        private bool watchListening;
        private Transform answerPoint;
        private int answering, heardStations;
        private bool carryingRadio;

        private static string StationName(int id)
        {
            switch (id)
            {
                case 1: return L10n.T("启闭机房", "Hoist House");
                case 2: return L10n.T("值班亭", "Crest Guard Booth");
                case 3: return L10n.T("中控楼", "Central Control Building");
                case 4: return L10n.T("东桥岛头", "East Bridgehead");
                case 5: return L10n.T("尾水泵房", "Tailwater Pump House");
                case 6: return L10n.T("守备营一队", "Guard Camp Squad One");
                case 7: return L10n.T("守备营二队", "Guard Camp Squad Two");
                case 8: return L10n.T("西桥岗楼", "West Bridge Watchtower");
                case 9: return L10n.T("拌合楼", "Concrete Batching Plant");
                case 10: return L10n.T("开关站", "Switchyard");
                default: return L10n.T("收费站", "Highway Toll Plaza");
            }
        }

        private void PreparePosts()
        {
            bool reverse = rng.Next(2) == 1;
            for (int i = 1; i < stations.Length; i++)
                stations[i] = new Station { Area = i <= 2 ? 1 : i <= 5 ? 2 : i <= 9 ? 3 : i == 10 ? 4 : 6 };
            foreach (Post p in posts)
            {
                p.Station = p.Id == "control_office" ? 3 : GuardRule.Station(p.Number, reverse);
                if (p.Station == 0) continue;
                Station s = stations[p.Station];
                s.At += p.Home;
                s.Members.Add(p);
            }
            for (int i = 1; i < stations.Length; i++)
            {
                var s = stations[i];
                if (s.Members.Count == 0) throw new FormatException("watch " + i);
                s.At /= s.Members.Count;
            }
        }

        private void StartRollCall()
        {
            if (watchListening) return;
            AIMainBrain.OnSoundSpawned += HearPost;
            watchListening = true;
            answerPoint = new GameObject("AnswerPost").transform;
            answerPoint.SetParent(root.transform, false);
            var radio = MoonwatchDevices.Bind(answerPoint, 1, () => L10n.T("答到", "Answer the Call"), CanAnswer, Answer);
            radio.transform.localPosition = Vector3.up * .5f;
            var contact = radio.GetComponent<SphereCollider>();
            contact.radius = .7f;
            contact.isTrigger = true;
            radio.Operating = active => { if (active) answering = MissingNearPlayer(); };
            answerPoint.gameObject.SetActive(false);
        }

        private static void Shout(Post p, string line)
        {
            if (p == null || !p.Alive || p.Sleeping) return;
            DialogueBubblesManager.Show(line, p.Actor.transform, 2.2f, false, false, -1f, 1.2f).Forget();
        }

        private void StartWatch(Post p)
        {
            if (alarms.Contains(stations[p.Station].Area)) Alert(p);
            if (p.Id == "control_office" || p.Alerted || p.Recalled || p.Siege || p.Raised || p.March != null ||
                (p.Role != Role.Trooper && p.Role != Role.Repair) || p.Region != "main") return;
            p.Resting = true;
            p.WasArmed = p.AI.defaultWeaponOut;
            p.AI.StopMove();
            p.AI.searchedEnemy = null;
            p.AI.noticed = false;
            p.AI.patrolPosition = p.Home;
            p.AI.patrolRange = 0;
            if (p.Station == 7)
            {
                p.AI.defaultWeaponOut = false;
                p.AI.PutBackWeapon();
            }
            p.Actor.SetMoveInput(Vector3.zero);
            if (p.AI.gameObject != p.Actor.gameObject) p.AI.gameObject.SetActive(false);
            else p.AI.enabled = false;
            p.Actor.SetSleeping(true);
        }

        private static void Wake(Post p)
        {
            p.Raised = true;
            if (!p.Resting || !p.Alive || !p.AI) return;
            p.Resting = false;
            p.Actor.SetSleeping(false);
            p.AI.gameObject.SetActive(true);
            p.AI.enabled = true;
            p.AI.defaultWeaponOut = p.WasArmed;
            p.AI.patrolRange = 3;
        }

        private void Raise(int id)
        {
            if (id == 0) return;
            foreach (Post member in stations[id].Members) Wake(member);
        }

        private static bool Sees(Post p, Vector3 at)
        {
            var eye = p.Actor.transform.position + Vector3.up * 1.5f;
            var target = at + Vector3.up * 1.1f;
            return !Blocks(p.Actor, eye, target, GameplayDataSettings.Layers.wallLayerMask.value, QueryTriggerInteraction.Ignore)
                && !Blocks(p.Actor, eye, target, GameplayDataSettings.Layers.fowBlockLayers.value, QueryTriggerInteraction.Collide);
        }

        // 登记在自己 nearByHalfObsticles 里的半掩体不挡自己的视线（官方半掩体登记的口径：贴着掩体的人隔着它照样看得见），例如套索身前的桥护绳。
        private static bool Blocks(CharacterMainControl who, Vector3 from, Vector3 to, int mask, QueryTriggerInteraction triggers)
        {
            RaycastHit first;
            if (!Physics.Linecast(from, to, out first, mask, triggers)) return false;
            if (!who || !who.IsNearByHalfObsticle(first.collider.gameObject)) return true;
            var line = to - from;
            foreach (var hit in Physics.RaycastAll(from, line.normalized, line.magnitude, mask, triggers))
                if (!who.IsNearByHalfObsticle(hit.collider.gameObject)) return true;
            return false;
        }

        private void WatchPost(Post p, float distance)
        {
            if (!p.Resting || !p.AI) return;
            if (p.Recalled || p.Siege || p.March != null) { Wake(p); return; }
            if (region != "main" || distance > Mathf.Max(6, p.AI.sightDistance) * (hide != null ? hide.Factor : 1f)) return;
            Vector3 at = player.transform.position;
            var forward = p.Station == 7 ? stations[7].At - p.Home : p.Actor.transform.forward;
            bool clear = Vector3.Dot(forward.normalized, (at - p.Home).normalized) > .15f && Sees(p, at);
            if (GuardRule.SightWake(MoonwatchRuntimeModule.Gear?.Armband == true, distance, player.Running, clear))
                Raise(p.Station);
        }

        private void HearPost(AISound sound)
        {
            if (!IsReady || sound.radius <= 0) return;
            foreach (Post p in posts)
            {
                if (!p.Resting || p.Sleeping || !p.Alive || !p.AI || p.Actor.Team == sound.fromTeam) continue;
                float r = sound.radius * p.AI.hearingAbility;
                if (sound.soundType == SoundTypes.combatSound) r = Mathf.Min(r, 30);
                if (r > 0 && (p.Actor.transform.position - sound.pos).sqrMagnitude <= r * r) heardStations |= 1 << p.Station;
            }
        }

        private void Expose(Vector3 at, bool box)
        {
            foreach (Post p in posts)
            {
                if (!p.Resting || p.Sleeping || !p.Alive) continue;
                float max = box ? p.AI.sightDistance : 30;
                if ((p.Actor.transform.position - at).sqrMagnitude <= max * max && (!box || Sees(p, at))) Raise(p.Station);
            }
        }

        private bool HearsCall()
        {
            var at = player.transform.position;
            return region == "main" && GuardRule.InDam(at.x, at.z);
        }

        private void CallPosts()
        {
            rollAt += 360;
            answerBy = elapsed + 8;
            answering = 0;
            bool nearby = HearsCall();
            if (nearby)
            {
                sounds.Play("rollcall", player.transform);
                Status(L10n.T("【坝区扩音喇叭】各岗报数。", "[Dam Tannoy] All posts, sound off."), false);
            }
            for (int i = 1; i < stations.Length; i++)
            {
                Station s = stations[i];
                s.Answered = false;
                foreach (var p in s.Members)
                {
                    if (p.Dead || p.Siege || p.Recalled || p.March != null || p.Issued && (!p.Alive || p.AI.searchedEnemy)) continue;
                    s.Answered = true;
                    if (nearby) Shout(p, StationName(i) + L10n.T("，到。", ", here."));
                    break;
                }
            }
        }

        private int MissingNearPlayer()
        {
            if (region != "main" || elapsed >= answerBy) return 0;
            int best = 0;
            float sq = 400;
            for (int i = 1; i < stations.Length; i++)
            {
                if (stations[i].Answered) continue;
                float d = (stations[i].At - player.transform.position).sqrMagnitude;
                if (d <= sq) { best = i; sq = d; }
            }
            return best;
        }

        private bool CanAnswer()
        {
            return IsReady && carryingRadio && MissingNearPlayer() != 0;
        }

        private bool HasRadio()
        {
            return TidegateInventory.Carries(player, 64) || TidegateInventory.Carries(player, 65);
        }

        private void Answer()
        {
            int id = MissingNearPlayer();
            if (id == 0 || id != answering || !CanAnswer() || !HasRadio()) return;
            stations[id].Answered = true;
            journeyDuty |= 1 << 11;
            sounds.Play("radio_reply", player.transform);
            Status(L10n.T("【坝区扩音喇叭】……收到。", "[Dam Tannoy] ...Copy."), false);
        }

        private void TickWatch()
        {
            // 声音回调里只记岗号，避免在 AI 自己分发声音时改变订阅集合。
            int heard = heardStations;
            heardStations = 0;
            for (int i = 1; heard != 0 && i < stations.Length; i++)
                if ((heard & (1 << i)) != 0) Raise(i);
            TickBreach();
            if (elapsed >= rollAt) CallPosts();
            if (answerBy == 0) return;
            if (elapsed < answerBy)
            {
                carryingRadio = MissingNearPlayer() != 0 && HasRadio();
                if (carryingRadio) answerPoint.position = player.transform.position;
                if (carryingRadio != answerPoint.gameObject.activeSelf) answerPoint.gameObject.SetActive(carryingRadio);
                return;
            }
            answerBy = 0;
            carryingRadio = false;
            answerPoint.gameObject.SetActive(false);
            // 几个岗同时不应只喊一声，免得喇叭一条接一条排队；每个岗照旧各派两人。
            int missing = 0, first = 0, second = 0;
            for (int i = 1; i < stations.Length; i++)
            {
                if (stations[i].Answered) continue;
                if (missing == 0) first = i;
                else if (missing == 1) second = i;
                missing++;
            }
            if (missing > 0 && HearsCall()) Status(Unanswered(first, second, missing), false);
            for (int i = 1; i < stations.Length; i++)
                if (!stations[i].Answered) Recall(stations[i].At, 2, false, 0, i);
        }

        private static string Unanswered(int first, int second, int count)
        {
            if (count == 1)
                return string.Format(L10n.T("【坝区扩音喇叭】{0}没应声。去两个人看看。",
                    "[Dam Tannoy] {0} isn't answering. Two of you, go take a look."), StationName(first));
            if (count == 2)
                return string.Format(L10n.T("【坝区扩音喇叭】{0}、{1}都没应声。各去两个人看看。",
                    "[Dam Tannoy] {0} and {1} aren't answering. Two to each, go take a look."), StationName(first), StationName(second));
            return string.Format(L10n.T("【坝区扩音喇叭】{0}、{1}等{2}处没应声。各去两个人看看。",
                "[Dam Tannoy] {0}, {1} and {3} more aren't answering. Two to each, go take a look."),
                StationName(first), StationName(second), count, count - 2);
        }

        private static void Alert(Post p)
        {
            if (p.Alerted || !p.AI) return;
            Wake(p);
            p.AI.baseReactionTime /= 1.2f;
            p.AI.reactionTime /= 1.2f;
            p.Alerted = true;
        }

        private void InspectPost(Post p)
        {
            Station station = stations[p.Inspect];
            if (Vector3.Distance(station.At, p.Actor.transform.position) > 15) return;
            foreach (Post victim in station.Members)
            {
                if (!victim.Dead || victim.Casualty == Vector3.zero || !Sees(p, victim.Casualty)) continue;
                if (alarms.Count < 3 && alarms.Add(station.Area))
                {
                    Shout(p, L10n.T("人倒了！有外人！", "Man down! We've got company!"));
                    foreach (Post guard in posts)
                        if (guard.Station > 0 && stations[guard.Station].Area == station.Area && guard.Alive) Alert(guard);
                }
                p.Inspect = 0;
                return;
            }
            if ((station.At - p.Actor.transform.position).sqrMagnitude <= 4 && !p.HeldPost)
            {
                p.HeldPost = true;
                Shout(p, L10n.T("这儿没人……再找找。", "Nobody here... keep looking."));
            }
        }
    }
}
