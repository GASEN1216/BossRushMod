using System;
using BossRush.Utils;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using Role = BossRush.MoonwatchCombatTuning.Role;

namespace BossRush
{
    internal sealed partial class MoonwatchSession
    {
        private const string PawnRear = "cabinet-s_pawn-2";
        private bool pawnRobbed;
        private float streetClock;
        private bool streetEvents, warnedMarket, lit, delayedTheft, concert;
        private float lastOffense = -10, fuse, crackers;
        private Transform arch;
        private enum Toll { Waiting, Asking, Paid, Fight }
        private Toll toll;

        private void PrepareStreet()
        {
            arch = root.transform.Find("Markers/Interact/bianpao");
            if (arch) MoonwatchDevices.Bind(arch, 2, () => L10n.T("点响千响挂鞭", "Light the firecrackers"),
                () => IsReady && region == "main" && !lit, LightFuse);
            var origin = root.transform.Find("Markers/Spawn/warden/field-104");
            if (!origin) throw new InvalidOperationException("field-104");
            int count = rng.Next(6,9);
            for (int i=0; i<count; i++)
            {
                Vector3 at = origin.position;
                float angle = Mathf.PI*2*i/count;
                if (i == 0 && arch) at = Vector3.Lerp(arch.position, at, .15f);
                else at += new Vector3(Mathf.Sin(angle),0,-Mathf.Cos(angle)) * 17;
                AddStreetPost(Role.Warden, "warden_" + i, at, "main");
            }
            if (!fair) PrepareStreetGang();
        }

        private void PrepareStreetGang()
        {
            int alleys = rng.Next(6,9), roofs = rng.Next(2,4), bridge = rng.Next(2,4);
            for (int j=0; j<4; j++)
            {
                var p = posts.Find(post => post.Id == "field-" + (100+j));
                if (p == null) continue;
                int total = j==2 ? roofs : j==3 ? bridge : j==0 ? alleys/2 : alleys-alleys/2;
                for (int i=1; i<total; i++)
                    AddStreetPost(Role.Gang, p.Id + "_" + i, p.Home + new Vector3(i%2 == 0 ? -1.5f : 1.5f,0,i-2), p.Surface);
            }
        }

        private void AddStreetPost(Role role, string name, Vector3 at, string graph)
        {
            Vector3 point;
            if (!TryLanding(graph, ResolveFeet(graph, at), out point)) return;
            RegisterPost(new Post { Id = name, Home = point, Surface = graph, Region = "main", Role = role });
        }

        private void StartStreet()
        {
            if (streetEvents || !player) return;
            player.OnShootEvent += StreetShot;
            Health.OnHurt += StreetHurt;
            streetEvents = true;
        }

        private void StopStreet()
        {
            if (!streetEvents) return;
            Health.OnHurt -= StreetHurt;
            if (player) player.OnShootEvent -= StreetShot;
            streetEvents = false;
        }

        private void StreetShot(DuckovItemAgent agent)
        {
            if (!IsReady || region != "main") return;
            Expose(player.transform.position, false);
            ValleyNoise(player.transform.position);
            if (InsideMarket(player.transform.position)) Offense();
        }

        private void StreetHurt(Health target, DamageInfo damage)
        {
            if (!IsReady || region != "main" || !target || target == playerHealth) return;
            foreach (var post in posts)
                if (post.Actor && post.Actor.Health == target)
                {
                    if (post.Station != 0) Raise(post.Station);
                    if (post.Napping) Rouse(post);
                    break;
                }
            if (damage.fromCharacter != player) return;
            var victim = target.TryGetCharacter();
            if (!victim) return;
            if (InsideMarket(victim.transform.position)) Offense();
            if (toll == Toll.Fight) return;
            foreach (var post in posts)
                if (Gang(post) && post.Actor == victim) { ResolveToll(false); break; }
        }

