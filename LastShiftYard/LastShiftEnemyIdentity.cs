using System;
using ItemStatsSystem;
using ItemStatsSystem.Items;
using UnityEngine;

namespace BossRush
{
    /// <summary>末班押运队的四个岗位与押运长（设计稿「敌人身份与强度」）。</summary>
    /// <remarks>
    /// 2026-11-13 追加三种小队长（不是 Boss）：信号工长、调车长、押运班长；2026-12-24 追加两种不是拾荒者身形的岗位：轨检机、道钉工（LastShiftCrew.cs）。
    /// 只往后追加，旧值不变。
    /// </remarks>
    internal enum LastShiftPost { Walker, Inspector, Escort, Captain, Chief, Signalman, Shunter, Sergeant, Crawler, Spiker }

    /// <summary>
    /// COMPAT：末班编组站普通敌人的战斗强度（根 AGENTS.md §4.8 第二层）。沿用潮闸镇 v2.4.0 发版时 owner 认可的那一档：
    /// 生命 ×1.5、押运员与押运队长 ×1.8，伤害 ×1.25，反应与开火前摇 ÷1.3，散布 ÷1.2。倍率改 1 即还原。
    /// 只改本次刷怪的克隆 preset（身份设好之后、官方 CreateCharacterAsync 之前），每个克隆调一次，倍率不复利；
    /// 不换武器护甲、不改掉落与人数。押运长有自己的固定数值（<see cref="LastShiftEscortChief.Tune"/>），这里跳过。
    /// </summary>
    internal static class LastShiftCombatTuning
    {
        internal const float HealthFactor = 1.5f;
        internal const float EscortHealthFactor = 1.8f;
        /// <summary>小队长（2026-11-13）：比押运员厚一截，不到 Boss；伤害、反应与散布同普通档。</summary>
        internal const float LeaderHealthFactor = 2.6f;
        internal const float DamageFactor = 1.25f;
        internal const float ReflexFactor = 1.3f;
        internal const float AccuracyFactor = 1.2f;

        internal static void Apply(CharacterRandomPreset clone, LastShiftPost post)
        {
            if (clone == null || post == LastShiftPost.Chief) return;
            bool sturdy = post == LastShiftPost.Escort || post == LastShiftPost.Captain;
            bool leader = post == LastShiftPost.Signalman || post == LastShiftPost.Shunter || post == LastShiftPost.Sergeant;
            clone.health *= leader ? LeaderHealthFactor : sturdy ? EscortHealthFactor : HealthFactor;
            clone.damageMultiplier *= DamageFactor;
            clone.setMeleeDamageMultiplier = true;
            clone.meleeDamageMultiplier *= DamageFactor;
            clone.reactionTime /= ReflexFactor;
            clone.shootDelay /= ReflexFactor;
            clone.gunScatterMultiplier /= AccuracyFactor;
        }
    }

    /// <summary>
    /// 岗位身份、配装与实例捏脸。口径照潮闸镇 `TidegateEnemyIdentity` / `TidegateEnemyAppearance`（主工作区 v2.4.0，本分支尚未并入，故按同一做法另写一份）：
    /// 创建前写 nameKey，创建后插官方帽盔 / 身甲 / 面罩，再只对这个实例调官方 `SetFaceFromData`；不写共享 preset、不复制材质，失败整体回滚。
    /// 押运长保留官方「路障」原装外观，只换名字。
    /// </summary>
    internal static class LastShiftEnemyIdentity
    {
        private sealed class Outfit
        {
            internal readonly string Key, Zh, En;
            internal readonly int Helmet, Armor, Face;
            internal Outfit(string key, string zh, string en, int helmet, int armor, int face)
            { Key = key; Zh = zh; En = en; Helmet = helmet; Armor = armor; Face = face; }
        }

        /// <summary>同一岗位的一身打扮：帽、甲、面罩（同级件，不抬掉落）、一张脸、随身小件。</summary>
        private sealed class Wear
        {
            internal readonly int Helmet, Armor, Face;
            internal readonly Look Look;
            internal readonly BestiaryPropLook[] Props;
            internal Wear(int helmet, int armor, int face, Look look, params BestiaryPropLook[] props)
            { Helmet = helmet; Armor = armor; Face = face; Look = look; Props = props; }
        }

        private sealed class Look
        {
            internal int Hair, Eye, Brow, Mouth;
            internal int Feather, Accent, Beak, Iris = 0x1E1A18;
            internal float Body = 1f, Head = .05f, Forehead = .08f, Round = .8f;
            internal float EyeScale = 1.15f, EyeDistance = 30f, BrowTwist = -8f;
            internal float MouthScale = 1f;
        }

