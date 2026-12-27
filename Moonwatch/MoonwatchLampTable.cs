// 生成文件，不手改：python -X utf8 Build/mw055-lamps/gen_table.py（交接副本里的生成器，见 Build/mw055-lamps/README.md）。
// 来源：执行方 A 交回的 v0.5.4 灯位表 Build/mw054/lamps.json，sha256 397e283c32b79ebd3170304d4927a800f238c6f5b52dec379164910eee803503，95 条（off 24 / on 55 / unknown 16）。
// 坐标是导出坐标 world，等于游戏世界坐标 [东, 高, 北]（米）；颜色已从 sRGB 十六进制换成线性 RGB。
// unknown 16 条按 plan.md「unknown 建议」写：13 条有区稿依据，3 条依据不够写 Pending（不点亮），等中控拍板。
using UnityEngine;

namespace BossRush
{
    internal static class MoonwatchLampTable
    {
        /// <summary>灯的样子，决定照明半径与基础亮度（MoonwatchLamps.Shape）。</summary>
        internal enum Kind { Ceiling, Screen, Indicator, Beacon, Opening, WorkLamp, Shaft, Backdrop, FloorLamp, Emergency, Darkroom, Lantern, StageLight, Mirror }

        /// <summary>
        /// Off：原表灭，不进运行时。Always：一直亮。Powered：开关站送电后亮，卫队长拉闸后灭（厂房）。
        /// Inspection：本趟检修机组等于 Unit 时亮，不看送电和拉闸（应急灯）。Pending：依据不够，等拍板，不点亮。
        /// Backup：没合闸时亮着的电池应急灯，合了闸就灭；卫队长拉闸先跟着黑三秒，再转成红的亮起来。
        /// </summary>
        internal enum Driver { Off, Always, Powered, Inspection, Pending, Backup }

        internal struct Row
        {
            internal readonly string Layer, Table, Source, Unit;
            internal readonly Vector3 At, Rgb;
            internal readonly float Strength;
            internal readonly Kind Kind;
            internal readonly Driver Driver;

            internal Row(string layer, float x, float y, float z, Kind kind, Driver driver,
                float r, float g, float b, float strength, string table, string source, string unit = null)
            {
                Layer = layer;
                At = new Vector3(x, y, z);
                Kind = kind;
                Driver = driver;
                Rgb = new Vector3(r, g, b);
                Strength = strength;
                Table = table;
                Source = source;
                Unit = unit;
            }
        }

