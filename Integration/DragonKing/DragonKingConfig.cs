// ============================================================================
// DragonKingConfig.cs - 龙王Boss配置
// ============================================================================
// 模块说明：
//   定义龙王Boss的所有可配置参数
//   基于泰拉瑞亚光之女皇的AI框架设计
// ============================================================================

using System.IO;

namespace BossRush
{
    /// <summary>
    /// 攻击类型枚举
    /// </summary>
    public enum DragonKingAttackType
    {
        PrismaticBolts,      // 棱彩弹
        PrismaticBolts2,     // 棱彩弹2（螺旋）
        Dash,                // 冲刺
        SunDance,            // 太阳舞
        EverlastingRainbow,  // 永恒彩虹
        EtherealLance,       // 以太长矛
        EtherealLance2,      // 以太长矛2（切屏）
        FlameSweep           // 必杀「龙息横扫」（只对玩家，半血后）
    }

    /// <summary>
    /// 龙王Boss配置参数
    /// </summary>
    public static class DragonKingConfig
    {
        // ========== 调试模式配置 ==========
        
        /// <summary>
        /// 是否启用调试模式（只重复释放指定技能）
        /// </summary>
        public static bool DebugMode = false;
        
        /// <summary>
        /// 调试模式下重复释放的技能类型
        /// </summary>
        public static DragonKingAttackType DebugAttackType = DragonKingAttackType.EtherealLance2;
        
        // ========== Boss基础属性 ==========
        
        /// <summary>
        /// 基础血量
        /// </summary>
        public const float BaseHealth = 800f;
        
        /// <summary>
        /// 枪械/近战伤害倍率 Stat 的刷怪基线。龙王的枪在初始化时被销毁，技能伤害取下面各技能常量；
        /// 这个值只作为比值基线：全局 Boss 倍率把 Stat 乘上去后，技能伤害按「当前 Stat / 基线」同步放大。
        /// </summary>
        public const float DamageMultiplier = 0.3f;
        
        /// <summary>
        /// Boss名称本地化键
        /// </summary>
        public const string BossNameKey = "boss_dragonking";
        
        /// <summary>
        /// Boss中文名称
        /// </summary>
        public const string BossNameCN = "焚天龙皇";
        
        /// <summary>
        /// Boss英文名称
        /// </summary>
        public const string BossNameEN = "Skyburner Dragon Lord";
        
        // ========== 阶段参数 ==========
        
        /// <summary>
        /// 二阶段血量阈值（50%）
        /// </summary>
        public const float Phase2HealthThreshold = 0.5f;
        
        /// <summary>
        /// 一阶段攻击间隔（秒）
        /// </summary>
        public const float Phase1AttackInterval = 1.0f;
        
        /// <summary>
        /// 二阶段攻击间隔（秒）
        /// </summary>
        public const float Phase2AttackInterval = 0.5f;
        
        /// <summary>
        /// 二阶段转换持续时间（秒）
        /// </summary>
        public const float Phase2TransitionDuration = 1.0f;
        
        // ========== 棱彩弹参数 ==========
        
        /// <summary>
        /// 棱彩弹数量
        /// </summary>
        public const int PrismaticBoltCount = 8;
        
        /// <summary>
        /// 棱彩弹延迟时间（秒）
        /// </summary>
        public const float PrismaticBoltDelay = 0.5f;
        
        /// <summary>
        /// 棱彩弹追踪强度（0-1，1为完美追踪）
        /// </summary>
        public const float PrismaticBoltTrackingStrength = 0.8f;
        
        /// <summary>
        /// 棱彩弹追踪持续时间（秒）- 超过此时间后直线飞行
        /// </summary>
        public const float PrismaticBoltTrackingDuration = 2.5f;
        
        /// <summary>
        /// 棱彩弹伤害
        /// </summary>
        public const float PrismaticBoltDamage = 15f;
        
        /// <summary>
        /// 棱彩弹生命周期（秒）
        /// </summary>
        public const float PrismaticBoltLifetime = 5f;
        