        internal const string ChiefKey = "BossRush_LastShiftEnemy_Chief";

        // 装备 ID / 原始名称沿用潮闸镇对照本机官方 ItemAssetsCollection 核过的那张表（见 OfficialKey）；只用普通 1–3 级件，穿在身上的就是尸体可搜到的。
        private static readonly Outfit Walker = new Outfit("BossRush_LastShiftEnemy_Walker", "巡道工", "Track Walker", 138, 32, 0);
        private static readonly Outfit Inspector = new Outfit("BossRush_LastShiftEnemy_Inspector", "检车员", "Carriage Inspector", 104, 32, 27);
        private static readonly Outfit Escort = new Outfit("BossRush_LastShiftEnemy_Escort", "押运员", "Escort Guard", 1144, 33, 0);
        private static readonly Outfit Captain = new Outfit("BossRush_LastShiftEnemy_Captain", "押运队长", "Escort Captain", 43, 2, 741);
        private static readonly Outfit Chief = new Outfit(ChiefKey, "押运长", "Chief Escort", 0, 0, 0);
        // 小队长（2026-11-13）：信号工长戴帽子与眼镜、二级甲；调车长戴头灯与护目镜、三级甲；押运班长戴三级盔与护目镜、三级甲。装备 ID 都在 OfficialKey 表里核过。
        private static readonly Outfit Signalman = new Outfit("BossRush_LastShiftEnemy_Signalman", "信号工长", "Signal Foreman", 104, 33, 741);
        private static readonly Outfit Shunter = new Outfit("BossRush_LastShiftEnemy_Shunter", "调车长", "Shunting Master", 138, 2, 27);
        private static readonly Outfit Sergeant = new Outfit("BossRush_LastShiftEnemy_Sergeant", "押运班长", "Escort Sergeant", 43, 2, 27);
        // 不是拾荒者身形的两种（2026-12-24）：机器不穿戴；壮汉只扎头巾、光着膀子扛枕木。
        private static readonly Outfit Crawler = new Outfit("BossRush_LastShiftEnemy_Crawler", "轨检机", "Track Crawler", 0, 0, 0);
        private static readonly Outfit Spiker = new Outfit("BossRush_LastShiftEnemy_Spiker", "道钉工", "Spike Driver", 1635, 0, 0);
        private static readonly Outfit[] All = { Walker, Inspector, Escort, Captain, Chief, Signalman, Shunter, Sergeant, Crawler, Spiker };

        // 2026-12-24 起部件只用自然的几款：黑圆点眼、半睁眼、带眼白的圆眼，短眉、浓眉、平板重眉，扁嘴和长鸭喙。
        // 旧脸里的爱心眼、花朵眼、圆环眼、畸形巨喙、鲨鱼头大帽凑近看都是怪脸（离线按官方网格拼图核过；守卫 MapEnemyVarietyGuard）。
        // 眼、眉、喙都压在帽檐下面，俯视镜头里看得见。服色走羽色 / 翼尾配色，帽盔照穿。
        // 巡道工：圆脸、扁嘴、浅色羽，瓶绿配色。
        private static readonly Look WalkerLook = new Look { Hair = 2, Eye = 1, Brow = 5, Mouth = 2,
            Feather = 0xE6DCC0, Accent = 0x2F5D45, Beak = 0xE3A04F, Head = .04f, Forehead = .02f, Round = .95f };
        // 检车员：窄脸、深色长喙，油污蓝配色。
        private static readonly Look InspectorLook = new Look { Hair = 0, Eye = 9, Brow = 8, Mouth = 23,
            Feather = 0x9AA3A6, Accent = 0x2E4A6B, Beak = 0x4A4652, Body = .97f, Head = -.04f, Forehead = .2f, Round = .5f };
        // 押运员：方脸、平板重眉，砖红配奶油。
        private static readonly Look EscortLook = new Look { Hair = 0, Eye = 1, Brow = 2, Mouth = 2,
            Feather = 0xB5523B, Accent = 0xF0E2BE, Beak = 0xD9B25E, Body = 1.03f, Head = .16f, Forehead = .08f, Round = .5f };
        // 押运队长：老派、眉压低，铜色配色，体型 ×1.06。
        private static readonly Look CaptainLook = new Look { Hair = 0, Eye = 2, Brow = 2, Mouth = 2,
            Feather = 0x9B4632, Accent = 0xC08A3E, Beak = 0xD7943F, Body = 1.06f, Head = .2f, Forehead = .16f, Round = .55f, EyeScale = 1.5f, BrowTwist = -18f };
        // 信号工长：奶白羽、信号红翼尾，细长脸，体型 ×1.04。
        private static readonly Look SignalmanLook = new Look { Hair = 0, Eye = 1, Brow = 9, Mouth = 27,
            Feather = 0xE8DCC2, Accent = 0xC0392B, Beak = 0xE3A04F, Body = 1.04f, Head = .02f, Forehead = .16f, Round = .55f, BrowTwist = -14f };
        // 调车长：橄榄羽、警示黄翼尾，浓眉、头顶三撮毛，体型 ×1.05。
        private static readonly Look ShunterLook = new Look { Hair = 3, Eye = 9, Brow = 1, Mouth = 2,
            Feather = 0x6E7B5A, Accent = 0xE0B030, Beak = 0xD9A84C, Body = 1.05f, Head = .14f, Forehead = .06f, Round = .75f };
        // 押运班长：深砖红羽、黑翼尾，方脸压眉，体型 ×1.08。
        private static readonly Look SergeantLook = new Look { Hair = 0, Eye = 7, Brow = 2, Mouth = 20,
            Feather = 0x7A2E22, Accent = 0x2B2B2B, Beak = 0xD7943F, Body = 1.08f, Head = .2f, Forehead = .12f, Round = .45f, BrowTwist = -20f };

