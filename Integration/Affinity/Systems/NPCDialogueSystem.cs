// ============================================================================
// NPCDialogueSystem.cs - 通用NPC对话系统
// ============================================================================
// 模块说明：
//   通用的NPC对话显示系统，支持任意实现 INPCDialogueConfig 的NPC。
//   使用游戏原版的 DialogueBubblesManager 显示对话气泡。
// ============================================================================

using System;
using System.Collections.Generic;
using UnityEngine;
using Duckov.UI.DialogueBubbles;

namespace BossRush
{
    /// <summary>
    /// 通用NPC对话系统
    /// </summary>
    public static class NPCDialogueSystem
    {
        // 默认配置
        private const float DEFAULT_DIALOGUE_HEIGHT = 2.5f;
        private const float DEFAULT_DURATION = 3f;
        private const float MARRIED_POOL_WEIGHT = 0.70f;

        public static void ResetStaticCaches()
        {
            DialogueLinePicker.ResetStaticCaches();
            NPCContextDialogueHook.ResetStaticCaches();
        }
        
        // ============================================================================
        // 公共方法
        // ============================================================================
        
        /// <summary>
        /// 获取指定NPC的对话内容
        /// </summary>
        public static string GetDialogue(string npcId, DialogueCategory category)
        {
            int level = AffinityManager.GetLevel(npcId);
            return GetDialogue(npcId, category, level);
        }
        
        /// <summary>
        /// 获取指定NPC和等级的对话内容
        /// </summary>
        public static string GetDialogue(string npcId, DialogueCategory category, int level)
        {
            // 岚潮外溢后，问候 / 闲聊偶尔换成一句百兽志见闻（只读存档、只说见闻；没有就照常）。
            if (category == DialogueCategory.Greeting || category == DialogueCategory.Idle)
            {
                // 12-16 起的生日活动周，偶尔先说一句活动周见闻（BirthdayNews）。
                string birthday = BirthdayNews.TryNpcLine(npcId);
                if (!string.IsNullOrEmpty(birthday)) return birthday;
                string dam = MoonwatchNews.TryNpcLine(npcId);
                if (!string.IsNullOrEmpty(dam)) return dam;
                string myriad = MyriadNews.TryNpcLine(npcId);
                if (!string.IsNullOrEmpty(myriad)) return myriad;
                // 你送到这户人家的崽，偶尔说一句它的近况（PetNestAdoption）。
                string adopted = PetNestAdoption.TryNpcLine(npcId);
                if (!string.IsNullOrEmpty(adopted)) return adopted;
                string news = BestiaryNews.TryNpcLine(npcId);
                if (!string.IsNullOrEmpty(news)) return news;
                if (category == DialogueCategory.Greeting)
                {
                    string contextual = NPCContextDialogueHook.TryLine(npcId);
                    if (!string.IsNullOrEmpty(contextual)) return contextual;
                }
            }

            var config = AffinityManager.GetNPCConfig(npcId);
            var dialogueConfig = config as INPCDialogueConfig;
            string relationshipKey = GetRelationshipKey(category);

            // 婚后问候 / 闲聊 / 告别按 70% 婚后 + 30% 常规高好感混抽，避免长期只剩几句反复循环。
            bool mixMarriedPool = (category == DialogueCategory.Greeting
                || category == DialogueCategory.Idle
                || category == DialogueCategory.Farewell)
                && IsCurrentSpouse(npcId);

            if (mixMarriedPool)
            {
                bool preferMarried = UnityEngine.Random.value < MARRIED_POOL_WEIGHT;
                if (preferMarried)
                {
                    string married = GetRelationshipDialogue(npcId, relationshipKey, level);
                    if (!string.IsNullOrEmpty(married)) return married;
                    if (dialogueConfig != null)
                    {
                        string regular = dialogueConfig.GetDialogue(category, level);
                        if (!string.IsNullOrEmpty(regular)) return regular;
                    }
                }
                else
                {
                    if (dialogueConfig != null)
                    {
                        string regular = dialogueConfig.GetDialogue(category, level);
                        if (!string.IsNullOrEmpty(regular)) return regular;
                    }
                    string married = GetRelationshipDialogue(npcId, relationshipKey, level);
                    if (!string.IsNullOrEmpty(married)) return married;
                }

                return GetDefaultDialogue(category);
            }

            string relationshipDialogue = GetRelationshipDialogue(npcId, relationshipKey, level);
            if (!string.IsNullOrEmpty(relationshipDialogue))
            {
                return relationshipDialogue;
            }

            if (dialogueConfig != null)
            {
                string regular = dialogueConfig.GetDialogue(category, level);
                if (!string.IsNullOrEmpty(regular))
                {
                    return regular;
                }
            }

            return GetDefaultDialogue(category);
        }
        
