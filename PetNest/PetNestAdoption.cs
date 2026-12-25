// ============================================================================
// PetNestAdoption.cs - 送走的崽去了谁家；那户人偶尔说一句它的近况
// ============================================================================
// 2026-12-09 生态优化：窝满了只能「放生」，崽就这么没了。现在「送走」时，如果有跟你熟的人（配偶优先，
// 不然好感 2 级以上里最高的），它就去那户人家；图鉴记一笔（PetNestMuseumData.adoptions，最多 40 条）。
// 只留文字：不在 NPC 身边刷实体、不改好感、不给东西。那户人问候 / 闲聊时偶尔说一句它的近况，
// 接点与生日见闻、百兽志见闻同一处（NPCDialogueSystem.GetDialogue），排在两者之间。
// 口吻跟人设：叮当自称「叮当」；无声钟守不开口，只在铜牌上写字。只说见闻，不讲机制。
// 不熟任何人时照旧放回外面，不记。Dev 专用测试 NPC（蓝图 testNpc）不收养。收养记录已在读档和复制时过滤空条目。
// ============================================================================

using System.Collections.Generic;

namespace BossRush
{
    internal static class PetNestAdoption
    {
        /// <summary>好感几级以上的人才托付得了。</summary>
        private const int MinLevel = 2;

        /// <summary>那户人每次问候 / 闲聊说一句它近况的机会。</summary>
        private const float LineChance = 0.2f;

        /// <summary>现在送走的话去谁家：配偶优先，不然好感最高的（一样高随便挑一个）。谁都不熟返回 null。</summary>
        internal static string PickHome()
        {
            string spouse = AffinityManager.GetCurrentSpouseNpcId();
            if (CanAdopt(spouse)) return spouse;

            List<string> ids = AffinityManager.GetRegisteredNpcIds();
            string best = null;
            int bestLevel = MinLevel - 1;
            int ties = 0;
            for (int i = 0; i < ids.Count; i++)
            {
                string id = ids[i];
                if (!CanAdopt(id)) continue;
                int level = AffinityManager.GetLevel(id);
                // 不够熟的不算（不能拿「起点」当并列：bestLevel 的初值本身就低于门槛）
                if (level < MinLevel || level < bestLevel) continue;
                if (level > bestLevel)
                {
                    best = id;
                    bestLevel = level;
                    ties = 1;
                    continue;
                }
                // 一样熟：蓄水池抽样，谁都有机会
                ties++;
                if (UnityEngine.Random.Range(0, ties) == 0) best = id;
            }
            return best;
        }

        /// <summary>那户人的名字；查不到返回 null。</summary>
        internal static string HomeName(string npcId)
        {
            INPCAffinityConfig config = string.IsNullOrEmpty(npcId) ? null : AffinityManager.GetNPCConfig(npcId);
            string name = config != null ? config.DisplayName : null;
            return string.IsNullOrEmpty(name) ? null : name;
        }

        /// <summary>图鉴页的一行：「送去别人家的 N 只：叮当家 2 只、羽织家 1 只」；一只都没有返回 null。</summary>
        internal static string DescribeHomes()
        {
            List<PetNestAdoptionEntry> adoptions = PetNestPersistenceAccess.Museum.adoptions;
            if (adoptions.Count == 0) return null;
            List<string> homes = new List<string>();
            List<int> counts = new List<int>();
            for (int i = 0; i < adoptions.Count; i++)
            {
                PetNestAdoptionEntry entry = adoptions[i];
                int at = homes.IndexOf(entry.npcId);
                if (at < 0)
                {
                    homes.Add(entry.npcId);
                    counts.Add(1);
                }
                else counts[at]++;
            }
            List<string> parts = new List<string>();
            int total = adoptions.Count;
            for (int i = 0; i < homes.Count; i++)
            {
                string name = HomeName(homes[i]);
                if (name == null) continue;
                parts.Add(L10n.T(name + "家 " + counts[i] + " 只", name + " " + counts[i]));
            }
            string list = string.Join(L10n.T("、", ", "), parts.ToArray());
            return L10n.T("送去别人家的 " + total + " 只" + (list.Length > 0 ? "：" + list : string.Empty),
                "Living with friends: " + total + (list.Length > 0 ? " (" + list + ")" : string.Empty));
        }

        /// <summary>这位 NPC 这次要不要说一句它家那只崽的近况；不说返回 null。</summary>
        internal static string TryNpcLine(string npcId)
        {
            if (string.IsNullOrEmpty(npcId)) return null;
            List<PetNestAdoptionEntry> adoptions = PetNestPersistenceAccess.Museum.adoptions;
            if (adoptions.Count == 0 || UnityEngine.Random.value >= LineChance) return null;
            PetNestAdoptionEntry pick = null;
            int seen = 0;
            for (int i = 0; i < adoptions.Count; i++)
            {
                PetNestAdoptionEntry entry = adoptions[i];
                if (entry.npcId != npcId || string.IsNullOrEmpty(entry.displayName)) continue;
                seen++;
                if (UnityEngine.Random.Range(0, seen) == 0) pick = entry;
            }
            return pick == null ? null : Line(npcId, pick.displayName, pick.personalityId);
        }