        // ---------------- 同岗换装（2026-12-24 owner「确保不要都是拾荒者」：同一岗位站一排也不是同一个人） ----------------
        // 帽盔只换同档件，甲不动，难度不变；帽子会进尸体箱，标价没有拉平，巡道工、检车员平均每人多卖几十块。护甲值离线读过：头灯 .5、帽子 .5、头巾 .5、草帽 .5、毛帽 .8；二级盔四顶：老钢盔和铁锅 2.0，轻型盔和雪地盔 2.2（押运员一人一顶，俯视下来认得开）。
        private static readonly Look WalkerStraw = new Look { Hair = 0, Eye = 7, Brow = 9, Mouth = 20,
            Feather = 0xC9A66B, Accent = 0x7A4A2A, Beak = 0xD98A3D, Head = .1f, Forehead = .06f, Round = .8f };
        private static readonly Look WalkerSlate = new Look { Hair = 0, Eye = 3, Brow = 3, Mouth = 28,
            Feather = 0x8C8F86, Accent = 0x3B5F73, Beak = 0xE0B25A, Body = .96f, Head = -.02f, Forehead = .14f, Round = .7f, EyeScale = 1.45f };
        private static readonly Look InspectorSage = new Look { Hair = 0, Eye = 1, Brow = 1, Mouth = 2,
            Feather = 0xB4BBA2, Accent = 0x5A3E2B, Beak = 0xC98A45, Head = .06f, Forehead = .12f, Round = .7f };
        private static readonly Look InspectorRust = new Look { Hair = 0, Eye = 7, Brow = 5, Mouth = 27,
            Feather = 0x6F7F88, Accent = 0xB5793A, Beak = 0xC98A45, Body = 1.02f, Head = .1f, Forehead = .16f, Round = .55f };
        private static readonly Look WalkerMoss = new Look { Hair = 0, Eye = 2, Brow = 0, Mouth = 27,
            Feather = 0xA9A886, Accent = 0x59652F, Beak = 0xD28B45, Body = 1.02f, Head = .14f, Forehead = .1f, Round = .6f, EyeScale = 1.4f };
        private static readonly Look InspectorPlum = new Look { Hair = 0, Eye = 3, Brow = 9, Mouth = 20,
            Feather = 0x8A7F86, Accent = 0x6B3A46, Beak = 0xD79A4C, Body = .98f, Head = .02f, Forehead = .08f, Round = .8f, EyeScale = 1.4f };
        private static readonly Look EscortOxblood = new Look { Hair = 0, Eye = 2, Brow = 9, Mouth = 23,
            Feather = 0x8F3F31, Accent = 0xD9C48F, Beak = 0xC79A4E, Body = 1.04f, Head = .1f, Forehead = .14f, Round = .5f, EyeScale = 1.5f };
        private static readonly Look EscortClay = new Look { Hair = 0, Eye = 6, Brow = 8, Mouth = 20,
            Feather = 0xC4694B, Accent = 0x3A2E28, Beak = 0xE0B25A, Head = .12f, Forehead = .04f, Round = .65f, EyeScale = 1f };
        private static readonly Look EscortUmber = new Look { Hair = 0, Eye = 9, Brow = 5, Mouth = 27,
            Feather = 0x7D4A38, Accent = 0xC9B27C, Beak = 0xCB8F46, Body = 1.02f, Head = .02f, Forehead = .2f, Round = .5f };