        /// <summary>
        /// 棱彩弹移动速度
        /// </summary>
        public const float PrismaticBoltSpeed = 10f;
        
        /// <summary>
        /// 棱彩弹缩放倍数（增大弹幕大小）
        /// </summary>
        public const float PrismaticBoltScale = 2.5f;
        
        // ========== 棱彩弹2参数（螺旋） ==========
        
        /// <summary>
        /// 螺旋发射间隔（秒）
        /// </summary>
        public const float SpiralFireInterval = 0.1f;
        
        /// <summary>
        /// 螺旋发射持续时间（秒）
        /// </summary>
        public const float SpiralFireDuration = 1f;
        
        /// <summary>
        /// 螺旋角度增量（度）
        /// </summary>
        public const float SpiralAngleIncrement = 15f;
        
        /// <summary>
        /// 棱彩弹2追踪持续时间（秒）- 超过此时间后直线飞行
        /// </summary>
        public const float PrismaticBolt2TrackingDuration = 2f;
        
        // ========== 冲刺参数 ==========
        
        /// <summary>
        /// 冲刺蓄力时间（秒）- 包含粒子聚拢和倒计时光圈
        /// </summary>
        public const float DashChargeTime = 0.8f;
        
        /// <summary>
        /// 倒计时光圈开始时间（蓄力结束前多少秒显示光圈）
        /// </summary>
        public const float DashCountdownRingTime = 0.3f;

        /// <summary>
        /// 二阶段第二段冲刺的起手预警（秒）：落地后停顿、转向并亮倒计时光圈，再冲出去。
        /// 此前第二段紧贴第一段瞬发，没有可读的起手。
        /// </summary>
        public const float DashSecondSegmentWindup = 0.3f;

        /// <summary>
        /// 大招（冲刺、太阳舞、以太长矛）期间常规扫射停火的兜底时长（秒）。
        /// 技能正常结束会立即恢复射击；技能协程被外部中断时最多停这么久。
        /// </summary>
        public const float SkillHoldFireMaxSeconds = 12f;
        
        /// <summary>
        /// 冲刺速度（单位/秒）- 使用 SetForceMoveVelocity
        /// </summary>
        public const float DashSpeed = 25f;
        
        /// <summary>
        /// 冲刺持续时间（秒）
        /// </summary>
        public const float DashDuration = 0.6f;
        
        /// <summary>
        /// 冲刺伤害
        /// </summary>
        public const float DashDamage = 30f;
        
        /// <summary>
        /// 冲刺碰撞检测半径
        /// </summary>
        public const float DashCollisionRadius = 1.5f;
        
        // ========== 岩浆区域参数 ==========
        
        /// <summary>
        /// 岩浆区域伤害（每次触发）
        /// </summary>
        public const float LavaDamage = 5f;
        
        /// <summary>
        /// 岩浆区域伤害间隔（秒）
        /// </summary>
        public const float LavaDamageInterval = 0.5f;
        
        /// <summary>
        /// 岩浆区域持续时间（秒）
        /// </summary>
        public const float LavaDuration = 3f;
        
        /// <summary>
        /// 岩浆区域检测半径
        /// </summary>
        public const float LavaRadius = 1f;
        
        // ========== 太阳舞参数 ==========
        
        // 光束数量、转速、波数与伤害 tick 由 SunBeamGroupPrefab 与 SunBeamDamageTrigger 决定，这里不再保留对应常量。

        /// <summary>
        /// 太阳舞每tick伤害
        /// </summary>
        public const float SunDanceDamagePerTick = 10f;
        
        /// <summary>
        /// 太阳舞持续时间（秒）
        /// </summary>
        public const float SunDanceDuration = 5f;

        /// <summary>
        /// 太阳舞弹幕方向数量（360度均分）
        /// </summary>
        public const int SunDanceBarrageDirectionCount = 24;

        /// <summary>
        /// 太阳舞弹幕方向间隔（度）
        /// </summary>
        public const float SunDanceBarrageAngleStep = 15f;

