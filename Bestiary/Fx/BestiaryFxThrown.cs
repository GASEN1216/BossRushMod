// ============================================================================
// BestiaryFxThrown.cs - 百兽志特效库：丢出来的那件东西本身（胶带卷、金蛋窝、酸囊、扇贝、酒瓶、雪块、煤块）
// ============================================================================
// 2026-12-24：原先所有投掷招式飞的都是一团光点，看不出丢的是什么。这里按招式借一件模型给 BestiaryFxLob 当本体：
//   - 多半就是那一家身上挂着的招牌件（BestiaryBodyAssets 同一把钥匙），丢的时候模板已经在内存里，不读盘；
//     身上没有同款的（雪球）由 Keep 在它出生时先借一份压着，读盘跟换装算在同一帧，不落在出手那一下；
//   - 雪块借尸潮碎石的形状换白贴图，煤块取煤渣魔像自己最后那一节；
//   - 泼水、喷液、吹云絮本来就没有实物，返回 null，本体照旧由特效画；模型没装（内容包没订）也走这一路，招式不受影响。
// 租约随 BestiaryPropLease 还（物体销毁时）。不带碰撞，不进敌人的物品栏。
// ============================================================================

using System;
using UnityEngine;

namespace BossRush
{
    /// <summary>抛物里飞的实物。</summary>
    internal static class BestiaryFxThrown
    {
        private const string BottleFile = CollectibleShowcaseModels.ModelFolder + "tide_bottle_message.brcm";
        private const string LumpFile = "Assets/ZombieMode/BossGear/chunk_rock.brcm";
        private const string CoalGolem = "ls_lair_coalgolem";
        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");

        /// <summary>借一件挂到 parent 原点，最长边收到该有的大小；这一招没有实物、或模型不可用时返回 null。</summary>
        internal static GameObject Take(string ability, Transform parent)
        {
            GameObject template;
            float size;
            bool snow = false;
            try
            {
                switch (ability)
                {
                    case "tape_spit": template = Family("prop_packing_tape_roll"); size = 0.42f; break;
                    case "egg_toss": template = Family("prop_golden_egg_clutch"); size = 0.42f; break;
                    case "acid_spit": template = Family("prop_spitter_acid_sac"); size = 0.44f; break;
                    case "conch_toss": template = Family("prop_shell_picker_scallop"); size = 0.46f; break;
                    case "bottle_toss": template = BestiaryBodyAssets.AcquireFile(BottleFile); size = 0.52f; break;
                    case "snowball": template = BestiaryBodyAssets.AcquireFile(LumpFile); size = 0.42f; snow = true; break;
                    case "coal_toss": template = BestiaryBodyAssets.Acquire(CoalGolem, BestiaryBodyKind.Stack); size = 0.66f; break;
                    default: return null;
                }
            }
            catch (Exception e)
            {
                ModBehaviour.CriticalLog("bestiary-thrown-" + ability, BestiaryData.LogPrefix + "投掷物模型不可用（改画光团，招式照常）" + ability + "：" + e.Message);
                return null;
            }
            // 到这里已经占了一份租约，之后无论成败都随 holder 销毁还回去。
            GameObject holder = new GameObject("Thrown");
            holder.AddComponent<BestiaryPropLease>();
            try
            {
                holder.transform.SetParent(parent, false);
                Transform source = template.transform.GetChild(template.transform.childCount - 1);
                GameObject body = UnityEngine.Object.Instantiate(source.gameObject, holder.transform, false);
                Bounds bounds = body.GetComponent<MeshFilter>().sharedMesh.bounds;
                float scale = size / Mathf.Max(0.01f, Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z)));
                body.transform.localRotation = Quaternion.identity;
                body.transform.localScale = Vector3.one * scale;
                body.transform.localPosition = bounds.center * -scale;
                if (snow)
                {
                    var block = new MaterialPropertyBlock();
                    block.SetTexture(MainTexId, Texture2D.whiteTexture);
                    body.GetComponent<MeshRenderer>().SetPropertyBlock(block);
                }
                holder.transform.localRotation = UnityEngine.Random.rotation;
                return holder;
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("投掷物", e);
                UnityEngine.Object.Destroy(holder);
                return null;
            }
        }

        /// <summary>
        /// 会丢实物、身上又没挂同款的那几家，出生时先借一份模板压在角色身上（随它销毁还）：第一次出手不再读盘。
        /// 别的招式什么都不做；借不到也不管，真出手时 Take 会记一次警告并改画光团。
        /// </summary>
        internal static void Keep(Transform thrower, string ability)
        {
            if (thrower == null || ability != "snowball") return;
            try { BestiaryBodyAssets.AcquireFile(LumpFile); }
            catch (Exception e) { ModBehaviour.DevLog(BestiaryData.LogPrefix + "投掷物预读失败 " + ability + "：" + e.Message); return; }
            GameObject holder = new GameObject("ThrownTemplateLease");
            holder.AddComponent<BestiaryPropLease>();
            holder.transform.SetParent(thrower, false);
        }

        private static GameObject Family(string model)
        {
            return BestiaryBodyAssets.Acquire(model, BestiaryBodyKind.Bounce);
        }
    }
}