        // 随身小件都是站场自己的收集品模型，只挂模型、不进装备槽、不掉落。腰间件挂在胸插槽右下，x 要过 .33 才不埋进身体（鸭身半宽 .28）。
        private static readonly BestiaryPropLook Mug = BestiaryProps.Worn(BestiaryPropSource.Collectible, "ls_enamel_mug", BestiaryPropSocket.Chest,
            .24f, new Vector3(.36f, -.22f, .04f), new Vector3(0f, 90f, 0f));
        private static readonly BestiaryPropLook Punch = BestiaryProps.Worn(BestiaryPropSource.Collectible, "ls_brass_punch", BestiaryPropSocket.Chest,
            .3f, new Vector3(.35f, -.22f, .04f), new Vector3(0f, 90f, -70f));
        // 轨检机：炮塔顶一盏红警灯、背后一块车牌；道钉工：背上一根枕木、腰里别着搪瓷缸。摆位离线合成图核过（官方机器蛛与壮汉鸭的插槽）。
        private static readonly BestiaryPropLook[] CrawlerKit =
        {
            BestiaryProps.Worn(BestiaryPropSource.Collectible, "mw_siren_lens", BestiaryPropSocket.Head, .26f, new Vector3(0f, .26f, 0f), Vector3.zero),
            BestiaryProps.Worn(BestiaryPropSource.Collectible, "ls_train_plate", BestiaryPropSocket.Back, .42f, new Vector3(0f, -.02f, -.22f), new Vector3(0f, 180f, 0f)),
        };
        private static readonly BestiaryPropLook[] SpikerKit =
        {
            BestiaryProps.Worn(BestiaryPropSource.Moonwatch, "mw_wood_chunk", BestiaryPropSocket.Back, .86f, new Vector3(-.02f, .02f, -.17f), new Vector3(0f, 90f, -10f)),
            BestiaryProps.Worn(BestiaryPropSource.Collectible, "ls_enamel_mug", BestiaryPropSocket.Chest, .2f, new Vector3(.31f, -.30f, .05f), Vector3.zero),
        };
        /// <summary>道钉工的羽色：煤灰、赭褐、铁锈，轮着来。</summary>
        private static readonly int[] SpikerFeathers = { 0x55453A, 0x7A5233, 0x6B3F2E };

        // 每岗四套，轮到哪一身由 LastShiftEnemies.WearSeat 挑：一屏以内同岗不重样；两岗的帽子错开排，一桌人撞帽的机会最小（按十二个小队的编制算过）。
        private static readonly Wear[] WalkerWear = { new Wear(138, 32, 0, WalkerLook), new Wear(1312, 32, 0, WalkerStraw, Mug), new Wear(1636, 32, 0, WalkerMoss), new Wear(104, 32, 0, WalkerSlate) };
        private static readonly Wear[] InspectorWear = { new Wear(1312, 32, 27, InspectorRust), new Wear(1635, 32, 27, InspectorSage), new Wear(104, 32, 27, InspectorLook, Punch), new Wear(138, 32, 27, InspectorPlum) };
        private static readonly Wear[] EscortWear = { new Wear(1144, 33, 0, EscortLook), new Wear(42, 33, 0, EscortOxblood), new Wear(1313, 33, 741, EscortClay), new Wear(59, 33, 0, EscortUmber) };

        private static Wear[] Rack(LastShiftPost post)
        {
            return post == LastShiftPost.Walker ? WalkerWear : post == LastShiftPost.Inspector ? InspectorWear : post == LastShiftPost.Escort ? EscortWear : null;
        }

        /// <summary>这个岗位有几身打扮轮着穿（道钉工是几种羽色）。</summary>
        internal static int Wears(LastShiftPost post)
        {
            Wear[] all = Rack(post);
            return all != null ? all.Length : post == LastShiftPost.Spiker ? SpikerFeathers.Length : 1;
        }

        /// <summary>这个岗位第 <paramref name="index"/> 身；没有换装的岗位返回 null，沿用原来那一套。</summary>
        private static Wear WearFor(LastShiftPost post, int index)
        {
            Wear[] all = Rack(post);
            return all == null ? null : all[(index & 0x7fffffff) % all.Length];
        }