        /// <summary>
        /// 太阳舞弹幕每次旋转角度（度）
        /// </summary>
        public const float SunDanceBarrageRotationPerTick = 5f;

        /// <summary>
        /// 太阳舞弹幕速度倍率（相对于原武器速度）
        /// </summary>
        public const float SunDanceBulletSpeedMultiplier = 0.3f;

        // ========== 永恒彩虹参数 ==========
        
        /// <summary>
        /// 永恒彩虹星数量
        /// </summary>
        public const int RainbowStarCount = 13;
        
        /// <summary>
        /// 永恒彩虹轨迹伤害
        /// </summary>
        public const float RainbowTrailDamage = 5f;
        
        /// <summary>
        /// 永恒彩虹持续时间（秒）
        /// </summary>
        public const float RainbowDuration = 8f;
        
        /// <summary>
        /// 永恒彩虹最大扩散半径
        /// </summary>
        public const float RainbowMaxRadius = 10f;
        
        /// <summary>
        /// 永恒彩虹旋转速度（度/秒）
        /// </summary>
        public const float RainbowRotationSpeed = 45f;
        
        // ========== 以太长矛参数 ==========
        
        /// <summary>
        /// 以太长矛数量
        /// </summary>
        public const int EtherealLanceCount = 12;
        
        /// <summary>
        /// 以太长矛预警时间（秒）
        /// </summary>
        public const float EtherealLanceWarningDuration = 1.0f;

        /// <summary>
        /// 以太长矛每波画完最后一条线后再等多久齐射（秒）。最后一条线落在玩家实时位置，
        /// 原先只剩 0.1 s 反应；加上这段后每条线至少有 0.4 s 预警。
        /// </summary>
        public const float EtherealLanceFinalGrace = 0.3f;
        
        /// <summary>
        /// 以太长矛速度（单位/秒）
        /// </summary>
        public const float EtherealLanceSpeed = 40f;
        
        /// <summary>
        /// 以太长矛伤害
        /// </summary>
        public const float EtherealLanceDamage = 25f;
        
        // ========== 以太长矛2参数（切屏） ==========
        
        /// <summary>
        /// 切屏剑阵波数
        /// </summary>
        public const int ScreenLanceWaveCount = 4;
        
        /// <summary>
        /// 每波长矛数量
        /// </summary>
        public const int ScreenLancePerWave = 16;
        
        /// <summary>
        /// 波间隔时间（秒）
        /// </summary>
        public const float ScreenLanceWaveInterval = 0.5f;
        
        // ========== 碰撞伤害参数 ==========
        
        /// <summary>
        /// 碰撞伤害值
        /// </summary>
        public const float CollisionDamage = 15f;
        
        /// <summary>
        /// 碰撞伤害冷却时间（秒）
        /// </summary>
        public const float CollisionCooldown = 0.5f;
        
        /// <summary>
        /// 碰撞检测半径
        /// </summary>
        public const float CollisionRadius = 1.5f;
        
        // ========== 位置偏移参数（提取的魔法数字） ==========
        
        /// <summary>
        /// Boss胸口高度偏移（弹幕发射位置）
        /// </summary>
        public const float BossChestHeightOffset = 1.2f;
        
        /// <summary>
        /// 玩家目标高度偏移（追踪目标位置）
        /// </summary>
        public const float PlayerTargetHeightOffset = 1f;
        
        /// <summary>
        /// 伤害点高度偏移（伤害数字显示位置）
        /// </summary>
        public const float DamagePointHeightOffset = 0.8f;
        
        /// <summary>
        /// 弹幕命中检测半径
        /// </summary>
        public const float ProjectileHitRadius = 1.05f;
        
        // ========== 换位参数 ==========
        
        /// <summary>
        /// 换位最小高度（米）
        /// </summary>
        public const float RepositionHeightMin = 3f;
        
        /// <summary>
        /// 换位最大高度（米）
        /// </summary>
        public const float RepositionHeightMax = 5f;
        
        /// <summary>
        /// 换位移动速度（单位/秒）
        /// </summary>
        public const float RepositionSpeed = 15f;
        
