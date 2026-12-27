// 生成文件，不手改：python -X utf8 tools/build_moonwatch_lamps.py
using UnityEngine;
using Driver = BossRush.MoonwatchLampTable.Driver;

namespace BossRush
{
    /// <summary>副图各层铺的房灯：照得开的那几盏在 <see cref="MoonwatchLampTable"/>，这里补齐大厅与走道，灯池之间留着暗处。</summary>
    internal static class MoonwatchHallTable
    {
        internal struct Row
        {
            internal readonly string Layer;
            internal readonly Vector3 At, Rgb;
            internal readonly float Radius;
            internal readonly Driver Driver;
            /// <summary>灯管接触不良，时亮时灭。</summary>
            internal readonly bool Broken;

            internal Row(string layer, float x, float y, float z, float radius, float r, float g, float b, Driver driver, bool broken)
            {
                Layer = layer;
                At = new Vector3(x, y, z);
                Radius = radius;
                Rgb = new Vector3(r, g, b);
                Driver = driver;
                Broken = broken;
            }
        }

        internal static readonly Row[] Rows =
        {
            new Row("tunnel", 527.19f, 1.70f, -210.31f, 8.5f, 0.50f, 0.64f, 0.60f, Driver.Always, false),
            new Row("tunnel", 526.69f, -2.40f, -164.31f, 8.5f, 0.50f, 0.64f, 0.60f, Driver.Always, false),
            new Row("tunnel", 527.19f, -2.40f, -155.81f, 8.5f, 0.50f, 0.64f, 0.60f, Driver.Always, false),
            new Row("tunnel", 535.19f, 1.70f, -198.81f, 8.5f, 0.50f, 0.64f, 0.60f, Driver.Always, false),
            new Row("tunnel", 531.69f, 2.60f, -184.31f, 8.5f, 0.50f, 0.64f, 0.60f, Driver.Always, true),
            new Row("tunnel", 535.69f, -2.40f, -170.31f, 8.5f, 0.50f, 0.64f, 0.60f, Driver.Always, false),
            new Row("tunnel", 535.19f, -2.40f, -159.81f, 8.5f, 0.50f, 0.64f, 0.60f, Driver.Always, false),
            new Row("tunnel", 537.19f, 1.70f, -208.81f, 8.5f, 0.50f, 0.64f, 0.60f, Driver.Always, false),
            new Row("tunnel", 541.69f, 1.33f, -191.31f, 8.5f, 0.50f, 0.64f, 0.60f, Driver.Always, false),
            new Row("tunnel", 546.19f, -2.40f, -155.81f, 8.5f, 0.50f, 0.64f, 0.60f, Driver.Always, true),
            new Row("tunnel", 554.69f, -0.26f, -184.31f, 8.5f, 0.50f, 0.64f, 0.60f, Driver.Always, false),
            new Row("tunnel", 555.69f, -2.58f, -161.81f, 8.5f, 0.50f, 0.64f, 0.60f, Driver.Always, false),
            new Row("tunnel", 561.69f, -1.56f, -174.31f, 8.5f, 0.50f, 0.64f, 0.60f, Driver.Always, false),
            new Row("tunnel", 567.69f, -2.80f, -163.81f, 8.5f, 0.50f, 0.64f, 0.60f, Driver.Always, false),
            new Row("tunnel", 581.69f, -3.06f, -166.81f, 8.5f, 0.50f, 0.64f, 0.60f, Driver.Always, true),
            new Row("tunnel", 602.69f, -3.52f, -180.81f, 8.5f, 0.50f, 0.64f, 0.60f, Driver.Always, false),
            new Row("tunnel", 608.19f, -3.72f, -190.81f, 8.5f, 0.50f, 0.64f, 0.60f, Driver.Always, false),
            new Row("tunnel", 616.69f, -3.98f, -202.31f, 8.5f, 0.50f, 0.64f, 0.60f, Driver.Always, false),
            new Row("tunnel", 621.69f, -4.16f, -210.81f, 8.5f, 0.50f, 0.64f, 0.60f, Driver.Always, false),
            new Row("tunnel", 621.69f, -2.40f, -184.31f, 8.5f, 0.50f, 0.64f, 0.60f, Driver.Always, true),
            new Row("tunnel", 622.69f, 0.40f, -149.81f, 8.5f, 0.50f, 0.64f, 0.60f, Driver.Always, false),
            new Row("tunnel", 630.69f, -4.33f, -214.81f, 8.5f, 0.50f, 0.64f, 0.60f, Driver.Always, false),
            new Row("tunnel", 630.19f, -2.40f, -181.31f, 8.5f, 0.50f, 0.64f, 0.60f, Driver.Always, false),
            new Row("tunnel", 638.69f, -4.51f, -220.81f, 8.5f, 0.50f, 0.64f, 0.60f, Driver.Always, false),
            new Row("tunnel", 638.69f, -2.40f, -179.31f, 8.5f, 0.50f, 0.64f, 0.60f, Driver.Always, true),
            new Row("tunnel", 648.19f, -4.67f, -221.81f, 8.5f, 0.50f, 0.64f, 0.60f, Driver.Always, false),
            new Row("tunnel", 645.69f, -2.40f, -185.31f, 8.5f, 0.50f, 0.64f, 0.60f, Driver.Always, false),
            new Row("tunnel", 651.69f, -2.40f, -190.81f, 8.5f, 0.50f, 0.64f, 0.60f, Driver.Always, false),
            new Row("tunnel", 657.19f, -4.86f, -226.31f, 8.5f, 0.50f, 0.64f, 0.60f, Driver.Always, false),
            new Row("tunnel", 660.19f, -2.49f, -199.31f, 8.5f, 0.50f, 0.64f, 0.60f, Driver.Always, true),
            new Row("tunnel", 659.69f, -2.40f, -191.31f, 8.5f, 0.50f, 0.64f, 0.60f, Driver.Always, false),
            new Row("tunnel", 666.19f, -5.00f, -230.31f, 8.5f, 0.50f, 0.64f, 0.60f, Driver.Always, false),
            new Row("tunnel", 665.19f, -3.60f, -220.81f, 8.5f, 0.50f, 0.64f, 0.60f, Driver.Always, false),
            new Row("tunnel", 664.19f, -3.06f, -210.81f, 8.5f, 0.50f, 0.64f, 0.60f, Driver.Always, false),
            new Row("tunnel", 675.69f, -3.60f, -219.81f, 8.5f, 0.50f, 0.64f, 0.60f, Driver.Always, true),
            new Row("G", 527.19f, 5.10f, 12.69f, 7.5f, 0.80f, 0.76f, 0.65f, Driver.Powered, false),
            new Row("G", 527.19f, 5.10f, 20.69f, 7.5f, 0.80f, 0.76f, 0.65f, Driver.Powered, false),
            new Row("G", 528.19f, 5.10f, 32.69f, 7.5f, 0.80f, 0.76f, 0.65f, Driver.Powered, false),
            new Row("G", 532.19f, 5.10f, 6.69f, 7.5f, 0.80f, 0.76f, 0.65f, Driver.Powered, false),
            new Row("G", 539.19f, 5.10f, 14.69f, 7.5f, 0.80f, 0.76f, 0.65f, Driver.Powered, false),
            new Row("G", 539.69f, 5.10f, 21.19f, 7.5f, 0.80f, 0.76f, 0.65f, Driver.Powered, false),
            new Row("G", 539.19f, 5.10f, 27.69f, 7.5f, 0.80f, 0.76f, 0.65f, Driver.Powered, false),
            new Row("G", 545.19f, 5.10f, 6.69f, 7.5f, 0.80f, 0.76f, 0.65f, Driver.Powered, false),
            new Row("G", 544.69f, 5.10f, 32.69f, 7.5f, 0.80f, 0.76f, 0.65f, Driver.Powered, false),
            new Row("T", 606.19f, 0.10f, 11.69f, 7.0f, 0.73f, 0.73f, 0.61f, Driver.Powered, false),
            new Row("T", 605.69f, 0.10f, 27.69f, 7.0f, 0.73f, 0.73f, 0.61f, Driver.Powered, false),
            new Row("T", 607.19f, 0.10f, 33.69f, 7.0f, 0.73f, 0.73f, 0.61f, Driver.Powered, false),
            new Row("T", 610.69f, 0.10f, 21.19f, 7.0f, 0.73f, 0.73f, 0.61f, Driver.Powered, false),
            new Row("T", 617.19f, 0.10f, 10.69f, 7.0f, 0.73f, 0.73f, 0.61f, Driver.Powered, true),
            new Row("T", 617.69f, 0.10f, 17.69f, 7.0f, 0.73f, 0.73f, 0.61f, Driver.Powered, false),
            new Row("T", 617.69f, 0.10f, 24.19f, 7.0f, 0.73f, 0.73f, 0.61f, Driver.Powered, false),
            new Row("T", 617.19f, 0.10f, 30.69f, 7.0f, 0.73f, 0.73f, 0.61f, Driver.Powered, false),
            new Row("T", 624.69f, 0.10f, 6.69f, 7.0f, 0.73f, 0.73f, 0.61f, Driver.Powered, false),
            new Row("T", 624.69f, 0.10f, 17.69f, 7.0f, 0.73f, 0.73f, 0.61f, Driver.Powered, true),
            new Row("T", 625.19f, 0.10f, 24.69f, 7.0f, 0.73f, 0.73f, 0.61f, Driver.Powered, false),
            new Row("T", 624.69f, 0.10f, 33.69f, 7.0f, 0.73f, 0.73f, 0.61f, Driver.Powered, false),
            new Row("D", 682.19f, -5.40f, 14.69f, 6.5f, 0.62f, 0.82f, 0.70f, Driver.Powered, false),
            new Row("D", 682.19f, -5.40f, 21.69f, 6.5f, 0.62f, 0.82f, 0.70f, Driver.Powered, false),
            new Row("D", 682.19f, -5.40f, 28.69f, 6.5f, 0.62f, 0.82f, 0.70f, Driver.Powered, false),
            new Row("D", 689.19f, -5.40f, 14.69f, 6.5f, 0.62f, 0.82f, 0.70f, Driver.Powered, true),
            new Row("D", 691.69f, -5.40f, 21.69f, 6.5f, 0.62f, 0.82f, 0.70f, Driver.Powered, false),
            new Row("D", 689.19f, -5.40f, 28.69f, 6.5f, 0.62f, 0.82f, 0.70f, Driver.Powered, false),
            new Row("D", 693.19f, -5.40f, 9.69f, 6.5f, 0.62f, 0.82f, 0.70f, Driver.Powered, false),
            new Row("D", 704.69f, -5.40f, 7.19f, 6.5f, 0.62f, 0.82f, 0.70f, Driver.Powered, true),
            new Row("D", 702.19f, -5.40f, 14.19f, 6.5f, 0.62f, 0.82f, 0.70f, Driver.Powered, false),
            new Row("D", 702.19f, -5.40f, 21.19f, 6.5f, 0.62f, 0.82f, 0.70f, Driver.Powered, false),
            new Row("D", 702.19f, -5.40f, 27.69f, 6.5f, 0.62f, 0.82f, 0.70f, Driver.Powered, false),
            new Row("D", 701.19f, -5.40f, 33.69f, 6.5f, 0.62f, 0.82f, 0.70f, Driver.Powered, true),
            new Row("archive", 1245.19f, 2.60f, 32.19f, 7.0f, 0.96f, 0.86f, 0.62f, Driver.Always, false),
            new Row("archive", 1264.19f, 2.60f, 26.19f, 7.0f, 0.96f, 0.86f, 0.62f, Driver.Always, false),
            new Row("archive", 1291.69f, 2.60f, 20.69f, 7.0f, 0.96f, 0.86f, 0.62f, Driver.Always, false),
            new Row("observatory", 1373.19f, 2.60f, 10.69f, 7.0f, 0.72f, 0.88f, 1.00f, Driver.Always, false),
            new Row("observatory", 1373.19f, 2.60f, 25.19f, 7.0f, 0.72f, 0.88f, 1.00f, Driver.Always, false),
            new Row("observatory", 1392.69f, 2.60f, 10.69f, 7.0f, 0.72f, 0.88f, 1.00f, Driver.Always, false),
            new Row("observatory", 1392.69f, 2.60f, 25.19f, 7.0f, 0.72f, 0.88f, 1.00f, Driver.Always, false),
            new Row("obs2", 1374.69f, -1.40f, 9.19f, 6.5f, 0.62f, 0.82f, 0.86f, Driver.Always, false),
            new Row("obs2", 1373.19f, -1.40f, 25.19f, 6.5f, 0.62f, 0.82f, 0.86f, Driver.Always, false),
            new Row("obs2", 1387.19f, -1.40f, 6.69f, 6.5f, 0.62f, 0.82f, 0.86f, Driver.Always, false),
            new Row("obs2", 1392.69f, -1.40f, 25.19f, 6.5f, 0.62f, 0.82f, 0.86f, Driver.Always, false),
            new Row("obs3", 1374.69f, -5.40f, 9.19f, 6.0f, 0.55f, 0.72f, 0.82f, Driver.Always, false),
            new Row("obs3", 1374.69f, -5.40f, 26.69f, 6.0f, 0.55f, 0.72f, 0.82f, Driver.Always, false),
            new Row("obs3", 1387.19f, -5.40f, 6.69f, 6.0f, 0.55f, 0.72f, 0.82f, Driver.Always, false),
            new Row("obs3", 1387.69f, -5.40f, 29.69f, 6.0f, 0.55f, 0.72f, 0.82f, Driver.Always, true),
            new Row("obs3", 1390.19f, -5.40f, 19.19f, 6.0f, 0.55f, 0.72f, 0.82f, Driver.Always, false),
            new Row("obs4", 1362.19f, -9.40f, 20.69f, 5.5f, 0.40f, 0.62f, 0.66f, Driver.Always, false),
            new Row("obs4", 1374.69f, -9.40f, 20.69f, 5.5f, 0.40f, 0.62f, 0.66f, Driver.Always, false),
            new Row("obs4", 1378.19f, -9.40f, 9.19f, 5.5f, 0.40f, 0.62f, 0.66f, Driver.Always, true),
            new Row("obs4", 1388.19f, -9.40f, 26.19f, 5.5f, 0.40f, 0.62f, 0.66f, Driver.Always, false),
            new Row("obs4", 1390.69f, -9.40f, 13.19f, 5.5f, 0.40f, 0.62f, 0.66f, Driver.Always, false),
            new Row("obs4", 1403.69f, -9.40f, 15.19f, 5.5f, 0.40f, 0.62f, 0.66f, Driver.Always, true),
            new Row("conveyor", 1460.19f, 1.93f, 6.69f, 7.0f, 1.00f, 0.74f, 0.42f, Driver.Always, false),
            new Row("conveyor", 1479.19f, -1.11f, 30.19f, 7.0f, 1.00f, 0.74f, 0.42f, Driver.Always, false),
            new Row("conveyor", 1490.69f, -2.95f, 16.19f, 7.0f, 1.00f, 0.74f, 0.42f, Driver.Always, false),
            new Row("conveyor", 1497.69f, -4.07f, 30.19f, 7.0f, 1.00f, 0.74f, 0.42f, Driver.Always, true),
            new Row("conveyor", 1503.69f, -5.03f, 14.19f, 7.0f, 1.00f, 0.74f, 0.42f, Driver.Always, false),
            new Row("conveyor", 1508.19f, -5.75f, 27.69f, 7.0f, 1.00f, 0.74f, 0.42f, Driver.Always, false),
            new Row("conveyor", 1519.19f, -7.51f, 10.19f, 7.0f, 1.00f, 0.74f, 0.42f, Driver.Always, false),
            new Row("conveyor", 1516.19f, -7.03f, 34.69f, 7.0f, 1.00f, 0.74f, 0.42f, Driver.Always, true),
            new Row("conveyor", 1527.69f, -8.87f, 7.69f, 7.0f, 1.00f, 0.74f, 0.42f, Driver.Always, false),
            new Row("conveyor", 1532.69f, -9.67f, 32.69f, 7.0f, 1.00f, 0.74f, 0.42f, Driver.Always, false),
            new Row("conveyor", 1541.19f, -11.03f, 8.19f, 7.0f, 1.00f, 0.74f, 0.42f, Driver.Always, false),
            new Row("conveyor", 1545.69f, -11.75f, 33.19f, 7.0f, 1.00f, 0.74f, 0.42f, Driver.Always, true),
            new Row("soundstage", 1621.19f, 2.60f, 1.19f, 8.0f, 0.92f, 0.84f, 0.78f, Driver.Always, false),
            new Row("soundstage", 1621.69f, 2.60f, 19.19f, 8.0f, 0.92f, 0.84f, 0.78f, Driver.Always, false),
            new Row("soundstage", 1625.69f, 2.60f, 35.19f, 8.0f, 0.92f, 0.84f, 0.78f, Driver.Always, false),
            new Row("soundstage", 1638.19f, 2.60f, 13.69f, 8.0f, 0.92f, 0.84f, 0.78f, Driver.Always, false),
            new Row("soundstage", 1639.69f, 2.60f, 27.19f, 8.0f, 0.92f, 0.84f, 0.78f, Driver.Always, false),
            new Row("soundstage", 1649.19f, 2.60f, 2.69f, 8.0f, 0.92f, 0.84f, 0.78f, Driver.Always, true),
            new Row("soundstage", 1650.69f, 2.60f, 35.19f, 8.0f, 0.92f, 0.84f, 0.78f, Driver.Always, false),
            new Row("soundstage", 1657.69f, 2.60f, 15.19f, 8.0f, 0.92f, 0.84f, 0.78f, Driver.Always, false),
            new Row("soundstage", 1662.69f, 2.60f, 27.19f, 8.0f, 0.92f, 0.84f, 0.78f, Driver.Always, false),
            new Row("soundstage", 1674.69f, 2.60f, 5.19f, 8.0f, 0.92f, 0.84f, 0.78f, Driver.Always, false),
            new Row("G", 527.19f, 4.80f, 21.69f, 6.0f, 0.30f, 0.58f, 0.45f, Driver.Backup, false),
            new Row("G", 532.19f, 4.80f, 6.69f, 6.0f, 0.30f, 0.58f, 0.45f, Driver.Backup, false),
            new Row("G", 533.19f, 4.80f, 35.19f, 6.0f, 0.30f, 0.58f, 0.45f, Driver.Backup, false),
            new Row("G", 539.19f, 4.80f, 14.69f, 6.0f, 0.30f, 0.58f, 0.45f, Driver.Backup, false),
            new Row("G", 540.19f, 4.80f, 26.19f, 6.0f, 0.30f, 0.58f, 0.45f, Driver.Backup, false),
            new Row("T", 605.69f, -0.20f, 11.19f, 5.5f, 0.30f, 0.58f, 0.45f, Driver.Backup, false),
            new Row("T", 607.19f, -0.20f, 33.69f, 5.5f, 0.30f, 0.58f, 0.45f, Driver.Backup, false),
            new Row("T", 617.69f, -0.20f, 17.69f, 5.5f, 0.30f, 0.58f, 0.45f, Driver.Backup, false),
            new Row("T", 624.69f, -0.20f, 6.69f, 5.5f, 0.30f, 0.58f, 0.45f, Driver.Backup, false),
            new Row("T", 624.69f, -0.20f, 33.69f, 5.5f, 0.30f, 0.58f, 0.45f, Driver.Backup, false),
            new Row("D", 682.19f, -5.70f, 28.69f, 5.5f, 0.30f, 0.58f, 0.45f, Driver.Backup, false),
            new Row("D", 689.19f, -5.70f, 14.69f, 5.5f, 0.30f, 0.58f, 0.45f, Driver.Backup, false),
            new Row("D", 700.69f, -5.70f, 32.19f, 5.5f, 0.30f, 0.58f, 0.45f, Driver.Backup, false),
            new Row("D", 702.19f, -5.70f, 20.19f, 5.5f, 0.30f, 0.58f, 0.45f, Driver.Backup, false),
            new Row("D", 706.19f, -5.70f, 8.69f, 5.5f, 0.30f, 0.58f, 0.45f, Driver.Backup, false),
        };
    }
}
