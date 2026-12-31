using System;
using System.Threading;
using BossRush.Utils;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class MyriadWorld
    {
        // 本趟的拓印只用于去重与提示。保存在 Story 上的仍是上趟带回的字。
        private int wetInk;
        internal int InkFresh { get { return MyriadStoryData.Bits(wetInk & (MyriadInkIndex.ReturnPage-1)); } }
        internal int InkBound { get { return MyriadStoryData.Bits(Story.Ink & (MyriadInkIndex.ReturnPage-1)); } }

        private void NoteInk(string key, char letter)
        {
            int bit = MyriadInkIndex.Bit(key, letter);
            if (!KeepRubbing(bit) || wetInk != bit) return;
            Duckov.UI.NotificationText.Push(L10n.T("拓下一个「" + letter + "」。平安回去，在纸门左柱或楼模翻《万间字帖》。",
                "Copied " + letter + ". Extract safely to read the Copybook at the left doorpost or the model."));
        }

        private bool KeepRubbing(int bit)
        {
            if (disposed || departed != 0 || bit == 0 || ((Story.Ink | wetInk) & bit) != 0 ||
                MyriadRuntimeModule.Persistence?.Stage(ink: bit) != true) return false;
            wetInk |= bit;
            return true;
        }

        private void InkReturned()
        {
            KeepRubbing(MyriadInkIndex.ReturnPage);
        }

        // 只在万问局借用一枚题签，贴在所经门洞的右手边，避开门槛正中的交互和通道。
        private MyriadTalk roomQuestion;
        private MyriadHouse questionHome;
        private int questionSide;
        private bool questionChinese, questionFault, answeringRoom;
        private ulong[] answeredRooms;

        private static string QuestionLabel() { return L10n.T("答这间屋", "Answer this room"); }

        private void TickInkBook(CharacterMainControl who)
        {
            if (!Story.InkQuestions || disposed || questionFault) return;
            if (answeringRoom)
            {
                if (!AtQuestion(questionHome)) Cancel(reading);
                return;
            }
            if (!who || Current == MyriadDeck.Tower || InCloset || Traveling || TokenBusy || BranchCinematic ||
                jarModel || seated || departed != 0 || !CanUseSite() || FloorMoving)
            {
                HideQuestion();
                return;
            }
            var feet = who.transform.position;
            var room = Find(Current, feet);
            if (room == null || Mathf.Abs(feet.y - room.Position.y) > 2f ||
                (answeredRooms != null && (answeredRooms[(int)Current] & 1UL << room.Id) != 0) ||
                (Current != MyriadDeck.Gallery && !SceneSite(room.Front).HasValue))
            {
                HideQuestion();
                return;
            }
            Vector3 here = feet - room.Position;
            bool northSouth = Mathf.Abs(here.z) >= Mathf.Abs(here.x);
            int side = northSouth ? (here.z > 0 ? MyriadGrid.North : MyriadGrid.South) :
                (here.x > 0 ? MyriadGrid.East : MyriadGrid.West);
            if ((room.Doors & side) == 0 || Mathf.Abs(northSouth ? here.x : here.z) > 4.7f ||
                Mathf.Abs(northSouth ? here.z : here.x) < 4.2f)
            {
                HideQuestion();
                return;
            }
            if (roomQuestion && questionChinese != L10n.IsChinese)
            {
                questionChinese = L10n.IsChinese;
                roomQuestion.Rename("AskThisRoom", QuestionLabel());
            }
            if (room == questionHome && side == questionSide && roomQuestion) return;
            try
            {
                if (!roomQuestion) MakeQuestion();
                HideQuestion();
                questionHome = room;
                questionSide = side;
                Vector3 outward = side == MyriadGrid.North ? Vector3.forward : side == MyriadGrid.South ? Vector3.back :
                    side == MyriadGrid.East ? Vector3.right : Vector3.left;
                Vector3 anchor = 8.24f * outward + 1.67f * Vector3.Cross(outward, Vector3.up);
                roomQuestion.transform.SetParent(room.Root, false);
                roomQuestion.transform.localPosition = anchor + Vector3.up * .78f;
                roomQuestion.gameObject.SetActive(true);
            }
            catch (Exception e)
            {
                questionFault = true;
                HideQuestion();
                Debug.LogWarning("[Myriad] door questions " + e.Message);
            }
        }

        private void HideQuestion()
        {
            if (roomQuestion && roomQuestion.gameObject.activeSelf) roomQuestion.gameObject.SetActive(false);
            questionHome = null;
            questionSide = 0;
        }

        private void MakeQuestion()
        {
            questionChinese = L10n.IsChinese;
            if (answeredRooms == null) answeredRooms = new ulong[4];
            roomQuestion = NPCInteractionGroupHelper.GetOrCreateStandaloneInteractable<MyriadTalk>(
                Root, "AskThisRoom", Vector3.zero, marker =>
                {
                    marker.Bind("AskThisRoom", QuestionLabel(), () => reading == null && !serving &&
                        !DialogueManager.IsDialogueActive && !Dialogues.DialogueUI.Active && AtQuestion(questionHome),
                        () => AnswerRoom(questionHome).Forget());
                    var sphere = marker.GetComponent<SphereCollider>();
                    sphere.isTrigger = true;
                    sphere.radius = 1.23f;
                });
            if (!roomQuestion) throw new InvalidOperationException("Missing question marker");
            // 纸面贴地，不给门边加门槛。颜色与廊间画师的粉笔印区分。
            var seal = Utensil(roomQuestion.transform, "QuestionSlip", new Vector3(0,-.747f,0), g =>
            {
                g.Rail(0,0,0,.92f,.009f,.97f,0x5E201B,26);
                g.Rail(0,.006f,0,.868f,.006f,.914f,0xE8B867,27);
                g.Rail(0,.011f,0,.831f,.006f,.879f,0xA4291C,26);
                const int paper = 0xFFF0BD;
                g.Rail(-.264f,.016f,.299f,.075f,.008f,.07f,paper,27);
                g.Rail(-.221f,.016f,.251f,.078f,.008f,.073f,paper,27);
                g.Rail(-.278f,.016f,-.08f,.063f,.008f,.496f,paper,27);
                g.Rail(.096f,.016f,.294f,.433f,.008f,.066f,paper,27);
                g.Rail(.278f,.016f,-.004f,.063f,.008f,.647f,paper,27);
                g.Rail(.219f,.016f,-.3f,.154f,.008f,.062f,paper,27);
                for (int s = -1; s <= 1; s += 2)
                {
                    g.Rail(.129f*s,.016f,-.052f,.057f,.008f,.299f,paper,27);
                    g.Rail(0,.016f,-.052f+.123f*s,.277f,.008f,.056f,paper,27);
                }
            });
            seal.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private bool AtQuestion(MyriadHouse room)
        {
            return room != null && room == questionHome && roomQuestion && roomQuestion.isActiveAndEnabled &&
                !disposed && Session && Session.Ready && !BranchCinematic && !jarModel && !seated && departed == 0 &&
                AtPage(room, roomQuestion) && Find(Current, CharacterMainControl.Main.transform.position) == room &&
                (room.Doors & questionSide) != 0 && (answeredRooms[(int)room.Deck] & 1UL << room.Id) == 0;
        }

        private sealed class DoorRiddle
        {
            internal readonly string[] Prompt, A, B, After;
            internal readonly bool FirstRight;

            internal DoorRiddle(string zh, string en, string a, string first, string b, string second,
                bool firstRight, string reply, string comment)
            {
                Prompt = new[] { zh, en };
                A = new[] { a, first };
                B = new[] { b, second };
                After = new[] { reply, comment };
                FirstRight = firstRight;
            }
        }

        private async UniTaskVoid AnswerRoom(MyriadHouse room)
        {
            if (!AtQuestion(room) || reading != null || DialogueManager.IsDialogueActive || Dialogues.DialogueUI.Active) return;
            var span = reading = new CancellationTokenSource();
            answeringRoom = true;
            UIInputManager.OnCancelEarly += ClosePage;
            try
            {
                const string key = "BossRush_Myriad_Question";
                LocalizationHelper.InjectLocalization(key, L10n.T("万问", "Myriad Questions"));
                paperReader = DialogueActorFactory.Create(roomQuestion.gameObject, key, key, Vector3.up);
                if (!paperReader) return;
                var quiz = AskRoom(room);
                // 翻牌和换位都不消费本局的掉落或挪排随机数。
                bool swap = ((room.Id + Story.Visits + CellOf(room.Deck, room.Id)) & 1) != 0;
                var choices = new[] { swap ? quiz.B : quiz.A, swap ? quiz.A : quiz.B, MyriadLines.Pair("UI.cancel") };
                int failures = DialogueManager.SequenceFailureSerial;
                int pick = await MyriadChoiceFit.ShowPrompt(paperReader, quiz.Prompt, choices, 0, key + "_Ask", span.Token);
                if ((uint)pick > 1 || span.IsCancellationRequested || !AtQuestion(room) ||
                    failures != DialogueManager.SequenceFailureSerial) return;
                bool right = ((pick == 0) != swap) == quiz.FirstRight;
                string words;
                if (right)
                {
                    answeredRooms[(int)room.Deck] |= 1UL << room.Id;
                    sounds.Play("P14", roomQuestion.transform);
                    words = L10n.T(quiz.After[0], quiz.After[1]) + " " + RevealNeighbor(room);
                }
                else
                {
                    sounds.Play("P10", roomQuestion.transform);
                    words = L10n.T("门敲了两下。「再瞧瞧，想好了再来。」", "Two knocks. \"Look again. I'll wait.\"");
                }
                Duckov.UI.NotificationText.Push(words);
            }
            catch (OperationCanceledException) { }
            catch (Exception e) { if (!disposed) Debug.LogWarning("[Myriad] question " + e.Message); }
            finally
            {
                UIInputManager.OnCancelEarly -= ClosePage;
                if (paperReader && roomQuestion) DialogueActorFactory.Remove(roomQuestion.gameObject);
                paperReader = null;
                reading = null;
                answeringRoom = false;
                span.Dispose();
                if ((answeredRooms[(int)room.Deck] & 1UL << room.Id) != 0) HideQuestion();
            }
        }

        private string RevealNeighbor(MyriadHouse room)
        {
            int cell = CellOf(room.Deck, room.Id);
            for (int side = 1; side <= 8; side <<= 1)
            {
                if (room.Deck == MyriadDeck.Gallery && studied) break;
                if ((room.Doors & side) == 0) continue;
                var next = AtCell(room.Deck, MyriadGrid.Neighbor(cell, side));
                if (next == null || mapData == null || mapData.Known(room.Deck,next.Id,mapped[(int)room.Deck])) continue;
                MapReveal(room.Deck, next.Id);
                string name = room.Deck == MyriadDeck.Gallery ? LoomName(next.Id) :
                    MyriadLines.Text(mapNames[(int)room.Deck][next.Id]);
                return L10n.T("地图上添了", "Mapped ") + name + L10n.T("。", ".");
            }
            MyriadItemRuntime.Sip(CharacterMainControl.Main);
            return L10n.T("邻居都认得，喝口茶吧。", "You know the neighbors. Have a sip of tea.");
        }

        // 有两种摆设的房间直接问本趟现场。问的是入场时的摆设，搜过箱或叫走守卫也不会偷换答案。
        private DoorRiddle AskRoom(MyriadHouse room)
        {
            var site = SceneSite(room.Front);
            if (site.HasValue)
            {
                bool first = states.Current(site.Value).Baseline;
                switch (site.Value)
                {
                    case MyriadSite.Kitchen: return new DoorRiddle("今儿的灶，伸爪过去能暖和吗？", "Could you warm your feet at today's stove?",
                        "冒着汽呢", "It's steaming", "冷得很", "Stone cold", first, "厨子把你的爪子从锅沿挪开了。", "The cook moves your feet off the pot.");
                    case MyriadSite.Water: return new DoorRiddle("想在缸里躲一宿，得先办什么事？", "Before you sleep in this jar, what needs doing?",
                        "先把水舀干", "Bail out the water", "已经空了", "It's empty already", first, "「睡前记得把勺还我。」", "\"Leave me the ladle.\"");
                    case MyriadSite.Stage: return new DoorRiddle("今儿开场时，台上的幕呢？", "How was the screen set when you arrived?",
                        "搭着", "In place", "收起来了", "Rolled away", first, "黄先生朝你一拱手。", "Mr. Huang bows.");
                    case MyriadSite.Pharmacy: return new DoorRiddle("你来之前，药柜遭过贼吗？", "Did someone get to the medicine before you?",
                        "屉子关得好好的", "Drawers still shut", "柜子翻乱了", "Ransacked", first, "「好，算清你这份了。」", "\"Good. Now I know what you took.\"");
                    case MyriadSite.Armory: return new DoorRiddle("今早点兵器，架子上有多少？", "How well stocked was the armory this morning?",
                        "挂满了", "Full racks", "空了一半", "Half empty", first, "「没问你包里还有几把。」", "\"I didn't ask about your bag.\"");
                    case MyriadSite.Flowers: return new DoorRiddle("花房今天该给我什么差事？", "What's my job in the greenhouse today?",
                        "赏花", "Admire the blooms", "扫落叶", "Sweep the leaves", first, "一把扫帚悄悄靠了过来。", "A broom edges closer.");
                    case MyriadSite.Jail: return new DoorRiddle("今儿刚进楼时，阿柴在哪儿？", "Where was Chai at the start of this trip?",
                        "牢里", "In jail", "客栈", "At the inn", first, "「问得这么细，要报销房钱？」", "\"Putting my room on expenses?\"");
                    case MyriadSite.Chess: return new DoorRiddle("想接着下这盘棋，先得干什么？", "How could you finish this game?",
                        "算下一步", "Plan my next move", "满地捡子", "Pick the pieces off the floor", first, "「捡到黑的都算我的。」", "\"I call the black pieces.\"");
                    case MyriadSite.Tea: return new DoorRiddle("开门做生意时，茶室有人来吗？", "Were there customers at opening time?",
                        "有客", "Yes", "空着", "No", first, "「反正还没人结账。」", "\"Still no one has paid.\"");
                    case MyriadSite.Bridge: return new DoorRiddle("眼前这座天桥，能直接走到对岸吗？", "Can you walk straight across this skybridge?",
                        "桥吊着", "It's raised", "桥放下了", "It's down", first, "「走之前，先看脚底。」", "\"Look down first.\"");
                    case MyriadSite.Terrace: return new DoorRiddle("今儿晒台上能躲到哪儿？", "Any cover on the terrace today?",
                        "被子后头", "Behind a quilt", "被子收了", "Quilts are gone", first, "「别把泥脚印蹭上去。」", "\"Keep those muddy feet off.\"");
                    case MyriadSite.Gear: return new DoorRiddle("眼前的大齿轮在偷懒吗？", "Is the great gear taking a break?",
                        "还转呢", "Still turning", "歇了", "Stopped", first, "「它歇一回，你就想抄近路。」", "\"Always looking for a shortcut.\"");
                    case MyriadSite.Store: return new DoorRiddle("进货时箱子往哪边堆？照 M 图的方向看。", "Which side got the crates? Face north as on the map.",
                        "左边", "Left", "右边", "Right", first, "「接下来轮你搬。」", "\"Your turn to haul them.\"");
                }
            }
            return AskGallery(room);
        }

        private DoorRiddle AskGallery(MyriadHouse room)
        {
            switch (room.Id)
            {
                case 0: case 1: case 12: case 13: case 14: case 15: case 5:
                    int other = room.Id ^ 1;
                    string[] neighbor = MyriadLines.Pair("E." + (other + 1).ToString("D2"));
                    return new DoorRiddle("我跟" + neighbor[0] + "今天挨上了吗？",
                        "Am I next to the " + neighbor[1] + " right now?",
                        "墙都抬起来了", "The wall is up", "还没挨上", "Still apart", Gallery.Joined((MyriadPair)(room.Id / 2)),
                        "「那就不用你替我传话了。」", "\"No need to pass on a message.\"");
                case 9: return new DoorRiddle("听门口那阵动静。这趟是谁当班？", "Who has the drumsticks on this trip?",
                    "老炉或福来", "Old Lu or Fulai", "黄先生或小雀", "Mr. Huang or Que",
                    Pattern == MyriadPattern.Plain || Pattern == MyriadPattern.Rush,
                    "老漏悄悄改了注。", "Old Lou quietly changes his bet.");
                case 11: return new DoorRiddle("替秋娘查一笔。退房钱，客官给过了没有？", "Qiu wants to know. Paid for checkout yet?",
                    "给过了", "Paid", "还没给", "Not yet", InnPaid,
                    "「那我先把第二间房的钱划掉。」", "\"I'll cross off the second room, then.\"");
                case 16: return new DoorRiddle("这屋有张床。下一声鼓能把床翻到底下去吗？", "Will the next beat flip this bedroom upside down?",
                    "翻不了", "No", "准会翻", "Definitely", true, "「放心睡，枕头不跑。」", "\"Sleep tight. The pillow won't escape.\"");
                case 17: return new DoorRiddle("我的梭子，织出第 49 间了吗？", "Has my shuttle woven Room 49?",
                    "织过了", "It has", "还差火候", "Not yet", loomSteps >= 3, "「下回给你织双袜子。」", "\"Socks next time.\"");
                case 18: return new DoorRiddle("不许把爪子藏背后。这趟染过翅尖吗？", "Show me those wings. Did you dye the tips this trip?",
                    "染过", "I did", "没动过颜料", "Still clean", dyeTips[0] || dyeTips[1] || dyeTips[2],
                    "「行，被子上的印子我再问问别人。」", "\"I'll ask around about the quilt stains.\"");
                case 21: return new DoorRiddle("做木头人面具，得从这屋带点什么？", "What do I need from here for the wooden mask?",
                    "鲁班锁", "A burr puzzle", "灯油", "Lamp oil", true, "「拆散了可别拿回来。」", "\"Don't return it in pieces.\"");
                case 24: case 25: case 26: case 27: case 28: case 29:
                    return new DoorRiddle("这一面还归睡觉的客人住吗？", "Is the bedroom side facing up right now?",
                        "还是卧房", "It's a bedroom", "已经翻面了", "It's flipped", room.Key == room.Front,
                        "床底下传来一声哈欠。", "Somewhere underneath, a yawn.");
                case 23: return new DoorRiddle("先生拿粉笔在「火」顶上添一横，你念什么？", "Add a bar above 火. What does the new sign say?",
                    "灭", "灭 · Put it out", "灯", "灯 · Lantern", true, "「字认得，粉笔怎么又短一截？」", "\"Correct. Where's the rest of my chalk?\"");
                case 30: return new DoorRiddle("在这面镜子前，打偏了最该防哪边？", "Miss a shot in this mirror. Which way do you dodge away from?",
                    "身后", "Behind me", "脚底下", "Underfoot", true, "镜子里的你先挪了一步。", "Your reflection sidesteps first.");
                case 31: return new DoorRiddle("影班主嫌自己个子矮，该往哪儿站？", "The Shadow Master wants to look taller. Where should he stand?",
                    "靠近灯", "Near the light", "离灯远些", "Far from the light", true, "「那就别再打灯了！」", "\"Then stop shooting my lamps!\"");
                case 32: return new DoorRiddle("先生的抽屉，哪一只最值得抢？", "Which of the master's drawers should you grab?",
                    "先弹开一寸的", "The one that twitches", "关得最紧的", "The tightest one", true, "「你手可比嘴快。」", "\"Quick hands, quicker than your beak.\"");
                case 33: return new DoorRiddle("梁上的客人不肯下来，打什么？", "How do you bring the guest down from the rafters?",
                    "吊灯的绳", "The lantern rope", "地上的影", "His shadow", true, "头顶有人把腿收了回去。", "A foot vanishes overhead.");
                case 34: return new DoorRiddle("想让门神各管各的，得把谁分开？", "What should you separate to break the Gatekeepers' defense?",
                    "两位门神", "The two guards", "他俩的饭碗", "Their rice bowls", true, "「碗倒是一直分着的。」", "\"We already have separate bowls.\"");
                case 35: case 36: case 37: case 38: case 39:
                    return new DoorRiddle("假如现在跳进这口井，有绳子可抓吗？", "If I jumped in here, would I find a rope to catch?",
                        "有一根", "There's a rope", "这里只有风", "Just wind here", room.Id == ropeRoom,
                        "「答题就好，不用演示。」", "\"No demonstration needed.\"");
                case 40: case 41: case 42: case 43:
                    int joints = room.Id == 40 ? 5 : room.Id == 41 ? 9 : room.Id == 42 ? 6 : 10;
                    return new DoorRiddle("眼下这块缺角，有一条缝对上邻居了吗？", "Does either edge of this corner line up with its neighbor right now?",
                        "至少一条", "At least one", "一条都没对上", "Neither", (Gallery.Seams & joints) != 0,
                        "「四个凑齐了才好开桌。」", "\"We still need four for a game.\"");
                case 44: case 45: return new DoorRiddle("此刻我这儿有日头照着吗？", "Is this room in the Sunlit Square now?",
                    "晒着呢", "In the sun", "照不着", "In the shade", Gallery.SunRoom == room.Id,
                    "「可没答应告诉你我是真是假。」", "\"I never said I'd tell you if I'm real.\"");
                case 46: return new DoorRiddle("床底下那张退房单，写的是哪一天？", "What date is on the checkout slip under the bed?",
                    "明天", "Tomorrow", "昨天", "Yesterday", true, "「那明天见。」", "\"See you tomorrow.\"");
            }
            int exits = MyriadStoryData.Bits(room.Doors);
            return new DoorRiddle("我现在有几扇门接着桥？", "How many of my doors connect to bridges right now?",
                "一两扇", "One or two", "三四扇", "Three or four", exits <= 2, "门轴响了 " + exits + " 声。", "The hinges creak " + exits + " times.");
        }
    }
}