        /// <summary>进图读条时把随身件的模型读好，刷人那一刻不再读盘。</summary>
        internal static void Preload()
        {
            BestiaryProps.Preload(CrawlerKit);
            BestiaryProps.Preload(SpikerKit);
            BestiaryProps.Preload(new[] { Mug, Punch });
        }

        private static Outfit For(LastShiftPost post)
        {
            switch (post)
            {
                case LastShiftPost.Walker: return Walker;
                case LastShiftPost.Inspector: return Inspector;
                case LastShiftPost.Escort: return Escort;
                case LastShiftPost.Captain: return Captain;
                case LastShiftPost.Signalman: return Signalman;
                case LastShiftPost.Shunter: return Shunter;
                case LastShiftPost.Sergeant: return Sergeant;
                case LastShiftPost.Crawler: return Crawler;
                case LastShiftPost.Spiker: return Spiker;
                default: return Chief;
            }
        }

        private static Look LookFor(LastShiftPost post)
        {
            switch (post)
            {
                case LastShiftPost.Walker: return WalkerLook;
                case LastShiftPost.Inspector: return InspectorLook;
                case LastShiftPost.Escort: return EscortLook;
                case LastShiftPost.Captain: return CaptainLook;
                case LastShiftPost.Signalman: return SignalmanLook;
                case LastShiftPost.Shunter: return ShunterLook;
                case LastShiftPost.Sergeant: return SergeantLook;
                default: return null;
            }
        }

        internal static string Name(LastShiftPost post) { Outfit o = For(post); return L10n.T(o.Zh, o.En); }

        /// <summary>中英文名注入（根 AGENTS.md §4.4）；会话开局按当前语言注一次。</summary>
        internal static void InjectLabels()
        {
            foreach (Outfit outfit in All) LocalizationHelper.InjectLocalization(outfit.Key, L10n.T(outfit.Zh, outfit.En));
        }

        /// <summary>创建前写身份：官方血条和击杀记录都读 characterPreset.nameKey。</summary>
        internal static void Tune(CharacterRandomPreset clone, LastShiftPost post)
        {
            clone.nameKey = For(post).Key;
            clone.showName = true;
            clone.showHealthBar = true;
            clone.isBoss = post == LastShiftPost.Chief;
        }

        /// <summary>创建完成后配装与捏脸。可失败的装饰：失败的装备沿用原件，捏脸有独立回滚。</summary>
        internal static void Dress(CharacterMainControl character, LastShiftPost post, int index)
        {
            if (character == null || post == LastShiftPost.Chief) return;
            if (post == LastShiftPost.Crawler) { BestiaryProps.AttachAll(character, Crawler.Key, CrawlerKit); return; }
            Outfit outfit = For(post);
            Wear wear = WearFor(post, index);
            // 壮汉鸭没有官方捏脸组件：染羽色代替换脸。要在穿戴之前染，免得染到帽子和锤子。
            bool brute = post == LastShiftPost.Spiker && character.characterModel != null && character.characterModel.CustomFace == null;
            if (brute) EnemyBodyKit.TintFeathers(character.characterModel, SpikerFeathers[(index & 0x7fffffff) % SpikerFeathers.Length]);
            try
            {
                Equip(character, "Helmat", wear != null ? wear.Helmet : outfit.Helmet);
                Equip(character, "Armor", wear != null ? wear.Armor : outfit.Armor);
                // 面罩 / 耳机有岗位归属；移除随机件，免得遮住帽盔和脸。
                Equip(character, "FaceMask", wear != null ? wear.Face : outfit.Face);
                Equip(character, "Headset", 0);
            }
            catch (Exception e) { Debug.LogWarning(LastShiftRaidScene.LogTag + " 岗位外观准备失败 " + outfit.Key + "：" + e.Message); }
            if (brute) { BestiaryProps.AttachAll(character, outfit.Key, SpikerKit); return; }
            ApplyFace(character, post, wear != null ? wear.Look : LookFor(post));
            if (wear != null && wear.Props.Length > 0) BestiaryProps.AttachAll(character, outfit.Key, wear.Props);
        }

        // 换穿官方装备的写法与核过的官方名称表在 Utilities/EnemyOutfitKit.cs（2026-11-29 与末班编组站、百兽志合并成一处，行为不变）。
        private static void Equip(CharacterMainControl character, string slotName, int typeId)
        {
            EnemyOutfitKit.Equip(character, slotName, typeId);
        }