        private static bool CanAdopt(string npcId)
        {
            if (string.IsNullOrEmpty(npcId) || AffinityManager.GetNPCConfig(npcId) == null) return false;
            DuckNpcBlueprint blueprint;
            if (PermanentDuckNpcRegistry.TryGetBlueprint(npcId, out blueprint) && blueprint != null && blueprint.testNpc) return false;
            return true;
        }

        internal static string Line(string npcId, string name, string personalityId)
        {
            if (npcId == BestiaryNews.BellkeeperNpcId)
            {
                return L10n.T("（他在铜牌上写：" + name + "睡在钟底下，钟响也不醒。）",
                    "(He writes on his brass plate: " + name + " sleeps under the bell. Doesn't even wake when it rings.)");
            }
            if (npcId == GoblinAffinityConfig.NPC_ID)
            {
                switch (personalityId)
                {
                    case PetNestTuning.PersonalityLazy:
                        return L10n.T(name + "在叮当铺子里睡了一下午，口水流了一柜台！",
                            name + " slept the whole afternoon in Dingdang's shop and drooled all over the counter!");
                    case PetNestTuning.PersonalityReckless:
                        return L10n.T(name + "今天又跟叮当的锤子较上劲了，叮当只好把锤子挂高一点！",
                            name + " picked a fight with Dingdang's hammer again. Dingdang had to hang it up higher!");
                    case PetNestTuning.PersonalityCautious:
                        return L10n.T(name + "还是躲在货架后面看人。不过叮当一敲铁，它就探出头来了！",
                            name + " still hides behind the shelves. But the moment Dingdang strikes iron, out pops its head!");
                    default:
                        return L10n.T(name + "天天蹲在叮当门口，有人进来就跑过去看是不是你！",
                            name + " sits by Dingdang's door every day and runs over whenever someone comes in, in case it's you!");
                }
            }
            if (npcId == NurseAffinityConfig.NPC_ID)
            {
                switch (personalityId)
                {
                    case PetNestTuning.PersonalityLazy:
                        return L10n.T(name + "总缩在药柜最底格的棉垫上打盹，我换药时都不忍心吵它。",
                            name + " curls up on the cotton mat under the medicine cabinet all day—I hate waking it during rounds.");
                    case PetNestTuning.PersonalityReckless:
                        return L10n.T(name + "刚把整卷纱布滚得满屋都是……行吧，看着还挺精神。",
                            name + " just unspooled a whole bandage across the floor... fine, at least it's lively.");
                    case PetNestTuning.PersonalityCautious:
                        return L10n.T(name + "只敢在我洗完手没消毒水味的时候凑过来。",
                            name + " only edges close once I've washed the antiseptic off my hands.");
                    default:
                        return L10n.T(name + "每天蹲在诊所门槛边盯着路，听见脚步声就竖耳朵。",
                            name + " sits at the clinic step watching the lane, ears up at every footstep.");
                }
            }
            if (npcId == "tidegate_zhabo")
            {
                return L10n.T(name + "老跟着我蹲在闸口看水位，拍一下水花能盯半天。",
                    name + " squats beside me at the sluice watching the waterline—one splash keeps it riveted all morning.");
            }
            if (npcId == "sky_qinghe")
            {
                return L10n.T(name + "帮不上种地，倒挺会往刚浇完水的田埂上打滚，沾一身泥。",
                    name + " isn't much help farming, mostly just rolls on the wet ridges till it's caked in mud.");
            }
            if (npcId == "sky_weibai")
            {
                return L10n.T(name + "最爱盯着风铃穗子跳，扑不到就冲着我哼哼。",
                    name + " loves leaping at the chime tassels—huffs at me whenever it misses.");
            }
            if (npcId == "sky_fuzhou")
            {
                return L10n.T(name + "认得我的绳结，每次收缆它都要叼住尾头往回拽。",
                    name + " knows my mooring ropes—tugs the bitter end every time I coil up.");
            }
            if (npcId == "sky_miantai")
            {
                return L10n.T(name + "嗅见药臼味就打喷嚏，倒学会自己躲回干草窝了。",
                    name + " sneezes every time it sniffs the mortar, so it learned to nap in the hay basket.");
            }
            if (npcId == "sky_zheling")
            {
                return L10n.T(name + "巡夜的时候老跟在我脚后跟，走三步停一步学我望风。",
                    name + " shadows my heels on night watch—stops every three paces like it's checking the wind too.");
            }
            switch (personalityId)
            {
                case PetNestTuning.PersonalityLazy:
                    return L10n.T(name + "在我这儿挺好，就是太能睡，晒着太阳能睡一下午。",
                        name + " is doing fine here. Sleeps a lot, though. Give it some sun and it's out all afternoon.");
                case PetNestTuning.PersonalityReckless:
                    return L10n.T(name + "今天又追着自己的尾巴转了好几圈，拦都拦不住。",
                        name + " chased its own tail round and round again today. No stopping it.");
                case PetNestTuning.PersonalityCautious:
                    return L10n.T(name + "还是有点怕生，不过现在敢从桌子底下出来吃东西了。",
                        name + " is still a bit shy, but it'll come out from under the table to eat now.");
                default:
                    return L10n.T(name + "每天都在门口张望，大概在等你路过。",
                        name + " looks out the door every day. Waiting for you to pass by, I think.");
            }
        }
    }
}