        /// <summary>
        /// 获取特殊事件对话
        /// </summary>
        public static string GetSpecialDialogue(string npcId, string eventKey)
        {
            int level = AffinityManager.GetLevel(npcId);
            return GetSpecialDialogue(npcId, eventKey, level);
        }
        
        /// <summary>
        /// 获取特殊事件对话（指定等级）
        /// </summary>
        public static string GetSpecialDialogue(string npcId, string eventKey, int level)
        {
            var config = AffinityManager.GetNPCConfig(npcId);
            string relationshipDialogue = GetRelationshipDialogue(npcId, eventKey + "_married", level);
            if (!string.IsNullOrEmpty(relationshipDialogue))
            {
                return relationshipDialogue;
            }

            var dialogueConfig = config as INPCDialogueConfig;
            
            if (dialogueConfig != null)
            {
                return dialogueConfig.GetSpecialDialogue(eventKey, level);
            }
            
            return null;
        }
        
        /// <summary>
        /// 在NPC头顶显示对话气泡
        /// </summary>
        public static void ShowDialogue(string npcId, Transform target, DialogueCategory category)
        {
            if (target == null) return;
            
            string text = GetDialogue(npcId, category);
            ShowDialogue(npcId, target, text);
        }
        
        /// <summary>
        /// 在NPC头顶显示指定文本的对话气泡
        /// </summary>
        public static void ShowDialogue(string npcId, Transform target, string text)
        {
            float duration = GetDialogueDuration(npcId);
            ShowDialogue(npcId, target, text, duration);
        }
        
        /// <summary>
        /// 在NPC头顶显示指定文本的对话气泡（自定义时长）
        /// </summary>
        public static void ShowDialogue(string npcId, Transform target, string text, float duration)
        {
            if (target == null || string.IsNullOrEmpty(text)) return;
            
            float height = GetDialogueHeight(npcId);
            
            try
            {
                DialogueBubblesManager.Show(
                    text,
                    target,
                    height,
                    false,  // 不需要交互
                    false,  // 不可跳过
                    -1f,    // 默认速度
                    duration
                );
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[NPCDialogue] 显示对话失败: " + e.Message);
            }
        }
        
        /// <summary>
        /// 显示问候对话
        /// </summary>
        public static void ShowGreeting(string npcId, Transform target)
        {
            ShowDialogue(npcId, target, DialogueCategory.Greeting);
        }
        
        /// <summary>
        /// 显示收到礼物后的对话
        /// </summary>
        public static void ShowAfterGift(string npcId, Transform target)
        {
            ShowDialogue(npcId, target, DialogueCategory.AfterGift);
        }
        
        /// <summary>
        /// 显示等级提升对话
        /// </summary>
        public static void ShowLevelUp(string npcId, Transform target, int newLevel)
        {
            string text = GetDialogue(npcId, DialogueCategory.LevelUp, newLevel);
            ShowDialogue(npcId, target, text, 4f);  // 等级提升对话显示更长时间
        }
        
        /// <summary>
        /// 显示今日已赠送礼物的提示
        /// </summary>
        public static void ShowAlreadyGifted(string npcId, Transform target)
        {
            ShowDialogue(npcId, target, DialogueCategory.AlreadyGifted);
        }
        
        /// <summary>
        /// 显示告别对话
        /// </summary>
        public static void ShowFarewell(string npcId, Transform target)
        {
            ShowDialogue(npcId, target, DialogueCategory.Farewell);
        }
        
        // ============================================================================
        // 私有方法
        // ============================================================================
        
        /// <summary>
        /// 获取对话气泡高度
        /// </summary>
        private static float GetDialogueHeight(string npcId)
        {
            var config = AffinityManager.GetNPCConfig(npcId);
            var dialogueConfig = config as INPCDialogueConfig;
            
            if (dialogueConfig != null)
            {
                return dialogueConfig.DialogueBubbleHeight;
            }
            
            return DEFAULT_DIALOGUE_HEIGHT;
        }
        
        /// <summary>
        /// 获取对话显示时长
        /// </summary>
        private static float GetDialogueDuration(string npcId)
        {
            var config = AffinityManager.GetNPCConfig(npcId);
            var dialogueConfig = config as INPCDialogueConfig;
            
            if (dialogueConfig != null)
            {
                return dialogueConfig.DefaultDialogueDuration;
            }
            
            return DEFAULT_DURATION;
        }
        
