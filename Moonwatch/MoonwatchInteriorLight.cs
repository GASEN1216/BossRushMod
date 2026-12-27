using System;
using Duckov.Utilities;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace BossRush
{
    /// <summary>
    /// 副图和停电时的光：一个本场景私有的官方 LightControl，压掉主图的太阳、按层给环境光，不碰全局配置和别的 Volume。
    /// 场景材质吃的就是官方光照，这里的环境光一变，墙、地、人和箱子一起变。人防里环境光是零，只有手电和身边一点点光，看得清自己站在哪。
    /// 手电是投影的聚光灯：扫过箱子会拖出影子，照到墙为止，不透到隔壁去。
    /// </summary>
    internal sealed class MoonwatchInteriorLight : IDisposable
    {
        private struct Mood
        {
            internal Color Sky, Equator, Ground;

            internal Mood(float r, float g, float b, float level)
            {
                // 天光、侧光、地面反光三个方向的底色取自官方室内实验室，各层只改冷暖和明暗。
                Sky = new Color(.161f * r, .183f * g, .217f * b) * level;
                Equator = new Color(.368f * r, .314f * g, .276f * b) * level;
                Ground = new Color(.340f * r, .289f * g, .271f * b) * level;
            }

            internal static Mood Mix(Mood a, Mood b, float t)
            {
                a.Sky = Color.Lerp(a.Sky, b.Sky, t);
                a.Equator = Color.Lerp(a.Equator, b.Equator, t);
                a.Ground = Color.Lerp(a.Ground, b.Ground, t);
                return a;
            }
        }

        private const float FadeSeconds = .7f, CutSeconds = .06f;
        private static readonly Mood Alarm = new Mood(1.16f, .84f, .80f, 1.35f);
        private const float BeamReach = 15f, BeamAngle = 70f, BeamHeight = 1.25f, BreathRadius = 3.4f;
        /// <summary>手电举得比头高、往下压一点：低着打，光贴着地面擦过去，前头几步反而是黑的。</summary>
        private const float TorchHeight = 2.5f, TorchDip = .31f, TorchPower = 150f;
        private readonly Transform root;
        private readonly MoonwatchWorld world;
        private Volume room, grade;
        private VolumeProfile roomProfile, gradeProfile;
        private SodaCraft.LightControl light;
        private Mood now, from, wanted;
        private float target, mixed = 1f, seconds;
        private string shown;
        private bool dimmed, lit, alarmed;
        private Light torch;
        private MoonwatchGlow breath;
        private float beam = BeamReach;

        internal MoonwatchInteriorLight(MoonwatchWorld owner)
        {
            world = owner;
            root = owner.Root.transform;
        }

        /// <summary>各层的底光，对着官方室内实验室的明暗分布核过。灯池之间要能看清地面和墙，又不能把灯池冲淡；人防是零。</summary>
        private static Mood Pick(string region, bool powered)
        {
            switch (region)
            {
                case "tunnel": return new Mood(.84f, 1.02f, 1.08f, 2f);
                case "G": return new Mood(.98f, 1f, 1.02f, powered ? 2f : 2.3f);
                case "T": return new Mood(.96f, 1f, 1f, powered ? 2f : 2.5f);
                case "D": return new Mood(.86f, 1.02f, 1f, powered ? 2.1f : 2.5f);
                case "archive": return new Mood(1.04f, 1f, .90f, 2.4f);
                case "observatory": return new Mood(.88f, 1f, 1.16f, 3.2f);
                case "obs2": return new Mood(.84f, 1f, 1.14f, 2.7f);
                case "obs3": return new Mood(.80f, 1f, 1.14f, 2.4f);
                case "obs4": return new Mood(.74f, 1f, 1.08f, 4.4f);
                case "conveyor": return new Mood(1.08f, .98f, .84f, 2f);
                case "soundstage": return new Mood(1f, .97f, 1f, 3.2f);
                default: return new Mood(0f, 0f, 0f, 0f);
            }
        }

        /// <param name="dark">停电或放映中：主图的室内也压暗，留一点轮廓。主图的官方调色会把暗部再往下压，底光要比副图给得多。</param>
        /// <param name="cut">断电是一下子的事；进出放映厅是慢慢暗下去。</param>
        /// <param name="alarm">拉闸后红灯已经亮起来：还是暗，但要看得清人和地上的东西。</param>
        internal void Set(string region, bool dark, bool cut, bool powered, bool alarm)
        {
            bool inside = region != "main";
            world.SetRoomBlackout(inside || dark);
            if (!room && (!inside && !dark || !Build())) return;
            if (shown == region && dimmed == dark && lit == powered && alarmed == alarm) return;
            bool moved = shown != region && (inside || shown != null && shown != "main");
            shown = region;
            dimmed = dark;
            lit = powered;
            alarmed = alarm;
            target = inside || dark ? 1f : 0f;
            grade.weight = inside ? 1f : 0f;
            // 回主图时 Volume 直接退场，底色留着不动，免得淡出途中变色。
            if (target > 0f)
            {
                wanted = alarm ? Alarm : dark ? new Mood(.70f, .92f, 1.2f, inside ? .5f : 1.6f) : Pick(region, powered);
                // 底光还没盖上来（刚从副图回来，再走进放映厅）：直接用新颜色，不从上一层留下的底色滑过来
                from = room.weight > 0f ? now : wanted;
                mixed = 0f;
            }
            seconds = dark && cut && !alarm ? CutSeconds : FadeSeconds;
            if (!moved) return;
            // 换层在黑场里，一步到位。
            now = wanted;
            mixed = 1f;
            room.weight = target;
            Write();
        }

        /// <summary>每帧调用。没有渐变、也不在副图时直接返回。</summary>
        internal void Tick(CharacterMainControl player, float step)
        {
            if (room)
            {
                if (room.weight != target) room.weight = Mathf.MoveTowards(room.weight, target, step / seconds);
                if (mixed < 1f)
                {
                    mixed = Mathf.Min(1f, mixed + step / seconds);
                    now = Mood.Mix(from, wanted, mixed);
                    Write();
                }
            }
            bool inside = shown != null && shown != "main";
            Breathe(player, inside && shown == "air_raid");
            Shine(player, inside && player.FlashLight, step);
        }

        // 全黑里也要看得见自己：贴身一点点冷光，照不出三步以外。
        private void Breathe(CharacterMainControl player, bool on)
        {
            if (!on)
            {
                if (breath != null) breath.Hide();
                return;
            }
            Vector3 at = player.transform.position + Vector3.up * 1.7f;
            if (breath == null) breath = new MoonwatchGlow(world, root, "MoonwatchBreath", at, BreathRadius);
            breath.MoveTo(at);
            breath.Set(new Color(1.04f, 1.16f, 1.36f, 0f));
        }

        private void Shine(CharacterMainControl player, bool on, float step)
        {
            if (!on)
            {
                if (torch && torch.enabled) torch.enabled = false;
                return;
            }
            Vector3 aim = player.CurrentAimDirection;
            aim.y = 0f;
            if (aim.sqrMagnitude < .0001f) aim = player.transform.forward;
            aim.Normalize();
            Vector3 start = player.transform.position + Vector3.up * BeamHeight;
            RaycastHit hit;
            float reach = Physics.Raycast(start, aim, out hit, BeamReach, GameplayDataSettings.Layers.wallLayerMask, QueryTriggerInteraction.Ignore)
                ? Mathf.Clamp(hit.distance + 3f, 6f, BeamReach) : BeamReach;
            if (!torch)
            {
                var go = new GameObject("MoonwatchTorch");
                go.transform.SetParent(root, false);
                torch = go.AddComponent<Light>();
                torch.type = LightType.Spot;
                torch.spotAngle = BeamAngle;
                torch.innerSpotAngle = 8f;
                torch.color = new Color(1f, .955f, .86f);
                torch.intensity = TorchPower;
                torch.shadows = LightShadows.Soft;
                torch.shadowStrength = .92f;
                torch.shadowNearPlane = .3f;
                beam = reach;
            }
            // 照到墙就收住；一抬手从近墙甩到远处时光柱要跟得上，但不闪。
            beam = Mathf.Lerp(beam, reach, 1f - Mathf.Exp(-step * 14f));
            torch.range = beam;
            torch.transform.SetPositionAndRotation(player.transform.position + Vector3.up * TorchHeight + aim * .45f, Quaternion.LookRotation(aim + Vector3.down * TorchDip));
            if (!torch.enabled) torch.enabled = true;
        }

        private bool Build()
        {
            var camera = GameCamera.Instance != null ? GameCamera.Instance.renderCamera : null;
            if (!camera) return false;
            var data = camera.GetComponent<UniversalAdditionalCameraData>();
            int mask = data ? data.volumeLayerMask.value : 1;
            float priority = 1f;
            foreach (var volume in VolumeManager.instance.GetVolumes(mask))
                if (volume && volume.priority >= priority) priority = volume.priority + 1f;
            int layer = 0;
            for (int i = 0; i < 32; i++)
                if ((mask & 1 << i) != 0) { layer = i; break; }
            room = Create("MoonwatchInteriorLight", layer, priority, out roomProfile);
            light = roomProfile.Add<SodaCraft.LightControl>(false);
            light.enable.Override(true);
            light.sunIntensity.Override(0f);
            light.fowColor.Override(Color.black);
            // 全局调色会把纯黑抬成蓝色。只在副图还原黑位，不改全局配置和主图停电时的调色。
            grade = Create("MoonwatchInteriorGrade", layer, priority, out gradeProfile);
            gradeProfile.Add<LiftGammaGain>(false).lift.Override(new Vector4(1f, 1f, 1f, 0f));
            gradeProfile.Add<ColorLookup>(false).contribution.Override(0f);
            return true;
        }

        private Volume Create(string name, int layer, float priority, out VolumeProfile profile)
        {
            var go = new GameObject(name) { layer = layer };
            go.transform.SetParent(root, false);
            var volume = go.AddComponent<Volume>();
            volume.priority = priority;
            volume.isGlobal = true;
            volume.weight = 0f;
            volume.sharedProfile = profile = ScriptableObject.CreateInstance<VolumeProfile>();
            return volume;
        }

        private void Write()
        {
            light.skyColor.Override(now.Sky);
            light.equatorColor.Override(now.Equator);
            light.groundColor.Override(now.Ground);
            // 枪口、爆炸这类跟着环境走的官方小灯，按这层的明暗压一压。
            light.SodaLightTint.Override(Color.white * Mathf.Clamp01(now.Equator.maxColorComponent / .33f));
        }

        /// <summary>只读诊断：隔离实机用文字核对。</summary>
        internal string Describe()
        {
            return "region=" + (shown ?? "-") + " weight=" + (room ? room.weight : 0f) + "/" + target + " equator=" + now.Equator.ToString("F3") +
                " torch=" + (torch && torch.enabled ? torch.range.ToString("F1") : "off") + " breath=" + (breath != null && breath.Shown);
        }

        public void Dispose()
        {
            if (torch) Object.Destroy(torch.gameObject);
            if (breath != null) breath.Dispose();
            breath = null;
            Drop(grade, gradeProfile);
            Drop(room, roomProfile);
            room = grade = null;
        }

        private static void Drop(Volume volume, VolumeProfile profile)
        {
            if (volume)
            {
                volume.weight = 0f;
                volume.enabled = false;
                volume.sharedProfile = null;
                Object.Destroy(volume.gameObject);
            }
            if (!profile) return;
            foreach (var component in profile.components) Object.Destroy(component);
            Object.Destroy(profile);
        }
    }
}
