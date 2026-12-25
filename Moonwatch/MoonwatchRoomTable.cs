// 生成文件，不手改：python -X utf8 tools/build_moonwatch_lamps.py
using UnityEngine;

namespace BossRush
{
    /// <summary>主图屋里、楼上和坝内廊道的灯位。人走进哪一间，哪一间才亮（<see cref="MoonwatchRoomLamps"/>）。</summary>
    internal static class MoonwatchRoomTable
    {
        internal struct Room
        {
            internal readonly string Id;
            internal readonly float West, South, East, North, Floor, Radius;
            /// <summary>头顶有盖才算在屋里（露天院子不亮灯）；跟坝上的主闸走。</summary>
            internal readonly bool Roofed, Mains;
            internal readonly Color Rgb;
            internal readonly Vector2[] Lamps;

            internal Room(string id, float west, float south, float east, float north, float floor, bool roofed, bool mains, Color rgb, float radius, params Vector2[] lamps)
            {
                Id = id;
                West = west;
                South = south;
                East = east;
                North = north;
                Floor = floor;
                Roofed = roofed;
                Mains = mains;
                Rgb = rgb;
                Radius = radius;
                Lamps = lamps;
            }
        }

        internal const float Height = 2.5f;

        internal static readonly Room[] Rows =
        {
            new Room("hoist", 62.0f, 152.0f, 76.0f, 159.0f, 10.00f, true, true, new Color(1.34f, 1.14f, 0.82f, 0f), 7.6f, new Vector2(72.45f, 155.24f), new Vector2(66.63f, 155.53f)),
            new Room("booth", 168.0f, 152.0f, 176.0f, 158.0f, 10.00f, true, true, new Color(1.34f, 1.14f, 0.82f, 0f), 5.8f, new Vector2(171.85f, 154.77f)),
            new Room("lift_top", 104.0f, 152.0f, 114.0f, 159.0f, 10.00f, true, true, new Color(1.34f, 1.14f, 0.82f, 0f), 7.6f, new Vector2(108.33f, 155.56f)),
            new Room("control", 101.0f, 98.0f, 116.0f, 112.0f, 2.50f, true, true, new Color(1.34f, 1.14f, 0.82f, 0f), 7.6f, new Vector2(111.28f, 101.76f), new Vector2(105.38f, 108.11f), new Vector2(112.07f, 107.97f), new Vector2(105.03f, 101.43f)),
            new Room("pump", 118.0f, 98.0f, 124.0f, 106.0f, 2.50f, true, true, new Color(1.34f, 1.14f, 0.82f, 0f), 5.8f, new Vector2(121.42f, 101.67f)),
            new Room("barrack1", 26.0f, 118.0f, 38.0f, 127.0f, 5.00f, true, true, new Color(1.34f, 1.14f, 0.82f, 0f), 7.6f, new Vector2(34.69f, 122.03f), new Vector2(29.48f, 122.68f)),
            new Room("barrack2", 41.0f, 118.0f, 53.0f, 127.0f, 5.00f, true, true, new Color(1.34f, 1.14f, 0.82f, 0f), 7.6f, new Vector2(44.30f, 122.82f), new Vector2(49.78f, 121.80f)),
            new Room("armory", 55.0f, 119.0f, 63.0f, 127.0f, 4.96f, true, true, new Color(1.34f, 1.14f, 0.82f, 0f), 5.8f, new Vector2(59.04f, 122.87f)),
            new Room("tower", 67.0f, 98.0f, 73.0f, 104.0f, 3.69f, true, true, new Color(1.34f, 1.14f, 0.82f, 0f), 5.8f, new Vector2(70.44f, 100.69f)),
            new Room("batching", 22.0f, 70.0f, 34.0f, 82.0f, 3.00f, true, true, new Color(1.34f, 1.14f, 0.82f, 0f), 7.6f, new Vector2(26.94f, 72.68f), new Vector2(25.82f, 79.06f), new Vector2(31.27f, 76.38f)),
            new Room("shed", 70.0f, 82.0f, 80.0f, 90.0f, 3.00f, true, true, new Color(1.34f, 1.14f, 0.82f, 0f), 7.6f, new Vector2(74.94f, 85.74f)),
            new Room("relay", 188.0f, 124.0f, 200.0f, 134.0f, 6.00f, true, true, new Color(1.34f, 1.14f, 0.82f, 0f), 7.6f, new Vector2(196.94f, 129.20f), new Vector2(191.44f, 128.67f)),
            new Room("xfmr_room", 158.0f, 110.0f, 166.0f, 116.0f, 4.89f, true, true, new Color(1.34f, 1.14f, 0.82f, 0f), 5.8f, new Vector2(162.08f, 112.84f)),
            new Room("dorm1", 168.0f, 80.0f, 182.0f, 90.0f, 4.20f, true, true, new Color(1.34f, 1.14f, 0.82f, 0f), 7.6f, new Vector2(172.17f, 84.51f), new Vector2(178.54f, 84.34f)),
            new Room("canteen", 156.0f, 60.0f, 168.0f, 68.0f, 4.20f, true, true, new Color(1.34f, 1.14f, 0.82f, 0f), 7.6f, new Vector2(164.76f, 63.65f), new Vector2(159.09f, 63.92f)),
            new Room("clinic", 198.0f, 63.0f, 207.0f, 71.0f, 4.20f, true, true, new Color(1.34f, 1.14f, 0.82f, 0f), 7.6f, new Vector2(202.65f, 66.93f)),
            new Room("tackle", 70.0f, 40.0f, 77.0f, 45.0f, 0.80f, true, true, new Color(1.34f, 1.14f, 0.82f, 0f), 5.8f, new Vector2(73.81f, 42.37f)),
            new Room("ferry_hut", 123.0f, 6.5f, 130.0f, 11.0f, 0.80f, true, true, new Color(1.34f, 1.14f, 0.82f, 0f), 5.8f, new Vector2(126.57f, 8.62f)),
            new Room("toll", 18.0f, 14.0f, 30.0f, 21.0f, 2.50f, true, true, new Color(1.34f, 1.14f, 0.82f, 0f), 7.6f, new Vector2(21.49f, 17.83f), new Vector2(26.68f, 17.04f)),
            new Room("gas", 40.0f, 20.0f, 52.0f, 28.0f, 2.50f, true, true, new Color(1.34f, 1.14f, 0.82f, 0f), 7.6f, new Vector2(48.49f, 23.97f), new Vector2(43.56f, 23.98f)),
            new Room("props", 184.0f, 22.0f, 196.0f, 32.0f, 2.50f, true, true, new Color(1.34f, 1.14f, 0.82f, 0f), 7.6f, new Vector2(187.35f, 27.27f), new Vector2(192.81f, 27.03f)),
            new Room("stage", 202.0f, 26.0f, 215.0f, 40.0f, 3.80f, true, true, new Color(1.34f, 1.14f, 0.82f, 0f), 7.6f, new Vector2(205.83f, 29.46f), new Vector2(207.40f, 36.70f), new Vector2(212.00f, 31.28f)),
            new Room("w_weigh", -125.0f, -78.0f, -115.0f, -68.0f, 4.77f, true, false, new Color(1.28f, 1.16f, 0.80f, 0f), 7.6f, new Vector2(-117.40f, -73.11f), new Vector2(-122.17f, -72.94f)),
            new Room("w_raw", -54.0f, 15.0f, -34.0f, 29.0f, 4.60f, true, false, new Color(1.28f, 1.16f, 0.80f, 0f), 7.6f, new Vector2(-43.91f, 19.94f), new Vector2(-39.49f, 26.31f), new Vector2(-36.47f, 18.43f), new Vector2(-49.15f, 26.02f), new Vector2(-50.37f, 17.37f)),
            new Room("w_kiln", -124.0f, 52.0f, -110.0f, 66.0f, 7.54f, true, false, new Color(1.28f, 1.16f, 0.80f, 0f), 7.6f, new Vector2(-113.85f, 55.58f), new Vector2(-119.45f, 62.57f), new Vector2(-113.40f, 61.81f), new Vector2(-120.35f, 55.88f)),
            new Room("w_silo", -50.0f, 85.0f, -38.0f, 95.0f, 7.54f, true, false, new Color(1.28f, 1.16f, 0.80f, 0f), 7.6f, new Vector2(-46.91f, 89.48f), new Vector2(-41.92f, 90.05f)),
            new Room("w_pack", -94.0f, 85.0f, -70.0f, 101.0f, 7.54f, true, false, new Color(1.28f, 1.16f, 0.80f, 0f), 7.6f, new Vector2(-82.12f, 88.81f), new Vector2(-89.62f, 97.49f), new Vector2(-89.64f, 88.56f), new Vector2(-73.69f, 97.33f), new Vector2(-74.23f, 88.40f), new Vector2(-80.99f, 97.00f)),
            new Room("w_lab", -112.0f, 85.0f, -100.0f, 95.0f, 7.54f, true, false, new Color(1.28f, 1.16f, 0.80f, 0f), 7.6f, new Vector2(-103.51f, 90.53f), new Vector2(-108.37f, 89.03f)),
            new Room("w_ctrl", -190.0f, -32.0f, -176.0f, -20.0f, 4.54f, true, false, new Color(1.28f, 1.16f, 0.80f, 0f), 7.6f, new Vector2(-180.39f, -29.36f), new Vector2(-180.77f, -23.05f), new Vector2(-186.89f, -26.61f)),
            new Room("w_shop", -83.0f, 24.0f, -67.0f, 34.0f, 5.58f, true, false, new Color(1.28f, 1.16f, 0.80f, 0f), 7.6f, new Vector2(-78.40f, 29.13f), new Vector2(-71.86f, 28.77f)),
            new Room("w_dorm", -176.0f, -95.0f, -152.0f, -82.0f, 5.04f, true, false, new Color(1.28f, 1.16f, 0.80f, 0f), 7.6f, new Vector2(-164.00f, -88.54f), new Vector2(-156.75f, -84.92f), new Vector2(-171.25f, -84.92f), new Vector2(-156.77f, -91.74f), new Vector2(-171.23f, -91.74f)),
            new Room("w_canteen", -206.0f, -95.0f, -188.0f, -85.0f, 5.04f, true, false, new Color(1.28f, 1.16f, 0.80f, 0f), 7.6f, new Vector2(-191.19f, -89.94f), new Vector2(-199.80f, -87.41f), new Vector2(-199.47f, -92.67f)),
            new Room("w_bath", -144.0f, 46.0f, -130.0f, 56.0f, 6.39f, true, false, new Color(1.28f, 1.16f, 0.80f, 0f), 7.6f, new Vector2(-133.50f, 51.48f), new Vector2(-139.81f, 50.53f)),
            new Room("w_quarry", -200.0f, 139.0f, -186.0f, 149.0f, 19.04f, true, false, new Color(1.28f, 1.16f, 0.80f, 0f), 7.6f, new Vector2(-196.07f, 143.88f), new Vector2(-190.12f, 143.61f)),
            new Room("sw_gate", -104.0f, -181.0f, -94.0f, -173.0f, 7.04f, true, false, new Color(1.46f, 1.00f, 0.54f, 0f), 7.6f, new Vector2(-99.08f, -177.18f)),
            new Room("sw_duty", -134.0f, -204.0f, -122.0f, -196.0f, 7.04f, true, false, new Color(1.46f, 1.00f, 0.54f, 0f), 7.6f, new Vector2(-130.76f, -200.25f), new Vector2(-125.50f, -199.88f)),
            new Room("sw_vet", -114.0f, -246.0f, -102.0f, -236.0f, 7.04f, true, false, new Color(1.46f, 1.00f, 0.54f, 0f), 7.6f, new Vector2(-111.12f, -240.78f), new Vector2(-106.03f, -241.51f)),
            new Room("sw_feed", -154.0f, -246.0f, -142.0f, -236.0f, 7.04f, true, false, new Color(1.46f, 1.00f, 0.54f, 0f), 7.6f, new Vector2(-147.37f, -238.74f), new Vector2(-147.34f, -243.70f)),
            new Room("sw_mill", -206.0f, -346.0f, -180.0f, -330.0f, 6.04f, true, false, new Color(1.46f, 1.00f, 0.54f, 0f), 7.6f, new Vector2(-193.38f, -334.61f), new Vector2(-184.27f, -342.26f), new Vector2(-184.48f, -333.38f), new Vector2(-202.69f, -342.15f), new Vector2(-202.16f, -333.97f), new Vector2(-194.13f, -342.12f)),
            new Room("sw_millshed", -176.0f, -343.0f, -164.0f, -333.0f, 6.04f, true, false, new Color(1.46f, 1.00f, 0.54f, 0f), 7.6f, new Vector2(-169.28f, -340.73f), new Vector2(-169.56f, -335.60f)),
            new Room("sw_ranger", -108.0f, -158.0f, -94.0f, -146.0f, 6.09f, true, false, new Color(1.46f, 1.00f, 0.54f, 0f), 7.6f, new Vector2(-97.08f, -151.86f), new Vector2(-104.67f, -155.14f), new Vector2(-103.98f, -149.52f)),
            new Room("sw_tower", -80.0f, -244.0f, -72.0f, -236.0f, 6.10f, true, false, new Color(1.46f, 1.00f, 0.54f, 0f), 5.8f, new Vector2(-75.77f, -240.32f)),
            new Room("sw_check", -228.0f, -360.0f, -218.0f, -353.0f, 6.54f, true, false, new Color(1.46f, 1.00f, 0.54f, 0f), 7.6f, new Vector2(-222.87f, -356.64f)),
            new Room("s_yard1", -16.3f, -381.6f, -6.3f, -371.6f, 3.36f, true, false, new Color(1.50f, 1.06f, 0.62f, 0f), 7.6f, new Vector2(-11.09f, -376.59f)),
            new Room("s_yard2", -15.2f, -368.7f, -5.2f, -358.7f, 3.40f, true, false, new Color(1.50f, 1.06f, 0.62f, 0f), 7.6f, new Vector2(-12.38f, -363.47f), new Vector2(-7.32f, -364.08f)),
            new Room("s_yard3", -11.9f, -354.1f, -1.9f, -344.1f, 3.47f, true, false, new Color(1.50f, 1.06f, 0.62f, 0f), 7.6f, new Vector2(-6.68f, -349.02f)),
            new Room("s_yard4", -9.0f, -343.9f, 1.0f, -333.9f, 3.45f, true, false, new Color(1.50f, 1.06f, 0.62f, 0f), 7.6f, new Vector2(-1.30f, -339.06f), new Vector2(-6.70f, -338.52f)),
            new Room("s_tea", -17.3f, -324.2f, 2.7f, -302.2f, 3.67f, true, false, new Color(1.50f, 1.06f, 0.62f, 0f), 7.6f, new Vector2(-2.83f, -313.57f), new Vector2(-13.62f, -307.10f), new Vector2(-10.50f, -320.55f), new Vector2(-1.48f, -319.96f), new Vector2(-2.70f, -306.61f), new Vector2(-11.90f, -313.44f)),
            new Room("s_court1", -5.0f, -300.9f, 8.0f, -287.9f, 3.71f, true, false, new Color(1.50f, 1.06f, 0.62f, 0f), 7.6f, new Vector2(4.77f, -295.05f), new Vector2(-0.80f, -291.13f), new Vector2(-1.53f, -296.83f)),
            new Room("s_clinic", -1.5f, -287.1f, 9.5f, -274.1f, 3.72f, true, false, new Color(1.50f, 1.06f, 0.62f, 0f), 7.6f, new Vector2(3.72f, -283.48f), new Vector2(4.34f, -278.20f)),
            new Room("s_court2", 0.5f, -269.2f, 13.4f, -256.2f, 3.57f, true, false, new Color(1.50f, 1.06f, 0.62f, 0f), 7.6f, new Vector2(9.58f, -265.61f), new Vector2(9.28f, -259.88f), new Vector2(3.71f, -262.86f)),
            new Room("s_barber", 7.3f, -256.2f, 16.3f, -248.2f, 3.52f, true, false, new Color(1.50f, 1.06f, 0.62f, 0f), 7.6f, new Vector2(11.94f, -252.18f)),
            new Room("s_post", 5.7f, -245.1f, 17.7f, -231.1f, 3.38f, true, false, new Color(1.50f, 1.06f, 0.62f, 0f), 7.6f, new Vector2(9.53f, -241.76f), new Vector2(14.83f, -238.33f), new Vector2(8.80f, -235.56f)),
            new Room("s_court3", 60.3f, -317.3f, 73.3f, -304.3f, 1.92f, true, false, new Color(1.50f, 1.06f, 0.62f, 0f), 7.6f, new Vector2(63.56f, -312.60f), new Vector2(70.03f, -312.03f), new Vector2(65.26f, -307.49f)),
            new Room("s_winery", 66.0f, -301.4f, 78.0f, -287.4f, 1.98f, true, false, new Color(1.50f, 1.06f, 0.62f, 0f), 7.6f, new Vector2(70.90f, -290.48f), new Vector2(75.21f, -295.44f), new Vector2(68.87f, -296.54f)),
            new Room("s_court4", 65.9f, -283.9f, 78.9f, -270.9f, 2.04f, true, false, new Color(1.50f, 1.06f, 0.62f, 0f), 7.6f, new Vector2(70.31f, -274.27f), new Vector2(69.44f, -280.15f), new Vector2(76.06f, -277.41f)),
            new Room("s_pawn", 14.0f, -138.0f, 28.0f, -126.0f, 2.74f, true, false, new Color(1.50f, 1.06f, 0.62f, 0f), 7.6f, new Vector2(24.86f, -132.93f), new Vector2(19.34f, -128.98f), new Vector2(18.73f, -134.69f)),
            new Room("s_coop", 34.0f, -135.0f, 50.0f, -125.0f, 2.50f, true, false, new Color(1.50f, 1.06f, 0.62f, 0f), 7.6f, new Vector2(45.10f, -130.17f), new Vector2(38.99f, -130.24f)),
            new Room("s_grain", 44.0f, -90.0f, 62.0f, -74.0f, 2.49f, true, false, new Color(1.50f, 1.06f, 0.62f, 0f), 7.6f, new Vector2(52.89f, -82.06f), new Vector2(46.36f, -86.18f), new Vector2(46.86f, -78.55f), new Vector2(59.32f, -84.86f), new Vector2(59.30f, -79.14f)),
            new Room("s_shop1", 108.2f, -167.7f, 118.2f, -156.7f, 1.90f, true, false, new Color(1.50f, 1.06f, 0.62f, 0f), 7.6f, new Vector2(112.51f, -159.84f), new Vector2(113.43f, -165.23f)),
            new Room("s_shop2", 121.6f, -166.0f, 131.6f, -155.0f, 2.13f, true, false, new Color(1.50f, 1.06f, 0.62f, 0f), 7.6f, new Vector2(126.86f, -163.26f), new Vector2(126.98f, -158.24f)),
            new Room("s_school", 142.5f, -165.7f, 166.5f, -149.7f, 2.28f, true, false, new Color(1.50f, 1.06f, 0.62f, 0f), 7.6f, new Vector2(154.32f, -154.06f), new Vector2(161.47f, -162.34f), new Vector2(146.38f, -154.77f), new Vector2(161.81f, -153.01f), new Vector2(153.26f, -161.88f)),
            new Room("s_shrine", 173.7f, -164.0f, 189.7f, -150.0f, 2.73f, true, false, new Color(1.50f, 1.06f, 0.62f, 0f), 7.6f, new Vector2(178.75f, -153.58f), new Vector2(185.57f, -153.97f), new Vector2(177.73f, -160.56f), new Vector2(184.15f, -160.49f)),
            new Room("s_shop3", 191.1f, -164.2f, 201.1f, -153.2f, 3.06f, true, false, new Color(1.50f, 1.06f, 0.62f, 0f), 7.6f, new Vector2(195.75f, -156.25f), new Vector2(196.26f, -161.68f)),
            new Room("s_shop4", 208.0f, -164.0f, 218.0f, -153.0f, 3.66f, true, false, new Color(1.50f, 1.06f, 0.62f, 0f), 7.6f, new Vector2(213.09f, -158.55f)),
            new Room("s_tube1", 115.8f, -195.6f, 129.8f, -185.6f, 2.33f, true, false, new Color(1.50f, 1.06f, 0.62f, 0f), 7.6f, new Vector2(125.40f, -190.30f), new Vector2(119.63f, -190.95f)),
            new Room("s_tube2", 137.3f, -196.5f, 151.3f, -186.5f, 2.33f, true, false, new Color(1.50f, 1.06f, 0.62f, 0f), 7.6f, new Vector2(147.14f, -191.55f), new Vector2(141.04f, -191.52f)),
            new Room("s_tube3", 153.2f, -194.0f, 167.2f, -184.0f, 2.35f, true, false, new Color(1.50f, 1.06f, 0.62f, 0f), 7.6f, new Vector2(163.33f, -188.86f), new Vector2(157.64f, -189.03f)),
            new Room("s_tube4", 175.5f, -195.3f, 189.5f, -185.3f, 2.74f, true, false, new Color(1.50f, 1.06f, 0.62f, 0f), 7.6f, new Vector2(179.46f, -190.20f), new Vector2(185.24f, -190.45f)),
            new Room("s_stilt1", 95.6f, -191.4f, 103.6f, -183.4f, 2.31f, true, false, new Color(1.50f, 1.06f, 0.62f, 0f), 5.8f, new Vector2(99.78f, -187.18f)),
            new Room("s_stilt2", 96.0f, -205.0f, 104.0f, -197.0f, 2.32f, true, false, new Color(1.50f, 1.06f, 0.62f, 0f), 5.8f, new Vector2(100.21f, -201.05f)),
            new Room("s_stilt3", 96.4f, -221.7f, 104.4f, -213.7f, 2.29f, true, false, new Color(1.50f, 1.06f, 0.62f, 0f), 5.8f, new Vector2(100.46f, -217.43f)),
            new Room("s_stilt4", 98.2f, -237.7f, 106.2f, -229.7f, 2.26f, true, false, new Color(1.50f, 1.06f, 0.62f, 0f), 5.8f, new Vector2(102.43f, -233.30f)),
            new Room("se_hall", 338.0f, -184.0f, 366.0f, -160.0f, 9.54f, true, false, new Color(1.42f, 1.18f, 0.84f, 0f), 7.6f, new Vector2(352.20f, -172.41f), new Vector2(342.99f, -164.32f), new Vector2(342.35f, -180.46f), new Vector2(360.61f, -164.13f), new Vector2(361.28f, -180.19f), new Vector2(351.80f, -164.64f), new Vector2(351.78f, -179.93f), new Vector2(342.73f, -172.23f), new Vector2(361.26f, -172.26f)),
            new Room("se_ticket", 330.0f, -208.0f, 340.0f, -198.0f, 9.54f, true, false, new Color(1.42f, 1.18f, 0.84f, 0f), 7.6f, new Vector2(335.80f, -205.51f), new Vector2(335.07f, -200.73f)),
            new Room("se_museum", 398.0f, -264.0f, 416.0f, -208.0f, 9.54f, true, false, new Color(1.42f, 1.18f, 0.84f, 0f), 7.6f, new Vector2(411.05f, -234.38f), new Vector2(411.36f, -213.95f), new Vector2(411.69f, -261.07f), new Vector2(402.36f, -222.33f), new Vector2(402.33f, -251.11f), new Vector2(410.93f, -225.57f), new Vector2(410.84f, -246.28f), new Vector2(403.03f, -260.94f), new Vector2(403.03f, -213.02f), new Vector2(402.75f, -231.75f), new Vector2(403.25f, -240.48f), new Vector2(410.13f, -254.36f)),
            new Room("se_sand", 374.0f, -162.0f, 390.0f, -148.0f, 9.54f, true, false, new Color(1.42f, 1.18f, 0.84f, 0f), 7.6f, new Vector2(385.94f, -157.61f), new Vector2(377.19f, -151.20f), new Vector2(378.53f, -157.84f), new Vector2(386.90f, -150.85f)),
            new Room("se_gift", 314.0f, -184.0f, 332.0f, -170.0f, 9.54f, true, false, new Color(1.42f, 1.18f, 0.84f, 0f), 7.6f, new Vector2(326.31f, -180.80f), new Vector2(319.68f, -173.53f), new Vector2(327.74f, -174.19f), new Vector2(317.97f, -179.78f)),
            new Room("se_overlook", 258.0f, -134.0f, 270.0f, -122.0f, 12.04f, true, false, new Color(1.42f, 1.18f, 0.84f, 0f), 7.6f, new Vector2(263.33f, -124.75f), new Vector2(261.32f, -130.18f), new Vector2(267.27f, -129.37f)),
            new Room("se_dispatch", 378.0f, -336.0f, 390.0f, -326.0f, 6.54f, true, false, new Color(1.42f, 1.18f, 0.84f, 0f), 7.6f, new Vector2(381.04f, -331.81f), new Vector2(386.71f, -331.20f)),
            new Room("se_security", 426.0f, -264.0f, 438.0f, -254.0f, 9.54f, true, false, new Color(1.42f, 1.18f, 0.84f, 0f), 7.6f, new Vector2(429.11f, -259.61f), new Vector2(434.62f, -259.45f)),
            new Room("se_dorm", 426.0f, -330.0f, 448.0f, -318.0f, 6.72f, true, false, new Color(1.42f, 1.18f, 0.84f, 0f), 7.6f, new Vector2(437.04f, -322.94f), new Vector2(442.54f, -328.07f), new Vector2(431.37f, -328.12f), new Vector2(443.69f, -320.80f), new Vector2(430.19f, -320.81f)),
            new Room("se_canteen", 348.0f, -227.0f, 366.0f, -213.0f, 9.54f, true, false, new Color(1.42f, 1.18f, 0.84f, 0f), 7.6f, new Vector2(353.64f, -216.10f), new Vector2(357.71f, -223.19f), new Vector2(363.73f, -218.66f), new Vector2(349.59f, -222.42f)),
            new Room("se_cart", 396.0f, -336.0f, 412.0f, -326.0f, 6.54f, true, false, new Color(1.42f, 1.18f, 0.84f, 0f), 7.6f, new Vector2(407.11f, -331.40f), new Vector2(399.96f, -330.15f)),
            new Room("se_cable", 283.0f, -182.0f, 297.0f, -168.0f, 9.85f, true, false, new Color(1.42f, 1.18f, 0.84f, 0f), 7.6f, new Vector2(293.43f, -172.03f), new Vector2(286.63f, -178.92f), new Vector2(286.59f, -171.08f), new Vector2(293.40f, -177.79f)),
            new Room("e_kiosk", 341.0f, 41.0f, 347.0f, 46.0f, 14.04f, true, false, new Color(1.10f, 1.18f, 1.22f, 0f), 5.8f, new Vector2(344.40f, 43.09f)),
            new Room("e_watch", 338.0f, 14.0f, 346.0f, 22.0f, 12.01f, true, false, new Color(1.10f, 1.18f, 1.22f, 0f), 5.8f, new Vector2(342.36f, 18.10f)),
            new Room("e_main", 340.0f, 74.0f, 360.0f, 92.0f, 14.04f, true, false, new Color(1.10f, 1.18f, 1.22f, 0f), 7.6f, new Vector2(349.97f, 82.90f), new Vector2(355.02f, 88.11f), new Vector2(355.26f, 78.35f), new Vector2(344.49f, 88.05f), new Vector2(344.75f, 78.23f)),
            new Room("e_dome", 352.0f, 106.0f, 368.0f, 122.0f, 14.04f, true, false, new Color(1.10f, 1.18f, 1.22f, 0f), 7.6f, new Vector2(356.45f, 117.79f), new Vector2(363.43f, 110.86f), new Vector2(356.51f, 110.28f), new Vector2(363.64f, 118.58f)),
            new Room("e_radar", 324.0f, 105.0f, 336.0f, 115.0f, 14.04f, true, false, new Color(1.10f, 1.18f, 1.22f, 0f), 7.6f, new Vector2(327.10f, 109.71f), new Vector2(332.63f, 109.48f)),
            new Room("e_antenna", 372.0f, 106.0f, 380.0f, 114.0f, 14.04f, true, false, new Color(1.10f, 1.18f, 1.22f, 0f), 5.8f, new Vector2(376.32f, 109.70f)),
            new Room("e_dorm", 314.0f, 82.0f, 330.0f, 94.0f, 14.04f, true, false, new Color(1.10f, 1.18f, 1.22f, 0f), 7.6f, new Vector2(326.80f, 87.79f), new Vector2(317.15f, 90.61f), new Vector2(319.31f, 85.89f)),
            new Room("e_canteen", 319.0f, 66.0f, 331.0f, 76.0f, 14.04f, true, false, new Color(1.10f, 1.18f, 1.22f, 0f), 7.6f, new Vector2(328.32f, 70.82f), new Vector2(321.95f, 71.34f)),
            new Room("e_garage", 354.0f, 58.0f, 368.0f, 68.0f, 14.04f, true, false, new Color(1.10f, 1.18f, 1.22f, 0f), 7.6f, new Vector2(364.84f, 62.66f), new Vector2(357.67f, 63.41f)),
            new Room("e_fuel", 361.0f, 72.0f, 369.0f, 80.0f, 14.04f, true, false, new Color(1.10f, 1.18f, 1.22f, 0f), 5.8f, new Vector2(365.25f, 75.93f)),
            new Room("e_power", 244.0f, -100.0f, 256.0f, -88.0f, 7.04f, true, false, new Color(1.10f, 1.18f, 1.22f, 0f), 7.6f, new Vector2(248.02f, -91.41f), new Vector2(247.64f, -96.71f), new Vector2(253.52f, -94.15f)),
            new Room("e_weather", 406.0f, 155.0f, 414.0f, 161.0f, 13.62f, true, false, new Color(1.10f, 1.18f, 1.22f, 0f), 5.8f, new Vector2(409.97f, 157.58f)),
            new Room("upper_1", 188.4f, 78.8f, 201.6f, 89.6f, 7.35f, false, true, new Color(1.34f, 1.14f, 0.82f, 0f), 7.6f, new Vector2(197.04f, 81.18f), new Vector2(189.96f, 84.72f)),
            new Room("upper_2", 66.5f, 97.5f, 73.5f, 104.5f, 6.84f, false, true, new Color(1.34f, 1.14f, 0.82f, 0f), 7.6f, new Vector2(70.30f, 100.92f)),
            new Room("upper_3", 101.4f, 98.4f, 115.6f, 111.6f, 5.65f, false, true, new Color(1.34f, 1.14f, 0.82f, 0f), 7.6f, new Vector2(104.83f, 101.78f), new Vector2(112.08f, 108.10f), new Vector2(104.77f, 108.44f), new Vector2(111.70f, 101.36f)),
            new Room("tower_1", 186.6f, 147.8f, 202.4f, 151.1f, 15.35f, false, true, new Color(1.34f, 1.14f, 0.82f, 0f), 6.0f, new Vector2(189.52f, 149.47f), new Vector2(198.12f, 149.44f)),
            new Room("gallery_1", 121.1f, 147.2f, 205.6f, 157.5f, 6.85f, false, true, new Color(1.34f, 1.14f, 0.82f, 0f), 5.5f, new Vector2(152.88f, 149.00f), new Vector2(200.38f, 149.00f), new Vector2(126.79f, 153.41f), new Vector2(178.19f, 149.00f), new Vector2(139.20f, 149.00f), new Vector2(189.62f, 149.00f), new Vector2(165.94f, 149.00f)),
        };
    }
}