        /// <summary>
        /// 悬浮跟随速度（单位/秒）- 非攻击时跟随玩家的速度
        /// </summary>
        public const float HoverFollowSpeed = 8f;
        
        /// <summary>
        /// 悬浮偏移角度（度）- 相对于玩家的偏移方向
        /// </summary>
        public const float HoverOffsetAngle = 45f;

        // ========== 自定义射击参数 ==========

        /// <summary>
        /// 自定义子弹基础伤害
        /// </summary>
        public const float CustomBulletDamage = 15f;

        /// <summary>
        /// 自定义子弹飞行距离
        /// </summary>
        public const float CustomBulletDistance = 100f;

        /// <summary>
        /// 自定义子弹半伤害距离
        /// </summary>
        public const float CustomBulletHalfDamageDistance = 50f;

        /// <summary>
        /// 自定义子弹暴击率
        /// </summary>
        public const float CustomBulletCritRate = 0.1f;

        /// <summary>
        /// 自定义子弹暴击伤害倍率
        /// </summary>
        public const float CustomBulletCritDamageFactor = 1.5f;

        /// <summary>
        /// 一阶段每发子弹数量
        /// </summary>
        public const int Phase1BulletCount = 1;

        /// <summary>
        /// 一阶段射击偏移范围（米）
        /// </summary>
        public const float Phase1OffsetRange = 2f;

        /// <summary>
        /// 二阶段每发子弹数量
        /// </summary>
        public const int Phase2BulletCount = 2;

        /// <summary>
        /// 二阶段射击偏移范围（米）
        /// </summary>
        public const float Phase2OffsetRange = 4f;

        // ========== 资源路径 ==========
        
        /// <summary>
        /// AssetBundle文件路径（相对于Mod目录）
        /// </summary>
        public const string AssetBundlePath = "Assets/boss/dragonking";
        
        /// <summary>
        /// 棱彩弹预制体名称
        /// </summary>
        public const string PrismaticBoltPrefab = "PrismaticBolt";
        
        /// <summary>
        /// 太阳舞光束组预制体名称
        /// </summary>
        public const string SunBeamGroupPrefab = "SunBeamGroup";
        
        /// <summary>
        /// 永恒彩虹星预制体名称
        /// </summary>
        public const string RainbowStarPrefab = "RainbowStar";
        
        /// <summary>
        /// 以太长矛预制体名称
        /// </summary>
        public const string EtherealLancePrefab = "EtherealLance";
        
        /// <summary>
        /// 冲刺残影预制体名称
        /// </summary>
        public const string DashTrailPrefab = "DashTrail";
        
        /// <summary>
        /// 传送特效预制体名称
        /// </summary>
        public const string TeleportFXPrefab = "TeleportFX";
        
        /// <summary>
        /// 阶段转换特效预制体名称
        /// </summary>
        public const string PhaseTransitionPrefab = "PhaseTransition";
        
        // ========== 音效路径 ==========
        
        // 用时才拼（2026-11-19）：静态字段初始化器里取程序集位置，取不到时会抛 TypeInitializationException，
        // 把承载全部龙王常量与攻击序列的本类型永久毒化（见 NewWeaponSfx 的注释）。路径统一走带兜底的
        // ModBehaviour.GetModPath()；Mod 根目录取不到时下列属性返回 null，PlaySoundEffect 照样静默跳过。
        // Mod 根目录在进程内不变，取到一次就记住（取不到不记，下次再取）。
        private static string soundDirectory;

        private static string SoundPath(string fileName)
        {
            if (soundDirectory == null)
            {
                string modPath = ModBehaviour.GetModPath();
                if (string.IsNullOrEmpty(modPath)) return null;
                soundDirectory = Path.Combine(modPath, "Assets", "Sounds", "DragonKing");
            }
            return Path.Combine(soundDirectory, fileName);
        }
        
        /// <summary>
        /// Boss登场音效
        /// </summary>
        public static string Sound_Spawn { get { return SoundPath("common_spawn.mp3"); } }
        