        private static void ApplyFace(CharacterMainControl character, LastShiftPost post, Look look)
        {
            if (look == null) return;
            if (character.characterModel == null || character.characterModel.CustomFace == null)
            {
                Debug.LogWarning(LastShiftRaidScene.LogTag + " 敌人底模缺少官方捏脸组件：" + post);
                return;
            }
            CharacterModel model = character.characterModel;
            CustomFaceSettingData before = default(CustomFaceSettingData);
            Vector3 oldScale = model.transform.localScale;
            bool changed = false;
            try
            {
                before = model.CustomFace.ConvertToSaveData();
                // 从实例完整值起步：radius / heightOffset 与脚、翼挂点不能清零。
                CustomFaceSettingData face = Design(before, look);
                CheckParts(face);
                changed = true; // 官方加载可能改完部分五官后才抛错，仍须回滚。
                model.SetFaceFromData(face);
                model.transform.localScale = Vector3.one * look.Body;
                CustomFaceSettingData actual = model.CustomFace.ConvertToSaveData();
                if (actual.hairID != look.Hair || actual.eyeID != look.Eye || actual.mouthID != look.Mouth || actual.eyebrowID != look.Brow)
                    throw new InvalidOperationException("捏脸读回不一致");
            }
            catch (Exception e)
            {
                if (changed)
                {
                    try { model.SetFaceFromData(before); }
                    catch (Exception restore) { Debug.LogWarning(LastShiftRaidScene.LogTag + " 敌人原脸恢复失败：" + restore.Message); }
                    model.transform.localScale = oldScale;
                }
                Debug.LogWarning(LastShiftRaidScene.LogTag + " 敌人捏脸未应用 " + post + "：" + e.Message);
            }
        }

        private static CustomFaceSettingData Design(CustomFaceSettingData face, Look look)
        {
            face.savedSetting = true;
            face.headSetting.mainColor = ColorOf(look.Feather); face.headSetting.headScaleOffset = look.Head;
            face.headSetting.foreheadHeight = look.Forehead; face.headSetting.foreheadRound = look.Round;
            face.hairID = look.Hair; face.hairInfo.color = ColorOf(look.Accent);
            face.eyeID = look.Eye; face.eyeInfo.color = ColorOf(look.Iris); face.eyeInfo.scale = look.EyeScale;
            face.eyeInfo.distanceAngle = look.EyeDistance; face.eyeInfo.height = 0f; face.eyeInfo.twist = 0f;
            face.eyebrowID = look.Brow; face.eyebrowInfo.color = ColorOf(look.Accent); face.eyebrowInfo.scale = EnemyOutfitKit.BrowScale(look.Brow);
            face.eyebrowInfo.distanceAngle = look.EyeDistance; face.eyebrowInfo.height = .085f; face.eyebrowInfo.twist = look.BrowTwist;
            face.mouthID = look.Mouth; face.mouthInfo.color = ColorOf(look.Beak); face.mouthInfo.scale = look.MouthScale;
            face.mouthInfo.height = -.02f; face.mouthInfo.twist = 0f; face.mouthInfo.leftRightAngle = 0f;
            face.wingInfo.color = ColorOf(look.Accent); face.wingInfo.scale = 1.1f;
            face.tailInfo.color = ColorOf(look.Accent); face.tailInfo.scale = 1.1f;
            return face;
        }

        private static void CheckParts(CustomFaceSettingData face)
        {
            CustomFaceData data = Duckov.Utilities.GameplayDataSettings.CustomFaceData;
            if (data == null) throw new InvalidOperationException("官方 CustomFaceData 缺失");
            CheckPart(data.Hairs, face.hairID); CheckPart(data.Eyes, face.eyeID); CheckPart(data.Eyebrows, face.eyebrowID);
            CheckPart(data.Mouths, face.mouthID); CheckPart(data.Tails, face.tailID); CheckPart(data.Wings, face.wingID); CheckPart(data.Foots, face.footID);
        }

        private static void CheckPart(CustomFacePartCollection collection, int id)
        {
            // 官方 GetPartPrefab 找不到 id 会静默返回首项，必须对照实际 id。
            CustomFacePart part = collection == null || collection.totalCount == 0 ? null : collection.GetPartPrefab(id);
            if (part == null || part.id != id) throw new InvalidOperationException("官方捏脸部件缺失 " + id);
        }

        private static Color ColorOf(int rgb) { return new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f); }
    }
}
