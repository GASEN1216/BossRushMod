using System;
using System.Reflection;
using BossRush;
using UnityEngine;
using UnityEngine.SceneManagement;

internal static class Program
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
    private static int assertions;
    private static void Check(bool condition, string message)
    { assertions++; if (!condition) throw new InvalidOperationException(message); }
    private static void Near(float actual, float expected, string message)
    { Check(Math.Abs(actual - expected) <= 0.001f, message + ": expected " + expected + ", got " + actual); }
    private static T Get<T>(object target, string field) { return (T)target.GetType().GetField(field, Flags).GetValue(target); }
    private static void Set(object target, string field, object value) { target.GetType().GetField(field, Flags).SetValue(target, value); }
    private static void Invoke(object target, string method) { target.GetType().GetMethod(method, Flags).Invoke(target, null); }

    private sealed class Subject : IDisposable
    {
        internal readonly CharacterMainControl Player, Npc;
        internal readonly GreedyMimicEncounter Encounter;
        internal HealthSimpleBase Health { get { return Get<HealthSimpleBase>(Encounter, "health"); } }
        internal DamageReceiver Receiver { get { return Get<DamageReceiver>(Encounter, "receiver"); } }
        internal GreedyMimicVisual Visual { get { return Get<GreedyMimicVisual>(Encounter, "visual"); } }
        internal Subject(bool medicine)
        {
            FieldAdventureSupport.Notices.Clear(); Physics.Blocked = false;
            GreedyMimicTerrain.WallBlocksShells = false; GreedyMimicTerrain.WallZ = 0.5f;
            Player = new GameObject("MainPlayer").AddComponent<CharacterMainControl>(); Player.IsMainCharacter = true;
            Player.Health = Player.gameObject.AddComponent<Health>();
            Player.transform.position = new Vector3(0, 0, 5);
            Npc = new GameObject("Npc").AddComponent<CharacterMainControl>();
            CharacterMainControl.Main = Player;
            Encounter = new GreedyMimicEncounter(new ModBehaviour(), default(Scene), Vector3.zero, Player);
            if (medicine)
            {
                Encounter.Rules.Feed(GreedyMimicFood.Medicine);
                Invoke(Encounter, "CreateReceiver");
            }
            Near(Health.HealthValue, Encounter.Rules.MaximumHealth, "production receiver activates only after official health assembly");
            Check(Receiver.simpleHealth == Health && Health.dmgReceiver == Receiver, "production simple receiver is wired in both directions");
        }
        internal void Hit(float raw, float factor = 1, bool critical = false, CharacterMainControl source = null, bool fromMain = true)
        {
            Receiver.Hurt(new DamageInfo(fromMain ? Player : source)
            { damageValue = raw, critRate = critical ? 1 : -1, critDamageFactor = factor });
        }
        internal void BeginRecovery()
        {
            Hit(200); // 真实官方扣血唤醒，再经生产 BeginAttack 进入已学习的回血轮次。
            Set(Encounter, "attackTurn", 1); Set(Encounter, "cooldown", 0f);
            Encounter.Tick(0.01f, Player);
            Check(Get<GreedyMimicAttack>(Encounter, "attack") == GreedyMimicAttack.Recovery && Get<float>(Encounter, "warningLeft") > 0f,
                "production learned attack enters recovery charge");
            Near(Get<float>(Encounter, "recoveryDamage"), 0, "recovery begins with empty damage credit");
        }
        public void Dispose()
        {
            HealthSimpleBase previous = Health; DamageReceiver receiver = Receiver; GameObject root = Visual.Root;
            Encounter.Dispose(); Encounter.Dispose();
            Check(previous == null && receiver == null && root == null, "dispose destroys receiver components and visual subtree using Unity null semantics");
            Check(Get<HealthSimpleBase>(Encounter, "health") == null && !Get<bool>(Encounter, "subscribed"), "dispose releases event owner");
            UnityEngine.Object.Destroy(Player.gameObject); UnityEngine.Object.Destroy(Npc.gameObject);
            CharacterMainControl.Main = null;
        }
    }

    private static void RecoveryCase(string name, float raw, float factor, bool critical, float expectedDamage, bool interrupt)
    {
        using (var subject = new Subject(true))
        {
            subject.BeginRecovery();
            float initial = subject.Health.HealthValue;
            subject.Hit(raw, factor, critical);
            float afterHit = subject.Health.HealthValue;
            Near(initial - afterHit, expectedDamage, name + ": official health deduction");
            Near(Get<float>(subject.Encounter, "recoveryDamage"), Math.Max(0f, expectedDamage), name + ": interrupt credits real positive health loss");
            subject.Encounter.Tick(2.8f, subject.Player);
            Near(subject.Health.HealthValue, interrupt ? afterHit : afterHit + subject.Encounter.Rules.Recovery(afterHit), name + ": recovery result");
            bool notice = FieldAdventureSupport.Notices.Contains("The bottle jams! Healing interrupted.");
            Check(notice == interrupt, name + ": interrupt notice matches damage threshold");
            Console.WriteLine("PASS " + name + " damage=" + expectedDamage + " interrupted=" + notice);
        }
    }

    private static void RecoveryThresholds()
    {
        RecoveryCase("ordinary below", 44.99f, 1, false, 44.99f, false);
        RecoveryCase("ordinary exact", 45f, 1, false, 45f, true);
        RecoveryCase("ordinary above", 45.01f, 1, false, 45.01f, true);
        RecoveryCase("critical exact", 22.5f, 2, true, 45f, true);
        RecoveryCase("critical below", 22.49f, 2, true, 44.98f, false);
        RecoveryCase("critical above", 22.51f, 2, true, 45.02f, true);
        RecoveryCase("critical sixty", 30f, 2, true, 60f, true);
        RecoveryCase("unrolled factor ignored", 30f, 2, false, 30f, false);
        RecoveryCase("zero critical factor", 50f, 0, true, 0f, false);
        RecoveryCase("negative critical factor heals", 50f, -1, true, -50f, false);
        RecoveryCase("negative damage heals", -10f, 2, true, -20f, false);
        RecoveryCase("zero raw damage", 0f, 2, true, 0f, false);
    }

    private static void FilterAndAccumulation()
    {
        using (var subject = new Subject(true))
        {
            subject.BeginRecovery(); float initial = subject.Health.HealthValue;
            subject.Hit(1000f, 2, true, subject.Npc, false);
            subject.Hit(1000f, 2, true, null, false);
            Near(subject.Health.HealthValue, initial, "non-main and missing sources have official zero damage multiplier");
            Near(Get<float>(subject.Encounter, "recoveryDamage"), 0, "non-main and missing sources cannot interrupt recovery");
            subject.Hit(20f, 2, true); subject.Hit(4.99f);
            Near(Get<float>(subject.Encounter, "recoveryDamage"), 44.99f, "mixed actual damage accumulates just below threshold");
            subject.Encounter.Tick(0.1f, subject.Player);
            Check(!FieldAdventureSupport.Notices.Contains("The bottle jams! Healing interrupted."), "subthreshold accumulated damage keeps charging");
            subject.Hit(0.02f);
            Near(Get<float>(subject.Encounter, "recoveryDamage"), 45.01f, "mixed actual damage crosses threshold");
            subject.Encounter.Tick(0.1f, subject.Player);
            Check(FieldAdventureSupport.Notices.Contains("The bottle jams! Healing interrupted."), "accumulated critical and normal hits interrupt");
            float credit = Get<float>(subject.Encounter, "recoveryDamage");
            subject.Hit(10f);
            Near(Get<float>(subject.Encounter, "recoveryDamage"), credit, "damage outside charge does not enter recovery credit");
        }
        using (var subject = new Subject(true))
        {
            subject.BeginRecovery(); float initial = subject.Health.HealthValue;
            subject.Health.onlyReceiveExplosion = true; subject.Hit(100f, 2, true);
            Near(subject.Health.HealthValue, initial, "official rejected damage never reaches owner");
            Near(Get<float>(subject.Encounter, "recoveryDamage"), 0, "official rejected damage earns no interrupt credit");
        }
        using (var subject = new Subject(false))
        {
            subject.Hit(10f, 0, true);
            Check(!Get<bool>(subject.Encounter, "fighting"), "zero applied damage cannot wake the encounter");
            subject.Hit(-10f);
            Check(!Get<bool>(subject.Encounter, "fighting"), "healing cannot wake the encounter");
            subject.Hit(10f);
            Check(Get<bool>(subject.Encounter, "fighting"), "ordinary positive damage wakes the encounter");
        }
    }

    private static void Begin(Subject subject, Vector3 player)
    {
        subject.Player.transform.position = player;
        Invoke(subject.Encounter, "BeginCombat"); Set(subject.Encounter, "cooldown", 0f);
        subject.Encounter.Tick(0.01f, subject.Player);
    }

    private static void TongueAndPounce()
    {
        foreach (float distance in new[] { 3f, 8.99f })
            using (var subject = new Subject(false))
            {
                Begin(subject, new Vector3(0, 0, distance));
                Check(Get<GreedyMimicAttack>(subject.Encounter, "attack") == GreedyMimicAttack.Bite && Get<float>(subject.Encounter, "warningLeft") > 0f
                    && subject.Visual.LaneShows == 1, "close bite telegraphs a locked tongue lane at " + distance);
                subject.Encounter.Tick(0.8f, subject.Player);
                Check(subject.Player.Health.DamageCalls == 1 && subject.Visual.TongueStrikes == 1, "tongue lash lands inside its lane at " + distance);
                Near(subject.Visual.TongueTarget.z, distance, "tongue strikes the locked endpoint at " + distance);
                Near(subject.Player.Health.LastDamage, 20f, "tongue keeps the bite damage budget at " + distance);
            }
        using (var subject = new Subject(false))
        {
            Begin(subject, new Vector3(0, 0, 6f));
            subject.Player.transform.position = new Vector3(1.5f, 0, 6f);
            subject.Encounter.Tick(0.8f, subject.Player);
            Check(subject.Player.Health.DamageCalls == 0 && subject.Visual.TongueStrikes == 1, "stepping out of the locked lane dodges the tongue");
        }
        using (var subject = new Subject(false))
        {
            Begin(subject, new Vector3(0, 0, 12f));
            Check(Get<GreedyMimicAttack>(subject.Encounter, "attack") == GreedyMimicAttack.Pounce && subject.Visual.CircleShows == 1,
                "a far bite turn becomes a telegraphed pounce");
            subject.Encounter.Tick(1.06f, subject.Player);
            Check(Get<float>(subject.Encounter, "leapLeft") > 0f && subject.Player.Health.DamageCalls == 0, "airborne pounce deals no damage before landing");
            for (int i = 0; i < 6; i++) subject.Encounter.Tick(0.1f, subject.Player);
            Near(subject.Visual.Root.transform.position.z, 12f, "pounce lands on the locked landing point");
            Check(subject.Visual.LeapFrames > 0 && subject.Visual.Slams == 1 && subject.Player.Health.DamageCalls == 1, "landing slam hits a player inside the ring");
            Near(subject.Player.Health.LastDamage, 26f, "unfed pounce damage budget");
        }
        using (var subject = new Subject(false))
        {
            Begin(subject, new Vector3(0, 0, 30f));
            subject.Encounter.Tick(1.06f, subject.Player);
            for (int i = 0; i < 6; i++) subject.Encounter.Tick(0.1f, subject.Player);
            Near(subject.Visual.Root.transform.position.z, GreedyMimicRules.MaximumLeap, "a long pounce is capped at the maximum leap");
            Check(subject.Player.Health.DamageCalls == 0, "a landing ring that misses the player deals no damage");
        }
        using (var subject = new Subject(false))
        {
            GreedyMimicTerrain.RejectLanding = true;
            try
            {
                Begin(subject, new Vector3(0, 0, 20f));
                Check(Get<float>(subject.Encounter, "warningLeft") == 0f && subject.Visual.CircleShows == 0 && subject.Player.Health.DamageCalls == 0,
                    "no valid landing produces no phantom attack");
            }
            finally { GreedyMimicTerrain.RejectLanding = false; }
        }
        using (var subject = new Subject(false))
        {
            Begin(subject, new Vector3(0, 0, 6f));
            subject.Player.transform.position = new Vector3(0, 0, 45.01f);
            subject.Encounter.Tick(0.8f, subject.Player);
            Check(subject.Player.Health.DamageCalls == 0 && subject.Visual.TongueStrikes == 0, "leaving combat range cancels a locked tongue");
        }
    }

    private static void ShellArmor()
    {
        DamageReceiver receiver;
        using (var subject = new Subject(false))
        {
            receiver = subject.Receiver;
            var closed = new DamageInfo(subject.Player) { damageValue = 100f };
            subject.Visual.MouthOpen = false; ReceiverDamageScaling.Apply(receiver, ref closed);
            Near(closed.damageValue, 100f * GreedyMimicRules.ShellArmor, "a closed iron shell only takes the armored share");
            var open = new DamageInfo(subject.Player) { damageValue = 100f };
            subject.Visual.MouthOpen = true; ReceiverDamageScaling.Apply(receiver, ref open);
            Near(open.damageValue, 100f, "an open mouth takes full damage");
            var heal = new DamageInfo(subject.Player) { damageValue = -50f };
            subject.Visual.MouthOpen = false; ReceiverDamageScaling.Apply(receiver, ref heal);
            Near(heal.damageValue, -50f, "armor never scales healing");
        }
        var after = new DamageInfo(null) { damageValue = 100f };
        ReceiverDamageScaling.Apply(receiver, ref after);
        Near(after.damageValue, 100f, "disposing the encounter unregisters its armor");
        Check(!ReceiverDamageScaling.IsArmed, "no stale armor registrations remain after dispose");
    }

    private static void PounceWallCase(float offset, float height, bool blocked, bool expectedHit, string label)
    {
        using (var subject = new Subject(false))
        {
            Begin(subject, new Vector3(0, 0, 12f));
            subject.Encounter.Tick(1.06f, subject.Player);
            Check(Get<float>(subject.Encounter, "leapLeft") > 0f, label + ": leap starts before cover changes");
            // 起跳后玩家绕到落点侧面；障碍只改变落地伤害路径，不否决合法起跳或落点。
            subject.Player.transform.position = new Vector3(offset, height, 12f);
            Physics.Blocked = blocked;
            for (int i = 0; i < 6; i++) subject.Encounter.Tick(0.1f, subject.Player);
            Check(subject.Player.Health.DamageCalls == (expectedHit ? 1 : 0), label);
            Check(subject.Visual.Slams == 1 && Get<float>(subject.Encounter, "leapLeft") == 0f,
                label + ": the landing slam still finishes once");
            Near(subject.Visual.Root.transform.position.z, 12f, label + ": cover does not move the locked landing point");
        }
    }

    private static void PounceWalls()
    {
        PounceWallCase(2f, 0f, true, false, "a wall between landing and player blocks the pounce slam");
        PounceWallCase(2f, 0f, false, true, "an unobstructed player keeps the pounce damage");
        float radius = new GreedyMimicRules().PounceRadius;
        PounceWallCase(radius - 0.01f, 0f, false, true, "inside the pounce radius remains hittable");
        PounceWallCase(radius + 0.01f, 0f, false, false, "outside the pounce radius remains safe");
        PounceWallCase(2f, 2.49f, false, true, "inside the pounce height allowance remains hittable");
        PounceWallCase(2f, 2.5f, false, false, "the pounce height boundary remains safe");
    }

    private static void FlyingVolley()
    {
        using (var subject = new Subject(false))
        {
            subject.Encounter.Rules.Feed(GreedyMimicFood.Ammunition); subject.Encounter.Rules.Feed(GreedyMimicFood.Ammunition);
            Invoke(subject.Encounter, "CreateReceiver");
            subject.Player.transform.position = new Vector3(0, 0, 10f);
            Invoke(subject.Encounter, "BeginCombat"); Set(subject.Encounter, "attackTurn", 1); Set(subject.Encounter, "cooldown", 0f);
            subject.Encounter.Tick(0.01f, subject.Player);
            Check(Get<GreedyMimicAttack>(subject.Encounter, "attack") == GreedyMimicAttack.Volley && subject.Visual.LaneShows == 5, "learned volley telegraphs five lanes");
            subject.Encounter.Tick(1.35f, subject.Player);
            Check(subject.Visual.Muzzles == 1 && subject.Player.Health.DamageCalls == 0, "shells leave the muzzle without instant lane damage");
            Check(Get<float>(subject.Encounter, "warningLeft") > 0f && subject.Visual.LaneShows == 10, "two ammunition meals re-aim a second wave");
            for (int i = 0; i < 40; i++) subject.Encounter.Tick(0.05f, subject.Player);
            Check(subject.Visual.Muzzles == 2 && subject.Player.Health.DamageCalls == 2, "each flying wave can hit a standing player once");
            Near(subject.Player.Health.LastDamage, 26f, "two ammunition meals volley damage");
            Check(subject.Visual.ShellPops >= 2, "shells burst on hit or at range");
        }
        using (var subject = new Subject(false))
        {
            subject.Encounter.Rules.Feed(GreedyMimicFood.Ammunition); Invoke(subject.Encounter, "CreateReceiver");
            subject.Player.transform.position = new Vector3(0, 0, 10f);
            Invoke(subject.Encounter, "BeginCombat"); Set(subject.Encounter, "attackTurn", 1); Set(subject.Encounter, "cooldown", 0f);
            subject.Encounter.Tick(0.01f, subject.Player); subject.Encounter.Tick(1.35f, subject.Player);
            subject.Player.transform.position = new Vector3(1.05f, 0, 10f);
            for (int i = 0; i < 30; i++) subject.Encounter.Tick(0.05f, subject.Player);
            Check(subject.Player.Health.DamageCalls == 0, "sidestepping after release dodges the flying shells");
        }
    }

    private static void ShellWallCase(float playerZ, float wallZ, float playerX, bool expectedHit, string label)
    {
        using (var subject = new Subject(false))
        {
            subject.Player.transform.position = new Vector3(playerX, 0, playerZ);
            Get<bool[]>(subject.Encounter, "shellActive")[0] = true;
            Get<Vector3[]>(subject.Encounter, "shellPosition")[0] = new Vector3(0, 1.2f, 0);
            Get<Vector3[]>(subject.Encounter, "shellDirection")[0] = new Vector3(0, 0, 1);
            GreedyMimicTerrain.WallZ = wallZ; GreedyMimicTerrain.WallBlocksShells = true;
            subject.Encounter.GetType().GetMethod("TickShells", Flags).Invoke(subject.Encounter, new object[] { 0.1f, subject.Player });
            Check(subject.Player.Health.DamageCalls == (expectedHit ? 1 : 0), label);
            Check(!Get<bool[]>(subject.Encounter, "shellActive")[0] && subject.Visual.ShellPops == 1,
                label + ": shell stops once at the wall or player");
            Check(Get<bool[]>(subject.Encounter, "waveHit")[0] == expectedHit,
                label + ": a blocked shell does not spend the wave hit");
            if (!expectedHit && wallZ <= GreedyMimicRules.ShellSpeed * 0.1f)
                Near(Get<Vector3[]>(subject.Encounter, "shellPosition")[0].z, wallZ,
                    label + ": shell ends on the nearest wall");
        }
    }

    private static void FlyingVolleyWalls()
    {
        ShellWallCase(1f, 0.5f, 0f, false, "a wall before the player blocks same-frame shell damage");
        ShellWallCase(0.6f, 0.5f, 0f, false, "the hit radius cannot reach through a nearby wall");
        ShellWallCase(0.5f, 0.5f, 0f, false, "the wall wins when the player centre is exactly on its boundary");
        ShellWallCase(0.49f, 0.5f, 0f, true, "a player immediately before the wall still takes the shell hit");
        ShellWallCase(0.25f, 1.2f, 0.79f, true, "a player in front of the wall retains the existing hit width");
        ShellWallCase(0.25f, 1.2f, 0.81f, false, "a player outside the existing hit width remains safe");
        ShellWallCase(1f, 2f, 0f, true, "a wall beyond this frame cannot block an earlier player hit");
    }

    /// <summary>岚君来了：没喂过、没惊动的自己走开，不掉东西；喂过的、打起来的留着。</summary>
    private static void Leaving()
    {
        GreedyMimicInventory.Rewards = 0;
        using (var subject = new Subject(false))
        {
            subject.Encounter.Leave(); subject.Encounter.Leave();
            Check(subject.Visual.Leaves == 1 && subject.Receiver == null && !Get<bool>(subject.Encounter, "subscribed"), "an untouched mimic leaves once and stops taking hits");
            Check(!subject.Encounter.Finished, "leaving waits for the sinking animation");
            subject.Encounter.Tick(1.29f, subject.Player);
            Check(!subject.Encounter.Finished, "leaving is still visible just before its duration");
            subject.Encounter.Tick(0.02f, subject.Player);
            Check(subject.Encounter.Finished && GreedyMimicInventory.Rewards == 0 && FieldAdventureSupport.Notices.Count == 0, "leaving drops nothing and says nothing");
            Check(subject.Player.Health.DamageCalls == 0, "a leaving mimic never attacks");
        }
        using (var subject = new Subject(true))
        {
            subject.Encounter.Leave();
            Check(subject.Visual.Leaves == 0 && subject.Receiver != null, "a fed mimic stays with what it was given");
        }
        using (var subject = new Subject(false))
        {
            subject.Hit(10f);
            subject.Encounter.Leave();
            Check(subject.Visual.Leaves == 0 && Get<bool>(subject.Encounter, "fighting"), "a fight already started is finished");
        }
    }

    private static void MovingHouses()
    {
        using (var plain = new Subject(false))
            Check(!plain.Visual.Root.transform.parent, "ordinary raid keeps its original scene root");
        var world = MyriadWorld.Visit = new MyriadWorld();
        try
        {
            world.Origin.position = new Vector3(1, 0, 1);
            world.Next.position = new Vector3(0, 0, 16);
            using (var subject = new Subject(false))
            {
                var root = subject.Visual.Root.transform;
                Check(root.parent == world.Origin && root.position.sqrMagnitude < .001f, "mimic binds its actual position to the starting floor");
                Begin(subject, new Vector3(0, 0, 12f));
                subject.Encounter.Tick(1.06f, subject.Player);
                for (int i=0; i<5; ++i) subject.Encounter.Tick(.1f, subject.Player);
                Check(root.parent == world.Next && subject.Visual.Slams == 1, "pounce lands on the adjacent owner, with one slam");
                world.Next.position += new Vector3(192f, 0, 0);
                subject.Encounter.Tick(.01f, subject.Player);
                Near(root.position.x, 192, "body follows a full wrap of the landing room");
                Near(Get<Rigidbody>(subject.Encounter,"receiverBody").position.x, 192, "receiver follows a full wrap");
                Near(root.position.z, 12, "wrap retains the local landing offset");
            }
            world.Next.position = new Vector3(0, 0, 16);
            using (var subject = new Subject(false))
            {
                Begin(subject, new Vector3(0, 0, 12f));
                subject.Encounter.Tick(1.06f, subject.Player);
                subject.Encounter.Tick(.1f, subject.Player);
                world.Open = false;
                world.Next.position += new Vector3(1, 0, 0);
                for (int i=0; i<5; ++i) subject.Encounter.Tick(.1f, subject.Player);
                Near(subject.Visual.Root.transform.position.x, 1, "moving floor carries an airborne arrival");
                Check(subject.Player.Health.DamageCalls == 0 && subject.Visual.Slams == 0, "no slam on a different floor");
                Check(!Get<BoxCollider>(subject.Encounter, "bodyCollider").enabled && subject.Visual.OutsideDeck, "inactive layer suspends targeting and HUD");
                world.Open = true;
                subject.Encounter.Tick(.01f, subject.Player);
                Check(Get<BoxCollider>(subject.Encounter, "bodyCollider").enabled && !subject.Visual.OutsideDeck, "returning to the floor restores targeting and HUD");
            }
            using (var subject = new Subject(false))
            {
                subject.Encounter.Rules.Feed(GreedyMimicFood.Ammunition);
                subject.Encounter.Rules.Feed(GreedyMimicFood.Ammunition);
                Invoke(subject.Encounter, "CreateReceiver");
                Invoke(subject.Encounter,"BeginCombat"); Set(subject.Encounter,"attackTurn",1); Set(subject.Encounter,"cooldown",0f);
                subject.Encounter.Tick(.01f, subject.Player);
                subject.Encounter.Tick(1.35f, subject.Player);
                Check(Array.Exists(subject.Visual.ShellVisible, v => v), "volley in flight before a beat");
                world.Open = false;
                subject.Encounter.Tick(.1f, subject.Player);
                Check(!Array.Exists(subject.Visual.ShellVisible, v => v) && Get<float>(subject.Encounter,"warningLeft") == 0,
                    "sliding floor clears the old volley and second warning");
                world.Open = true;
                subject.Encounter.Tick(.1f, subject.Player);
                Check(subject.Visual.Muzzles == 1 && subject.Encounter.Rules.Meals == 2 && subject.Player.Health.DamageCalls == 0,
                    "returning preserves meals without replaying a stale attack");
                Set(subject.Encounter,"attackTurn",1);
                Set(subject.Encounter,"cooldown",0f);
                subject.Encounter.Tick(.01f, subject.Player);
                subject.Encounter.Tick(1.35f, subject.Player);
                Check(Array.Exists(subject.Visual.ShellVisible, v => v), "sudden floor removal during a new volley");
                UnityEngine.Object.Destroy(world.Origin.gameObject);
                subject.Encounter.Tick(.01f, subject.Player);
                Check(subject.Encounter.Finished && !Array.Exists(Get<bool[]>(subject.Encounter,"shellActive"), v => v),
                    "external floor removal ends the encounter and clears every live projectile");
            }
        }
        finally { MyriadWorld.Visit = null; }
    }

    private static void Main()
    {
        RecoveryThresholds(); FilterAndAccumulation(); TongueAndPounce(); PounceWalls(); FlyingVolley(); FlyingVolleyWalls(); ShellArmor(); Leaving();
        MovingHouses();
        Console.WriteLine("PASS FieldAdventureMimicRuntime: " + assertions + " assertions; real Encounter, Rules, official HealthSimpleBase and DamageReceiver; host/visual are stubs.");
    }
}
