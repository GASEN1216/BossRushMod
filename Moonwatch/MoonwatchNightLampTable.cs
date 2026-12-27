// 生成文件，不手改：python -X utf8 tools/build_moonwatch_night_lamps.py。立杆 116 盏，包里原有灯具补光 14 处。
using UnityEngine;

namespace BossRush
{
    /// <summary>望月川主图的夜灯。立杆的几种复制包里现成的灯具；原有灯具只给灯头位置，不再摆模型。</summary>
    internal static class MoonwatchNightLampTable
    {
        /// <summary>Globe 坝顶双球灯、Pole 水泥灯杆、Lantern 一对红灯笼、Moon 月亮景观灯；其余只有光。</summary>
        internal enum Body { Globe, Pole, Lantern, Moon, Door, Flood, Sign, Ember }

        internal struct Row
        {
            internal readonly Vector3 At;
            internal readonly float Yaw;
            internal readonly Body Body;
            /// <summary>Powered：合上主闸才亮（坝顶一排跟着逐杆送电依次亮）。Stand：要在这儿立一盏。</summary>
            internal readonly bool Powered, Stand;

            internal Row(float x, float y, float z, float yaw, Body body, bool powered)
            {
                At = new Vector3(x, y, z); Yaw = yaw; Body = body; Powered = powered; Stand = true;
            }

            internal Row(float x, float y, float z, Body body)
            {
                At = new Vector3(x, y, z); Yaw = 0f; Body = body; Powered = false; Stand = false;
            }
        }