        private void CheckStall(Cabinet box)
        {
            if (region != "main" || !box.Id.StartsWith("cabinet-s_",StringComparison.Ordinal)) return;
            bool pawn = box.Id == PawnRear;
            if (!pawn && !InsideMarket(box.Position)) return;
            if (!pawn) { Offense(); return; }
            if (crackers > 0) delayedTheft = true;
            else Robbery();
        }

        private void Robbery()
        {
            pawnRobbed = true;
            var merchant = posts.Find(p => p.Id == "chaofeng");
            if (merchant != null && merchant.Alive)
            {
                merchant.Actor.SetTeam(Teams.scav);
                merchant.AI.SetNoticedToTarget(player.mainDamageReceiver);
            }
            warnedMarket = true;
            lastOffense = -10;
            Offense();
        }

        private void Offense()
        {
            // 同一发在开火和受伤两个入口各来一次，只按一次处理。
            if (marketClosed || Time.time - lastOffense < .2f) return;
            lastOffense = Time.time;
            if (!warnedMarket)
            {
                warnedMarket = true;
                Status(L10n.T("红线里头，守规矩！", "Mind the rules inside the red line!"), true);
                return;
            }
            marketClosed = true;
            Status(L10n.T("收摊！", "Shut the stalls!"), true);
            foreach (var p in posts)
                if (p.Role == Role.Warden && p.Alive)
                {
                    p.Actor.SetTeam(Teams.wolf);
                    if (p.AI && InsideMarket(player.transform.position)) p.AI.SetNoticedToTarget(player.mainDamageReceiver);
                }
        }

        private void LightFuse()
        {
            if (lit) return;
            lit = true;
            fuse = 3;
            sounds.Play("cracker_fuse", arch);
            show?.Cue("firecracker", 1, arch.position);
            foreach (var p in posts)
                if (p.Role == Role.Warden && p.Alive) p.Actor.SetAimPoint(arch.position + Vector3.up);
        }

        private static bool Gang(Post p) { return p.Role == Role.Gang || p.Id == "zuodihu"; }

        private bool Civilian(Post p)
        {
            if (p.Id == "chaofeng") return !pawnRobbed;
            return p.Role == Role.Warden ? !marketClosed : Gang(p) && toll != Toll.Fight;
        }

        private void ResolveToll(bool agree)
        {
            if (toll == Toll.Fight) return;
            if (agree && (toll != Toll.Asking || !IsReady)) return;
            toll = agree && Spend(3000) ? Toll.Paid : Toll.Fight;
            if (toll == Toll.Paid) paidOnce = true;
            if (toll != Toll.Fight) return;
            Post boss;
            if (chiefs.TryGetValue("zuodihu", out boss) && boss.Alive)
                Shout(boss, L10n.T("敬酒不吃！关茶馆门，把这条街给我清了！", "Won't drink the toast? Bolt the teahouse doors and clear my street!"));
            foreach (var p in posts)
                if (Gang(p) && p.Alive)
                {
                    p.Actor.SetTeam(Teams.scav);
                    if (p.AI && Vector3.Distance(p.Actor.transform.position, player.transform.position)<22)
                        p.AI.SetNoticedToTarget(player.mainDamageReceiver);
                }
        }

        private void TickStreet()
        {
            float dt = elapsed - streetClock;
            streetClock = elapsed;
            if (fuse > 0)
            {
                fuse -= dt;
                if (fuse <= 0)
                {
                    crackers = 30;
                    sounds.Play("crackers", arch);
                    show?.Loop("firecracker", 2, arch);
                }
            }
            else if (crackers > 0 && (crackers -= dt) <= 0)
            {
                show?.Stop("firecracker", 2, arch);
                show?.Loop("firecracker", 3, arch);
                if (delayedTheft) { delayedTheft = false; Robbery(); }
            }
            if (region != "main" || toll != Toll.Waiting) return;
            var at = player.transform.position;
            if (Mathf.Abs(at.x + 7.28f) > 11 || Mathf.Abs(at.z + 313.24f) > 12) return;
            if (fair)
            {
                if (!concert) { concert = true; sounds.Play("stage_opera", root.transform.Find("Markers/Spawn/boss/zuodihu")); }
                return;
            }
            var leader = posts.Find(p => p.Id == "zuodihu");
            if (leader == null || !leader.Alive || chatting || Dialogues.DialogueUI.Active) return;
            toll = Toll.Asking;
            AskForToll(leader).Forget();
        }

