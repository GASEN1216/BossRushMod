using System;
using System.Collections.Generic;
using System.Threading;
using BossRush.Utils;
using Cysharp.Threading.Tasks;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BossRush
{
    // 纸门左柱与桌上楼模共读一册。用原版选项翻页，门闩仍然直接选择险境。
    internal sealed class MyriadInkBook : IDisposable
    {
        private const string Id = "BossRush_Myriad_Copybook";
        private readonly MyriadTalk point;
        private DuckovDialogueActor actor;
        private CancellationTokenSource reading;
        private Transform plaque, stroke;
        private Mesh boardMesh, strokeMesh;
        private bool closed, chinese;

        internal MyriadInkBook(Transform door, Material palette, MyriadStoryData data)
        {
            try
            {
                chinese = L10n.IsChinese;
                point = NPCInteractionGroupHelper.GetOrCreateStandaloneInteractable<MyriadTalk>(
                    door, "InkBook", new Vector3(-1.23f,.87f,-.38f), marker =>
                    {
                        marker.Bind("ReadInkBook", Label(), Near, () => Open().Forget());
                        var sensor = marker.GetComponent<SphereCollider>();
                        sensor.radius = 1.18f;
                        sensor.isTrigger = true;
                    });
                if (!point) throw new InvalidOperationException("Missing ink book");
                if (data.CanAskRooms) Hang(door, palette, data.InkQuestions);
            }
            catch { Dispose(); throw; }
        }

        private static string Label() { return L10n.T("翻《万间字帖》", "Read the Myriad Copybook"); }

        private bool Near()
        {
            var who = CharacterMainControl.Main;
            return !closed && point && who && !SceneLoader.IsSceneLoading && !BossRushConfirmDialog.IsOpen &&
                (who.transform.position - point.transform.position).sqrMagnitude < 3.7f;
        }

        internal void Refresh(MyriadStoryData data)
        {
            if (closed) return;
            if (point && chinese != L10n.IsChinese)
            {
                chinese = L10n.IsChinese;
                point.Rename("ReadInkBook", Label());
            }
            if (stroke && stroke.gameObject.activeSelf == data.InkQuestions) stroke.gameObject.SetActive(!data.InkQuestions);
            if (reading != null && !Near()) reading.Cancel();
        }

        private void Cancel(UIInputEventData input)
        {
            if (input == null || input.Used || !actor || !DialogueManager.IsDialogueActiveFor(actor)) return;
            input.Use();
            reading?.Cancel();
        }

        private async UniTaskVoid Open()
        {
            if (!Near() || reading != null || DialogueManager.IsDialogueActive || Dialogues.DialogueUI.Active) return;
            var span = reading = new CancellationTokenSource();
            UIInputManager.OnCancelEarly += Cancel;
            try
            {
                LocalizationHelper.InjectLocalization(Id, L10n.T("万间字帖", "Myriad Copybook"));
                actor = DialogueActorFactory.Create(point.gameObject, Id, Id, Vector3.up);
                if (actor) await Browse(actor, Near, span.Token);
            }
            catch (OperationCanceledException) { }
            catch (Exception e) { if (!closed) Debug.LogWarning("[Myriad] copybook " + e.Message); }
            finally
            {
                UIInputManager.OnCancelEarly -= Cancel;
                reading = null;
                span.Dispose();
            }
        }

        private static string[] Pair(string zh, string en) { return new[] { zh, en }; }

        private static string[] Title(int group)
        {
            switch (group)
            {
                case 0: return Pair("滚灯匠", "Lantern Roller");
                case 1: return Pair("木头人", "Wooden Men");
                case 2: return Pair("门框", "Doorframe");
                case 3: return MyriadLines.Pair("B07.name");
                case 4: return MyriadLines.Pair("B12.name");
                case 5: return MyriadLines.Pair("B04.name");
                case 6: return MyriadLines.Pair("E.26");
                case 7: return MyriadLines.Pair("E.16");
                case 8: return Pair("第 49 间", "Room 49");
                case 9: return MyriadLines.Pair("E.29");
                default: return Pair("附页 · 一笔勾销", "P.S. · A Clean Slate");
            }
        }

        // 空白页只留去处，翻过的牌只拓回亲手写出的字，避免凭一个字看完整条路。
        private static string[] Rubbing(int group, int ink, bool details)
        {
            var page = Title(group);
            if (group == MyriadInkIndex.Count)
                return !details ? page : Pair("一笔勾销\n一笔串过五块牌，又回到借笔的地方。秋娘翻完账本，头一回找不着由头收钱。",
                    "A Clean Slate\nFive signs and the stroke came home. For once, Qiu can't find a thing to charge you for.");
            string letters = MyriadInkIndex.Letters(group);
            int seen = MyriadInkIndex.Row(ink, group);
            string marks = "";
            for (int j = 0; j < letters.Length; ++j)
                marks += (seen & 1 << j) != 0 ? letters[j] : '□';
            page[0] += "  " + marks;
            page[1] += "  " + marks;
            if (!details) return page;
            if (seen == 0) return Pair(page[0] + "\n这页还是白的。去那儿改个字，活着带回来。",
                page[1] + "\nStill blank. Change a character there and make it home.");
            for (int j = 0; j < letters.Length; ++j)
            {
                if ((seen & 1 << j) == 0) continue;
                var note = Note(group, letters[j]);
                for (int lang = 0; lang < 2; ++lang) page[lang] += "\n" + letters[j] + "  " + note[lang];
            }
            return page;
        }

        private static string[] Note(int group, char form)
        {
            switch (group)
            {
                case 0: return form == '火' ? Pair("再过一次门，火就来接它。", "The next crossing lights it again.")
                    : Pair("灯灭了。师傅可没说它会停。", "Dark lanterns still roll.");
                case 1: return form == '目' ? Pair("门替我盯着它。我去换个弹匣。", "The door watches the doll. I reload.")
                    : Pair("门一眨眼，木脚近了一步。", "The door blinks. A wooden foot moves.");
                case 2:
                    if (form == '问') return Pair("只喊了一声，隔壁全来答了。", "One shout. All the neighbors answered.");
                    return form == '间' ? Pair("门里晒一回，地板藏不住东西。", "A spot of sun betrays a floor cache.")
                        : Pair("来弹在闸里等了一拍。快躲！", "Bullets pause at the gate. Dodge!");
                case 3:
                    if (form == '三') return Pair("三声梆子，第三声让路。", "Three clacks. Step aside on the third.");
                    return form == '二' ? Pair("收掉一更，少等一声。", "One clack less to wait.")
                        : Pair("他才抬手，我就该躲了。", "Dodge as soon as he lifts his arm.");
                case 4:
                    if (form == '本') return Pair("木头挨的打，顺线找回了本主。", "A blow runs up the string to its owner.");
                    if (form == '未') return Pair("没走的步子，攒在脚底下。", "Unspent steps pile up underfoot.");
                    return form == '末' ? Pair("排在末尾，等旁人先动。", "At the back of the line. Others go first.")
                        : Pair("木头人的老规矩。别眨眼。", "Wood as usual. Don't blink.");
                case 5:
                    if (form == '百') return Pair("先生又要开屉。留神先冒头的。", "Watch for the first drawer to twitch.");
                    return form == '白' ? Pair("眼前白跑一趟，账还压在柜里。", "Empty for now. The debt stays inside.")
                        : Pair("他自己开的，自己收。", "He opened it. He can take it.");
                case 6:
                    if (form == '自') return Pair("这回上台的是我自己的影子。", "My shadow gets a turn on stage.");
                    if (form == '白') return Pair("幕一白，班主自己掏枪了。", "Blank screen. The master draws a gun.");
                    return form == '目' ? Pair("幕上的眼睛也会盯木头人。", "The frame watches wooden men, too.")
                        : Pair("幕上有光，影子就有了戏。", "Light gives a shadow its part.");
                case 7: return form == '乌' ? Pair("灯黑了，认路得靠耳朵。", "Lights out. Follow the sound.")
                    : Pair("把眼睛点回去，又是那只鸟。", "Dot the eye and the bird is back.");
                case 8:
                    if (form == '旧') return Pair("蓝帘还记得上一位房客。", "The blue curtain recalls the last tenant.");
                    if (form == '日') return Pair("今天谁占着原址，就去谁家。", "Visit whoever holds the old spot now.");
                    return form == '旦' ? Pair("天没亮，下一位房客先露了脸。", "A glimpse of the next arrival.")
                        : Pair("客人还没到，先晒开他家暗格。", "Sun the next tenant's cache in advance.");
                default: return form == '尸' ? Pair("双盾一散，过门藏身。别开枪。", "Shields split. Cross to hide. Don't fire.")
                    : Pair("补回一点，门神又认得彼此了。", "Dot restored. The shields meet again.");
            }
        }

        internal static async UniTask Browse(DuckovDialogueActor actor, Func<bool> near, CancellationToken token)
        {
            int slot = Saves.SavesSystem.CurrentSlot, serial = DialogueManager.SequenceFailureSerial;
            var save = MyriadRuntimeModule.Persistence;
            if (save == null) return;
            int start = 0;
            while (actor && !token.IsCancellationRequested && near() && serial == DialogueManager.SequenceFailureSerial &&
                slot == Saves.SavesSystem.CurrentSlot && save == MyriadRuntimeModule.Persistence)
            {
                var data = save.Load();
                bool extra = (data.Ink & MyriadInkIndex.ReturnPage) != 0;
                int total = MyriadInkIndex.Count + (extra ? 1 : 0), end = Math.Min(total, start + 3);
                var rows = new List<string[]>();
                for (int i = start; i < end; i++) rows.Add(Rubbing(i, data.Ink, false));
                int turn = rows.Count;
                rows.Add(end < total ? Pair("下一页", "Next page") : Pair("翻回首页", "First page"));
                int toggle = -1;
                if (data.CanAskRooms)
                {
                    toggle = rows.Count;
                    rows.Add(data.InkQuestions ? Pair("补一横，改回万间", "Add a stroke · Normal mode")
                        : Pair("擦一横，改成万问", "Erase a stroke · Myriad Questions"));
                }
                rows.Add(Pair("合上字帖", "Close book"));
                string count = data.InkGroups + "/" + MyriadInkIndex.Count;
                string sheet = "   " + (start / 3 + 1) + "/" + ((total + 2) / 3);
                var prompt = Pair("《万间字帖》已拓 " + count + " 组" + sheet + " 页\n",
                    "Myriad Copybook   " + count + " sets    Page" + sheet + "\n");
                if (data.CanAskRooms)
                {
                    prompt[0] += data.InkQuestions ? "匾上写着「万问」。进屋靠门边答题，答对就能看邻屋。" : "匾上的「间」字，里头那一横擦得掉。";
                    prompt[1] += data.InkQuestions ? "Questions on. Answer at doors to uncover neighbors." : "The bar inside 间 on the sign rubs off.";
                }
                else
                {
                    prompt[0] += "拓回六组，楼模亮八扇窗，纸门上就会多块匾。已亮 " + data.LightCount + " 扇。";
                    prompt[1] += "A sign appears at 6 sets and 8 lit windows. You have " + data.LightCount + " lit.";
                }
                int pick = await MyriadChoiceFit.ShowPrompt(actor, prompt, rows.ToArray(), 0, Id + "_Contents", token);
                if (pick < 0 || pick >= rows.Count - 1 || !actor || token.IsCancellationRequested || !near() ||
                    serial != DialogueManager.SequenceFailureSerial || slot != Saves.SavesSystem.CurrentSlot ||
                    save != MyriadRuntimeModule.Persistence) return;
                if (pick == turn) { start = end < total ? end : 0; continue; }
                string[] reply;
                if (pick == toggle)
                {
                    if (!save.SetInkQuestions(!data.InkQuestions)) reply = MyriadLines.Pair("UI.changed");
                    else reply = data.InkQuestions ? Pair("补回一横。门又肯让人安静走路了。", "Stroke restored. The rooms fall quiet.")
                        : Pair("万问。下趟进屋，贴着门边找「答这间屋」。答对了，隔壁就肯在地图上露脸。",
                            "Myriad Questions. Next visit, look for Answer this room beside a doorway. A right answer reveals a neighbor.");
                }
                else reply = Rubbing(start + pick, data.Ink, true);
                await DialogueManager.ShowDialogueSequenceBilingual(actor, new[] { reply }, Id + "_Read", token);
            }
        }

        // 门楣在原门铜圈上方。整块漆木合为一个实体，单独显隐「间」字里的一横。
        private void Hang(Transform door, Material palette, bool questions)
        {
            var board = new MyriadJoinery();
            board.Rail(0,0,0,1.01f,.44f,.056f,0x702719,26);
            board.Rail(0,0,-.031f,.966f,.397f,.009f,0xEEAD57,1);
            board.Rail(0,0,-.039f,.944f,.372f,.012f,0x243B3D,26);
            for (int side = -1; side <= 1; side += 2)
            {
                board.Rail(.421f*side,0,-.047f,.066f,.066f,.005f,0xDA8951,1,0,45);
                board.Rail(.421f*side,0,-.051f,.037f,.037f,.005f,0x992C23,26,0,45);
            }
            const int gold = 0xFFE09A;
            board.Rail(-.18f,.127f,-.05f,.292f,.028f,.009f,gold,27);
            board.Rail(-.221f,.017f,-.05f,.029f,.244f,.009f,gold,27,0,-20);
            board.Rail(-.277f,-.112f,-.05f,.026f,.088f,.009f,gold,27,0,-38);
            board.Rail(-.161f,.035f,-.05f,.165f,.028f,.009f,gold,27);
            board.Rail(-.097f,-.044f,-.05f,.03f,.167f,.009f,gold,27,0,-12);
            board.Rail(-.14f,-.125f,-.05f,.076f,.029f,.009f,gold,27,0,-15);
            board.Rail(.074f,.127f,-.05f,.029f,.065f,.009f,gold,27,0,42);
            board.Rail(.057f,-.04f,-.05f,.028f,.218f,.009f,gold,27);
            board.Rail(.227f,.129f,-.05f,.192f,.028f,.009f,gold,27);
            board.Rail(.309f,0,-.05f,.028f,.278f,.009f,gold,27);
            board.Rail(.284f,-.134f,-.05f,.064f,.028f,.009f,gold,27,0,-10);
            for (int side = -1; side <= 1; side += 2)
            {
                board.Rail(.183f + .063f*side,-.017f,-.05f,.023f,.15f,.009f,gold,27);
                board.Rail(.183f,-.017f+.064f*side,-.05f,.126f,.023f,.009f,gold,27);
            }
            boardMesh = board.Complete("Myriad_InkPlaque");
            plaque = MyriadHouse.Child(door, "CopybookPlaque");
            plaque.localPosition = new Vector3(0,2.645f,-.306f);
            plaque.gameObject.AddComponent<MeshFilter>().sharedMesh = boardMesh;
            plaque.gameObject.AddComponent<MeshRenderer>().sharedMaterial = palette;
            MyriadFitting.Cover(plaque,"PlaqueHull",false);
            var bar = new MyriadJoinery();
            bar.Rail(.183f,-.017f,-.05f,.126f,.021f,.009f,gold,27);
            strokeMesh = bar.Complete("Myriad_InkStroke");
            stroke = MyriadHouse.Child(plaque, "LastStroke");
            stroke.gameObject.AddComponent<MeshFilter>().sharedMesh = strokeMesh;
            stroke.gameObject.AddComponent<MeshRenderer>().sharedMaterial = palette;
            stroke.gameObject.SetActive(!questions);
        }

        public void Dispose()
        {
            if (closed) return;
            closed = true;
            UIInputManager.OnCancelEarly -= Cancel;
            reading?.Cancel();
            if (point)
            {
                DialogueActorFactory.Remove(point.gameObject);
                Object.Destroy(point.gameObject);
            }
            if (plaque) Object.Destroy(plaque.gameObject);
            if (boardMesh) Object.Destroy(boardMesh);
            if (strokeMesh) Object.Destroy(strokeMesh);
        }
    }
}
