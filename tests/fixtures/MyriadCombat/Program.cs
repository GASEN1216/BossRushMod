using System;
using System.Globalization;
using System.Linq;
using BossRush;

internal static partial class Program
{
    private static void Check(bool value, string label)
    {
        if (!value) throw new Exception(label);
    }

    private static void Main()
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        Roster();
        Benchmarks();
        Attacks();
        Effects();
        Console.WriteLine("PASS MyriadCombat");
    }

    // 本机 resources.assets 中的原版血量和通用伤害。地盘头目要保留这些差异。
    private static CharacterRandomPreset Source(MyriadSlot slot)
    {
        var src = new CharacterRandomPreset { name = slot.Preset, nameKey = "vanilla", health = 101f, damageMultiplier = .1f };
        if (slot.Post != MyriadPost.Turf) return src; // 反例：岗位不能误读宿主的假参照
        switch (slot.Preset)
        {
            case "EnemyPreset_Boss_Speedy_Ice": src.health = 226; src.damageMultiplier = .8f; break;
            case "EnemyPreset_Boss_Snow_Fleeze": src.health = 350; src.damageMultiplier = 1f; break;
            case "EnemyPreset_Boss_PMCLeader": src.health = 550; src.damageMultiplier = .95f; break;
            case "EnemyPreset_Boss_BALeader": src.health = 250; src.damageMultiplier = 1f; break;
            case "EnemyPreset_Boss_Snow_BigIce": src.health = 300; src.damageMultiplier = 1f; break;
            case "EnemyPreset_Boss_Island_UltraMan": src.health = 400; src.damageMultiplier = 1f; break;
            case "EnemyPreset_Boss_Killa": src.health = 415; src.damageMultiplier = 1.15f; break;
            case "EnemyPreset_Prison_Boss": src.health = 135; src.damageMultiplier = 1.35f; break;
            default: throw new Exception(slot.Preset);
        }
        return src;
    }

    private static void Roster()
    {
        var roster = MyriadCombatTuning.Roster;
        Check(roster.Count == 111 && roster.Select(s => s.Id).SequenceEqual(Enumerable.Range(0,111)), "body ids");
        Check(MyriadCombatTuning.ActiveLimit == 16, "active cap");
        var vault = roster.Where(s => s.VaultGuard).ToArray();
        var gallery = roster.First(s => s.Deck == MyriadDeck.Gallery && s.Post == MyriadPost.Guard);
        var wellCrew = roster.Where(s => s.Follows == MyriadChief.Strings).ToArray();
        Check(vault.Length == 3 && vault.All(s => s.Post == MyriadPost.Puppet && s.Deck == MyriadDeck.Gallery), "vault crew");
        Check(wellCrew.Length == 3 && wellCrew.All(s => !s.VaultGuard), "strings crew is separate");
        // 假金库按三具、两具、一具、全灭四种状态重进，未上场的活人不能被普通岗位挤掉。
        for (int survivors = 3; survivors >= 0; --survivors)
        {
            int ordinary = MyriadCombatTuning.Available(MyriadDeck.Gallery, survivors, gallery);
            Check(ordinary == 16 - survivors, "released dead guards");
            for (int visible = 0; visible < survivors; ++visible)
            {
                int remaining = survivors - visible;
                Check(ordinary + visible < MyriadCombatTuning.Available(MyriadDeck.Gallery, remaining, vault[visible]),
                    "missing slot for returning guard");
                Check(ordinary + visible == MyriadCombatTuning.Available(MyriadDeck.Gallery, remaining, gallery),
                    "reserve stolen while issuing occupants");
            }
            Check(wellCrew.All(s => MyriadCombatTuning.Available(MyriadDeck.Well, survivors, s) == 16), "cross-floor budget");
        }
        Console.WriteLine("VAULT PASS entry and return with 3/2/1/0 survivors, three independent well puppets");
        for (int mask = 0; mask < 4; ++mask)
        {
            bool half = (mask & 1) != 0, guests = (mask & 2) != 0;
            int[] houses = new int[48];
            int armory = 0, table = 0;
            foreach (var slot in roster.Where(s => s.Deck == MyriadDeck.Gallery && s.Post == MyriadPost.Guard))
            {
                int station = MyriadCombatTuning.GuardStation(slot.Member, half, guests, out int place);
                ++houses[station];
                if (place < 0) continue;
                Check(place < 4 && (station == 4 || station == 19), "guard seat outside site");
                if (station == 4) armory |= 1 << place;
                else table |= 1 << place;
            }
            Check(armory == (half ? 15 : 0) && houses[4] == (half ? 4 : 1) &&
                table == (guests ? 15 : 0) && houses[19] == (guests ? 4 : 0), "state crews and seat uniqueness");
            Check(houses.Sum() == 18 && houses[2] == 2 && houses[11] == 2 && houses[17] == 2 &&
                houses[9] == 1 && houses[3] == 1 && houses[10] == 1, "lost guest dialogue or water/stage guard");
        }
        Console.WriteLine("GUARDS PASS 4 rack/tea combinations, 18 hall guards, 4 distinct seats each, 6 fixed posts");
        int[][] byDeck = {
            new[] { 0,0,10,0,0,0,0,0,0,3,3,1 }, new[] { 18,0,0,8,8,3,3,3,0,3,3,9 },
            new[] { 8,12,0,0,0,3,2,0,0,2,2,2 }, new[] { 0,0,0,0,0,0,0,0,4,0,0,1 } };
        for (int deck = 0; deck < byDeck.Length; deck++)
        for (int post = 0; post < byDeck[deck].Length; post++)
            Check(roster.Count(s => (int)s.Deck == deck && (int)s.Post == post) == byDeck[deck][post], $"deck {deck} post {post}");
        foreach (MyriadTurf turf in Enum.GetValues(typeof(MyriadTurf)))
        {
            if (turf == MyriadTurf.None) continue;
            var pair = roster.Where(s => s.Turf == turf).ToArray();
            Check(pair.Length == 2 && pair[0].Deck == pair[1].Deck && pair.Count(s => s.Post == MyriadPost.Turf) == 1
                && pair.Count(s => s.Post == MyriadPost.Escort) == 1, "turf " + turf);
        }
        Check(roster.Where(s => s.Post == MyriadPost.Turf).Select(s => s.Preset).Distinct().Count() == 8, "turf diversity");
        Check(roster.Count(s => s.Follows == MyriadChief.Drum) == 4 && roster.Count(s => s.Follows == MyriadChief.Strings) == 3, "followers");
        Check(roster.Where(s => s.Post == MyriadPost.Named).Select(s => s.Chief).Distinct().Count() == 12, "chief ids");
        Check(roster.Where(s => s.Post == MyriadPost.Named).Select(s => s.NameKey).Distinct().Count() == 12, "chief keys");
        foreach (var slot in roster)
        {
            var source = Source(slot);
            float life = source.health, damage = source.damageMultiplier;
            var clone = source.Clone();
            MyriadCombatTuning.Tune(clone, source, slot, 1f);
            float first = clone.health, hit = clone.damageMultiplier;
            MyriadCombatTuning.Tune(clone, source, slot, 1.5f);
            Check(source.health == life && source.damageMultiplier == damage && source.nameKey == "vanilla"
                && source.setActiveByPlayerDistance, "mutated template");
            Check(!clone.setActiveByPlayerDistance && clone.forceTracePlayerDistance == 0f && clone.dropBoxOnDead, "distance sleep/loot");
            Check(hit == clone.damageMultiplier && hit >= 1.19f && hit < 2.1f, "compounded damage");
            switch (slot.Post)
            {
                case MyriadPost.Named:
                    int expected = slot.Chief == MyriadChief.Drum ? 1800 : slot.Chief == MyriadChief.Gates ? 700 :
                        slot.Deck == MyriadDeck.Gallery && slot.Chief != MyriadChief.NightWatch &&
                        slot.Chief != MyriadChief.Lanterns && slot.Chief != MyriadChief.Abacus ? 1400 : 1000;
                    Check(clone.isBoss && clone.nameKey.StartsWith("BossRush_Myriad_") && first == expected &&
                        clone.health == 1.5f * expected, "body life " + slot.Chief);
                    break;
                case MyriadPost.Turf:
                    Check(clone.nameKey == "vanilla" && clone.isBoss && first == 1000f && clone.health == 1500f &&
                        clone.damageMultiplier == damage * 1.5f, "turf floor/identity");
                    break;
                default:
                    float[] hp = {330,450,675,255,600,240,622.5f,375,450,450};
                    Check(first == hp[(int)slot.Post] && clone.health == first && !clone.isBoss, "post life " + slot.Post);
                    bool elite = new[]{MyriadPost.Ranger,MyriadPost.Marksman,MyriadPost.Mover,MyriadPost.Drummer,MyriadPost.Escort}.Contains(slot.Post);
                    Check(slot.Tier == (elite ? SkyIslandEnemyTier.Elite : SkyIslandEnemyTier.Scav), "tier " + slot.Post);
                    break;
            }
            bool refused = false;
            try { MyriadCombatTuning.Tune(source, source, slot, 1f); }
            catch (ArgumentException) { refused = true; }
            Check(refused, "allowed tuning a template");
        }
        Console.WriteLine("ROSTER PASS 17/58/31/5, 111 bodies, 78 posts, 8 turf pairs, 4 drummers, 12 identities (13 bodies)");
    }

    // Health.Hurt 的单物理分量、非暴击、无元素抗性分支。这里只做离线估算。
    private static float Hurt(float raw, float armor, float pierce, float difficulty)
    {
        return Math.Max(1f, raw * difficulty * 2f / (Math.Clamp(armor - pierce, 0f, 999f) + 2f));
    }

    private static string Fire(float max, bool paced, float share, float magazine, int rounds, float rate, float reload)
    {
        var clock = new BossKillClock();
        float seconds = BossKillPaceRules.SecondsFor(max), hp = max;
        float damage = share * magazine / rounds;
        for (int i = 0; i < 5000; i++)
        {
            float t = i / rate + (i / rounds) * reload;
            hp -= paced ? clock.Take(damage, hp, max, seconds, t) : damage;
            if (hp > .0001f) continue;
            Check(!paced || t + .01f >= seconds, "kill clock bypass");
            return $"{t:F2} s / {i + 1} / {i / rounds + 1}";
        }
        throw new Exception("never killed");
    }

    private static string Falls(float damage, float difficulty, int player = 100)
    {
        return string.Join("/", new[] { 0, 6, 12 }.Select(a => (int)Math.Ceiling(player / Hurt(damage, a, 3, difficulty))));
    }

    private static void Benchmarks()
    {
        Console.WriteLine("| 身份 | 生命 | 伤害倍率 | M14 | MK-47 | ASh-12 | 47 血 ×1 | 47 血 ×1.5 | 100 血 ×1 | 100 血 ×1.5 |");
        Console.WriteLine("|---|---:|---:|---|---|---|---|---|---|---|");
        foreach (var group in MyriadCombatTuning.Roster.GroupBy(s => new { s.Post, s.Chief, Boss = s.Post == MyriadPost.Turf ? s.Turf : MyriadTurf.None }))
        {
            var s = group.First();
            var source = Source(s);
            var clone = source.Clone();
            MyriadCombatTuning.Tune(clone, source, s, 1);
            bool paced = s.Post == MyriadPost.Named;
            string name = paced ? s.Chief.ToString() : s.Post == MyriadPost.Turf ? s.Turf.ToString() : s.Post.ToString();
            foreach (float share in s.Chief == MyriadChief.Gates ? new[] { MyriadGatePair.Damage(1,0,1,true), MyriadGatePair.Damage(1,0,0,true) } : new float[] { 1 })
            {
                float hp = clone.health, raw = 17 * clone.damageMultiplier;
                string a = Fire(hp, paced, share, 2544, 60, 11.67f, 3);
                string b = Fire(hp, paced, share, 3080, 90, 12, 2.6f);
                string c = Fire(hp, paced, share, 3762, 60, 8.8f, 3.5f);
                string suffix = share == 1 ? "" : " (同屋)";
                Console.WriteLine($"| {name}{suffix} | {hp} | {clone.damageMultiplier:F3} | {a} | {b} | {c} | {Falls(raw,1,47)} | {Falls(raw,1.5f,47)} | {Falls(raw,1)} | {Falls(raw,1.5f)} |");
            }
        }
    }
}
