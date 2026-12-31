using UnityEngine;

namespace BossRush
{
    /// <summary>只借用 ModSprites 的图片。过图时由共享缓存释放，本模块不持有任何 Unity 对象。</summary>
    internal static class MyriadIllustrations
    {
        // 一基，直接对应画师清单 E01–41；房号和翻面到图号的转换由 MyriadMapPlan 统一处理。
        private static readonly string[] Rooms =
        {
            null, "smithy", "charcoal", "kitchen", "water", "armory",
            "accounts", "pharmacy", "flowers", "cell", "watch", "stage",
            "inn", "study", "studio", "bell", "aviary", "bedroom",
            "weaving", "dye", "tea", "board", "carpentry", "storage",
            "classroom", "reflection", "shadows", "drawers", "inverted", "twin_gates",
            "corner_nw", "corner_ne", "corner_sw", "corner_se", "flip_cell", "flip_store",
            "flip_shrine", "well_square", "well_crossbeam", "exit", "low_door", "vault"
        };

        internal static Sprite Room(int picture)
        {
            if (picture <= 0 || picture >= Rooms.Length) return null;
            return ModSprites.Get("Assets/ui/Myriad/myriad_room_" + Rooms[picture] + ".png");
        }

        // 保存键来自 MyriadSlot.NameKey，画师交件名和审定文本编号各有自己的顺序。
        internal sealed class Entry
        {
            internal readonly string Key, Plate, TextKey;
            internal Entry(string key, string plate, string textKey)
            {
                Key = key;
                Plate = "Assets/ui/Codex/codex_portrait_bossrush_myriad_" + plate + ".png";
                TextKey = textKey;
            }
            internal string Name { get { return MyriadLines.Text(TextKey + ".name"); } }
            internal string Description(bool unlocked)
            {
                if (!unlocked) return MyriadLines.Text(TextKey + ".sign");
                string note = MyriadLines.Text(TextKey + ".note");
                return TextKey == "B01" ? note + "\n" + MyriadLines.Text("B01.note2") : note;
            }
        }

        internal static readonly Entry[] Portraits =
        {
            new Entry("BossRush_Myriad_Drum", "drummer", "B01"),
            new Entry("BossRush_Myriad_Mirror", "reflection", "B02"),
            new Entry("BossRush_Myriad_Shadow", "puppeteer", "B03"),
            new Entry("BossRush_Myriad_Drawers", "apothecary", "B04"),
            new Entry("BossRush_Myriad_Beam", "rafter", "B05"),
            new Entry("BossRush_Myriad_Gates", "gatekeepers", "B06"),
            new Entry("BossRush_Myriad_NightWatch", "watchman", "B07"),
            new Entry("BossRush_Myriad_Lanterns", "lanternroller", "B08"),
            new Entry("BossRush_Myriad_Abacus", "accountant", "B09"),
            new Entry("BossRush_Myriad_BackGunner", "backshot", "B10"),
            new Entry("BossRush_Myriad_InkLine", "snapline", "B11"),
            new Entry("BossRush_Myriad_Strings", "stringmaster", "B12")
        };

        internal static Entry ByKey(string key)
        {
            if (key == null || !key.StartsWith("BossRush_Myriad_", System.StringComparison.Ordinal)) return null;
            foreach (var entry in Portraits) if (entry.Key == key) return entry;
            return null;
        }

        internal static Sprite Portrait(string key)
        {
            var entry = ByKey(key);
            return entry == null ? null : ModSprites.Get(entry.Plate);
        }
    }
}
