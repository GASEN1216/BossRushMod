// 叮当的婚恋场景专属台词（求婚被拒、离婚、结婚气泡、花心、拒绝跟随等），走 INPCRelationshipDialogueConfig，
// 由 NPCDialogueSystem.GetPersonaLine 读取；没有专属版本的 NPC 落回通用文案。
// 主文件受行数预算限制，原样放到这里（根 AGENTS.md 4.15）。
namespace BossRush
{
    public partial class GoblinAffinityConfig
    {
        private string GetPersonaRelationshipDialogue(string eventKey)
        {
            switch (eventKey)
            {
                case "marriage_chapel_required":
                    return L10n.T("要办就办正式的！先盖间教堂，叮当想在有彩灯的地方点头。",
                        "If we're doing this, we do it properly! Build a chapel first. Dingdang wants fairy lights when Dingdang says yes.");
                case "marriage_divorce":
                    return L10n.T("……叮当不哭。叮当本来也哭不出来。",
                        "...Dingdang won't cry. Dingdang can't anyway.");
                case "marriage_bubble_date":
                    return L10n.T("{date}。叮当把这天刻在锤柄上了！",
                        "{date}. Dingdang carved this day into the hammer handle!");
                case "marriage_cheat_first":
                    return L10n.T("你把戒指给别人了？……叮当这次先不咬你，下不为例！",
                        "You gave a ring to someone else? ...Dingdang won't bite you this once. Never again!");
                case "marriage_cheat_repeat":
                    return L10n.T("又来……叮当的脸还在笑，可叮当是真的难过。",
                        "Again... Dingdang's face is still smiling, but Dingdang is really hurt.");
                case "marriage_follow_refused":
                    return L10n.T("今天叮当想自己溜达，下次吧！",
                        "Dingdang wants to wander alone today. Next time!");
                case "ring_reject":
                    return L10n.T("这个……叮当不敢收。再处处看吧。",
                        "This... Dingdang can't take it yet. Let's see how things go.");
                case "ring_cheater":
                    return L10n.T("你不是有家的人吗？这个叮当不能收。",
                        "Aren't you already spoken for? Dingdang can't take this.");
                case "ring_spouse_repeat":
                    return L10n.T("一枚就够了，叮当收着呢。",
                        "One is enough. Dingdang's keeping it safe.");
                case "gift_week_full":
                    return L10n.T("这几天你送的，叮当的宝贝盒子都快合不上盖了！过些日子再送嘛。",
                        "Dingdang's treasure box can barely close with everything you've brought lately! Save the next one for a few days.");
                default:
                    return null;
            }
        }

        private string GetMarriedGreetingOrIdleDialogue()
        {
            return GetRandomRelationshipDialogue(new string[]
            {
                L10n.T("你来啦！叮当刚刚还在想你今天会不会来找叮当！", "You're here! Dingdang was just wondering if you'd come by today!"),
                L10n.T("嘿嘿，叮当的专属客人到场！心情直接变好了！", "Hehe, Dingdang's one and only customer is here! Mood fixed, just like that!"),
                L10n.T("别站那么远嘛，叮当又不会咬你。今天最多只是想黏着你一点。", "Don't stand so far away. Dingdang won't bite you. At most, Dingdang just wants to stick close to you today."),
                L10n.T("你一出现，叮当就懒得搭理别的鸭子了。", "Once you show up, Dingdang can't be bothered with any other duck."),
                L10n.T("听见你的脚步声，叮当连锤子都放下啦。快过来！", "Dingdang heard your footsteps and put the hammer down. Come here!"),
                L10n.T("叮当刚把手边的活收好，就猜你会过来。", "Dingdang had just put the work aside and already guessed you'd come over."),
                L10n.T("今天也让叮当好好看看你，好不好？", "Let Dingdang get a good look at you today too, okay?"),
                L10n.T("你靠近一点，叮当就安心一点。", "The closer you are, the calmer Dingdang feels."),
                L10n.T("有你在，叮当脑子里那盏白灯就没那么亮了。", "With you here, that white light in Dingdang's head isn't so bright."),
                L10n.T("叮当刚刚还在数屋顶木纹，现在改成数你眨了几次眼。", "Dingdang was counting the wood grain on the ceiling just now. Now Dingdang is counting how many times you blink."),
                L10n.T("你来了就好。今天风箱漏气，叮当一个人跟它较劲了半天。", "Good, you're here. The bellows sprang a leak today. Dingdang spent ages fighting with it alone."),
                L10n.T("叮当认得你敲门的声音。三下，第二下最轻。", "Dingdang knows your knock. Three taps, the second one softest."),
                L10n.T("嘘，别笑叮当。刚才还在对着门口发呆，你就来了。", "Shh, don't laugh. Dingdang was staring at the door, and then you walked in."),
                L10n.T("以前叮当最烦等人。等你嘛……叮当先把炉子烧热了等。", "Dingdang used to hate waiting on anyone. For you, Dingdang gets the forge hot first and waits."),
                L10n.T("如果今天哪儿都不去，陪叮当站一会儿也很好。", "If we go nowhere today, just standing here with Dingdang would already be nice."),
                L10n.T("叮当把最软的位置留给你了，谁来也不给。", "Dingdang saved the softest spot for you. Nobody else gets it."),
                L10n.T("你别总让叮当先开口呀……虽然叮当其实很愿意。", "Don't always make Dingdang speak first... even though Dingdang actually doesn't mind."),
                L10n.T("你回头那会儿，叮当正好在看你。……看锤子，叮当在看锤子。", "When you turned around, Dingdang was looking at you. ...At the hammer. Dingdang was looking at the hammer."),
                L10n.T("以前叮当讨厌别人盯着脸看，只有你看过来时不难受。", "Dingdang used to hate people staring at the face. You're the only one who doesn't make it hurt."),
                L10n.T("羽织姐姐今天托人送了罐润手膏，说叮当整天摸炭灰，爪子都裂了。", "Big sis Yu Zhi sent over hand salve today—says Dingdang's hands crack from all the coal dust."),
                L10n.T("你回来得正好！叮当刚给羽织打了把小镊子，你帮忙看歪没歪嘛。", "Just in time! Dingdang just forged tiny tweezers for Yu Zhi—tell Dingdang if they're straight."),
                L10n.T("来吧，今天的第一句好话，叮当想先听你说。", "Come on, Dingdang wants the first nice thing of today to come from you.")
            });
        }
    }
}