        internal static readonly Row[] Rows =
        {
            new Row(30.0f, 10.0f, 147.12f, 0.0f, Body.Globe, true), // 坝顶
            new Row(55.0f, 10.0f, 147.12f, 0.0f, Body.Globe, true), // 坝顶
            new Row(79.0f, 10.0f, 147.12f, 0.0f, Body.Globe, true), // 坝顶
            new Row(102.0f, 10.0f, 147.12f, 0.0f, Body.Globe, true), // 坝顶
            new Row(130.0f, 10.0f, 147.12f, 0.0f, Body.Globe, true), // 坝顶
            new Row(154.0f, 10.0f, 147.12f, 0.0f, Body.Globe, true), // 坝顶
            new Row(178.5f, 10.0f, 147.12f, 0.0f, Body.Globe, true), // 坝顶
            new Row(198.0f, 10.0f, 147.12f, 0.0f, Body.Globe, true), // 坝顶
            new Row(-232.38f, 6.976f, 40.12f, 166.3f, Body.Pole, false), // w_county
            new Row(-197.88f, 5.641f, 34.38f, 4.4f, Body.Pole, false), // w_county
            new Row(-164.62f, 5.61f, 45.38f, 168.0f, Body.Pole, false), // w_county
            new Row(-130.12f, 6.165f, 29.38f, 0.9f, Body.Pole, false), // w_county
            new Row(-95.38f, 6.062f, 29.38f, -154.4f, Body.Pole, false), // w_county
            new Row(-66.88f, 4.664f, 6.88f, 11.1f, Body.Pole, false), // w_county
            new Row(-29.88f, 4.735f, 18.62f, -168.1f, Body.Pole, false), // w_county
            new Row(-64.62f, 5.804f, 26.12f, 81.4f, Body.Pole, false), // w_plant
            new Row(-52.88f, 7.5f, 56.62f, -88.9f, Body.Pole, false), // w_plant
            new Row(-103.88f, 7.5f, 84.62f, -163.2f, Body.Pole, false), // w_row
            new Row(-75.38f, 7.5f, 75.62f, 1.9f, Body.Pole, false), // w_row
            new Row(-47.12f, 7.5f, 82.38f, 155.9f, Body.Pole, false), // w_row
            new Row(-121.62f, 5.448f, -103.62f, -4.9f, Body.Pole, false), // w_dorm
            new Row(-146.38f, 5.0f, -94.88f, -156.5f, Body.Pole, false), // w_dorm
            new Row(-174.38f, 5.0f, -102.38f, 6.6f, Body.Pole, false), // w_dorm
            new Row(-200.12f, 5.0f, -95.12f, 176.6f, Body.Pole, false), // w_dorm
            new Row(-27.62f, 3.888f, -390.62f, 35.2f, Body.Pole, false), // sw_log
            new Row(-62.38f, 4.866f, -355.62f, -153.8f, Body.Pole, false), // sw_log
            new Row(-104.38f, 5.708f, -341.62f, -8.0f, Body.Pole, false), // sw_log
            new Row(-152.38f, 6.231f, -339.12f, -176.5f, Body.Pole, false), // sw_log
            new Row(-199.88f, 6.622f, -359.88f, 13.8f, Body.Pole, false), // sw_log
            new Row(-89.88f, 5.52f, -312.38f, 162.0f, Body.Pole, false), // sw_rescue
            new Row(-74.38f, 5.264f, -282.12f, -64.1f, Body.Pole, false), // sw_rescue
            new Row(-71.62f, 6.062f, -242.38f, 86.4f, Body.Pole, false), // sw_rescue
            new Row(-74.62f, 6.24f, -201.88f, -124.2f, Body.Pole, false), // sw_rescue
            new Row(-102.88f, 7.0f, -191.38f, -14.9f, Body.Pole, false), // sw_station
            new Row(-125.12f, 7.0f, -187.12f, -135.2f, Body.Pole, false), // sw_station
            new Row(-151.88f, 7.0f, -190.88f, 3.9f, Body.Pole, false), // sw_station
            new Row(-8.88f, 3.251f, -400.38f, 49.5f, Body.Pole, false), // s_prov
            new Row(6.88f, 3.036f, -363.12f, -111.7f, Body.Pole, false), // s_prov
            new Row(2.62f, 3.397f, -335.62f, 99.8f, Body.Pole, false), // s_prov
            new Row(18.12f, 3.237f, -308.62f, -75.8f, Body.Pole, false), // s_prov
            new Row(11.12f, 3.667f, -275.38f, 112.3f, Body.Pole, false), // s_prov
            new Row(28.62f, 3.102f, -244.88f, -120.0f, Body.Pole, false), // s_prov
            new Row(22.12f, 3.138f, -218.12f, 97.6f, Body.Pole, false), // s_prov
            new Row(32.38f, 2.679f, -187.88f, 117.1f, Body.Pole, false), // s_prov
            new Row(40.62f, 2.516f, -160.12f, 106.5f, Body.Pole, false), // s_prov
            new Row(63.62f, 2.356f, -134.38f, -86.0f, Body.Pole, false), // s_prov
            new Row(57.62f, 2.447f, -102.62f, 110.2f, Body.Pole, false), // s_prov
            new Row(73.88f, 2.371f, -75.38f, -87.3f, Body.Pole, false), // s_prov
            new Row(62.12f, 2.458f, -45.12f, 90.4f, Body.Pole, false), // s_prov
            new Row(71.88f, 2.489f, -15.88f, -87.2f, Body.Pole, false), // s_prov
            new Row(67.38f, 1.907f, -325.38f, 132.6f, Body.Lantern, false), // s_hebian
            new Row(81.62f, 1.017f, -315.38f, -46.2f, Body.Lantern, false), // s_hebian
            new Row(78.62f, 1.946f, -293.88f, 100.3f, Body.Lantern, false), // s_hebian
            new Row(87.88f, 2.121f, -280.12f, -52.6f, Body.Lantern, false), // s_hebian
            new Row(77.12f, 2.018f, -260.12f, 71.6f, Body.Lantern, false), // s_hebian
            new Row(76.12f, 1.217f, -239.12f, -150.9f, Body.Lantern, false), // s_hebian
            new Row(64.38f, 2.201f, -226.12f, 75.6f, Body.Lantern, false), // s_hebian
            new Row(67.88f, 0.824f, -208.38f, -70.0f, Body.Lantern, false), // s_hebian
            new Row(63.12f, 0.909f, -189.88f, 84.5f, Body.Lantern, false), // s_hebian
            new Row(112.88f, 1.885f, -168.12f, 173.6f, Body.Lantern, false), // s_dongjie
            new Row(132.12f, 2.3f, -172.88f, -62.4f, Body.Lantern, false), // s_dongjie
            new Row(143.62f, 2.243f, -167.12f, -172.8f, Body.Lantern, false), // s_dongjie
            new Row(159.12f, 2.42f, -176.38f, -9.2f, Body.Lantern, false), // s_dongjie
            new Row(175.38f, 2.702f, -164.38f, -146.9f, Body.Lantern, false), // s_dongjie
            new Row(186.12f, 2.897f, -175.12f, 17.8f, Body.Lantern, false), // s_dongjie
            new Row(202.38f, 3.08f, -164.62f, 174.5f, Body.Lantern, false), // s_dongjie
            new Row(214.12f, 3.832f, -174.12f, 43.1f, Body.Lantern, false), // s_dongjie
            new Row(227.12f, 4.318f, -177.62f, 51.1f, Body.Lantern, false), // s_dongjie
            new Row(116.38f, 2.3f, -196.62f, -168.0f, Body.Lantern, false), // s_dongback
            new Row(132.12f, 2.3f, -204.62f, 3.4f, Body.Lantern, false), // s_dongback
            new Row(148.88f, 2.3f, -196.88f, 172.8f, Body.Lantern, false), // s_dongback
            new Row(165.88f, 2.538f, -200.88f, 5.3f, Body.Lantern, false), // s_dongback
            new Row(183.38f, 2.708f, -195.88f, -175.2f, Body.Lantern, false), // s_dongback
            new Row(200.12f, 3.304f, -205.12f, -1.0f, Body.Lantern, false), // s_dongback
            new Row(204.38f, 3.496f, -187.38f, 102.7f, Body.Lantern, false), // s_dongback
            new Row(76.12f, 2.305f, -58.38f, 169.9f, Body.Lantern, false), // s_north_lane
            new Row(93.38f, 1.925f, -65.88f, -7.2f, Body.Lantern, false), // s_north_lane
            new Row(288.38f, 8.867f, -58.12f, -54.5f, Body.Pole, false), // se_main
            new Row(283.38f, 9.209f, -88.62f, 66.2f, Body.Pole, false), // se_main
            new Row(298.12f, 10.375f, -112.62f, -147.8f, Body.Pole, false), // se_main
            new Row(296.62f, 9.693f, -149.12f, 94.7f, Body.Pole, false), // se_main
            new Row(308.88f, 9.5f, -179.62f, -109.3f, Body.Pole, false), // se_main
            new Row(323.12f, 9.5f, -188.88f, -176.3f, Body.Moon, false), // se_plaza
            new Row(347.38f, 9.5f, -194.62f, 17.9f, Body.Moon, false), // se_plaza
            new Row(375.38f, 9.5f, -188.62f, -167.2f, Body.Moon, false), // se_plaza
            new Row(398.62f, 9.5f, -201.12f, 21.7f, Body.Moon, false), // se_plaza
            new Row(391.62f, 9.5f, -181.12f, 140.0f, Body.Moon, false), // se_east
            new Row(398.62f, 9.5f, -161.38f, -75.6f, Body.Moon, false), // se_east
            new Row(340.88f, 9.5f, -222.38f, 167.6f, Body.Moon, false), // se_south
            new Row(369.38f, 9.5f, -236.62f, -5.8f, Body.Moon, false), // se_south
            new Row(395.12f, 9.5f, -212.62f, -39.2f, Body.Moon, false), // se_museum_lane
            new Row(386.38f, 9.5f, -227.88f, 125.9f, Body.Moon, false), // se_museum_lane
            new Row(393.38f, 9.5f, -255.62f, -93.7f, Body.Moon, false), // se_museum_lane
            new Row(397.12f, 9.5f, -267.12f, -119.5f, Body.Moon, false), // se_museum
            new Row(416.12f, 9.5f, -275.12f, -2.7f, Body.Moon, false), // se_museum
            new Row(453.62f, 12.054f, -35.88f, 4.7f, Body.Pole, false), // e_county
            new Row(419.62f, 11.58f, -29.88f, -167.0f, Body.Pole, false), // e_county
            new Row(382.62f, 10.972f, -42.88f, 1.3f, Body.Pole, false), // e_county
            new Row(347.12f, 10.598f, -35.62f, 3.4f, Body.Pole, false), // e_county
            new Row(314.62f, 10.04f, -36.38f, -31.3f, Body.Pole, false), // e_county
            new Row(275.38f, 8.192f, -36.62f, 158.8f, Body.Pole, false), // e_county
            new Row(250.62f, 6.801f, -62.88f, -59.9f, Body.Pole, false), // e_county
            new Row(233.88f, 7.237f, -91.88f, -78.6f, Body.Pole, false), // e_county
            new Row(228.62f, 7.308f, -128.88f, -82.5f, Body.Pole, false), // e_county_s
            new Row(223.12f, 4.649f, -159.12f, 89.5f, Body.Pole, false), // e_county_s
            new Row(362.38f, 10.956f, -24.12f, 74.6f, Body.Pole, false), // e_gate
            new Row(358.12f, 11.925f, 8.88f, -166.6f, Body.Pole, false), // e_gate
            new Row(344.12f, 13.27f, 30.88f, 103.0f, Body.Pole, false), // e_gate
            new Row(365.12f, 14.0f, 56.38f, 160.3f, Body.Pole, false), // e_ring
            new Row(394.88f, 14.0f, 71.38f, -49.2f, Body.Pole, false), // e_ring
            new Row(383.38f, 14.0f, 105.62f, 78.6f, Body.Pole, false), // e_ring
            new Row(377.88f, 14.0f, 136.12f, -115.9f, Body.Pole, false), // e_ring
            new Row(336.88f, 14.0f, 135.62f, 45.6f, Body.Pole, false), // e_ring
            new Row(310.62f, 14.0f, 124.12f, 127.5f, Body.Pole, false), // e_ring
            new Row(308.62f, 14.0f, 90.38f, -92.5f, Body.Pole, false), // e_ring
            new Row(316.12f, 14.0f, 56.88f, 42.7f, Body.Pole, false), // e_ring
            new Row(185.9f, 12.2f, 157.4f, Body.Globe),
            new Row(-158.9f, 8.1f, -341.1f, Body.Pole),
            new Row(406.6f, 11.8f, -194.4f, Body.Moon),
            new Row(-10.7f, 5.6f, -406.8f, Body.Moon),
            new Row(-107.1f, 10.1f, 95.3f, Body.Lantern),
            new Row(-163.7f, 8.7f, -341.6f, Body.Door),
            new Row(-57.4f, 4.8f, -5.6f, Body.Door),
            new Row(326.9f, 9.1f, -254.4f, Body.Door),
            new Row(374.4f, 17.4f, 64.1f, Body.Flood),
            new Row(349.5f, 17.4f, 131.1f, Body.Flood),
            new Row(196.5f, 5.4f, 9f, Body.Flood),
            new Row(31.1f, 3.8f, 33.2f, Body.Sign),
            new Row(-90.4f, 6.2f, -295.2f, Body.Ember),
            new Row(-147.1f, 5.7f, -101.4f, Body.Ember),
        };
    }
}
