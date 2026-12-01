// ============================================================================
// BestiaryCritterCatalog.cs - 百兽志数据表里的小动物一节（P9，计划 6.9、6.10，名册与经济表 1.5）
// ============================================================================
// 小动物不是家族：不当官方角色造、没有底模 / 阵营 / 招式 / 旗帜，所以单列在 Bestiary.json 的 "critters" 数组里，
// 不进 families（家族的结构校验要底模、阵营与专属招式）。18 种（每个群系 2 种）加彩蛋冠菌蚓（egg = true，不进随机刷）。
// 本文件是 BestiaryCatalog 的同名 partial：解析、校验、规范文本三处各由 BestiaryCatalog.cs 一行转进来；
// 兜底那一段写在 BestiaryCatalogBuiltIn.cs 的 BuiltIn() 末尾（连续一段），用这里的 Critter(...) 帮手。
// 不碰 UnityEngine：回归夹具 BestiaryRules 直接编译它，逐字段比对 JSON 与兜底。
// ============================================================================

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace BossRush
{
    /// <summary>小动物怎么跑：跑、蹦、飞（受惊起飞后飞走）、爬（慢）、钻土（冠菌蚓）。</summary>
    internal enum BestiaryCritterMove
    {
        Run = 0,
        Hop,
        Fly,
        Crawl,
        Burrow,
    }

    internal sealed class BestiaryCritter
    {
        internal string Id, Biome, NameCN, NameEN;
        internal BestiaryCritterMove Move;
        /// <summary>受惊逃跑的速度（米 / 秒）。</summary>
        internal float Speed;
        /// <summary>几点伤害打倒（只认主角的伤害，见 BestiaryCritters）。</summary>
        internal float Health;
        /// <summary>模型最长边（米），也是受击球的直径参考。</summary>
        internal float Size;
        /// <summary>彩蛋（冠菌蚓）：不进随机刷，按自己的出没规则刷。</summary>
        internal bool Egg;

        /// <summary>本地化键（图鉴小动物栏与 F3 读数显示名字）：与家族同一前缀，id 带 _critter_，不会撞家族。</summary>
        internal string NameKey { get { return BestiaryCatalog.NameKeyPrefix + Id; } }
    }

    internal static partial class BestiaryCatalog
    {
        /// <summary>小动物 id 里必须带的一段（旗帜规则按它排除小动物，BestiaryBannerRules）。</summary>
        internal const string CritterMark = "_critter_";
        /// <summary>冠菌蚓（彩蛋钓饵，计划 6.10）：数据表里唯一一种 egg。</summary>
        internal const string CrownwormId = "fm_critter_crownworm";
        internal const float MaxCritterSpeed = 12f, MaxCritterHealth = 200f, MinCritterSize = 0.05f, MaxCritterSize = 2f;

        internal static BestiaryCritter CritterOf(BestiaryCatalogData data, string id)
        {
            if (data == null || string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < data.Critters.Count; i++)
                if (string.Equals(data.Critters[i].Id, id, StringComparison.Ordinal)) return data.Critters[i];
            return null;
        }

        /// <summary>某群系能随机刷的小动物（不含彩蛋），按表内顺序。</summary>
        internal static void CrittersOf(BestiaryCatalogData data, string biomeId, List<BestiaryCritter> result)
        {
            result.Clear();
            if (data == null) return;
            for (int i = 0; i < data.Critters.Count; i++)
            {
                BestiaryCritter c = data.Critters[i];
                if (!c.Egg && string.Equals(c.Biome, biomeId, StringComparison.Ordinal)) result.Add(c);
            }
        }

        private static bool TryParseCritters(BossRushJsonValue root, BestiaryCatalogData result, out string error)
        {
            foreach (BossRushJsonValue v in root.GetArray("critters"))
            {
                if (v == null) { error = "critters 里有空项"; return false; }
                var critter = new BestiaryCritter
                {
                    Id = v.GetString("id", null),
                    Biome = v.GetString("biome", null),
                    NameCN = v.GetString("cn", null),
                    NameEN = v.GetString("en", null),
                    Speed = v.GetFloat("speed", 0f),
                    Health = v.GetFloat("health", 0f),
                    Size = v.GetFloat("size", 0f),
                    Egg = v.GetBool("egg", false),
                };
                if (!TryParseCritterMove(v.GetString("move", null), out critter.Move)) { error = "critter move: " + critter.Id; return false; }
                result.Critters.Add(critter);
            }
            error = null;
            return true;
        }

        private static bool TryParseCritterMove(string text, out BestiaryCritterMove move)
        {
            switch (text)
            {
                case "run": move = BestiaryCritterMove.Run; return true;
                case "hop": move = BestiaryCritterMove.Hop; return true;
                case "fly": move = BestiaryCritterMove.Fly; return true;
                case "crawl": move = BestiaryCritterMove.Crawl; return true;
                case "burrow": move = BestiaryCritterMove.Burrow; return true;
                default: move = BestiaryCritterMove.Run; return false;
            }
        }

        /// <summary>id 唯一（也不撞家族）、带 _critter_ 与群系前缀、群系存在、双语名字齐、数值在范围里；彩蛋至多一种。</summary>
        private static string ValidateCritters(BestiaryCatalogData data)
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (BestiaryFamily f in data.Families) ids.Add(f.Id);
            int eggs = 0;
            foreach (BestiaryCritter c in data.Critters)
            {
                if (string.IsNullOrEmpty(c.Id) || !ids.Add(c.Id)) return "critter id 缺失或与家族 / 小动物重复: " + c.Id;
                if (c.Id.IndexOf(CritterMark, StringComparison.Ordinal) <= 0) return "critter id 要写成 <群系前缀>_critter_<名>: " + c.Id;
                bool biomeFound = false;
                foreach (BestiaryBiome b in data.Biomes) if (string.Equals(b.Id, c.Biome, StringComparison.Ordinal)) biomeFound = true;
                if (!biomeFound) return "critter 群系不存在: " + c.Id;
                if (string.IsNullOrEmpty(c.NameCN) || string.IsNullOrEmpty(c.NameEN)) return "critter 缺名字: " + c.Id;
                if (!(c.Speed > 0f && c.Speed <= MaxCritterSpeed)) return "critter 速度不合法: " + c.Id;
                if (!(c.Health > 0f && c.Health <= MaxCritterHealth)) return "critter 生命不合法: " + c.Id;
                if (!(c.Size >= MinCritterSize && c.Size <= MaxCritterSize)) return "critter 尺寸不合法: " + c.Id;
                if (c.Egg) eggs++;
                if (c.Egg != string.Equals(c.Id, CrownwormId, StringComparison.Ordinal)) return "彩蛋小动物只有冠菌蚓（" + CrownwormId + "）: " + c.Id;
                if ((c.Move == BestiaryCritterMove.Burrow) != c.Egg) return "只有彩蛋（冠菌蚓）钻土: " + c.Id;
            }
            if (eggs > 1) return "彩蛋小动物至多一种";
            return null;
        }

        private static void DescribeCritters(BestiaryCatalogData d, StringBuilder sb, CultureInfo c)
        {
            foreach (BestiaryCritter x in d.Critters)
                sb.Append("critter ").Append(x.Id).Append('|').Append(x.Biome).Append('|').Append(x.NameCN).Append('|').Append(x.NameEN)
                    .Append('|').Append(x.Move).Append('|').Append(x.Speed.ToString("R", c)).Append('|').Append(x.Health.ToString("R", c))
                    .Append('|').Append(x.Size.ToString("R", c)).Append(x.Egg ? "|egg" : "").Append('\n');
        }

        /// <summary>兜底用：与数据表一条 critters 记录逐字段对应。</summary>
        private static void Critter(BestiaryCatalogData d, string id, string biome, string cn, string en, BestiaryCritterMove move,
            float speed, float health, float size, bool egg = false)
        {
            d.Critters.Add(new BestiaryCritter { Id = id, Biome = biome, NameCN = cn, NameEN = en, Move = move,
                Speed = speed, Health = health, Size = size, Egg = egg });
        }
    }
}