        /// <summary>
        /// Boss死亡音效
        /// </summary>
        public static string Sound_Death { get { return SoundPath("common_death.mp3"); } }
        
        /// <summary>
        /// 碰撞/受击音效
        /// </summary>
        public static string Sound_Hit { get { return SoundPath("common_hit.mp3"); } }
        
        /// <summary>
        /// 二阶段转换音效
        /// </summary>
        public static string Sound_Phase2 { get { return SoundPath("phase2_transition.mp3"); } }
        
        /// <summary>
        /// 冲刺蓄力音效
        /// </summary>
        public static string Sound_DashCharge { get { return SoundPath("dash_charge.mp3"); } }
        
        /// <summary>
        /// 冲刺爆发音效
        /// </summary>
        public static string Sound_DashBurst { get { return SoundPath("dash_burst.mp3"); } }
        
        /// <summary>
        /// 太阳舞警告音效
        /// </summary>
        public static string Sound_SunWarning { get { return SoundPath("sun_warning.mp3"); } }
        
        /// <summary>
        /// 长矛警告音效
        /// </summary>
        public static string Sound_LanceWarning { get { return SoundPath("lance_warning.mp3"); } }
        
        /// <summary>
        /// 长矛发射音效
        /// </summary>
        public static string Sound_LanceFire { get { return SoundPath("lance_fire.mp3"); } }
        
        /// <summary>
        /// 棱彩弹1生成音效
        /// </summary>
        public static string Sound_BoltSpawn { get { return SoundPath("bolt_spawn.mp3"); } }
        
        /// <summary>
        /// 棱彩弹2生成音效
        /// </summary>
        public static string Sound_BoltSpawn2 { get { return SoundPath("bolt_spawn2.mp3"); } }
        
        /// <summary>
        /// 棱彩弹命中音效
        /// </summary>
        public static string Sound_BoltHit { get { return SoundPath("bolt_hit.mp3"); } }
        
        /// <summary>
        /// 永恒彩虹生成音效
        /// </summary>
        public static string Sound_RainbowSpawn { get { return SoundPath("rainbow_spawn.mp3"); } }
        
        // ========== 攻击序列 ==========
        
        /// <summary>
        /// 一阶段攻击序列
        /// </summary>
        public static readonly DragonKingAttackType[] Phase1Sequence = new DragonKingAttackType[]
        {
            DragonKingAttackType.PrismaticBolts,
            DragonKingAttackType.Dash,
            DragonKingAttackType.SunDance,
            DragonKingAttackType.Dash,
            DragonKingAttackType.EverlastingRainbow,
            DragonKingAttackType.PrismaticBolts,
            DragonKingAttackType.Dash,
            DragonKingAttackType.EtherealLance,
            DragonKingAttackType.Dash,
            DragonKingAttackType.EverlastingRainbow
        };
        
        /// <summary>
        /// 二阶段攻击序列
        /// </summary>
        public static readonly DragonKingAttackType[] Phase2Sequence = new DragonKingAttackType[]
        {
            DragonKingAttackType.EtherealLance2,
            DragonKingAttackType.PrismaticBolts,
            DragonKingAttackType.Dash,
            DragonKingAttackType.EverlastingRainbow,
            DragonKingAttackType.PrismaticBolts,
            DragonKingAttackType.SunDance,
            DragonKingAttackType.EtherealLance,
            DragonKingAttackType.Dash,
            DragonKingAttackType.PrismaticBolts2
        };
        
        // ========== 掉落物配置 ==========
        
        /// <summary>
        /// 龙王专属掉落物TypeID（腾云驾雾 I 飞行图腾）
        /// </summary>
        public const int DRAGON_KING_LOOT_TYPE_ID = FlightConfig.TotemTypeIdBase;
        
        /// <summary>
        /// 逆鳞图腾TypeID
        /// </summary>
        public const int REVERSE_SCALE_TYPE_ID = 500013;
        
        /// <summary>
        /// 飞行图腾掉落概率（15%）
        /// </summary>
        public const float DROP_CHANCE_FLIGHT_TOTEM = 0.15f;
        