        /// <summary>
        /// 获取默认对话
        /// </summary>
        private static string GetDefaultDialogue(DialogueCategory category)
        {
            switch (category)
            {
                case DialogueCategory.Greeting:
                    return L10n.T("又见面了，今天还顺利吧？", "Hey, you again. Things going all right?");
                case DialogueCategory.AfterGift:
                    return L10n.T("还给我带了东西？谢了。", "You brought me something? Thanks.");
                case DialogueCategory.LevelUp:
                    return L10n.T("咱俩算是混熟了。", "Guess we're on good terms now.");
                case DialogueCategory.Shopping:
                    return L10n.T("要看看货吗？慢慢挑。", "Want a look at what I've got? Take your time.");
                case DialogueCategory.AlreadyGifted:
                    return L10n.T("今天已经收过了，留着明天吧。", "Already got one from you today. Save it for tomorrow.");
                case DialogueCategory.Farewell:
                    return L10n.T("路上小心，回头见。", "Take care out there. See you.");
                default:
                    return "";
            }
        }

        public static string GetRelationshipDialogue(string npcId, string eventKey)
        {
            int level = AffinityManager.GetLevel(npcId);
            return GetRelationshipDialogue(npcId, eventKey, level);
        }

        public static string GetRelationshipDialogue(string npcId, string eventKey, int level)
        {
            if (string.IsNullOrEmpty(npcId) || string.IsNullOrEmpty(eventKey))
            {
                return null;
            }

            if (!IsCurrentSpouse(npcId))
            {
                return null;
            }

            var config = AffinityManager.GetNPCConfig(npcId);
            var relationshipConfig = config as INPCRelationshipDialogueConfig;
            if (relationshipConfig == null)
            {
                return null;
            }

            return relationshipConfig.GetRelationshipDialogue(eventKey, level);
        }

        /// <summary>
        /// 取 NPC 专属的婚恋 / 求婚场景台词（不要求已婚）。
        /// 复用 INPCRelationshipDialogueConfig：配置里实现了对应 eventKey 就返回专属台词，
        /// 没实现（返回 null）由调用方落回通用文案。
        /// 约定的 eventKey：marriage_chapel_required / marriage_divorce / marriage_bubble_date（含 {date} 占位）/
        /// marriage_cheat_first / marriage_cheat_repeat / marriage_follow_refused /
        /// ring_reject / ring_cheater / ring_spouse_repeat / gift_fallback / gift_already_fallback
        /// </summary>
        public static string GetPersonaLine(string npcId, string eventKey)
        {
            if (string.IsNullOrEmpty(npcId) || string.IsNullOrEmpty(eventKey))
            {
                return null;
            }

            try
            {
                var relationshipConfig = AffinityManager.GetNPCConfig(npcId) as INPCRelationshipDialogueConfig;
                if (relationshipConfig == null)
                {
                    return null;
                }

                return relationshipConfig.GetRelationshipDialogue(eventKey, AffinityManager.GetLevel(npcId));
            }
            catch
            {
                return null;
            }
        }

        /// <summary>专属台词优先，没有就用通用文案。</summary>
        public static string GetPersonaLineOrDefault(string npcId, string eventKey, string defaultCn, string defaultEn)
        {
            string persona = GetPersonaLine(npcId, eventKey);
            return !string.IsNullOrEmpty(persona) ? persona : L10n.T(defaultCn, defaultEn);
        }

        private static bool IsCurrentSpouse(string npcId)
        {
            string spouseNpcId = AffinityManager.GetCurrentSpouseNpcId();
            return !string.IsNullOrEmpty(spouseNpcId)
                && string.Equals(spouseNpcId, npcId, StringComparison.Ordinal)
                && AffinityManager.IsMarriedToPlayer(npcId);
        }

        private static string GetRelationshipKey(DialogueCategory category)
        {
            switch (category)
            {
                case DialogueCategory.Greeting:
                    return "dialogue_greeting_married";
                case DialogueCategory.AfterGift:
                    return "dialogue_after_gift_married";
                case DialogueCategory.LevelUp:
                    return "dialogue_level_up_married";
                case DialogueCategory.Shopping:
                    return "dialogue_shopping_married";
                case DialogueCategory.AlreadyGifted:
                    return "dialogue_already_gifted_married";
                case DialogueCategory.Idle:
                    return "dialogue_idle_married";
                case DialogueCategory.Farewell:
                    return "dialogue_farewell_married";
                case DialogueCategory.Special:
                default:
                    return null;
            }
        }
    }
}
