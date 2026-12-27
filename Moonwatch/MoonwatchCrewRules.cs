using System;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// COMPAT：望月川的原创头目家族「合龙班」（owner 2026-12-18：照断风游猎的板子重新设计，不搬天空岛的断风游猎）。
    /// 二十年前截流合龙的那班老施工队，坝修完没散，三位班头各占一处老工地：拌合站、职工村、筒仓与管道区。
    /// 板子同断风游猎：同一招家族招（夯地）+ 每位一个变体，档案里有数值参照的官方底模、专属捏脸、体型、一件专属装备与掉落权重，
    /// 装备被打坏或血线过半会改招式。纯规则与几何都在这里，控制器 <see cref="MoonwatchCrewChief"/> 只管时机与表现。
    ///
    /// 家族招「夯地」：站定蓄力（脚下画出整片判定圈、圈内填充随蓄力长满，模型下蹲），一夯砸地（顿帧、震屏、扬尘），
    /// 从脚下推出一道贴地冲击波，按固定速度向外扫。波扫过你的那一刻：在翻滚就躲开；站得比他脚下高 0.8 m 以上（料堆、台阶、平台）也躲开；
    /// 其余吃一下按最大生命比例的真实伤害并被往外推一步。砸完夯杵扎在地里拔不出来，整段时间不动、不开枪，这是反打窗口。
    ///
    /// 查重（owner 2026-12-14「逐个动词查同质化」）：
    /// - 断风游猎是冲过来、落点一圈静态判定，躲法是横着让开；夯地人不动、判定是一道「会走的波」，躲法是掐时机翻滚或上高处。
    /// - 穗镰贴身镰扫、星焰、落石都是静态圈；尸潮巨像震地是原地一圈；百兽志「蹦跳」是落地一圈。夯地是唯一的移动波前，且高处能躲。
    /// - 望舒的绿标靠翻滚 / 挪位躲落在你身上的点；夯地的波从他脚下出发，到你身上的时机能看着圈算，不看你站哪儿。
    /// - 合是往里收的波，躲法反过来要贴身；顶的「架杆」惩罚开枪、奖励收枪，和蚋笛翁「打断吹笛」、百兽志「缩壳侧打」正好相反。
    /// </summary>
    internal static class MoonwatchCrewRules
    {
        internal const int Rammer = 1, Closer = 2, Brace = 3;

        // ---------------- 家族招「夯地」 ----------------
        /// <summary>开战（官方 AI 认准了你，或被你打了）后隔这么久才第一次夯。</summary>
        internal const float FirstDelay = 3f;
        internal const float Cooldown = 7f;
        internal const float RetryDelay = 2f;
        internal const float TickInterval = 0.2f;
        /// <summary>蓄力时长；夯的安全帽被打穿后蓄得更久。</summary>
        internal const float WindUp = 1.2f, LooseHatWindUp = 1.8f;
        /// <summary>砸完夯杵扎在地里的硬直。</summary>
        internal const float Stuck = 1.6f;
        /// <summary>波从脚下这一圈出发（不从 0 起，免得贴身的人在砸地同一帧挨打、没得翻）。</summary>
        internal const float WaveStart = 0.8f;
        /// <summary>望月川按第几档的装备算（和 Bestiary.json 的 visitorMap.tier 一个数：4 级护甲）。</summary>
        internal const int GearTier = 3;
        /// <summary>穿着这张图该有的护甲时，吃一下掉几成生命；换成固定伤害走官方护甲，口径同望月川具名头目的招式。</summary>
        internal const float HitFraction = 0.16f;
        /// <summary>比他脚下高这么多就不挨波；低这么多以上算不同层，也不挨。</summary>
        internal const float HighGround = 0.8f, FloorBand = 2.5f;
        /// <summary>挨波后往外推：速度 × 时长 ≈ 1.6 m（走官方 Movement 的强制位移，撞墙即停）。</summary>
        internal const float KnockSpeed = 7f, KnockSeconds = 0.22f;
        /// <summary>你离他比判定半径再远这么多就不起夯（够不着，不白画圈）。</summary>
        internal const float EngageSlack = 2f;
        internal const float SecondPhaseBelow = 0.5f;
        /// <summary>夯的「连夯」：第二道波晚这么久出。</summary>
        internal const float DoubleRamGap = 0.7f;

        // ---------------- 合 ----------------
        /// <summary>往里收的波收到这一圈就停：贴在他身边这一圈里不挨。合龙工装打坏之后这一圈变大。</summary>
        internal const float SafeCore = 1.8f, TornJacketCore = 3f;

        // ---------------- 顶 ----------------
        /// <summary>架杆时长（过半血后更久，更难忍住不开枪）。</summary>
        internal const float BraceSeconds = 1.6f, LateBraceSeconds = 2.2f;
        internal const float BraceRingRadius = 1.3f;
        /// <summary>架杆时挨了你的枪：在你脚下亮圈、这么久之后顶回来。</summary>
        internal const float CounterTelegraph = 0.7f, CounterRadius = 2.4f;
        /// <summary>忍住没开枪：他扑空栽倒的时长；工具包散了以后被打会直接栽倒（短一些）。</summary>
        internal const float Topple = 2.5f, ShortTopple = 1.5f;
        internal const float ToolsSpillBelow = 0.5f;

        internal static readonly Color WaveTint = new Color(0.98f, 0.66f, 0.30f, 1f);
        internal static readonly Color CoreTint = new Color(0.62f, 0.88f, 0.74f, 1f);
        internal static readonly Color BraceTint = new Color(0.62f, 0.76f, 0.90f, 1f);

        internal sealed class Profile
        {
            /// <summary>地盘表 <see cref="MoonwatchCombatTuning.Turfs"/> 的 Preset 栏写的就是它。</summary>
            internal string Token;
            internal int Variant;
            internal string NameCn, NameEn;
            /// <summary>配装与掉落借天空岛的档案结构（<see cref="SkyIslandBossForge.TryEquip"/> / <see cref="SkyIslandBossLoot"/>），不登记进天空岛的档案表。</summary>
            internal SkyIslandBossProfile Boss;
        }

        // 【五栏】小环境：拌合站 · 拌合楼与料场，料堆、楼梯和装车台到处是能站高的地方
        // 【五栏】核心招式：夯地最慢最宽（11 m、每秒 6 m），过半血后连夯两下
        // 【五栏】克制：看圈算时机翻滚，或者站上料堆台阶；砸完那 1.6 秒他拔不出夯，上去打
        // 【五栏】装备联动：合龙安全帽被爆头打穿，蓄力从 1.2 秒拖到 1.8 秒
        // 【五栏】串联：四成掉合龙安全帽；图鉴收录；M 图标出地盘
        // 【五栏】小环境：职工村 · 两排宿舍夹出来的窄巷，巷子只有 4.5 m 宽，往外跑跑不出圈
        // 【五栏】核心招式：合龙——波从 9 m 外往他身上收，收到他身边 1.8 m 停；过半血后合完立刻再往外推一道
        // 【五栏】克制：圈一画出来就往他身上贴（贴身这一圈不挨），或者开圈前就在 9 m 外；二阶段贴进去以后接着翻外推那道
        // 【五栏】装备联动：合龙工装耐久打空，贴身不挨的那一圈从 1.8 m 放大到 3 m
        // 【五栏】串联：四成掉合龙工装；图鉴收录；M 图标出地盘
        // 【五栏】小环境：筒仓与管道区 · 筒仓脚下的管廊，铁梯和检修平台多
        // 【五栏】核心招式：夯地最快最短（8 m、每秒 9 m）；和夯地轮着来的是「架杆」：顶着一根钢管站 1.6 秒，挨了你的枪就在你脚下顶回来
        // 【五栏】克制：他架杆时收枪，他会扑空栽倒 2.5 秒；忍不住开了枪就看脚下亮圈挪开
        // 【五栏】装备联动：血线打到一半合龙工具包散一地，架杆再挨枪不顶回来，直接栽倒
        // 【五栏】串联：四成掉合龙工具包；图鉴收录；M 图标出地盘
        private static readonly Profile[] profiles =
        {
            Make("Crew_Rammer", Rammer, "合龙班 · 夯", "Closure Crew · Rammer", "CrewRammer", "moonwatch_crew_rammer",
                "EnemyPreset_Boss_Tagilla", 1.12f, "Helmat", BossRushItemIds.MoonwatchCrewHardHat),
            Make("Crew_Closer", Closer, "合龙班 · 合", "Closure Crew · Closer", "CrewCloser", "moonwatch_crew_closer",
                "EnemyPreset_Boss_Killa", 1.04f, "Armor", BossRushItemIds.MoonwatchCrewJacket),
            Make("Crew_Brace", Brace, "合龙班 · 顶", "Closure Crew · Brace", "CrewBrace", "moonwatch_crew_brace",
                "EnemyPreset_Boss_BALeader", 1.08f, "Backpack", BossRushItemIds.MoonwatchCrewToolBag),
        };

        /// <summary>
        /// 专属装备掉落权重：同断风游猎（自己那件 40、不掉 60）。三位都穿同一套班组行头（安全帽 + 工装 + 工具包，认得出是一个班子），
        /// 死后只可能掉自己那一件，另外两件权重 0，结算时卸下销毁（<see cref="SkyIslandBossLoot"/>）。
        /// </summary>
        internal const int PieceWeight = 40, NoDropWeight = 60;

        private static Profile Make(string token, int variant, string cn, string en, string id, string face, string preset, float scale,
            string slot, int typeId)
        {
            return new Profile
            {
                Token = token, Variant = variant, NameCn = cn, NameEn = en,
                Boss = new SkyIslandBossProfile
                {
                    EncounterId = token, Index = 0, Tier = SkyIslandEnemyTier.Chief, Id = id,
                    NameKey = "BossRush_Moonwatch_" + id, FaceId = face, VanillaPresetId = preset, Scale = scale,
                    NoDropWeight = NoDropWeight, Variant = variant,
                    Gear = new[]
                    {
                        Piece("Helmat", BossRushItemIds.MoonwatchCrewHardHat, slot, typeId),
                        Piece("Armor", BossRushItemIds.MoonwatchCrewJacket, slot, typeId),
                        Piece("Backpack", BossRushItemIds.MoonwatchCrewToolBag, slot, typeId),
                    }
                }
            };
        }

        private static SkyIslandBossGearPiece Piece(string slot, int typeId, string ownSlot, int ownTypeId)
        {
            bool own = slot == ownSlot && typeId == ownTypeId;
            return new SkyIslandBossGearPiece { Slot = slot, TypeId = typeId, Weight = own ? PieceWeight : 0 };
        }

        internal static Profile[] Profiles { get { return profiles; } }

        internal static Profile Find(string token)
        {
            if (string.IsNullOrEmpty(token)) return null;
            for (int i = 0; i < profiles.Length; i++)
                if (profiles[i].Token == token) return profiles[i];
            return null;
        }

        internal static string Name(Profile profile)
        {
            return profile == null ? "" : L10n.T(profile.NameCn, profile.NameEn);
        }

        /// <summary>判定半径：夯 11、合 9、顶 8。</summary>
        internal static float Reach(int variant)
        {
            return variant == Rammer ? 11f : variant == Closer ? 9f : 8f;
        }

        /// <summary>波速（米 / 秒）：夯最慢最好读，顶最快；合二阶段那道外推更快。</summary>
        internal static float Speed(int variant, bool secondPhase)
        {
            if (variant == Rammer) return 6f;
            if (variant == Closer) return secondPhase ? 8.5f : 7f;
            return 9f;
        }

        internal static float CoreRadius(bool jacketTorn)
        {
            return jacketTorn ? TornJacketCore : SafeCore;
        }

        internal static float WindUpFor(bool hatBroken)
        {
            return hatBroken ? LooseHatWindUp : WindUp;
        }

        /// <summary>波前半径：从 <paramref name="from"/> 按 <paramref name="speed"/> 走向 <paramref name="to"/>（外推 from &lt; to，内收 from &gt; to），不越过终点。</summary>
        internal static float FrontRadius(float from, float to, float speed, float seconds)
        {
            float travelled = Math.Max(0f, seconds) * Math.Max(0f, speed);
            return from <= to ? Math.Min(to, from + travelled) : Math.Max(to, from - travelled);
        }

        /// <summary>这一道波走完要多久。</summary>
        internal static float WaveSeconds(float from, float to, float speed)
        {
            return speed <= 0f ? 0f : Math.Abs(to - from) / speed;
        }

        /// <summary>这一帧波前从 <paramref name="before"/> 走到 <paramref name="after"/>，有没有扫过离他 <paramref name="distance"/> 米的人。</summary>
        internal static bool Sweeps(float before, float after, float distance)
        {
            float low = Math.Min(before, after), high = Math.Max(before, after);
            return distance >= low && distance <= high;
        }

        /// <summary>
        /// 扫到的人挨不挨：在翻滚不挨；比他脚下高 <see cref="HighGround"/> 以上不挨；低 <see cref="FloorBand"/> 以上算别的层也不挨。
        /// <paramref name="rise"/> 是你脚下减他脚下的高度差。
        /// </summary>
        internal static bool Lands(float rise, bool dashing)
        {
            return !dashing && rise < HighGround && rise > -FloorBand;
        }

        /// <summary>该不该起夯：够得着（判定半径再加一点）且在同一层。</summary>
        internal static bool InReach(int variant, float horizontal, float rise)
        {
            return horizontal <= Reach(variant) + EngageSlack && Math.Abs(rise) < FloorBand;
        }

        /// <summary>顶这一回合该架杆还是夯地：第一下总是夯，之后轮着来。</summary>
        internal static bool BraceTurn(int variant, int movesDone)
        {
            return variant == Brace && movesDone % 2 == 1;
        }

        internal static float BraceFor(bool secondPhase)
        {
            return secondPhase ? LateBraceSeconds : BraceSeconds;
        }
    }
}