        private async UniTaskVoid AskForToll(Post leader)
        {
            chatting = true;
            bool agree = false;
            var line = CancellationTokenSource.CreateLinkedTokenSource(village.Token);
            speaking = line;
            UIInputManager.OnCancelEarly += CancelSpeech;
            try
            {
                speaker = DialogueActorFactory.Create(leader.Actor.gameObject, "moonwatch_racketeer",
                    leader.Boss.Key, Vector3.up * 1.5f);
                if (!speaker) throw new InvalidOperationException(leader.Id);
                int failures = DialogueManager.SequenceFailureSerial;
                show?.Act(leader.Actor, "boss_zuodihu", "demand_fee");
                await DialogueManager.ShowDialogueSequenceBilingual(speaker,
                    new[] { new[] { "这条老街归我管，茶馆铺面哪家不交点分子？保护费，三千。",
                        "I run this street. Every shop and teahouse pays its share — protection money, three thousand." } },
                    "BossRush_Moonwatch_Demand", line.Token);
                if (!IsReady || toll != Toll.Asking || !leader.Alive || failures != DialogueManager.SequenceFailureSerial) return;
                int pick = await DialogueManager.ShowMultipleChoiceBilingual(speaker,
                    new[] { new[] { "交三千", "Pay 3,000" }, new[] { "不交", "Refuse" } }, 1,
                    "BossRush_Moonwatch_Toll", line.Token);
                agree = pick == 0 && failures == DialogueManager.SequenceFailureSerial && !line.IsCancellationRequested;
            }
            catch (OperationCanceledException) { agree = false; }
            catch (Exception e) { Debug.LogWarning("[Moonwatch] toll " + e.Message); }
            finally
            {
                UIInputManager.OnCancelEarly -= CancelSpeech;
                if (speaker && leader.Actor) DialogueActorFactory.Remove(leader.Actor.gameObject);
                line.Dispose();
                speaking = null;
                speaker = null;
                chatting = false;
                if (IsReady && leader.Alive && toll == Toll.Asking) ResolveToll(agree);
            }
        }

        private void EnforceBoundary(Post p, Vector3 at)
        {
            if (p.Region != "main") return;
            var ai = p.AI;
            var where = p.Actor.transform.position;
            bool smoke = crackers > 0 && where.x >= -20 && where.x <= 242 && where.z <= -110 && where.z >= -410;
            if (smoke != p.Deaf)
            {
                p.Deaf = smoke;
                if (smoke)
                {
                    p.Hearing = ai.hearingAbility;
                    p.Sight = ai.sightDistance;
                    ai.hearingAbility = 0;
                    if (InsideMarket(where)) ai.sightDistance = Mathf.Min(5, p.Sight);
                }
                else { ai.hearingAbility = p.Hearing; ai.sightDistance = p.Sight; }
            }
            if (p.Sleeping || p.March != null) return;
            bool inMarket = InsideMarket(where);
            bool targetInside = region == "main" && InsideMarket(at);
            bool warden = p.Role == Role.Warden;
            bool retreat = warden ? !inMarket : inMarket && !InsideMarket(p.Home);
            if (retreat || ai.searchedEnemy == player.mainDamageReceiver && targetInside != warden)
            {
                ai.searchedEnemy = null;
                ai.noticed = false;
                ai.PutBackWeapon();
                if (elapsed >= p.NextOrder)
                {
                    p.NextOrder = elapsed + 1;
                    ai.MoveToPos(p.Home);
                }
            }
        }
    }
}
