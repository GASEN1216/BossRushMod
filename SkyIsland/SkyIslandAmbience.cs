using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace BossRush
{
    /// <summary>COMPAT：地图会话独占的空间音效与装置反馈；集中距离调度，不控制碰撞或剧情。
    /// 背景音乐走 BossBgmCoordinator 的场景常驻层（sceneTracks.SkyIsland），只在登云码头循环；本类按会话与所在岛获取、释放租约。</summary>
    internal sealed class SkyIslandAmbience : IDisposable
    {
        private sealed class Device
        {
            internal GameObject Root;
            internal Transform Rotor;
            internal Light Light;
            /// <summary>发声体上的官方 AudioObject：发声体被别处先销毁时仍能停掉它手里的 FMOD 事件（见 Stop）。</summary>
            internal Duckov.AudioObject Audio;
            internal int Flag;
            internal bool Near, Looping, FrogChorus, Endless;
            internal string Ambient;
            internal float NextSound, Phase;
            internal float Speed;
        }

        private readonly List<Device> devices = new List<Device>();
        private readonly string soundDirectory;
        /// <summary>装置上那几道流动的光（观感包的共享材质，只借用）。</summary>
        private readonly Material flow;
        private int flags = -1;
        private SkyIslandStoryData appliedStory;
        private bool frogsHome;
        private float nextDistanceCheck;
        private bool disposed, audioWarning, musicOn;
        private Vector3 playerPosition;
        private readonly GameObject bgmOwner;

        internal SkyIslandAmbience(GameObject root)
        {
            if (root == null) throw new ArgumentNullException("root");
            try
            {
                soundDirectory = Path.Combine(ModBehaviour.GetModPath(), "Assets", "Sounds", "SkyIsland");
                flow = new SkyIslandKit(root.transform).Paint("flow");
                // 官方音效入口及其 owner 的停止方法经 BossRushOfficialAudio 反射（正式构建不引用 FMOD），不持有全局音源。
                Add(root, "POI_B", 0, new Color(1f, .82f, .50f), "wind_chimes.wav", 5f);
                Add(root, "Search_D", (int)SkyIslandStoryFlag.WindBeacon, new Color(.45f, .90f, .78f), "island_wind.wav", 48f);
                Add(root, "Search_G", (int)SkyIslandStoryFlag.StarLamp, new Color(.62f, .90f, 1f), null, 15f);
                Add(root, "Search_S4", (int)SkyIslandStoryFlag.Telescope, new Color(.80f, .68f, 1f), null, 9f);
                Add(root, "Search_C", (int)SkyIslandStoryFlag.PlantingDelivered, new Color(.98f, .70f, .52f), null, 65f);
                Add(root, "Search_H", (int)SkyIslandStoryFlag.Ending, new Color(1f, .88f, .57f), null, 6f);
                AddFrogPool(root);
                // 六道瀑布和梯田的筒车：走近了听得见水。位置取自观感包的造形脚本（falls.py 的 SITES、waterwheel.py 的轴心）。
                AddWater(root, "B", new Vector3(-33f, 5f, -147f), "waterfall.wav");
                AddWater(root, "C", new Vector3(-203f, 10f, -137f), "waterfall.wav");
                AddWater(root, "D", new Vector3(-186f, 16f, 15f), "waterfall.wav");
                AddWater(root, "F", new Vector3(148f, 15f, -122.5f), "waterfall.wav");
                AddWater(root, "H", new Vector3(44f, 26f, 174f), "waterfall.wav");
                AddWater(root, "S1", new Vector3(-299f, 7f, -124.5f), "waterfall.wav");
                AddWater(root, "Wheel", new Vector3(-199.2f, 12f, -73.5f), "wheel_water.wav");
                // 场景常驻 BGM：登岛（落在登云码头）即起播并循环，Boss 曲结束后由协调器接回；没配曲目或文件缺失时什么也不做。
                // 只在码头放（owner 2026-10-01：一直放太吵），离开码头由 SetDockMusic 释放，回到码头再接上。
                bgmOwner = root;
                musicOn = true;
                BossBgmCoordinator.AcquireSceneBgm(BossBgmScenes.SkyIsland, bgmOwner);
            }
            catch { Dispose(); throw; }
        }

        /// <summary>
        /// 背景音乐只在登云码头放：<paramref name="onDock"/> 由会话按「脚下那块地」给（走在桥上保持上一个岛，不会来回跳）。
        /// 只在状态变化时动租约；离开码头时官方停曲，Boss 曲停下后也不会再把场景曲接回来（租约已经不在）。
        /// </summary>
        internal void SetDockMusic(bool onDock)
        {
            if (disposed || onDock == musicOn) return;
            musicOn = onDock;
            if (onDock) BossBgmCoordinator.AcquireSceneBgm(BossBgmScenes.SkyIsland, bgmOwner);
            else BossBgmCoordinator.ReleaseSceneBgm(bgmOwner);
        }

        /// <summary>只有一个无灯、无碰撞的池边发声体；夜里修复繁育水域后，近处才会发声。</summary>
        private void AddFrogPool(GameObject map)
        {
            Transform anchor = map.transform.Find("Search_S1");
            if (anchor == null)
            {
                Debug.LogWarning("[SkyIsland] 蛙鸣池标记缺失，蛙声无法定位");
                return;
            }
            var owned = new GameObject("SkyIslandFrogChorus");
            owned.transform.SetParent(map.transform, false);
            owned.transform.position = anchor.position + Vector3.up * .4f;
            owned.SetActive(false);
            devices.Add(new Device { Root = owned, FrogChorus = true, Ambient = "frog_chorus.wav",
                NextSound = Time.time + 2f, Phase = 5f });
        }

        /// <summary>一处水声：无灯、无碰撞的发声体，走近了循环，走开就停。</summary>
        private void AddWater(GameObject map, string name, Vector3 at, string file)
        {
            var owned = new GameObject("SkyIslandWater_" + name);
            owned.transform.SetParent(map.transform, false);
            owned.transform.position = at;
            owned.SetActive(false);
            devices.Add(new Device { Root = owned, Ambient = file, Endless = true, NextSound = Time.time + 1f });
        }

        internal void ApplyStory(SkyIslandStoryData data)
        {
            if (disposed || data == null || ReferenceEquals(appliedStory, data)) return;
            appliedStory = data;
            frogsHome = SkyIslandMosquitoRules.FrogsComplete(data);
            ApplyStoryFlags(data.flags);
            // 蛙卵写在 discoveredNotes，不翻剧情 flags；下一次距离采样仍须更新声场。
            nextDistanceCheck = 0f;
        }

        private void Add(GameObject map, string marker, int required, Color color, string ambient, float speed)
        {
            Transform anchor = map.transform.Find(marker);
            if (anchor == null) return;
            GameObject owned = new GameObject("SkyIslandAmbience_" + marker);
            owned.transform.SetParent(map.transform, false);
            owned.transform.position = anchor.position + Vector3.up * 3.2f;
            GameObject rotor = new GameObject("MovingLightFilaments");
            rotor.transform.SetParent(owned.transform, false);
            var device = new Device { Root = owned, Rotor = rotor.transform, Flag = required,
                Ambient = ambient, Speed = speed, Phase = devices.Count * 1.37f, NextSound = Time.time + 2 + devices.Count };
            // 构造后立刻登记，后续任何表现装配抛错都能由 Dispose 回收半成品。
            devices.Add(device);
            device.Light = owned.AddComponent<Light>();
            device.Light.type = LightType.Point;
            device.Light.shadows = LightShadows.None;
            device.Light.range = required == (int)SkyIslandStoryFlag.Ending ? 20f : 12f;
            device.Light.color = color;
            device.Light.intensity = 0;
            // 装置修好之后，头顶上有几道光绕着它慢慢走：风的装置是三道往外甩开的旋臂，灯和钟是互相错着的几道环。
            // 没有 collider，不会改变合并场景网格、寻路或射线命中。
            if (required == (int)SkyIslandStoryFlag.WindBeacon || required == (int)SkyIslandStoryFlag.PlantingDelivered)
            {
                for (int i = 0; i < 3; i++) Arc(rotor.transform, color, .35f, 1.85f, i * 120f, 205f, Vector3.zero);
            }
            else
            {
                float size = required == (int)SkyIslandStoryFlag.Ending ? 1.5f : required == (int)SkyIslandStoryFlag.StarLamp ? 1.25f : 1f;
                Arc(rotor.transform, color, 1.35f * size, 1.35f * size, 0f, 250f, new Vector3(16f, 0f, 0f));
                Arc(rotor.transform, color, 1.05f * size, 1.05f * size, 150f, 235f, new Vector3(-38f, 0f, 24f));
                if (required != 0) Arc(rotor.transform, color, .75f * size, .75f * size, 280f, 220f, new Vector3(58f, 0f, -20f));
            }
            owned.SetActive(false);
        }

        /// <summary>
        /// 一道绕着装置走的光：从 <paramref name="start"/> 度起扫过 <paramref name="sweep"/> 度，半径从 <paramref name="inner"/> 走到 <paramref name="outer"/>，
        /// 两头收细淡出；整道弧按 <paramref name="tilt"/> 歪着放。几股细丝在光带里自己扭着往前流（观感包 flow）。
        /// </summary>
        private void Arc(Transform parent, Color color, float inner, float outer, float start, float sweep, Vector3 tilt)
        {
            const int points = 40;
            GameObject child = new GameObject("LightFilament");
            child.transform.SetParent(parent, false);
            child.transform.localRotation = Quaternion.Euler(tilt);
            LineRenderer line = child.AddComponent<LineRenderer>();
            line.sharedMaterial = flow;
            line.textureMode = LineTextureMode.Tile;
            line.useWorldSpace = false;
            line.loop = false;
            line.numCornerVertices = 2;
            line.positionCount = points;
            for (int i = 0; i < points; i++)
            {
                float t = i / (points - 1f);
                float angle = (start + sweep * t) * Mathf.Deg2Rad;
                float radius = Mathf.Lerp(inner, outer, t);
                line.SetPosition(i, new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(t * Mathf.PI * 2f) * .10f, Mathf.Sin(angle) * radius));
            }
            line.widthCurve = new AnimationCurve(new Keyframe(0f, .25f), new Keyframe(.35f, 1f), new Keyframe(.7f, .9f), new Keyframe(1f, .2f));
            line.widthMultiplier = .46f;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            SkyIslandBossRigs.SoftEnds(line, new Color(color.r, color.g, color.b, .9f), .3f);
        }

        internal void ApplyStoryFlags(int value)
        {
            if (disposed || flags == value) return;
            int added = flags < 0 ? 0 : value & ~flags;
            flags = value;
            foreach (Device device in devices)
            {
                UpdateDistance(device);
                // 重访只恢复世界状态，不能把旧存档当作一次新的装置完成事件。
                if (device.Near && device.Flag != 0 && (added & device.Flag) != 0)
                    Play(device, device.Flag == (int)SkyIslandStoryFlag.Ending ? "homecoming_bell.wav" : "device_awake.wav", false);
            }
        }

        internal void Tick(Vector3 position)
        {
            if (disposed) return;
            playerPosition = position;
            bool checkDistance = Time.time >= nextDistanceCheck;
            if (checkDistance) nextDistanceCheck = Time.time + .25f;
            foreach (Device device in devices)
            {
                // 发声体被别处先销毁：循环风声不会随 GameObject 停（见 Stop），这里补停一次，不等离岛。
                if (device.Root == null) { if (device.Looping) Stop(device); continue; }
                if (checkDistance) UpdateDistance(device);
                if (!device.Near) continue;
                if (device.Rotor != null)
                    device.Rotor.localRotation = Quaternion.Euler(0, Time.time * device.Speed, Mathf.Sin(Time.time * .7f + device.Phase) * 6f);
                if (device.Light != null)
                    device.Light.intensity = 1.2f + Mathf.Sin(Time.time * 1.5f + device.Phase) * .18f;
                if (device.Ambient == null || Time.time < device.NextSound || device.Looping) continue;
                bool loop = device.Endless || device.Ambient == "island_wind.wav";
                device.Looping = Play(device, device.Ambient, loop) && loop;
                device.NextSound = Time.time + (loop ? 10 : 13 + device.Phase);
            }
        }

        private void UpdateDistance(Device device)
        {
            if (device.Root == null) return;
            bool enabled = device.FrogChorus
                ? frogsHome && SkyIslandNight.IsNight(SkyIslandLighting.ClockHours())
                : device.Flag == 0 || (flags >= 0 && (flags & device.Flag) != 0);
            // 进入 38m、离开 44m 的滞回防止区域边沿反复启停；只影响本类装饰对象。
            float radius = device.Near ? 44f : 38f;
            bool near = enabled && (device.Root.transform.position - playerPosition).sqrMagnitude <= radius * radius;
            if (device.Near == near) return;
            if (!near) Stop(device);
            device.Near = near;
            device.Root.SetActive(near);
        }

        private bool Play(Device device, string file, bool loop)
        {
            try
            {
                if (!BossRushOfficialAudio.HasPostCustomSfx || !BossRushOfficialAudio.HasStopAll) throw new InvalidOperationException("官方空间音效生命周期入口缺失");
                string path = Path.Combine(soundDirectory, file);
                if (!File.Exists(path)) throw new FileNotFoundException("天空岛音效未部署", file);
                object instance;
                Exception error;
                if (!BossRushOfficialAudio.TryPostCustomSfx(path, device.Root, loop, out instance, out error)) throw error;
                bool posted = instance != null;
                // 官方 PostCustomSFX 经 AudioObject.GetOrCreate 把事件挂在发声体的组件上；趁它活着记住引用。
                if (posted && (object)device.Audio == null) device.Audio = device.Root.GetComponent<Duckov.AudioObject>();
                return posted;
            }
            catch (Exception e)
            {
                if (!audioWarning) { audioWarning = true; ModBehaviour.DevLog("[SkyIsland] [WARNING] 局部音效不可用：" + e.Message); }
                return false;
            }
        }

        private void Stop(Device device)
        {
            try
            {
                // 官方 AudioObject 没有 OnDestroy，PostFile 的事件 start 后即 release，FMOD 只在事件停下后才回收：
                // 发声体销毁不会停掉 custom_loop 的循环风声（反编译源 Duckov/AudioObject.cs）。所以先显式 StopAll 再销毁 emitter；
                // 发声体被别处先销毁时 Unity 判空、GetComponent 拿不到，改用 Play 时记下的引用：StopAll 只遍历托管的 events
                // 列表调 FMOD，不碰已销毁的原生对象（CR-2026-09-30-012）。ReferenceEquals 绕开 Unity 的判空重载。
                Duckov.AudioObject audio = device.Audio;
                if (ReferenceEquals(audio, null) && device.Root != null) audio = device.Root.GetComponent<Duckov.AudioObject>();
                Exception error;
                if (!ReferenceEquals(audio, null) && BossRushOfficialAudio.HasStopAll)
                {
                    if (!BossRushOfficialAudio.TryStopAll(audio, out error)) throw error;
                    // 循环已停，折返即可重播。启动失败和单次音效仍沿用原有间隔。
                    if (device.Looping) device.NextSound = 0f;
                }
            }
            catch (Exception e) { ModBehaviour.DevLog("[SkyIsland] [WARNING] 局部音效停止失败：" + e.Message); }
            device.Looping = false;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            BossBgmCoordinator.ReleaseSceneBgm(bgmOwner);
            foreach (Device device in devices)
            {
                Stop(device);
                if (device.Root != null) UnityEngine.Object.Destroy(device.Root);
            }
            devices.Clear();
            appliedStory = null;
        }
    }
}