        /// <summary>
        /// 龙王之冕掉落概率（15%）
        /// </summary>
        public const float DROP_CHANCE_CROWN = 0.15f;
        
        /// <summary>
        /// 龙王鳞铠掉落概率（15%）
        /// </summary>
        public const float DROP_CHANCE_ARMOR = 0.15f;
        
        /// <summary>
        /// 逆鳞掉落概率（39%）
        /// </summary>
        public const float DROP_CHANCE_REVERSE_SCALE = 0.39f;

        /// <summary>
        /// 焚天龙铳掉落概率（1%）
        /// </summary>
        public const float DROP_CHANCE_BOSS_GUN = 0.01f;
        
        // ========== 装备配置 ==========
        
        /// <summary>
        /// 龙王之冕TypeID
        /// </summary>
        public const int DRAGON_KING_HELM_TYPE_ID = 500011;
        
        /// <summary>
        /// 龙王鳞铠TypeID
        /// </summary>
        public const int DRAGON_KING_ARMOR_TYPE_ID = 500012;
        
        /// <summary>
        /// 龙王之冕资源名称
        /// </summary>
        public const string DRAGON_KING_HELM_NAME = "dragonking_Helmet_Item";
        
        /// <summary>
        /// 龙王鳞铠资源名称
        /// </summary>
        public const string DRAGON_KING_ARMOR_NAME = "dragonking_Armor_Item";
        
        /// <summary>
        /// 焚皇断界戟TypeID
        /// </summary>
        public const int FEN_HUANG_HALBERD_TYPE_ID = 500034;
        
        /// <summary>
        /// 焚皇断界戟资源名称
        /// </summary>
        public const string FEN_HUANG_HALBERD_NAME = "FenHuangHalberd_Item";
        
        /// <summary>
        /// 焚皇断界戟掉落概率（15%）
        /// </summary>
        public const float DROP_CHANCE_HALBERD = 0.15f;
        
        // ========== 孩儿护我配置 ==========
        
        /// <summary>
        /// 孩儿护我触发血量阈值（HP）
        /// </summary>
        public const float ChildProtectionHealthThreshold = 1f;
        
        /// <summary>
        /// 飞升目标高度（米）
        /// </summary>
        public const float ChildProtectionFlyHeight = 5f;
        
        /// <summary>
        /// 飞升速度（米/秒）
        /// </summary>
        public const float ChildProtectionFlySpeed = 3f;
        
        /// <summary>
        /// 召唤的龙裔遗族属性倍率（相对于正常龙裔遗族）
        /// </summary>
        public const float ChildProtectionDescendantStatMultiplier = 0.5f;
        
        /// <summary>
        /// 孩儿护我阶段棱彩弹发射间隔（秒）
        /// </summary>
        public const float ChildProtectionBoltInterval = 3f;
        
        /// <summary>
        /// 龙王对话内容（中文）
        /// </summary>
        public const string ChildProtectionDialogueCN = "遗脉，护驾！";
        
        /// <summary>
        /// 龙王对话内容（英文）
        /// </summary>
        public const string ChildProtectionDialogueEN = "Bloodline, shield me!";
        
        /// <summary>
        /// 龙裔遗族对话内容（中文）
        /// </summary>
        public const string DescendantDialogueCN = "在！别碰龙皇！";
        
        /// <summary>
        /// 龙裔遗族对话内容（英文）
        /// </summary>
        public const string DescendantDialogueEN = "Here! Hands off the Dragon Lord!";
        
        /// <summary>
        /// 对话气泡显示时长（秒）
        /// </summary>
        public const float DialogueDuration = 2f;
        
        /// <summary>
        /// 对话气泡Y轴偏移（米）
        /// </summary>
        public const float DialogueBubbleYOffset = 2.5f;
        
        /// <summary>
        /// Mode E 脱战距离（米）：玩家超过此距离时龙王停止攻击玩家
        /// </summary>
        public const float LeashDistance = 40f;
    }
}