        internal static readonly Row[] Rows =
        {
            // 1 tunnel · 月宫 · 布景月亮 · 原表 unknown -> Always U-01
            new Row("tunnel", 537.1f, -3.26f, -150.1f, Kind.Backdrop, Driver.Always, 0.8308f, 0.6514f, 0.3231f, 1f, "unknown", "prototype"),
            // 2 G · 电梯 · 层灯 · 原表 unknown -> Powered U-02
            new Row("G", 533f, 5.31f, 37.54f, Kind.FloorLamp, Driver.Powered, 0.6795f, 0.3813f, 0.0762f, 1f, "unknown", "prototype"),
            // 3 D · 尾水槽应急灯（检修态） · 原表 unknown -> Inspection U-03
            new Row("D", 680.87f, -4.58f, 14.5f, Kind.Emergency, Driver.Inspection, 0.3564f, 0.7835f, 0.491f, 1f, "unknown", "prototype", "U1"),
            // 4 obs4 · 测距筒指示灯 · 原表 on
            new Row("obs4", 1380.89f, -10.35f, 18f, Kind.Beacon, Driver.Always, 0.1746f, 0.7157f, 0.5906f, 0.08f, "on", "prototype"),
            // 5 conveyor · 料斗口透光 · 原表 on
            new Row("conveyor", 1479f, -0.88f, 11f, Kind.Opening, Driver.Always, 1f, 0.7379f, 0.3712f, 1f, "on", "prototype"),
            // 6 conveyor · 料斗口透光 · 原表 on
            new Row("conveyor", 1521f, -7.6f, 19f, Kind.Opening, Driver.Always, 1f, 0.7379f, 0.3712f, 1f, "on", "prototype"),
            // 7 soundstage · 暗房红灯 · 原表 on
            new Row("soundstage", 1675f, 2.5f, 31f, Kind.Darkroom, Driver.Always, 1f, 0.0212f, 0.0086f, 1f, "on", "prototype"),
            // 8 air_raid · 配电箱指示灯 · 原表 off
            new Row("air_raid", 1166f, 1.09f, 15f, Kind.Indicator, Driver.Off, 0.4851f, 0.5972f, 0.3231f, 0.35f, "off", "sub_air_raid_061"),
            // 9 air_raid · 配电箱指示灯 · 原表 off
            new Row("air_raid", 1165f, 1.09f, 17f, Kind.Indicator, Driver.Off, 0.4851f, 0.5972f, 0.3231f, 0.35f, "off", "sub_air_raid_065"),
            // 10 conveyor · 配电箱指示灯 · 原表 off
            new Row("conveyor", 1463.05f, 0.045f, 9.315f, Kind.Indicator, Driver.Off, 0.4851f, 0.5972f, 0.3231f, 0.35f, "off", "sub_conveyor_013"),
            // 11 conveyor · 配电箱指示灯 · 原表 off
            new Row("conveyor", 1538.45f, -12.019f, 35.315f, Kind.Indicator, Driver.Off, 0.4851f, 0.5972f, 0.3231f, 0.35f, "off", "sub_conveyor_014"),
            // 12 conveyor · 配电箱指示灯 · 原表 off
            new Row("conveyor", 1475.5f, -1.947f, 22f, Kind.Indicator, Driver.Off, 0.4851f, 0.5972f, 0.3231f, 0.35f, "off", "sub_conveyor_020"),
            // 13 conveyor · 配电箱指示灯 · 原表 off
            new Row("conveyor", 1475f, -1.908f, 25.5f, Kind.Indicator, Driver.Off, 0.4851f, 0.5972f, 0.3231f, 0.35f, "off", "sub_conveyor_028"),
            // 14 conveyor · 配电箱指示灯 · 原表 off
            new Row("conveyor", 1504f, -6.548f, 18.75f, Kind.Indicator, Driver.Off, 0.4851f, 0.5972f, 0.3231f, 0.35f, "off", "sub_conveyor_036"),
            // 15 conveyor · 配电箱指示灯 · 原表 off
            new Row("conveyor", 1523f, -9.547f, 30f, Kind.Indicator, Driver.Off, 0.4851f, 0.5972f, 0.3231f, 0.35f, "off", "sub_conveyor_039"),
            // 16 D · 配电箱指示灯 · 原表 unknown -> Powered U-04
            new Row("D", 698.75f, -6.91f, 7f, Kind.Indicator, Driver.Powered, 0.4851f, 0.5972f, 0.3231f, 0.35f, "unknown", "sub_D_007"),
            // 17 D · 配电箱指示灯 · 原表 unknown -> Powered U-04
            new Row("D", 701f, -6.91f, 7f, Kind.Indicator, Driver.Powered, 0.4851f, 0.5972f, 0.3231f, 0.35f, "unknown", "sub_D_014"),
            // 18 soundstage · 配电箱指示灯 · 原表 off
            new Row("soundstage", 1678f, 1.09f, 8.5f, Kind.Indicator, Driver.Off, 0.4851f, 0.5972f, 0.3231f, 0.35f, "off", "sub_soundstage_027"),
            // 19 soundstage · 配电箱指示灯 · 原表 off
            new Row("soundstage", 1678f, 1.09f, 2.5f, Kind.Indicator, Driver.Off, 0.4851f, 0.5972f, 0.3231f, 0.35f, "off", "sub_soundstage_031"),
            // 20 T · 配电箱指示灯 · 原表 unknown -> Powered U-05
            new Row("T", 607.75f, -1.41f, 8.25f, Kind.Indicator, Driver.Powered, 0.4851f, 0.5972f, 0.3231f, 0.35f, "unknown", "sub_T_007"),
            // 21 T · 配电箱指示灯 · 原表 unknown -> Powered U-05
            new Row("T", 609f, -1.41f, 33f, Kind.Indicator, Driver.Powered, 0.4851f, 0.5972f, 0.3231f, 0.35f, "unknown", "sub_T_024"),
            // 22 tunnel · 配电箱指示灯 · 原表 unknown -> Pending P-01
            new Row("tunnel", 535.75f, 1.09f, -187f, Kind.Indicator, Driver.Pending, 0.4851f, 0.5972f, 0.3231f, 0.35f, "unknown", "sub_tunnel_027"),
            // 23 tunnel · 配电箱指示灯 · 原表 unknown -> Pending P-01
            new Row("tunnel", 532f, 0.19f, -206f, Kind.Indicator, Driver.Pending, 0.4851f, 0.5972f, 0.3231f, 0.35f, "unknown", "sub_tunnel_039"),
            // 24 tunnel · 配电箱指示灯 · 原表 unknown -> Pending P-01
            new Row("tunnel", 544f, -3.91f, -153f, Kind.Indicator, Driver.Pending, 0.4851f, 0.5972f, 0.3231f, 0.35f, "unknown", "sub_tunnel_058"),
            // 25 soundstage · 开关柜指示灯 · 原表 off
            new Row("soundstage", 1678f, 1.826f, 10f, Kind.Indicator, Driver.Off, 0.4851f, 0.5972f, 0.3231f, 0.35f, "off", "sub_soundstage_026"),
            // 26 soundstage · 开关柜指示灯 · 原表 off
            new Row("soundstage", 1678f, 1.826f, 13f, Kind.Indicator, Driver.Off, 0.4851f, 0.5972f, 0.3231f, 0.35f, "off", "sub_soundstage_030"),
            // 27 soundstage · 片场灯光架 · 原表 off
            new Row("soundstage", 1636f, 2.722f, 38f, Kind.StageLight, Driver.Off, 0.855f, 0.9047f, 1f, 1f, "off", "sub_soundstage_034"),
            // 28 soundstage · 片场灯光架 · 原表 off
            new Row("soundstage", 1664.5f, 2.722f, 38f, Kind.StageLight, Driver.Off, 0.855f, 0.9047f, 1f, 1f, "off", "sub_soundstage_043"),
            // 29 soundstage · 片场灯光架 · 原表 off
            new Row("soundstage", 1636f, 2.722f, 2f, Kind.StageLight, Driver.Off, 0.855f, 0.9047f, 1f, 1f, "off", "sub_soundstage_045"),
            // 30 soundstage · 片场灯光架 · 原表 off
            new Row("soundstage", 1666f, 2.722f, 2f, Kind.StageLight, Driver.Off, 0.855f, 0.9047f, 1f, 1f, "off", "sub_soundstage_054"),
            // 31 observatory · 监控台屏幕 · 原表 on
            new Row("observatory", 1399f, 0.858f, 19f, Kind.Screen, Driver.Always, 0.2664f, 0.6308f, 0.3564f, 0.58f, "on", "sub_observatory_002"),
            // 32 observatory · 监控台屏幕 · 原表 on
            new Row("observatory", 1401f, 0.858f, 20.5f, Kind.Screen, Driver.Always, 0.2664f, 0.6308f, 0.3564f, 0.58f, "on", "sub_observatory_007"),
            // 33 observatory · 监控台屏幕 · 原表 on
            new Row("observatory", 1367f, 0.858f, 16f, Kind.Screen, Driver.Always, 0.2664f, 0.6308f, 0.3564f, 0.58f, "on", "sub_observatory_011"),
            // 34 observatory · 监控台屏幕 · 原表 on
            new Row("observatory", 1384f, 0.858f, 31f, Kind.Screen, Driver.Always, 0.2664f, 0.6308f, 0.3564f, 0.58f, "on", "sub_observatory_018"),
            // 35 obs3 · 仪表指示灯 · 原表 on
            new Row("obs3", 1376f, -6.425f, 30f, Kind.Indicator, Driver.Always, 0.3005f, 0.6376f, 0.6172f, 0.15f, "on", "sub_obs3_022"),
            // 36 observatory · 仪表指示灯 · 原表 on
            new Row("observatory", 1399f, 1.575f, 20f, Kind.Indicator, Driver.Always, 0.3005f, 0.6376f, 0.6172f, 0.58f, "on", "sub_observatory_001"),
            // 37 observatory · 仪表指示灯 · 原表 on
            new Row("observatory", 1397f, 1.575f, 20f, Kind.Indicator, Driver.Always, 0.3005f, 0.6376f, 0.6172f, 0.58f, "on", "sub_observatory_006"),
            // 38 observatory · 仪表指示灯 · 原表 on
            new Row("observatory", 1366f, 1.575f, 15f, Kind.Indicator, Driver.Always, 0.3005f, 0.6376f, 0.6172f, 0.58f, "on", "sub_observatory_008"),
            // 39 observatory · 仪表指示灯 · 原表 on
            new Row("observatory", 1383f, 1.575f, 30f, Kind.Indicator, Driver.Always, 0.3005f, 0.6376f, 0.6172f, 0.58f, "on", "sub_observatory_016"),
            // 40 T · 仪表指示灯 · 原表 unknown -> Powered U-06
            new Row("T", 612.75f, -0.925f, 6.25f, Kind.Indicator, Driver.Powered, 0.3005f, 0.6376f, 0.6172f, 0.35f, "unknown", "sub_T_005"),
            // 41 T · 仪表指示灯 · 原表 unknown -> Powered U-06
            new Row("T", 616.25f, -0.925f, 8.25f, Kind.Indicator, Driver.Powered, 0.3005f, 0.6376f, 0.6172f, 0.35f, "unknown", "sub_T_013"),
            // 42 T · 仪表指示灯 · 原表 unknown -> Powered U-06
            new Row("T", 618.5f, -0.925f, 33f, Kind.Indicator, Driver.Powered, 0.3005f, 0.6376f, 0.6172f, 0.35f, "unknown", "sub_T_018"),
            // 43 T · 仪表指示灯 · 原表 unknown -> Powered U-06
            new Row("T", 610.5f, -0.925f, 33f, Kind.Indicator, Driver.Powered, 0.3005f, 0.6376f, 0.6172f, 0.35f, "unknown", "sub_T_021"),
            // 44 air_raid · 机柜指示灯 · 原表 off
            new Row("air_raid", 1166f, 1.019f, 16f, Kind.Indicator, Driver.Off, 0.3185f, 0.5841f, 0.3663f, 0.35f, "off", "sub_air_raid_059"),
            // 45 air_raid · 机柜指示灯 · 原表 off
            new Row("air_raid", 1167f, 1.019f, 16f, Kind.Indicator, Driver.Off, 0.3185f, 0.5841f, 0.3663f, 0.35f, "off", "sub_air_raid_063"),
            // 46 obs3 · 机柜指示灯 · 原表 on
            new Row("obs3", 1395.5f, -6.981f, 13.5f, Kind.Indicator, Driver.Always, 0.3185f, 0.5841f, 0.3663f, 0.15f, "on", "sub_obs3_001"),
            // 47 obs3 · 机柜指示灯 · 原表 on
            new Row("obs3", 1395.5f, -6.981f, 23f, Kind.Indicator, Driver.Always, 0.3185f, 0.5841f, 0.3663f, 0.15f, "on", "sub_obs3_003"),
            // 48 obs3 · 机柜指示灯 · 原表 on
            new Row("obs3", 1362f, -6.981f, 17f, Kind.Indicator, Driver.Always, 0.3185f, 0.5841f, 0.3663f, 0.15f, "on", "sub_obs3_008"),
            // 49 obs3 · 机柜指示灯 · 原表 on
            new Row("obs3", 1363f, -6.981f, 16f, Kind.Indicator, Driver.Always, 0.3185f, 0.5841f, 0.3663f, 0.15f, "on", "sub_obs3_013"),
            // 50 obs3 · 机柜指示灯 · 原表 on
            new Row("obs3", 1381f, -6.981f, 30f, Kind.Indicator, Driver.Always, 0.3185f, 0.5841f, 0.3663f, 0.15f, "on", "sub_obs3_016"),
            // 51 obs3 · 继保屏指示灯 · 原表 on
            new Row("obs3", 1402f, -6.652f, 21f, Kind.Indicator, Driver.Always, 0.3467f, 0.5711f, 0.4233f, 0.15f, "on", "sub_obs3_005"),
            // 52 obs3 · 继保屏指示灯 · 原表 on
            new Row("obs3", 1362f, -6.652f, 19f, Kind.Indicator, Driver.Always, 0.3467f, 0.5711f, 0.4233f, 0.15f, "on", "sub_obs3_010"),
            // 53 obs3 · 继保屏指示灯 · 原表 on
            new Row("obs3", 1365f, -6.652f, 16f, Kind.Indicator, Driver.Always, 0.3467f, 0.5711f, 0.4233f, 0.15f, "on", "sub_obs3_015"),
            // 54 obs3 · 继保屏指示灯 · 原表 on
            new Row("obs3", 1383f, -6.652f, 30f, Kind.Indicator, Driver.Always, 0.3467f, 0.5711f, 0.4233f, 0.15f, "on", "sub_obs3_018"),
            // 55 air_raid · 煤油灯 · 原表 off
            new Row("air_raid", 1112f, 0.664f, 30f, Kind.Lantern, Driver.Off, 1f, 0.4621f, 0.1441f, 1f, "off", "sub_air_raid_039"),
            // 56 air_raid · 煤油灯 · 原表 off
            new Row("air_raid", 1149f, 0.664f, 45.5f, Kind.Lantern, Driver.Off, 1f, 0.4621f, 0.1441f, 1f, "off", "sub_air_raid_057"),
            // 57 air_raid · 野战电台指示灯 · 原表 off
            new Row("air_raid", 1150f, 0.789f, 43.5f, Kind.Indicator, Driver.Off, 0.7913f, 0.3813f, 0.1779f, 0.35f, "off", "sub_air_raid_049"),
            // 58 air_raid · 野战电台指示灯 · 原表 off
            new Row("air_raid", 1151f, 0.789f, 44.5f, Kind.Indicator, Driver.Off, 0.7913f, 0.3813f, 0.1779f, 0.35f, "off", "sub_air_raid_056"),
            // 59 obs3 · 野战电台指示灯 · 原表 on
            new Row("obs3", 1395.5f, -7.211f, 24.5f, Kind.Indicator, Driver.Always, 0.7913f, 0.3813f, 0.1779f, 0.15f, "on", "sub_obs3_007"),
            // 60 obs3 · 野战电台指示灯 · 原表 on
            new Row("obs3", 1363f, -7.211f, 18f, Kind.Indicator, Driver.Always, 0.7913f, 0.3813f, 0.1779f, 0.15f, "on", "sub_obs3_012"),
            // 61 obs3 · 野战电台指示灯 · 原表 on
            new Row("obs3", 1377f, -7.211f, 30f, Kind.Indicator, Driver.Always, 0.7913f, 0.3813f, 0.1779f, 0.15f, "on", "sub_obs3_020"),
            // 62 obs3 · 磁带机指示灯 · 原表 on
            new Row("obs3", 1395.5f, -6.425f, 12f, Kind.Indicator, Driver.Always, 0.4072f, 0.5457f, 0.3763f, 0.15f, "on", "sub_obs3_002"),
            // 63 obs3 · 磁带机指示灯 · 原表 on
            new Row("obs3", 1400f, -6.425f, 21f, Kind.Indicator, Driver.Always, 0.4072f, 0.5457f, 0.3763f, 0.15f, "on", "sub_obs3_004"),
            // 64 obs3 · 磁带机指示灯 · 原表 on
            new Row("obs3", 1362f, -6.425f, 15.5f, Kind.Indicator, Driver.Always, 0.4072f, 0.5457f, 0.3763f, 0.15f, "on", "sub_obs3_009"),
            // 65 obs3 · 磁带机指示灯 · 原表 on
            new Row("obs3", 1363f, -6.425f, 19.5f, Kind.Indicator, Driver.Always, 0.4072f, 0.5457f, 0.3763f, 0.15f, "on", "sub_obs3_014"),
            // 66 obs3 · 磁带机指示灯 · 原表 on
            new Row("obs3", 1379.5f, -6.425f, 30f, Kind.Indicator, Driver.Always, 0.4072f, 0.5457f, 0.3763f, 0.15f, "on", "sub_obs3_017"),
            // 67 soundstage · 化妆镜灯 · 原表 off
            new Row("soundstage", 1621.75f, 1.328f, 9.75f, Kind.Mirror, Driver.Off, 1f, 0.7605f, 0.5089f, 1f, "off", "sub_soundstage_001"),
            // 68 soundstage · 化妆镜灯 · 原表 off
            new Row("soundstage", 1622.25f, 1.328f, 11.75f, Kind.Mirror, Driver.Off, 1f, 0.7605f, 0.5089f, 1f, "off", "sub_soundstage_005"),
            // 69 archive · 库房吸顶灯 · 原表 on
            new Row("archive", 1245f, 2.78f, 6f, Kind.Ceiling, Driver.Always, 0.8632f, 0.8148f, 0.6584f, 0.8f, "on", "suggested"),
            // 70 archive · 库房吸顶灯 · 原表 on
            new Row("archive", 1253f, 2.78f, 7f, Kind.Ceiling, Driver.Always, 0.8632f, 0.8148f, 0.6584f, 0.8f, "on", "suggested"),
            // 71 archive · 库房吸顶灯 · 原表 on
            new Row("archive", 1265f, 2.78f, 8f, Kind.Ceiling, Driver.Always, 0.8632f, 0.8148f, 0.6584f, 0.8f, "on", "suggested"),
            // 72 archive · 库房吸顶灯 · 原表 on
            new Row("archive", 1278f, 2.78f, 8f, Kind.Ceiling, Driver.Always, 0.8632f, 0.8148f, 0.6584f, 0.8f, "on", "suggested"),
            // 73 archive · 库房吸顶灯 · 原表 on
            new Row("archive", 1291f, 2.78f, 8f, Kind.Ceiling, Driver.Always, 0.8632f, 0.8148f, 0.6584f, 0.8f, "on", "suggested"),
            // 74 archive · 库房吸顶灯 · 原表 on
            new Row("archive", 1302f, 2.78f, 8f, Kind.Ceiling, Driver.Always, 0.8632f, 0.8148f, 0.6584f, 0.8f, "on", "suggested"),
            // 75 archive · 库房吸顶灯 · 原表 on
            new Row("archive", 1249f, 2.78f, 22f, Kind.Ceiling, Driver.Always, 0.8632f, 0.8148f, 0.6584f, 0.8f, "on", "suggested"),
            // 76 archive · 库房吸顶灯 · 原表 on
            new Row("archive", 1248f, 2.78f, 43f, Kind.Ceiling, Driver.Always, 0.8632f, 0.8148f, 0.6584f, 0.8f, "on", "suggested"),
            // 77 archive · 库房吸顶灯 · 原表 on
            new Row("archive", 1264f, 2.78f, 42f, Kind.Ceiling, Driver.Always, 0.8632f, 0.8148f, 0.6584f, 0.8f, "on", "suggested"),
            // 78 archive · 库房吸顶灯 · 原表 on
            new Row("archive", 1278f, 2.78f, 42f, Kind.Ceiling, Driver.Always, 0.8632f, 0.8148f, 0.6584f, 0.8f, "on", "suggested"),
            // 79 archive · 库房吸顶灯 · 原表 on
            new Row("archive", 1290f, 2.78f, 43f, Kind.Ceiling, Driver.Always, 0.8632f, 0.8148f, 0.6584f, 0.8f, "on", "suggested"),
            // 80 archive · 库房吸顶灯 · 原表 on
            new Row("archive", 1302f, 2.78f, 28f, Kind.Ceiling, Driver.Always, 0.8632f, 0.8148f, 0.6584f, 0.8f, "on", "suggested"),
            // 81 archive · 库房吸顶灯 · 原表 on
            new Row("archive", 1304f, 2.78f, 43f, Kind.Ceiling, Driver.Always, 0.8632f, 0.8148f, 0.6584f, 0.8f, "on", "suggested"),
            // 82 observatory · 值班或侧室吸顶灯 · 原表 on
            new Row("observatory", 1365f, 2.8f, 18f, Kind.Ceiling, Driver.Always, 0.521f, 0.7379f, 0.7231f, 0.55f, "on", "suggested"),
            // 83 observatory · 值班或侧室吸顶灯 · 原表 on
            new Row("observatory", 1401f, 2.8f, 18f, Kind.Ceiling, Driver.Always, 0.521f, 0.7379f, 0.7231f, 0.55f, "on", "suggested"),
            // 84 observatory · 值班或侧室吸顶灯 · 原表 on
            new Row("observatory", 1383f, 2.8f, 30f, Kind.Ceiling, Driver.Always, 0.521f, 0.7379f, 0.7231f, 0.55f, "on", "suggested"),
            // 85 observatory · 值班或侧室吸顶灯 · 原表 on
            new Row("observatory", 1383f, 2.8f, 6f, Kind.Ceiling, Driver.Always, 0.521f, 0.7379f, 0.7231f, 0.55f, "on", "suggested"),
            // 86 obs2 · 值班或侧室吸顶灯 · 原表 on
            new Row("obs2", 1365f, -1.35f, 18f, Kind.Ceiling, Driver.Always, 0.521f, 0.7379f, 0.7231f, 0.3f, "on", "suggested"),
            // 87 obs2 · 值班或侧室吸顶灯 · 原表 on
            new Row("obs2", 1401f, -1.35f, 18f, Kind.Ceiling, Driver.Always, 0.521f, 0.7379f, 0.7231f, 0.3f, "on", "suggested"),
            // 88 obs2 · 值班或侧室吸顶灯 · 原表 on
            new Row("obs2", 1383f, -1.35f, 30f, Kind.Ceiling, Driver.Always, 0.521f, 0.7379f, 0.7231f, 0.3f, "on", "suggested"),
            // 89 obs3 · 值班或侧室吸顶灯 · 原表 on
            new Row("obs3", 1365f, -5.4f, 18f, Kind.Ceiling, Driver.Always, 0.521f, 0.7379f, 0.7231f, 0.15f, "on", "suggested"),
            // 90 obs3 · 值班或侧室吸顶灯 · 原表 on
            new Row("obs3", 1401f, -5.4f, 18f, Kind.Ceiling, Driver.Always, 0.521f, 0.7379f, 0.7231f, 0.15f, "on", "suggested"),
            // 91 tunnel · 支洞口工作灯 · 原表 on
            new Row("tunnel", 527.2f, 2.3f, -192.8f, Kind.WorkLamp, Driver.Always, 0.8228f, 0.6654f, 0.3613f, 1f, "on", "design"),
            // 92 tunnel · 闸门井透光 · 原表 on
            new Row("tunnel", 544f, -1.8f, -164f, Kind.Shaft, Driver.Always, 0.4678f, 0.6376f, 0.7157f, 1f, "on", "design"),
            // 93 tunnel · 主洞通风竖井透光 · 原表 on
            new Row("tunnel", 592.9f, -2.9f, -174.7f, Kind.Shaft, Driver.Always, 0.4678f, 0.6376f, 0.7157f, 1f, "on", "design"),
            // 94 D · 尾水槽应急灯（检修态） · 原表 unknown -> Inspection U-03
            new Row("D", 680.87f, -4.58f, 21.5f, Kind.Emergency, Driver.Inspection, 0.3564f, 0.7835f, 0.491f, 1f, "unknown", "prototype_variant", "U2"),
            // 95 D · 尾水槽应急灯（检修态） · 原表 unknown -> Inspection U-03
            new Row("D", 680.87f, -4.58f, 28.5f, Kind.Emergency, Driver.Inspection, 0.3564f, 0.7835f, 0.491f, 1f, "unknown", "prototype_variant", "U3"),
        };
    }
}
