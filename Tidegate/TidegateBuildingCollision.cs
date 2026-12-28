using UnityEngine;

namespace BossRush
{
    /// <summary>旧潮闸镇场景漏掉的实体。坐标由生产模型量取并换成 Unity 轴向。</summary>
    internal static class TidegateBuildingCollision
    {
        private struct Part
        {
            internal readonly string Name;
            internal readonly Vector3 Center;
            internal readonly Vector3 Size;
            internal readonly float Yaw;

            internal Part(string name, float x, float y, float z, float width, float height, float depth, float yaw)
            {
                Name = name;
                Center = new Vector3(x, y, z);
                Size = new Vector3(width, height, depth);
                Yaw = yaw;
            }
        }

        // 由 tools/tidegate_legacy_collision.py 复算并由实包属性测试核对。重打包后沿用同名实体。
        private static readonly Part[] MissingParts =
        {
            new Part("COL_Wall_O_B_h1_wallDetails_0", -84f, 3.2f, 27.18f, 2f, 0.4f, 0.36f, 0f),
            new Part("COL_Wall_O_B_h1_wallDetails_1", -84f, 4.8f, 27.18f, 8f, 2.8f, 0.36f, 0f),
            new Part("COL_Wall_O_B_h1_wallDetails_2", -84f, 4.8f, 35.82f, 8f, 2.8f, 0.36f, 0f),
            new Part("COL_Wall_O_B_h1_wallDetails_3", -80.18f, 4.8f, 31.5f, 0.36f, 2.8f, 8.28f, 0f),
            new Part("COL_Wall_O_B_h1_wallDetails_4", -87.82f, 4.8f, 31.5f, 0.36f, 2.8f, 8.28f, 0f),
            new Part("COL_Wall_O_B_h2_wallDetails_0", -84f, 6.2f, 14.18f, 8f, 5.6f, 0.36f, 0f),
            new Part("COL_Wall_O_B_h2_wallDetails_1", -84f, 6.2f, 22.82f, 8f, 5.6f, 0.36f, 0f),
            new Part("COL_Wall_O_B_h2_wallDetails_2", -80.18f, 3.2f, 18f, 0.36f, 0.4f, 2f, 0f),
            new Part("COL_Wall_O_B_h2_wallDetails_3", -80.18f, 6.2f, 18.5f, 0.36f, 5.6f, 8.28f, 0f),
            new Part("COL_Wall_O_B_h2_wallDetails_4", -87.82f, 6.2f, 18.5f, 0.36f, 5.6f, 8.28f, 0f),
            new Part("COL_Wall_O_B_hw_wallDetails_0", -63f, 3.6f, 24.18f, 2f, 0.4f, 0.36f, 0f),
            new Part("COL_Wall_O_B_hw_wallDetails_1", -63f, 5.2f, 24.18f, 14f, 2.8f, 0.36f, 0f),
            new Part("COL_Wall_O_B_hw_wallDetails_2", -63f, 5.2f, 34.82f, 14f, 2.8f, 0.36f, 0f),
            new Part("COL_Wall_O_B_hw_wallDetails_3", -56.18f, 3.6f, 28f, 0.36f, 0.4f, 2f, 0f),
            new Part("COL_Wall_O_B_hw_wallDetails_4", -56.18f, 5.2f, 29.5f, 0.36f, 2.8f, 10.28f, 0f),
            new Part("COL_Wall_O_B_hw_wallDetails_5", -69.82f, 5.2f, 29.5f, 0.36f, 2.8f, 10.28f, 0f),
            new Part("COL_Wall_O_B_h4_wallDetails_0", -46f, 3.2f, 26.18f, 2f, 0.4f, 0.36f, 0f),
            new Part("COL_Wall_O_B_h4_wallDetails_1", -46.5f, 4.8f, 26.18f, 11f, 2.8f, 0.36f, 0f),
            new Part("COL_Wall_O_B_h4_wallDetails_2", -46.5f, 4.8f, 34.82f, 11f, 2.8f, 0.36f, 0f),
            new Part("COL_Wall_O_B_h4_wallDetails_3", -41.18f, 4.8f, 30.5f, 0.36f, 2.8f, 8.28f, 0f),
            new Part("COL_Wall_O_B_h4_wallDetails_4", -51.82f, 4.8f, 30.5f, 0.36f, 2.8f, 8.28f, 0f),
            new Part("COL_Wall_O_B_inn_wallDetails_0", -60f, 3.35f, 14.18f, 2f, 0.5f, 0.36f, 0f),
            new Part("COL_Wall_O_B_inn_wallDetails_1", -60f, 5f, 14.18f, 20f, 2.8f, 0.36f, 0f),
            new Part("COL_Wall_O_B_inn_wallDetails_2", -60f, 5f, 20.82f, 20f, 2.8f, 0.36f, 0f),
            new Part("COL_Wall_O_B_inn_wallDetails_3", -50.18f, 5f, 17.5f, 0.36f, 2.8f, 6.28f, 0f),
            new Part("COL_Wall_O_B_inn_wallDetails_4", -69.82f, 3.35f, 17.5f, 0.36f, 0.5f, 2f, 0f),
            new Part("COL_Wall_O_B_inn_wallDetails_5", -69.82f, 5f, 17.5f, 0.36f, 2.8f, 6.28f, 0f),
            new Part("COL_Prop_O_B_hall_furniture_8_0", -11.184f, 1.55f, 35.25f, 1.4f, 0.05f, 0.7f, 0f),
            new Part("COL_Prop_O_B_hall_furniture_8_1", -10.734f, 1.16f, 35.25f, 0.45f, 0.72f, 0.65f, 0f),
            new Part("COL_Prop_O_B_hall_furniture_8_2", -11.844f, 1.16f, 35.25f, 0.04f, 0.72f, 0.65f, 0f),
            new Part("COL_Prop_O_B_hall_furniture_8_3", -11.434f, 1.75f, 35.4f, 0.45f, 0.35f, 0.35f, 0f),
            new Part("COL_Prop_O_B_hall_furniture_8_4", -11.284f, 1.03f, 34.78f, 0.418f, 0.45f, 0.44f, 0f),
            new Part("COL_Prop_O_B_hall_furniture_8_5", -11.284f, 1.5f, 34.58f, 0.45f, 0.5f, 0.06f, 0f),
            new Part("COL_Wall_O_B_hall_wallDetails_0", -18f, 3.5f, 29.18f, 2f, 0.6f, 0.36f, 0f),
            new Part("COL_Wall_O_B_hall_wallDetails_1", -18f, 5.2f, 29.18f, 20f, 2.8f, 0.36f, 0f),
            new Part("COL_Wall_O_B_hall_wallDetails_2", -18f, 5.2f, 35.82f, 20f, 2.8f, 0.36f, 0f),
            new Part("COL_Wall_O_B_hall_wallDetails_3", -8.18f, 5.2f, 32.5f, 0.36f, 2.8f, 6.28f, 0f),
            new Part("COL_Wall_O_B_hall_wallDetails_4", -27.82f, 5.2f, 32.5f, 0.36f, 2.8f, 6.28f, 0f),
            new Part("COL_Wall_O_B_fish_wallDetails_0", 16f, 3.6f, 25.18f, 2f, 0.4f, 0.36f, 0f),
            new Part("COL_Wall_O_B_fish_wallDetails_1", 16f, 5.2f, 25.18f, 12f, 2.8f, 0.36f, 0f),
            new Part("COL_Wall_O_B_fish_wallDetails_2", 16f, 5.2f, 34.82f, 12f, 2.8f, 0.36f, 0f),
            new Part("COL_Wall_O_B_fish_wallDetails_3", 21.82f, 5.2f, 30f, 0.36f, 2.8f, 9.28f, 0f),
            new Part("COL_Wall_O_B_fish_wallDetails_4", 10.18f, 5.2f, 30f, 0.36f, 2.8f, 9.28f, 0f),
            new Part("COL_Wall_O_B_shed_wallDetails_0", 15f, 5.1f, 14.15f, 10f, 1.8f, 0.3f, 0f),
            new Part("COL_Wall_O_B_shed_wallDetails_1", 15f, 5.1f, 21.85f, 10f, 1.8f, 0.3f, 0f),
            new Part("COL_Wall_O_B_shed_wallDetails_2", 19.85f, 5.1f, 18f, 0.3f, 1.8f, 7.4f, 0f),
            new Part("COL_Wall_O_B_shed_wallDetails_3", 10.15f, 3.8f, 18f, 0.3f, 0.8f, 2f, 0f),
            new Part("COL_Wall_O_B_shed_wallDetails_4", 10.15f, 5.1f, 18f, 0.3f, 1.8f, 7.4f, 0f),
            new Part("COL_Prop_O_B_clinic_furniture_12_0", -68.581f, 1.55f, -5.25f, 1.4f, 0.05f, 0.7f, -180f),
            new Part("COL_Prop_O_B_clinic_furniture_12_1", -69.031f, 1.16f, -5.25f, 0.45f, 0.72f, 0.65f, -180f),
            new Part("COL_Prop_O_B_clinic_furniture_12_2", -67.921f, 1.16f, -5.25f, 0.04f, 0.72f, 0.65f, -180f),
            new Part("COL_Prop_O_B_clinic_furniture_12_3", -68.331f, 1.75f, -5.4f, 0.45f, 0.35f, 0.35f, -180f),
            new Part("COL_Prop_O_B_clinic_furniture_12_4", -68.481f, 1.03f, -4.78f, 0.418f, 0.45f, 0.44f, -180f),
            new Part("COL_Prop_O_B_clinic_furniture_12_5", -68.481f, 1.5f, -4.58f, 0.45f, 0.5f, 0.06f, -180f),
            new Part("COL_Prop_O_B_clinic_furniture_17_0", -57.497f, 1.55f, -5.25f, 1.4f, 0.05f, 0.7f, -180f),
            new Part("COL_Prop_O_B_clinic_furniture_17_1", -57.947f, 1.16f, -5.25f, 0.45f, 0.72f, 0.65f, -180f),
            new Part("COL_Prop_O_B_clinic_furniture_17_2", -56.837f, 1.16f, -5.25f, 0.04f, 0.72f, 0.65f, -180f),
            new Part("COL_Prop_O_B_clinic_furniture_17_3", -57.247f, 1.75f, -5.4f, 0.45f, 0.35f, 0.35f, -180f),
            new Part("COL_Prop_O_B_clinic_furniture_17_4", -57.397f, 1.03f, -4.78f, 0.418f, 0.45f, 0.44f, -180f),
            new Part("COL_Prop_O_B_clinic_furniture_17_5", -57.397f, 1.5f, -4.58f, 0.45f, 0.5f, 0.06f, -180f),
            new Part("COL_Wall_O_B_clinic_wallDetails_0", -63f, 5f, -5.82f, 14f, 2.8f, 0.36f, 0f),
            new Part("COL_Wall_O_B_clinic_wallDetails_1", -63f, 3.35f, 3.82f, 2f, 0.5f, 0.36f, 0f),
            new Part("COL_Wall_O_B_clinic_wallDetails_2", -63f, 5f, 3.82f, 14f, 2.8f, 0.36f, 0f),
            new Part("COL_Wall_O_B_clinic_wallDetails_3", -56.18f, 5f, -1f, 0.36f, 2.8f, 9.28f, 0f),
            new Part("COL_Wall_O_B_clinic_wallDetails_4", -69.82f, 5f, -1f, 0.36f, 2.8f, 9.28f, 0f),
            new Part("COL_Wall_O_B_h10_wallDetails_0", -47f, 4.8f, -5.82f, 10f, 2.8f, 0.36f, 0f),
            new Part("COL_Wall_O_B_h10_wallDetails_1", -47f, 3.2f, 3.82f, 2f, 0.4f, 0.36f, 0f),
            new Part("COL_Wall_O_B_h10_wallDetails_2", -47f, 4.8f, 3.82f, 10f, 2.8f, 0.36f, 0f),
            new Part("COL_Wall_O_B_h10_wallDetails_3", -42.18f, 4.8f, -1f, 0.36f, 2.8f, 9.28f, 0f),
            new Part("COL_Wall_O_B_h10_wallDetails_4", -51.82f, 4.8f, -1f, 0.36f, 2.8f, 9.28f, 0f),
            new Part("COL_Wall_O_B_store_wallDetails_0", -22f, 5.2f, -5.82f, 16f, 2.8f, 0.36f, 0f),
            new Part("COL_Wall_O_B_store_wallDetails_1", -22f, 3.6f, 3.82f, 2f, 0.4f, 0.36f, 0f),
            new Part("COL_Wall_O_B_store_wallDetails_2", -22f, 5.2f, 3.82f, 16f, 2.8f, 0.36f, 0f),
            new Part("COL_Wall_O_B_store_wallDetails_3", -14.18f, 5.2f, -1f, 0.36f, 2.8f, 9.28f, 0f),
            new Part("COL_Wall_O_B_store_wallDetails_4", -29.82f, 5.2f, -1f, 0.36f, 2.8f, 9.28f, 0f),
            new Part("COL_Wall_O_B_h12_wallDetails_0", -6f, 6.2f, -5.82f, 10f, 5.6f, 0.36f, 0f),
            new Part("COL_Wall_O_B_h12_wallDetails_1", -6f, 6.2f, 3.82f, 10f, 5.6f, 0.36f, 0f),
            new Part("COL_Wall_O_B_h12_wallDetails_2", -1.18f, 3.2f, -1f, 0.36f, 0.4f, 2f, 0f),
            new Part("COL_Wall_O_B_h12_wallDetails_3", -1.18f, 6.2f, -1f, 0.36f, 5.6f, 9.28f, 0f),
            new Part("COL_Wall_O_B_h12_wallDetails_4", -10.82f, 6.2f, -1f, 0.36f, 5.6f, 9.28f, 0f),
            new Part("COL_Prop_O_B_pump2_pipe_0", 26.02f, 1.7f, 0.856f, 1.96f, 0.44f, 0.428f, 0f),
            new Part("COL_Prop_O_B_pump2_pipe_1", 26.06f, 1.7f, 0.856f, 0.06f, 0.58f, 0.566f, 0f),
            new Part("COL_Prop_O_B_pump2_pipe_2", 26.6f, 1.7f, 0.856f, 0.06f, 0.58f, 0.566f, 0f),
            new Part("COL_Prop_O_B_pump2_pipe_3", 25.58f, 1.7f, 0.856f, 0.06f, 0.58f, 0.566f, 0f),
            new Part("COL_Prop_O_B_pump2_pipe_5", 26.95f, 0.86f, 0.856f, 1.04f, 0.12f, 1.04f, 0f),
            new Part("COL_Prop_O_B_pump2_pipe_6", 26.35f, 2.07f, 0.856f, 0.06f, 0.3f, 0.06f, 0f),
            new Part("COL_Prop_O_B_pump2_pipe_7", 26.35f, 2.24f, 0.856f, 0.5f, 0.052f, 0.5f, 0f),
            new Part("COL_Prop_O_B_pump2_pipe_10", 26.02f, 1.5f, -2.114f, 1.96f, 0.32f, 0.312f, 0f),
            new Part("COL_Prop_O_B_pump2_pipe_11", 26.06f, 1.5f, -2.114f, 0.06f, 0.46f, 0.449f, 0f),
            new Part("COL_Prop_O_B_pump2_pipe_12", 26.6f, 1.5f, -2.114f, 0.06f, 0.46f, 0.449f, 0f),
            new Part("COL_Prop_O_B_pump2_pipe_13", 25.58f, 1.5f, -2.114f, 0.06f, 0.46f, 0.449f, 0f),
            new Part("COL_Prop_O_B_pump2_pipe_15", 26.95f, 0.86f, -2.114f, 0.92f, 0.12f, 0.92f, 0f),
            new Part("COL_Prop_O_B_pump2_pipe_16", 26.35f, 1.81f, -2.114f, 0.06f, 0.3f, 0.06f, 0f),
            new Part("COL_Prop_O_B_pump2_pipe_17", 26.35f, 1.98f, -2.114f, 0.5f, 0.052f, 0.5f, 0f),
            new Part("COL_Prop_O_B_pump2_pipe_18", 26.11f, 1.85f, -1.214f, 0.22f, 0.6f, 0.45f, 0f),
            new Part("COL_Wall_O_B_pump2_wallDetails_0", 19f, 4.5f, -5.82f, 14f, 1f, 0.36f, 0f),
            new Part("COL_Wall_O_B_pump2_wallDetails_1", 19f, 3.5f, 3.82f, 2f, 1f, 0.36f, 0f),
            new Part("COL_Wall_O_B_pump2_wallDetails_2", 19f, 4.5f, 3.82f, 14f, 1f, 0.36f, 0f),
            new Part("COL_Wall_O_B_pump2_wallDetails_3", 25.82f, 4.5f, -1f, 0.36f, 1f, 9.28f, 0f),
            new Part("COL_Wall_O_B_pump2_wallDetails_4", 12.18f, 3.5f, -1f, 0.36f, 1f, 2f, 0f),
            new Part("COL_Wall_O_B_pump2_wallDetails_5", 12.18f, 4.5f, -1f, 0.36f, 1f, 9.28f, 0f),
            new Part("COL_Prop_O_B_pump2_pipeDetails_0", 26.23f, 2.12f, 1.756f, 0.03f, 0.24f, 0.234f, 0f),
            new Part("COL_Prop_O_B_pump2_pipeDetails_1", 26.23f, 1.92f, -1.214f, 0.03f, 0.24f, 0.234f, 0f),
            new Part("COL_Wall_O_B_h14_wallDetails_0", -84f, 4.8f, -4.82f, 8f, 2.8f, 0.36f, 0f),
            new Part("COL_Wall_O_B_h14_wallDetails_1", -84f, 4.8f, 3.82f, 8f, 2.8f, 0.36f, 0f),
            new Part("COL_Wall_O_B_h14_wallDetails_2", -80.18f, 3.2f, 0f, 0.36f, 0.4f, 2f, 0f),
            new Part("COL_Wall_O_B_h14_wallDetails_3", -80.18f, 4.8f, -0.5f, 0.36f, 2.8f, 8.28f, 0f),
            new Part("COL_Wall_O_B_h14_wallDetails_4", -87.82f, 4.8f, -0.5f, 0.36f, 2.8f, 8.28f, 0f),
            new Part("COL_Wall_O_B_wh1_wallDetails_0", -81f, 3.75f, -27.85f, 2f, 0.8f, 0.3f, 0f),
            new Part("COL_Wall_O_B_wh1_wallDetails_1", -81f, 5.05f, -27.85f, 14f, 1.8f, 0.3f, 0f),
            new Part("COL_Wall_O_B_wh1_wallDetails_2", -81f, 5.05f, -16.15f, 14f, 1.8f, 0.3f, 0f),
            new Part("COL_Wall_O_B_wh1_wallDetails_3", -74.15f, 5.05f, -22f, 0.3f, 1.8f, 11.4f, 0f),
            new Part("COL_Wall_O_B_wh1_wallDetails_4", -87.85f, 5.05f, -22f, 0.3f, 1.8f, 11.4f, 0f),
            new Part("COL_Wall_O_B_wh2_wallDetails_0", -60f, 3.75f, -26.85f, 2f, 0.8f, 0.3f, 0f),
            new Part("COL_Wall_O_B_wh2_wallDetails_1", -60f, 5.05f, -26.85f, 16f, 1.8f, 0.3f, 0f),
            new Part("COL_Wall_O_B_wh2_wallDetails_2", -60f, 5.05f, -16.15f, 16f, 1.8f, 0.3f, 0f),
            new Part("COL_Wall_O_B_wh2_wallDetails_3", -52.15f, 5.05f, -21.5f, 0.3f, 1.8f, 10.4f, 0f),
            new Part("COL_Wall_O_B_wh2_wallDetails_4", -67.85f, 5.05f, -21.5f, 0.3f, 1.8f, 10.4f, 0f),
            new Part("COL_Wall_O_B_wh3_wallDetails_0", -39f, 3.75f, -27.85f, 2f, 0.8f, 0.3f, 0f),
            new Part("COL_Wall_O_B_wh3_wallDetails_1", -39f, 5.05f, -27.85f, 14f, 1.8f, 0.3f, 0f),
            new Part("COL_Wall_O_B_wh3_wallDetails_2", -39f, 3.75f, -16.15f, 2f, 0.8f, 0.3f, 0f),
            new Part("COL_Wall_O_B_wh3_wallDetails_3", -39f, 5.05f, -16.15f, 14f, 1.8f, 0.3f, 0f),
            new Part("COL_Wall_O_B_wh3_wallDetails_4", -32.15f, 5.05f, -22f, 0.3f, 1.8f, 11.4f, 0f),
            new Part("COL_Wall_O_B_wh3_wallDetails_5", -45.85f, 5.05f, -22f, 0.3f, 1.8f, 11.4f, 0f),
            new Part("COL_Prop_O_B_pump1_pipe_0", 0.02f, 2.9f, 62.856f, 1.96f, 0.44f, 0.428f, 0f),
            new Part("COL_Prop_O_B_pump1_pipe_1", 0.06f, 2.9f, 62.856f, 0.06f, 0.58f, 0.566f, 0f),
            new Part("COL_Prop_O_B_pump1_pipe_2", 0.6f, 2.9f, 62.856f, 0.06f, 0.58f, 0.566f, 0f),
            new Part("COL_Prop_O_B_pump1_pipe_3", -0.42f, 2.9f, 62.856f, 0.06f, 0.58f, 0.566f, 0f),
            new Part("COL_Prop_O_B_pump1_pipe_5", 0.95f, 2.06f, 62.856f, 1.04f, 0.12f, 1.04f, 0f),
            new Part("COL_Prop_O_B_pump1_pipe_6", 0.35f, 3.27f, 62.856f, 0.06f, 0.3f, 0.06f, 0f),
            new Part("COL_Prop_O_B_pump1_pipe_7", 0.35f, 3.44f, 62.856f, 0.5f, 0.052f, 0.5f, 0f),
            new Part("COL_Prop_O_B_pump1_pipe_8", 0.11f, 3.25f, 63.756f, 0.22f, 0.6f, 0.45f, 0f),
            new Part("COL_Prop_O_B_pump1_pipe_10", 0.02f, 2.7f, 59.886f, 1.96f, 0.32f, 0.312f, 0f),
            new Part("COL_Prop_O_B_pump1_pipe_11", 0.06f, 2.7f, 59.886f, 0.06f, 0.46f, 0.449f, 0f),
            new Part("COL_Prop_O_B_pump1_pipe_12", 0.6f, 2.7f, 59.886f, 0.06f, 0.46f, 0.449f, 0f),
            new Part("COL_Prop_O_B_pump1_pipe_13", -0.42f, 2.7f, 59.886f, 0.06f, 0.46f, 0.449f, 0f),
            new Part("COL_Prop_O_B_pump1_pipe_15", 0.95f, 2.06f, 59.886f, 0.92f, 0.12f, 0.92f, 0f),
            new Part("COL_Prop_O_B_pump1_pipe_16", 0.35f, 3.01f, 59.886f, 0.06f, 0.3f, 0.06f, 0f),
            new Part("COL_Prop_O_B_pump1_pipe_17", 0.35f, 3.18f, 59.886f, 0.5f, 0.052f, 0.5f, 0f),
            new Part("COL_Wall_O_B_pump1_wallDetails_0", -8f, 4.7f, 56.18f, 2f, 1f, 0.36f, 0f),
            new Part("COL_Wall_O_B_pump1_wallDetails_1", -8f, 5.7f, 56.18f, 16f, 1f, 0.36f, 0f),
            new Part("COL_Wall_O_B_pump1_wallDetails_2", -8f, 5.7f, 65.82f, 16f, 1f, 0.36f, 0f),
            new Part("COL_Wall_O_B_pump1_wallDetails_3", -0.18f, 5.7f, 61f, 0.36f, 1f, 9.28f, 0f),
            new Part("COL_Wall_O_B_pump1_wallDetails_4", -15.82f, 5.7f, 61f, 0.36f, 1f, 9.28f, 0f),
            new Part("COL_Prop_O_B_pump1_pipeDetails_0", 0.23f, 3.32f, 63.756f, 0.03f, 0.24f, 0.234f, 0f),
            new Part("COL_Prop_O_B_pump1_pipeDetails_1", 0.23f, 3.12f, 60.786f, 0.03f, 0.24f, 0.234f, 0f),
            new Part("COL_Prop_O_B_ctrl_pipe_0", 20.02f, 2.9f, 63.156f, 1.96f, 0.44f, 0.428f, 0f),
            new Part("COL_Prop_O_B_ctrl_pipe_1", 20.06f, 2.9f, 63.156f, 0.06f, 0.58f, 0.566f, 0f),
            new Part("COL_Prop_O_B_ctrl_pipe_2", 20.6f, 2.9f, 63.156f, 0.06f, 0.58f, 0.566f, 0f),
            new Part("COL_Prop_O_B_ctrl_pipe_3", 19.58f, 2.9f, 63.156f, 0.06f, 0.58f, 0.566f, 0f),
            new Part("COL_Prop_O_B_ctrl_pipe_5", 20.95f, 2.06f, 63.156f, 1.04f, 0.12f, 1.04f, 0f),
            new Part("COL_Prop_O_B_ctrl_pipe_6", 20.35f, 3.27f, 63.156f, 0.06f, 0.3f, 0.06f, 0f),
            new Part("COL_Prop_O_B_ctrl_pipe_7", 20.35f, 3.44f, 63.156f, 0.5f, 0.052f, 0.5f, 0f),
            new Part("COL_Prop_O_B_ctrl_pipe_8", 20.11f, 3.25f, 64.056f, 0.22f, 0.6f, 0.45f, 0f),
            new Part("COL_Prop_O_B_ctrl_pipe_10", 20.02f, 2.7f, 60.506f, 1.96f, 0.32f, 0.312f, 0f),
            new Part("COL_Prop_O_B_ctrl_pipe_11", 20.06f, 2.7f, 60.507f, 0.06f, 0.46f, 0.449f, 0f),
            new Part("COL_Prop_O_B_ctrl_pipe_12", 20.6f, 2.7f, 60.507f, 0.06f, 0.46f, 0.449f, 0f),
            new Part("COL_Prop_O_B_ctrl_pipe_13", 19.58f, 2.7f, 60.507f, 0.06f, 0.46f, 0.449f, 0f),
            new Part("COL_Prop_O_B_ctrl_pipe_15", 20.95f, 2.06f, 60.506f, 0.92f, 0.12f, 0.92f, 0f),
            new Part("COL_Prop_O_B_ctrl_pipe_16", 20.35f, 3.01f, 60.506f, 0.06f, 0.3f, 0.06f, 0f),
            new Part("COL_Prop_O_B_ctrl_pipe_17", 20.35f, 3.18f, 60.506f, 0.5f, 0.052f, 0.5f, 0f),
            new Part("COL_Prop_O_B_ctrl_furniture_0_0", 7.251f, 2.75f, 65.25f, 1.4f, 0.05f, 0.7f, 0f),
            new Part("COL_Prop_O_B_ctrl_furniture_0_1", 7.701f, 2.36f, 65.25f, 0.45f, 0.72f, 0.65f, 0f),
            new Part("COL_Prop_O_B_ctrl_furniture_0_2", 6.591f, 2.36f, 65.25f, 0.04f, 0.72f, 0.65f, 0f),
            new Part("COL_Prop_O_B_ctrl_furniture_0_3", 7.001f, 2.95f, 65.4f, 0.45f, 0.35f, 0.35f, 0f),
            new Part("COL_Prop_O_B_ctrl_furniture_0_4", 7.151f, 2.23f, 64.78f, 0.418f, 0.45f, 0.44f, 0f),
            new Part("COL_Prop_O_B_ctrl_furniture_0_5", 7.151f, 2.7f, 64.58f, 0.45f, 0.5f, 0.06f, 0f),
            new Part("COL_Wall_O_B_ctrl_wallDetails_0", 13f, 4.6f, 57.18f, 2f, 0.8f, 0.36f, 0f),
            new Part("COL_Wall_O_B_ctrl_wallDetails_1", 13f, 6.4f, 57.18f, 14f, 2.8f, 0.36f, 0f),
            new Part("COL_Wall_O_B_ctrl_wallDetails_2", 13f, 6.4f, 65.82f, 14f, 2.8f, 0.36f, 0f),
            new Part("COL_Wall_O_B_ctrl_wallDetails_3", 19.82f, 6.4f, 61.5f, 0.36f, 2.8f, 8.28f, 0f),
            new Part("COL_Wall_O_B_ctrl_wallDetails_4", 6.18f, 6.4f, 61.5f, 0.36f, 2.8f, 8.28f, 0f),
            new Part("COL_Prop_O_B_ctrl_pipeDetails_0", 20.23f, 3.32f, 64.056f, 0.03f, 0.24f, 0.234f, 0f),
            new Part("COL_Prop_O_B_ctrl_pipeDetails_1", 20.23f, 3.12f, 61.406f, 0.03f, 0.24f, 0.234f, 0f),
            new Part("COL_Wall_O_B_boat_wallDetails_0", 68f, 3.15f, 52.15f, 2f, 0.6f, 0.3f, 0f),
            new Part("COL_Wall_O_B_boat_wallDetails_1", 68f, 3.625f, 52.15f, 12f, 0.35f, 0.3f, 0f),
            new Part("COL_Wall_O_B_boat_wallDetails_2", 68f, 3.25f, 61.85f, 12f, 0.4f, 0.3f, 0f),
            new Part("COL_Wall_O_B_boat_wallDetails_3", 73.357f, 1.444f, 62.2f, 0.199f, 0.2f, 0.2f, 0f),
            new Part("COL_Wall_O_B_boat_wallDetails_4", 72.873f, 1.496f, 62.2f, 0.199f, 0.2f, 0.2f, 0f),
            new Part("COL_Wall_O_B_boat_wallDetails_5", 72.388f, 1.462f, 62.2f, 0.201f, 0.2f, 0.2f, 0f),
            new Part("COL_Wall_O_B_boat_wallDetails_6", 71.903f, 1.442f, 62.2f, 0.2f, 0.2f, 0.2f, 0f),
            new Part("COL_Wall_O_B_boat_wallDetails_7", 71.417f, 1.485f, 62.2f, 0.199f, 0.2f, 0.2f, 0f),
            new Part("COL_Wall_O_B_boat_wallDetails_8", 68f, 3.625f, 61.85f, 12f, 0.35f, 0.3f, 0f),
            new Part("COL_Wall_O_B_boat_wallDetails_9", 73.85f, 3.625f, 57f, 0.3f, 0.35f, 9.4f, 0f),
            new Part("COL_Wall_O_B_boat_wallDetails_10", 62.15f, 3.625f, 57f, 0.3f, 0.35f, 9.4f, 0f),
            new Part("COL_Prop_O_B_tide_furniture_1_0", 78.624f, 2f, -30.75f, 2.2f, 0.8f, 0.7f, 0f),
            new Part("COL_Prop_O_B_tide_furniture_1_1", 78.624f, 2.48f, -30.75f, 2.2f, 0.185f, 0.545f, 0f),
            new Part("COL_Prop_O_B_tide_furniture_1_2", 78.624f, 2.75f, -30.5f, 2.2f, 0.55f, 0.2f, 0f),
            new Part("COL_Prop_O_B_tide_furniture_1_3", 79.024f, 1.83f, -31.28f, 0.418f, 0.45f, 0.44f, 0f),
            new Part("COL_Prop_O_B_tide_furniture_4_0", 83.25f, 2f, -32.544f, 2.2f, 0.8f, 0.7f, 90f),
            new Part("COL_Prop_O_B_tide_furniture_4_1", 83.25f, 2.48f, -32.544f, 2.2f, 0.185f, 0.545f, 90f),
            new Part("COL_Prop_O_B_tide_furniture_4_2", 83.5f, 2.75f, -32.544f, 2.2f, 0.55f, 0.2f, 90f),
            new Part("COL_Prop_O_B_tide_furniture_4_3", 82.72f, 1.83f, -32.944f, 0.418f, 0.45f, 0.44f, 90f),
            new Part("COL_Prop_O_B_tide_furniture_5_0", 83.25f, 2.35f, -34.795f, 1.4f, 0.05f, 0.7f, 90f),
            new Part("COL_Prop_O_B_tide_furniture_5_1", 83.25f, 1.96f, -35.245f, 0.45f, 0.72f, 0.65f, 90f),
            new Part("COL_Prop_O_B_tide_furniture_5_2", 83.25f, 1.96f, -34.135f, 0.04f, 0.72f, 0.65f, 90f),
            new Part("COL_Prop_O_B_tide_furniture_5_3", 83.4f, 2.55f, -34.545f, 0.45f, 0.35f, 0.35f, 90f),
            new Part("COL_Prop_O_B_tide_furniture_5_4", 82.78f, 1.83f, -34.695f, 0.418f, 0.45f, 0.44f, 90f),
            new Part("COL_Prop_O_B_tide_furniture_5_5", 82.58f, 2.3f, -34.695f, 0.45f, 0.5f, 0.06f, 90f),
            new Part("COL_Wall_O_B_tide_wallDetails_0", 80f, 4.45f, -37.82f, 8f, 0.5f, 0.36f, 0f),
            new Part("COL_Wall_O_B_tide_wallDetails_1", 80f, 4.45f, -30.18f, 8f, 0.5f, 0.36f, 0f),
            new Part("COL_Wall_O_B_tide_wallDetails_2", 83.82f, 4.45f, -34f, 0.36f, 0.5f, 7.28f, 0f),
            new Part("COL_Wall_O_B_tide_wallDetails_3", 76.18f, 4f, -34f, 0.36f, 0.4f, 2f, 0f),
            new Part("COL_Wall_O_B_tide_wallDetails_4", 76.18f, 4.45f, -34f, 0.36f, 0.5f, 7.28f, 0f),
            new Part("COL_Wall_O_B_cabin_wallDetails_0", 38f, 3.425f, -62.85f, 6f, 0.55f, 0.3f, 0f),
            new Part("COL_Wall_O_B_cabin_wallDetails_1", 38f, 3.025f, -58.15f, 2f, 0.25f, 0.3f, 0f),
            new Part("COL_Wall_O_B_cabin_wallDetails_2", 38f, 3.425f, -58.15f, 6f, 0.55f, 0.3f, 0f),
            new Part("COL_Wall_O_B_cabin_wallDetails_3", 40.85f, 3.425f, -60.5f, 0.3f, 0.55f, 4.4f, 0f),
            new Part("COL_Wall_O_B_cabin_wallDetails_4", 35.15f, 3.425f, -60.5f, 0.3f, 0.55f, 4.4f, 0f),
            new Part("COL_Prop_O_B_vault_furniture_0_0", 62.007f, -0.897f, 8.98f, 0.439f, 0.34f, 0.352f, -23.331f),
            new Part("COL_Prop_O_B_vault_furniture_0_1", 61.856f, -0.839f, 8.845f, 0.76f, 0.624f, 0.552f, -45.241f),
            new Part("COL_Prop_O_B_vault_furniture_0_2", 62.222f, -0.864f, 9.223f, 0.654f, 0.57f, 0.471f, -37.053f),
            new Part("COL_Prop_O_B_vault_furniture_0_3", 62.354f, -0.817f, 8.976f, 0.83f, 0.585f, 0.588f, -112.248f),
            new Part("COL_Prop_O_B_vault_furniture_0_4", 62.865f, -0.888f, 9.188f, 0.512f, 0.416f, 0.373f, -23.474f),
            new Part("COL_Prop_O_B_vault_furniture_0_5", 62.81f, -0.796f, 8.931f, 0.964f, 0.767f, 0.693f, -152.16f),
            new Part("COL_Prop_O_B_vault_furniture_0_6", 62.243f, -0.804f, 9.005f, 0.946f, 0.799f, 0.673f, -66.87f),
            new Part("COL_Prop_O_B_vault_furniture_0_7", 62.788f, -0.69f, 8.86f, 0.9f, 0.6f, 0.6f, 0f),
            new Part("COL_Prop_O_B_vault_furniture_3_0", 70.155f, -0.839f, 6.854f, 0.713f, 0.519f, 0.545f, -52.569f),
            new Part("COL_Prop_O_B_vault_furniture_3_1", 70.057f, -0.896f, 6.689f, 0.434f, 0.296f, 0.337f, -57.915f),
            new Part("COL_Prop_O_B_vault_furniture_3_2", 70.236f, -0.856f, 7.492f, 0.672f, 0.545f, 0.484f, 65.243f),
            new Part("COL_Prop_O_B_vault_furniture_3_3", 69.771f, -0.86f, 8.111f, 0.619f, 0.439f, 0.453f, 31.198f),
            new Part("COL_Prop_O_B_vault_furniture_3_4", 70.022f, -0.914f, 7.458f, 0.377f, 0.299f, 0.269f, 18.06f),
            new Part("COL_Prop_O_B_vault_furniture_3_5", 70.142f, -0.826f, 6.856f, 0.804f, 0.632f, 0.604f, 52.936f),
            new Part("COL_Prop_O_B_vault_furniture_3_6", 70.196f, -0.807f, 7.146f, 0.98f, 0.896f, 0.724f, -83.973f),
            new Part("COL_Prop_O_B_vault_furniture_3_7", 69.86f, -0.69f, 7.186f, 0.9f, 0.6f, 0.6f, 90f),
            new Part("COL_Prop_O_B_vault_furniture_5_0", 62.907f, -0.812f, 0.782f, 0.903f, 0.768f, 0.638f, 147.428f),
            new Part("COL_Prop_O_B_vault_furniture_5_1", 63.258f, -0.874f, 1.017f, 0.594f, 0.515f, 0.421f, 132.239f),
            new Part("COL_Prop_O_B_vault_furniture_5_2", 63.192f, -0.856f, 1.24f, 0.611f, 0.377f, 0.447f, 96.847f),
            new Part("COL_Prop_O_B_vault_furniture_5_3", 62.295f, -0.872f, 0.771f, 0.579f, 0.506f, 0.395f, 87.554f),
            new Part("COL_Prop_O_B_vault_furniture_5_4", 63.206f, -0.817f, 0.857f, 0.913f, 0.818f, 0.679f, 178.184f),
            new Part("COL_Prop_O_B_vault_furniture_5_5", 62.41f, -0.796f, 1.102f, 1.004f, 0.899f, 0.713f, 137.223f),
            new Part("COL_Prop_O_B_vault_furniture_5_6", 62.591f, -0.824f, 1.256f, 0.818f, 0.702f, 0.555f, 88.946f),
            new Part("COL_Prop_O_B_vault_furniture_5_7", 62.457f, -0.69f, 1.14f, 0.9f, 0.6f, 0.6f, -180f),
            new Part("COL_Prop_O_B_vault_furniture_7_0", 68.136f, -0.817f, 0.873f, 0.853f, 0.672f, 0.591f, 9.924f),
            new Part("COL_Prop_O_B_vault_furniture_7_1", 67.61f, -0.89f, 0.901f, 0.5f, 0.402f, 0.368f, 150.184f),
            new Part("COL_Prop_O_B_vault_furniture_7_2", 68.329f, -0.835f, 1.142f, 0.801f, 0.727f, 0.566f, 52.151f),
            new Part("COL_Prop_O_B_vault_furniture_7_3", 67.741f, -0.842f, 1.022f, 0.741f, 0.601f, 0.519f, 133.986f),
            new Part("COL_Prop_O_B_vault_furniture_7_4", 69.04f, -0.842f, 0.868f, 0.758f, 0.649f, 0.545f, 6.457f),
            new Part("COL_Prop_O_B_vault_furniture_7_5", 67.692f, -0.877f, 0.815f, 0.577f, 0.491f, 0.417f, 130.474f),
            new Part("COL_Prop_O_B_vault_furniture_7_6", 68.818f, -0.826f, 0.884f, 0.853f, 0.746f, 0.637f, 170.598f),
            new Part("COL_Prop_O_B_vault_furniture_7_7", 68.157f, -0.69f, 1.14f, 0.9f, 0.6f, 0.6f, -180f),
            new Part("COL_Prop_O_bollard_0_0", -88f, 0.775f, -39.4f, 0.54f, 0.05f, 0.54f, 0f),
            new Part("COL_Prop_O_bollard_0_1", -88f, 0.99f, -39.4f, 0.368f, 0.38f, 0.368f, 0f),
            new Part("COL_Prop_O_bollard_0_2", -88f, 1.255f, -39.4f, 0.42f, 0.15f, 0.42f, 0f),
            new Part("COL_Prop_O_bollard_1_0", -82f, 0.775f, -39.4f, 0.54f, 0.05f, 0.54f, 0f),
            new Part("COL_Prop_O_bollard_1_1", -82f, 0.99f, -39.4f, 0.368f, 0.38f, 0.368f, 0f),
            new Part("COL_Prop_O_bollard_1_2", -82f, 1.255f, -39.4f, 0.42f, 0.15f, 0.42f, 0f),
            new Part("COL_Prop_O_bollard_2_0", -76f, 0.775f, -39.4f, 0.54f, 0.05f, 0.54f, 0f),
            new Part("COL_Prop_O_bollard_2_1", -76f, 0.99f, -39.4f, 0.368f, 0.38f, 0.368f, 0f),
            new Part("COL_Prop_O_bollard_2_2", -76f, 1.255f, -39.4f, 0.42f, 0.15f, 0.42f, 0f),
            new Part("COL_Prop_O_bollard_3_0", -70f, 0.775f, -39.4f, 0.54f, 0.05f, 0.54f, 0f),
            new Part("COL_Prop_O_bollard_3_1", -70f, 0.99f, -39.4f, 0.368f, 0.38f, 0.368f, 0f),
            new Part("COL_Prop_O_bollard_3_2", -70f, 1.255f, -39.4f, 0.42f, 0.15f, 0.42f, 0f),
            new Part("COL_Prop_O_bollard_4_0", -64f, 0.775f, -39.4f, 0.54f, 0.05f, 0.54f, 0f),
            new Part("COL_Prop_O_bollard_4_1", -64f, 0.99f, -39.4f, 0.368f, 0.38f, 0.368f, 0f),
            new Part("COL_Prop_O_bollard_4_2", -64f, 1.255f, -39.4f, 0.42f, 0.15f, 0.42f, 0f),
            new Part("COL_Prop_O_bollard_5_0", -58f, 0.775f, -39.4f, 0.54f, 0.05f, 0.54f, 0f),
            new Part("COL_Prop_O_bollard_5_1", -58f, 0.99f, -39.4f, 0.368f, 0.38f, 0.368f, 0f),
            new Part("COL_Prop_O_bollard_5_2", -58f, 1.255f, -39.4f, 0.42f, 0.15f, 0.42f, 0f),
            new Part("COL_Prop_O_bollard_6_0", -46f, 0.775f, -39.4f, 0.54f, 0.05f, 0.54f, 0f),
            new Part("COL_Prop_O_bollard_6_1", -46f, 0.99f, -39.4f, 0.368f, 0.38f, 0.368f, 0f),
            new Part("COL_Prop_O_bollard_6_2", -46f, 1.255f, -39.4f, 0.42f, 0.15f, 0.42f, 0f),
            new Part("COL_Prop_O_bollard_7_0", -34f, 0.775f, -39.4f, 0.54f, 0.05f, 0.54f, 0f),
            new Part("COL_Prop_O_bollard_7_1", -34f, 0.99f, -39.4f, 0.368f, 0.38f, 0.368f, 0f),
            new Part("COL_Prop_O_bollard_7_2", -34f, 1.255f, -39.4f, 0.42f, 0.15f, 0.42f, 0f),
            new Part("COL_Prop_O_driftwood_0", -25.593f, 0.637f, -19.462f, 2.094f, 0.437f, 0.655f, -10.027f),
            new Part("COL_Prop_O_lobsterTrap_0", 80.635f, -0.717f, 23.686f, 2.599f, 0.349f, 0.358f, -132.525f),
            new Part("COL_Prop_O_lobsterTrap_3", 31.367f, -0.721f, -29.836f, 2.599f, 0.349f, 0.358f, -18.163f),
            new Part("COL_Prop_O_lobsterTrap_4", -1.577f, -0.689f, -32.515f, 2.599f, 0.349f, 0.358f, -334.264f),
            new Part("COL_Prop_O_lobsterTrap_8", -68.322f, -0.784f, -48.553f, 2.599f, 0.349f, 0.358f, -304.928f),
            new Part("COL_Prop_O_lobsterTrap_9", -74.656f, -0.792f, -55.323f, 2.599f, 0.349f, 0.358f, -211.822f),
            new Part("COL_Prop_O_pallet_0", 39.454f, 0.879f, 57.875f, 1.2f, 0.158f, 1f, -140.26f),
            new Part("COL_Prop_O_pallet_1", 45.784f, 1.679f, -20.483f, 1.2f, 0.158f, 1f, -166.502f),
            new Part("COL_Prop_O_pallet_3", -75.822f, 0.829f, -33.837f, 1.2f, 0.158f, 1f, -111.211f),
            new Part("COL_Prop_O_pallet_4", -54.729f, 0.829f, -34.822f, 1.2f, 0.158f, 1f, -342.228f),
            new Part("COL_Prop_O_rock2_1", 72.737f, 0.515f, -40.597f, 1.331f, 0.552f, 2.295f, -109.893f),
            new Part("COL_Prop_O_tire_0", -71.446f, 0.833f, -14.466f, 0.756f, 0.166f, 0.756f, -219.099f),
            new Part("COL_Prop_O_tire_2", 39.218f, 1.683f, -23.779f, 0.756f, 0.166f, 0.756f, -136.135f),
            new Part("COL_Prop_O_tire_4", 8.7f, -0.846f, -31.831f, 0.756f, 0.166f, 0.756f, -359.245f),
        };

        internal static void RestoreMissingParts(Transform world)
        {
            Transform collision = world.Find("Collision");
            Transform objects = collision == null ? null : collision.Find("COL_Objects");
            if (objects == null) return;
            Transform holder = objects;
            if (!objects.gameObject.activeSelf)
            {
                // 作者分组关闭时，补件挂在可独立启用的同级分组下。
                holder = collision.Find("COL_RestoredObjects");
                if (holder == null)
                {
                    holder = new GameObject("COL_RestoredObjects").transform;
                    holder.SetParent(collision, false);
                }
            }
            foreach (Part part in MissingParts)
            {
                Transform existing = holder.Find(part.Name);
                if (existing != null)
                {
                    BoxCollider solid = existing.GetComponent<BoxCollider>();
                    if (solid != null && solid.enabled && !solid.isTrigger && existing.gameObject.activeSelf) continue;
                    existing.gameObject.name += "_Inactive";
                }
                var node = new GameObject(part.Name).transform;
                node.SetParent(holder, false);
                node.localPosition = part.Center;
                node.localRotation = Quaternion.Euler(0f, part.Yaw, 0f);
                node.gameObject.AddComponent<BoxCollider>().size = part.Size;
            }
            Transform fit = collision.Find("COL_Fit");
            if (fit == null) return;
            AlignRamp(fit, "COL_Wall_Fit_Flight0_Ramp", -0.77f, 0.75f);
            AlignRamp(fit, "COL_Wall_Fit_Flight1_Ramp", -0.77f, 0.75f);
            AlignRamp(fit, "COL_Prop_Fit_MouthRamp", 0.92f, 1.6f);
            AlignRamp(fit, "COL_Wall_Fit_StoopRamp", -0.88f, 1.6f);
        }

        /// <summary>旧包的凸体坡顶低 8 厘米。保持坡脚不动，只拉伸这件碰撞的高度，补齐低帧上岸时会顶住的台差。</summary>
        private static void AlignRamp(Transform fit, string name, float foot, float top)
        {
            Transform ramp = fit.Find(name);
            MeshCollider collider = ramp != null ? ramp.GetComponent<MeshCollider>() : null;
            if (collider == null || collider.sharedMesh == null) return;
            // 作者工程把顶点直接写在 COL_Fit 的局部坐标里。可读包围盒，无需给碰撞网格保留 CPU 顶点。
            float height = collider.sharedMesh.bounds.max.y;
            if (Mathf.Abs(top - height - 0.08f) > 0.001f) return;
            float scale = (top - foot) / (height - foot);
            ramp.localScale = new Vector3(1f, scale, 1f);
            ramp.localPosition = new Vector3(0f, foot * (1f - scale), 0f);
        }
    }
}
