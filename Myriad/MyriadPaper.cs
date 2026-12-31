using System;
using System.Collections.Generic;
using Duckov.Utilities;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace BossRush
{
    internal sealed partial class MyriadWorld
    {
        internal bool SkipBloodPane(int id) { return grannyDark.Contains(id); }
        internal event Action<int> PaperLampOut, ThroughPaperKill;
        private static MyriadWorld paperOwner;
        private MyriadPaper paper;

        partial void PreparePaper()
        {
            if (paper != null) return;
            paper = new MyriadPaper(this, paperLayer);
            paper.LampOut = id => PaperLampOut?.Invoke(id);
            paper.Kill = id => ThroughPaperKill?.Invoke(id);
            Enemies.Died += paper.Died;
            paperOwner = this;
        }

        partial void TickPaper(Vector3 player) { paper?.Tick(player); }

        partial void ClearPaper()
        {
            if (paperOwner == this) paperOwner = null;
            if (Enemies != null && paper != null) Enemies.Died -= paper.Died;
            paper?.Dispose();
            paper = null;
            PaperLampOut = ThroughPaperKill = null;
        }

        internal static MyriadPaper LivePaper
        {
            get { return paperOwner != null && !paperOwner.disposed ? paperOwner.paper : null; }
        }

        internal bool ScreenLit(MyriadHouse room, int side)
        {
            return paper != null && paper.Lit(room, side);
        }

        // 只收住纸窗主动开枪。矮门前和挡枪时仍要投影，末枪本身由 LastShot 独立触发。
        internal bool QuietPaperGuns { get { return doorQuiet != null || stageQuiet != null; } }
        internal bool HoldWindowShots
        {
            get { return QuietPaperGuns || Traveling || InCloset || shifting && Current != MyriadDeck.Tower; }
        }
        internal bool CanDeferPaper
        {
            get { return watchingLamps && !TowerMoving && !shifting && GraphicsSettings.currentRenderPipeline; }
        }
        internal bool SuspendLampAim
        {
            get { return QuietPaperGuns || HoldingKeeper || plunge || mercyPending || mercyTalking; }
        }

        private MyriadHouse lastSlidingLamp;
        private static bool ContainsLampPoint(MyriadHouse room, Vector3 p)
        {
            var d = room.Position - p;
            return Mathf.Abs(d.x) <= 12f && Mathf.Abs(d.z) <= 12f;
        }

        // 落锁前盘面和 offset 仍是起拍的格子。只有旧屋已滑出采样点，才向同层动屋找实物。
        // 同一发的两端及同一簇霰弹可复用上次的屋，每次仍以它此刻的实体位置为准。
        internal MyriadHouse LampRoom(Vector3 at, MyriadHouse from = null)
        {
            if (from != null && ContainsLampPoint(from, at)) return from;
            var room = Find(Current, at);
            bool tower = Current == MyriadDeck.Tower;
            if ((tower ? opCount == 0 : !shifting || moving != Current) || room == null || ContainsLampPoint(room, at)) return room;
            if (lastSlidingLamp != null && lastSlidingLamp.Deck == Current && ContainsLampPoint(lastSlidingLamp, at))
                return lastSlidingLamp;
            for (int i = 0; i < (tower ? 16 : 48); ++i)
            {
                if (!tower && !held[i]) continue;
                var candidate = ById[(int)Current,i];
                if (ContainsLampPoint(candidate, at)) return lastSlidingLamp = candidate;
            }
            return null;
        }

        internal bool TurningLamps
        {
            get { return Current == MyriadDeck.Gallery && shifting && moving == Current && !stillBeat; }
        }

        internal bool LampTilts(MyriadHouse room)
        {
            return TurningLamps && (uint)(room.Id - 24) < 6 && rollers[room.Id - 24]?.TurningNow == true;
        }

        internal bool LampsWithdrawn(MyriadHouse room, MaterialPropertyBlock block)
        {
            if (!(room.Deck == MyriadDeck.Tower ? opCount > 0 && towerReduced :
                shifting && moving == room.Deck && stillBeat) || Library.Material.GetFloat(StillId) < .5f) return false;
            room.Lamps.GetPropertyBlock(block);
            return block.GetFloat(MovingId) > .5f;
        }

        internal bool LampInView(Vector3 bulb)
        {
            // farRoom 在 44 至 49 米按距离平方渐消，保留至少一半灯纸才交给准星。
            var focus = Library.Material.GetVector(DepthFocus);
            float x = bulb.x - focus.x, z = bulb.z - focus.z;
            return focus.w <= .5f || x*x + z*z < (44*44 + 49*49) * .5f;
        }
    }

    // FowBlock 实体纸面挡视线和角色通行。投影与灯芯判定读已有的纸窗碰撞和灯位，不另加挡弹体。
    internal sealed class MyriadPaper : IDisposable
    {
        private const int Slots = 8, Size = 256;
        private static readonly int Dark = Shader.PropertyToID("_MyriadDark");
        private static readonly int Figures = Shader.PropertyToID("_MyriadFigures");
        private static readonly int Casts = Shader.PropertyToID("_MyriadPaperSlots");
        private static readonly int SlotMask = Shader.PropertyToID("_MyriadCount");
        private static readonly int Light = Shader.PropertyToID("_MyriadLight");
        private static readonly int Projection = Shader.PropertyToID("_MyriadProjection");
        // 只用近地铜盏作投影光源。上方灯罩可以单独被子弹击中。
        private static readonly Vector3[] Wicks = {
            new Vector3(2.54f,.38f,9.337f), new Vector3(9.337f,.38f,-2.54f),
            new Vector3(-2.54f,.38f,-9.337f), new Vector3(-9.337f,.38f,2.54f)
        };
        // 井底直栏没有纸窗，带窗井屋的低火跟门框一起外移，悬灯固定在横臂上。
        private static readonly Vector3[] WellWicks = {
            new Vector3(3.24f,.38f,9.337f), new Vector3(9.337f,.38f,-3.24f),
            new Vector3(-3.24f,.38f,-9.337f), new Vector3(-9.337f,.38f,3.24f)
        };
        private static Vector3 LowLamp(MyriadHouse room,int side)
        {
            return room.Deck==MyriadDeck.Well ? WellWicks[side] : Wicks[side];
        }
        private readonly MyriadWorld world;
        private readonly int paper, solid;
        private readonly MyriadScreens[,] lights = new MyriadScreens[4,48];
        private readonly bool[,] dimmed = new bool[4,48];
        private readonly List<MeshRenderer> rigid = new List<MeshRenderer>(32);
        private readonly List<SkinnedMeshRenderer> skin = new List<SkinnedMeshRenderer>(16);
        private readonly Dictionary<Mesh,Mesh> accessories = new Dictionary<Mesh,Mesh>();
        // 一次曝光中同一演员可照到多面窗，离屏姿态每个蒙皮只烘一次。
        private readonly List<Mesh> poses = new List<Mesh>(16);
        private readonly Dictionary<SkinnedMeshRenderer,Mesh> exposure = new Dictionary<SkinnedMeshRenderer,Mesh>(16);
        private readonly List<MeshRenderer> worn = new List<MeshRenderer>(16);
        private CharacterMainControl caster;
        private readonly List<MyriadHouse> receivers = new List<MyriadHouse>(Slots);
        private readonly ProjectionInfo[] frames = new ProjectionInfo[Slots];
        private readonly Vector4[] data = new Vector4[Slots];
        private readonly Material[] projectors = new Material[Slots];
        private readonly MaterialPropertyBlock properties = new MaterialPropertyBlock();
        private readonly RaycastHit[] papers = new RaycastHit[6];
        private readonly List<MyriadEffects.PaperHoles> holes = new List<MyriadEffects.PaperHoles>();
        private readonly float[] cool;
        private readonly CharacterMainControl[] triggered;
        private readonly Dictionary<ItemAgent_Gun, MyriadRoster.Post> windowBursts =
            new Dictionary<ItemAgent_Gun, MyriadRoster.Post>(9);
        private readonly Dictionary<CharacterMainControl, MyriadRoster.Post> actors =
            new Dictionary<CharacterMainControl, MyriadRoster.Post>();
        private int pass, used, hole;
        private readonly MyriadRoster.Post master;
        private float exposeAt, nextTear;
        private RenderTexture atlas;
        private CommandBuffer buffer, slotBuffer;
        // 图集中每一格最多保留到下一次采样。只暂存离屏窗格的绘制，角色、方位和灯态即时生效。
        private readonly CommandBuffer[] deferred = new CommandBuffer[Slots];
        private readonly Bounds[] castAreas = new Bounds[Slots];
        private readonly Plane[] castPlanes = new Plane[6];
        private int pending;
        private MyriadDeck deck;
        private bool closed, relight, triggerHeld;
        private Projectile bullet;
        private readonly List<Projectile> passed = new List<Projectile>(32);
        internal Action<int> LampOut, Kill;

        private struct ProjectionInfo
        {
            internal MyriadHouse Home;
            internal Vector3 Point;
            internal int Lamp;
            internal bool Player;
        }

        internal MyriadPaper(MyriadWorld owner, int layer)
        {
            world = owner;
            cool = new float[owner.Enemies.Posts.Count];
            foreach (var post in owner.Enemies.Posts)
                if (post.Slot.Chief == MyriadChief.Shadow) { master = post; break; }
            triggered = new CharacterMainControl[cool.Length];
            var layers = GameplayDataSettings.Layers;
            paper = layers.fowBlockLayers.value & (1 << layer);
            solid = layers.wallLayerMask.value | layers.blockBulletLayers.value | layers.groundLayerMask.value;
            if (paper == 0 || (paper & solid) != 0)
                throw new InvalidOperationException("Myriad paper must block vision only");
            pass = world.Library.Material.FindPass("PaperCast");
            if (pass < 0) throw new InvalidOperationException("Myriad surface missing PaperCast");
        }

        // 现有材质的第 27 种表面是透光纸。只在本趟分支生成副本，保留原法线、
        // 投影、灯芯和挪排残影；不改室内木器、预警灯、任何共享材质或灯的开关状态。
        private readonly Dictionary<Mesh,Mesh> bloodPanes = new Dictionary<Mesh,Mesh>();
        private readonly List<Color> fibres = new List<Color>();
        private bool redWindows;
        private int readyPane;

        private Mesh Stain(Mesh source)
        {
            Mesh stained;
            if (bloodPanes.TryGetValue(source, out stained)) return stained;
            source.GetColors(fibres);
            int count = 0;
            for (int i=0; i<fibres.Count; i++)
            {
                var c=fibres[i];
                if (Mathf.RoundToInt(c.a*255f)!=27) continue;
                // 保留纸浆深浅和原有灯光衰减，红漆透光比门灯的警示亮芯低一档。
                float ink = Mathf.Clamp01(c.r*.25f+c.g*.65f+c.b*.10f);
                fibres[i]=new Color(.091f+.42f*ink,.006f+.023f*ink,.008f+.029f*ink,c.a);
                count++;
            }
            if (count==0) return source;
            stained=Object.Instantiate(source);
            bloodPanes.Add(source,stained);
            stained.name=source.name+"_MyriadCinnabar";
            stained.SetColors(fibres);
            stained.UploadMeshData(true);
            return stained;
        }

        private void RefreshPane(MyriadHouse home)
        {
            if (home.Deck!=MyriadDeck.Gallery) return;
            var source=home.WholePaneSource();
            var wanted=redWindows && !world.SkipBloodPane(home.Id) ? Stain(source) : source;
            home.UseWholePane(wanted);
        }

        internal void Reveal(bool value)
        {
            if (closed || value==redWindows) return;
            redWindows=value;
            for (int i=0; i<48; ++i) RefreshPane(world.ById[(int)MyriadDeck.Gallery,i]);
            exposeAt=0;
        }

        private void PreparePane()
        {
            // 只有已满足听劝条件时才分帧备好各屋。共享结构只烘一份。
            if (readyPane>=48 || redWindows || !(world.KeeperAllied || world.Story.Burnt || world.CanOfferKeeperMercy)) return;
            var room=world.ById[(int)MyriadDeck.Gallery,readyPane++];
            Stain(room.WholePaneSource());
        }

        internal bool Lit(MyriadHouse room, int side)
        {
            return room != null && room.WickLit(side) && !dimmed[(int)room.Deck, room.Id] && lights[(int)room.Deck, room.Id].Lit(side)
                && (room.Deck!=MyriadDeck.Gallery || room.Id!=15 || world.InkMark("bird")!='乌');
        }

        internal void Dim(MyriadDeck layer, int room, bool dark)
        {
            dimmed[(int)layer, room] = dark;
            var home = world.ById[(int)layer, room];
            if (home != null) ChangeLight(home);
        }

        internal void ChangeLight(MyriadHouse room)
        {
            if (redWindows) RefreshPane(room);
            Vector4 state = Vector4.zero;
            for (int i = 0; i < 4; i++) if (!Lit(room, i)) state[i] = 1;
            SetDark(room.Lamps, state);
            SetDark(room.Windows, state, room);
            SetDark(room.Interior, state);
            SetDark(room.Crossing, state);
            exposeAt = 0;
        }

        private void SetDark(MeshRenderer target, Vector4 mask, MyriadHouse pane = null)
        {
            target.GetPropertyBlock(properties);
            properties.SetVector(Dark, mask);
            // 子弹可能在本帧投影之后才击灭灯芯。当帧撤掉该灯的影子，其他灯不受影响。
            if (pane != null) properties.SetFloat(SlotMask, WindowSlots(pane));
            target.SetPropertyBlock(properties);
        }

        private float WindowSlots(MyriadHouse room)
        {
            int bits = 0;
            for (int j = 0; j < used; ++j)
                if (frames[j].Home == room && Lit(room, frames[j].Lamp)) bits |= 1 << j;
            // 沿用既有浮点槽。八位掩码除以 256 可精确还原，旧材质取整为 0。
            return bits * (1f / 256f);
        }

        private void Expose()
        {
            if (atlas && atlas.IsCreated()) return;
            if (!atlas)
            {
                var fmt = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.R8)
                    ? RenderTextureFormat.R8 : RenderTextureFormat.ARGB32;
                atlas = new RenderTexture(Size * Slots, Size, 0, fmt, RenderTextureReadWrite.Linear)
                {
                    name = "MyriadPaper", useMipMap = false, filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp
                };
                buffer = new CommandBuffer { name = "MyriadPaper" };
            }
            if (!atlas.Create()) throw new InvalidOperationException("Myriad paper atlas");
            // MyriadKits.Material 是本趟的独立材质，只有收到本屋槽位的窗才会采样。
            world.Library.Material.SetTexture(Figures, atlas);
        }

        // 不借用摄影机，也不改变人物显隐。按原人物、头盔和持枪模型直接向灯的反面投影。
        private void Draw(Renderer r, Mesh mesh, Material projector)
        {
            if (!r || !mesh || !r.gameObject.activeInHierarchy || !r.enabled || r.isPartOfStaticBatch) return;
            // 同一拍的各扇窗共用一次骨骼快照。即时 DrawRenderer 的蒙皮结果可能还停在上一动画帧。
            if (slotBuffer == buffer && !(r is SkinnedMeshRenderer))
            {
                for (int i = 0; i < mesh.subMeshCount; ++i) slotBuffer.DrawRenderer(r, projector, i, pass);
                return;
            }
            // DrawRenderer 在提交时才读当前姿态。开镜甩枪后再补画，不能把新枪口接到上一拍的手上。
            // 不可读的刚体网格也能直接使用采样帧矩阵，无须把顶点读回 CPU。
            Matrix4x4 pose = r.localToWorldMatrix;
            if (r is SkinnedMeshRenderer body)
            {
                if (!exposure.TryGetValue(body, out var baked))
                {
                    if (poses.Count == exposure.Count)
                    {
                        var next = new Mesh { name = "MyriadPaperPose" };
                        next.MarkDynamic();
                        poses.Add(next);
                    }
                    baked = poses[exposure.Count];
                    body.BakeMesh(baked);
                    exposure.Add(body, baked);
                }
                mesh = baked;
                pose = body.transform.localToWorldMatrix;
            }
            for (int i = 0; i < mesh.subMeshCount; ++i) slotBuffer.DrawMesh(mesh, pose, projector, i, pass);
        }

        // 与 Surface.paperShadow 的局部投影格同轴。实占半宽 .492，离纸深度 .114，
        // 周围再留出采样和窗纱的余量。不按演员的位置、朝向或整屋的 isVisible 取舍。
        private bool OutsidePane(Camera camera, MyriadHouse room, Bounds area)
        {
            if (!camera || camera.stereoEnabled || !room.Windows || room.RaisedSide != 0 || world.LampTilts(room)) return false;
            GeometryUtility.CalculateFrustumPlanes(camera.cullingMatrix * room.Windows.localToWorldMatrix, castPlanes);
            return !GeometryUtility.TestPlanesAABB(castPlanes, area);
        }

        // 玩家甩镜、开镜或房屋移动会在两次投影之间露出另一面纸。提交当格的原始绘制指令，
        // 不清空此前已投好的格子。其他世界相机也按各自视锥补上，不依赖主镜头上一帧的裁剪。
        internal void RevealPaper(Camera camera)
        {
            if (pending == 0 || closed || !camera || !atlas || !atlas.IsCreated()) return;
            for (int i = 0; i < used && pending != 0; ++i)
            {
                if ((pending & (1 << i)) == 0) continue;
                var room = frames[i].Home;
                if (!room.Windows || (camera.cullingMask & (1 << room.Windows.gameObject.layer)) == 0 ||
                    OutsidePane(camera, room, castAreas[i])) continue;
                Graphics.ExecuteCommandBuffer(deferred[i]);
                pending &= ~(1 << i);
            }
        }

        // 挪排时蒙皮会随演员离开曝光点，部分层还会暂停投影更新。必须在搬动前完成这一拍。
        internal void FinishExposure()
        {
            if (pending == 0 || closed || !atlas || !atlas.IsCreated()) return;
            for (int i = 0; i < used; ++i)
                if ((pending & (1 << i)) != 0) Graphics.ExecuteCommandBuffer(deferred[i]);
            pending = 0;
        }

        internal void ResumeFullExposure()
        {
            pending = 0;
            exposeAt = 0;
        }

        private void Cast(CharacterMainControl actor, MyriadHouse room, int lamp, Vector3 point, float width, bool north)
        {
            if (used == 0)
            {
                Expose();
                buffer.Clear();
                buffer.SetRenderTarget(atlas);
                buffer.ClearRenderTarget(false, true, Color.clear);
            }
            var source = room.Position + LowLamp(room,lamp);
            var center = room.Position + point;
            var material = projectors[used];
            if (!material) material = projectors[used] = new Material(world.Library.Material) { name = "MyriadPaperCast" };
            material.SetVector(Light, new Vector4(source.x, source.y, source.z, north ? 0 : 1));
            material.SetVector(Projection, new Vector4(center.x, center.y, center.z, 1f / width));
            slotBuffer = buffer;
            var size = width + .08f;
            // 射线也能先碰到窗纸的窄端，碰撞法向与实际接影面的法向此时相垂直。
            // 端头与墙角同时保留两个方向的包围范围。
            bool edge = Mathf.Abs(north ? point.x : point.z) > 9.4f || Mathf.Abs(north ? point.z : point.x) < 9.4f;
            var area = new Bounds(point, edge ? Vector3.one * size :
                north ? new Vector3(size, size, .32f) : new Vector3(.32f, size, size));
            if (world.CanDeferPaper && GameCamera.Instance && OutsidePane(GameCamera.Instance.renderCamera, room, area))
            {
                pending |= 1 << used;
                castAreas[used] = area;
                slotBuffer = deferred[used];
                if (slotBuffer == null)
                    deferred[used] = slotBuffer = new CommandBuffer { name = "MyriadPaperWindow" };
                slotBuffer.Clear();
                slotBuffer.SetRenderTarget(atlas, RenderBufferLoadAction.Load, RenderBufferStoreAction.Store);
            }
            slotBuffer.SetViewport(new Rect(used * Size, 0, Size, Size));
            if (used == 0 || caster != actor) PrepareSilhouette(actor);
            foreach (var r in skin) Draw(r, r.sharedMesh, material);
            foreach (var r in worn)
            {
                var m = r.GetComponent<MeshFilter>();
                if (m) Draw(r, m.sharedMesh, material);
            }
            data[used] = new Vector4(point.x, point.y, point.z, 1f / width);
            frames[used++] = new ProjectionInfo { Home = room, Point = point, Lamp = lamp, Player = actor.IsMainCharacter };
        }

        // 镜影要合批，未开启 Read/Write 的装备得先取回顶点。同步取回会排空 GPU 队列，
        // 等待期间镜影仍用原件逐件画，全部流就绪后才换成可合批的副本。
        internal Mesh ReadAccessory(Mesh source)
        {
            if (accessories.TryGetValue(source, out var cached)) return cached ? cached : source;
            accessories.Add(source, null);
            if (SystemInfo.supportsAsyncGPUReadback)
                new AccessoryCopy(source, accessories).Begin();
            return source;
        }

        private sealed class AccessoryCopy
        {
            private const MeshUpdateFlags Flags = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices;
            private readonly Mesh source;
            // 不保留世界或演员。离图时 Dispose 清空字典，未完成的回调只归还缓冲句柄。
            private readonly Dictionary<Mesh, Mesh> cache;
            private readonly byte[][] vertices;
            private readonly int count;
            private readonly IndexFormat format;
            private ushort[] small;
            private uint[] large;
            private int remaining, indices;
            private bool failed;

            internal AccessoryCopy(Mesh original, Dictionary<Mesh, Mesh> entries)
            {
                source = original;
                cache = entries;
                count = original.vertexCount;
                format = original.indexFormat;
                vertices = new byte[original.vertexBufferCount][];
                remaining = vertices.Length + 1;
            }

            internal void Begin()
            {
                try
                {
                    for (int i = 0; i < vertices.Length; ++i) Queue(source.GetVertexBuffer(i), i);
                    Queue(source.GetIndexBuffer(), -1);
                }
                catch (Exception e) { Fallback(e.Message); }
            }

            private void Queue(GraphicsBuffer buffer, int stream)
            {
                try
                {
                    if (stream < 0) indices = buffer.count;
                    AsyncGPUReadback.Request(buffer, r =>
                    {
                        try
                        {
                            if (failed || !source || !cache.ContainsKey(source)) return;
                            if (r.hasError) { Fallback("readback"); return; }
                            if (stream >= 0) vertices[stream] = r.GetData<byte>().ToArray();
                            else if (format == IndexFormat.UInt16) small = r.GetData<ushort>().ToArray();
                            else large = r.GetData<uint>().ToArray();
                            if (--remaining == 0) Publish();
                        }
                        catch (Exception e) { Fallback(e.Message); }
                        finally { buffer.Dispose(); }
                    });
                }
                catch
                {
                    buffer?.Dispose();
                    throw;
                }
            }

            private void Fallback(string reason)
            {
                failed = true;
                ModBehaviour.DevLog("[Myriad] Paper uses original mesh: " + reason);
            }

            private void Publish()
            {
                if (source.vertexCount != count || source.vertexBufferCount != vertices.Length ||
                    source.indexFormat != format) return;
                var result = new Mesh { name = "MyriadPaperStatic" };
                try
                {
                    result.SetVertexBufferParams(count, source.GetVertexAttributes());
                    for (int i = 0; i < vertices.Length; ++i)
                        result.SetVertexBufferData(vertices[i], 0, 0, count * source.GetVertexBufferStride(i), i, Flags);
                    result.SetIndexBufferParams(indices, format);
                    if (small != null) result.SetIndexBufferData(small, 0, 0, indices, Flags);
                    else result.SetIndexBufferData(large, 0, 0, indices, Flags);
                    result.subMeshCount = source.subMeshCount;
                    for (int i = 0; i < source.subMeshCount; ++i) result.SetSubMesh(i, source.GetSubMesh(i), Flags);
                    result.bounds = source.bounds;
                    cache[source] = result;
                }
                catch
                {
                    Object.Destroy(result);
                    throw;
                }
            }
        }

        // 每件装备各画一次，不拼网格。正式游戏开着渲染线程，逐件录制一人约 0.007 毫秒。
        // 拼成一张要连法线、贴图坐标一起重写，一人约 0.6 毫秒。光锥和点光代理不参与身体轮廓。
        private void PrepareSilhouette(CharacterMainControl actor)
        {
            caster = actor;
            actor.GetComponentsInChildren(false, skin);
            actor.GetComponentsInChildren(false, rigid);
            worn.Clear();
            foreach (var r in rigid)
                if (r && r.gameObject.activeInHierarchy && r.enabled && !r.isPartOfStaticBatch && BossSignatureFx.IsBody(r) &&
                    !r.TryGetComponent<VLB.BeamGeometryAbstractBase>(out _) && !r.TryGetComponent<SodaPointLight>(out _)) worn.Add(r);
        }

        private void Receive()
        {
            if (used != 0)
            {
                Graphics.ExecuteCommandBuffer(buffer);
                // 坐标表与图集一一对应。和望月川的材质表一样走全局常量区，
                // 不把动态数组逐屋写进 UnityPerMaterial 的属性覆盖块。
                Shader.SetGlobalVectorArray(Casts, data);
            }
            for (int i = receivers.Count - 1; i >= 0; --i)
            {
                var room = receivers[i];
                // 死亡换场时纸窗可能已由 Unity 先销毁。
                if (room == null || !room.Windows) { receivers.RemoveAt(i); continue; }
                float mask = WindowSlots(room);
                room.Windows.GetPropertyBlock(properties);
                properties.SetFloat(SlotMask, mask);
                room.Windows.SetPropertyBlock(properties);
                if (mask == 0) receivers.RemoveAt(i);
            }
        }

        // 按灯、人、纸的交点求投影放大率。上沿也落不到窗台以上的影子不触发隔窗开枪。
        private void Project(CharacterMainControl actor, Vector3 viewer)
        {
            Vector3 feet = actor.transform.position;
            if (used == Slots || (feet - viewer).sqrMagnitude > 41f * 41f ||
                Mathf.Abs(feet.y - MyriadWorld.Height(deck)) > 4) return;
            // 鼓楼交叉移排仍要投影。起拍格要等两轴落锁才改，先按脚下的实体找灯和窗。
            var room = deck == MyriadDeck.Tower ? world.LampRoom(feet) : world.Find(deck, feet);
            if (room == null) return;
            var model = actor.characterModel;
            var head = model && model.HelmatSocket ? model.HelmatSocket.position + Vector3.up * .17f : feet + Vector3.up * 1.6f;
            int wicks = room.PaperWicks;
            for (int i = 0; i < 4 && used < Slots; ++i)
            {
                if ((wicks & (1 << i)) == 0 || !Lit(room, i)) continue;
                Vector3 light = room.Position + LowLamp(room,i);
                Vector3 axis = head - light;
                if (axis.sqrMagnitude < .16f || Physics.Linecast(light, head, solid, QueryTriggerInteraction.Ignore)) continue;
                RaycastHit hit;
                if (!Physics.Raycast(head, axis.normalized, out hit, 29f, paper | solid, QueryTriggerInteraction.Collide) ||
                    (paper & (1 << hit.collider.gameObject.layer)) == 0 || hit.rigidbody != room.Body ||
                    (hit.point - viewer).sqrMagnitude > 400f) continue;
                var point = hit.point - room.Position;
                bool north = Mathf.Abs(hit.normal.z) > .8f;
                float ratio = (hit.point - light).magnitude / axis.magnitude;
                if (ratio > 8f) continue;
                // 物理纸厚 10.6 cm，取中面。完整人身留在图集中，窗台、横梁、窗柱自然裁掉多余轮廓。
                float pivot = Mathf.Clamp((head.y - feet.y) * .42f * ratio, .27f, 2.1f);
                point.y -= pivot;
                if (north) point.z = hit.collider.bounds.center.z - room.Position.z;
                else point.x = hit.collider.bounds.center.x - room.Position.x;
                if (!receivers.Contains(room)) receivers.Add(room);
                Cast(actor, room, i, point, Mathf.Clamp(2.4f * ratio, 1.92f, 6.6f), north);
            }
        }

        // 同一枚官方子弹在 UpdateMoveAndCheck 内按命中顺序结算。死亡回调可能先于这一步的终点回写，
        // 因而同时检查本帧剩下的短线段。回收再用的实例在首帧清掉旧记录。
        internal void Begin(Projectile shot, bool first)
        {
            bullet = shot;
            if (first) passed.Remove(shot);
        }

        internal void Died(MyriadRoster.Post post, DamageInfo hit)
        {
            if (!bullet || !hit.fromCharacter || !hit.fromCharacter.IsMainCharacter ||
                bullet.context.fromCharacter != hit.fromCharacter) return;
            if (passed.Contains(bullet) || Physics.Linecast(bullet.transform.position, hit.damagePoint, paper, QueryTriggerInteraction.Collide))
                Kill?.Invoke(post.Slot.Id);
        }

        private void Tear(RaycastHit hit)
        {
            if (!hit.rigidbody) return;
            var room = world.Find(world.Current, hit.point);
            if (room == null || room.Body != hit.rigidbody) return;
            MyriadEffects.PaperHoles sheet = null;
            foreach (var entry in holes) if (entry.Matches(room)) { sheet=entry; break; }
            if (sheet == null)
            {
                sheet = new MyriadEffects.PaperHoles(room);
                holes.Add(sheet);
            }
            var center = room.Windows.transform.InverseTransformPoint(hit.point-hit.normal*.053f);
            if (!sheet.Add(center)) return;
            ++hole;
            if (Time.time >= nextTear)
            {
                nextTear = Time.time + .09f;
                world.sounds.Play("P13", hit.point);
            }
        }

        // 默认俯视准星落在脚上半米。只把穿过本层亮灯的那一条屏幕射线还原到灯纸上。
        // 玩家已瞄到人、在用技能或枪口与灯之间有实墙时，仍走原版。命中只认 End 记录的飞行段。
        internal bool AimLantern(ItemAgent_Gun gun, out Vector3 target)
        {
            target = default;
            if (world.Current == MyriadDeck.Eaves || world.InCloset || world.Traveling || !gun || !gun.muzzle) return false;
            var who = gun.Holder;
            if (!who || !who.IsMainCharacter || !who.CanControlAim() || who.GetCurrentRunningSkill() ||
                !LevelManager.Instance || !InputManager.InputActived) return false;
            var input = LevelManager.Instance.InputManager;
            var lens = GameCamera.Instance;
            if (!input || !lens || lens.target != who || world.SuspendLampAim || input.AimingEnemyHead) return false;
            var cam = lens.renderCamera;
            if (!cam || !cam.pixelRect.Contains(input.AimScreenPoint)) return false;
            Vector3 aim = who.GetCurrentAimPoint();
            if ((aim - input.InputAimPoint).sqrMagnitude > .000001f ||
                Mathf.Abs(aim.y - who.transform.position.y - .5f) > .12f) return false;

            var ray = cam.ScreenPointToRay(input.AimScreenPoint);
            if (ray.direction.y >= -.1f) return false;
            float height = MyriadWorld.Height(world.Current);
            float reach = (height + 2.22f - ray.origin.y) / ray.direction.y;
            if (reach <= 0) return false;
            var room = world.LampRoom(ray.GetPoint(reach));
            if (AimAtLamp(room, gun, ray, out target)) return true;
            // 翻过轴顶的灯可能投到相邻格。只查六座滚轴中正在翻面的正面，背面到交接才接管。
            if (world.TurningLamps)
                for (int i = 24; i < 30; ++i)
                {
                    var roller = world.ById[(int)MyriadDeck.Gallery,i];
                    if (roller != room && world.LampTilts(roller) && AimAtLamp(roller, gun, ray, out target)) return true;
                }
            return false;
        }

        private bool AimAtLamp(MyriadHouse room, ItemAgent_Gun gun, Ray ray, out Vector3 target)
        {
            target = default;
            if (room == null || !room.Lamps || !room.Lamps.enabled || !room.Lamps.gameObject.activeInHierarchy) return false;
            var tilt = world.LampTilts(room) ? room.Visual : null;
            for (int side = 0; side < 4; ++side)
            {
                var offset = MyriadKits.LanternPoint(room.RailLamps, side);
                var bulb = tilt ? tilt.TransformPoint(offset) : room.Position + offset;
                float distance = Vector3.Dot(bulb - ray.origin, ray.direction);
                if (distance <= 0) continue;
                Vector3 point = ray.GetPoint(distance);
                if ((bulb - point).sqrMagnitude > .32f * .32f) continue;
                if (room.Notice(side) == 0 || !Lit(room, side)) continue;
                if (!world.LampInView(bulb) || world.LampsWithdrawn(room, properties) || !Exposed(room, side, bulb) ||
                    Physics.Linecast(gun.muzzle.position, point, solid, QueryTriggerInteraction.Ignore)) return false;
                target = point;
                return true;
            }
            return false;
        }

        // 与 Surface 的 assemblyFade 同一视轴。退让到看不见的灯和挑杆不能在人物跟前截走准星。
        private static bool Exposed(MyriadHouse room, int side, Vector3 bulb)
        {
            Vector3 eye = Shader.GetGlobalVector("OC_CharacterPos");
            Vector3 view = Shader.GetGlobalVector("OC_CharacterViewDir");
            var d = bulb - eye;
            if (d.y < .35f || d.y > 4.5f) return true;
            float t = Vector3.Dot(d, view);
            if (t < -.35f && (d - t * view).sqrMagnitude < 1.27f * 1.27f) return false;
            if (room.RailLamps) return true;
            bool ew = (side & 1) != 0;
            float sign = side < 2 ? 1 : -1;
            var root = room.Visual.TransformPoint(new Vector3(ew ? 9.6635f * sign : 3.6f * sign, 3.173f,
                ew ? 2.54f : 9.6635f * sign)) - eye;
            float along = Vector3.Dot(root, view);
            float back = (root.x * view.x + root.z * view.z) /
                Mathf.Sqrt(Mathf.Max(.001f, view.x * view.x + view.z * view.z));
            float radius = Shader.GetGlobalFloat("ViewRange") * .71f +
                .5f * Mathf.Max(.12f, Shader.GetGlobalFloat("ViewFadeRange"));
            return along >= .015f || back >= 1.085f || root.y <= .90f ||
                (root - along * view).magnitude >= radius + .32f;
        }

        private static bool LampHit(Vector3 to, Vector3 segment, float length, float radius)
        {
            float t = Mathf.Clamp01(Vector3.Dot(to, segment) / length);
            Vector3 d = to - segment * t;
            d.y *= .79f;
            return d.sqrMagnitude <= radius * radius;
        }

        private void Extinguish(MyriadHouse room, Vector3 from, Vector3 segment, bool player)
        {
            if (room == null || room.Deck == MyriadDeck.Eaves) return;
            Vector3 local = from - room.Position;
            // 翻面只转可视根，不转碰撞刚体。将弹道变回这一面的坐标，连同灯罩长轴一起判定。
            if (world.LampTilts(room))
            {
                var inverse = room.Visual.worldToLocalMatrix;
                local = inverse.MultiplyPoint3x4(from);
                segment = inverse.MultiplyVector(segment);
            }
            float length = segment.sqrMagnitude;
            int wicks = room.PaperWicks;
            for (int i = 0; i < 4; ++i)
            {
                if (!Lit(room, i)) continue;
                // 无门一面仍可能有实窗和铜盏，绝不能在挑杆下方给它补一盏不存在的悬灯。
                bool shade = room.Notice(i) != 0 && LampHit(MyriadKits.LanternPoint(room.RailLamps, i) - local, segment, length, .397f);
                if (!shade && ((wicks & (1 << i)) == 0 || !LampHit(LowLamp(room,i) - local, segment, length, .193f))) continue;
                if (!room.Lamps || !room.Lamps.enabled || !room.Lamps.gameObject.activeInHierarchy ||
                    world.LampsWithdrawn(room, properties)) return;
                lights[(int)room.Deck,room.Id].Extinguish(i, Time.time);
                ChangeLight(room);
                if (room.Front == "hall25" && master != null && !master.Dead) relight = true;
                if (player) LampOut?.Invoke((((int)room.Deck * 48 + room.Id) << 2) + i);
            }
        }

        internal void End(Projectile shot, Vector3 from, bool dead)
        {
            bullet = null;
            bool player = shot.context.fromCharacter && shot.context.fromCharacter.IsMainCharacter;
            if (dead) passed.Remove(shot);
            Vector3 final = shot.transform.position;
            Vector3 d = final - from;
            float length = d.magnitude;
            if (length < .001f || length > 50f) return;
            // 翻面时灯盏最高越过常规六米带，单独放行正在绕轴的本面。纸窗仍只认原来的楼层。
            float rise = Mathf.Abs(from.y - MyriadWorld.Height(world.Current));
            if (rise > 6f && (!world.TurningLamps || rise > 10f)) return;
            int hits = rise > 6f ? 0 : Physics.RaycastNonAlloc(from, d / length, papers, length, paper, QueryTriggerInteraction.Collide);
            if (hits != 0 && !dead && player && !passed.Contains(shot)) passed.Add(shot);
            for (int i = 0; i < hits; ++i) Tear(papers[i]);
            // 只沿实际飞过的线段判灯芯，实墙或中弹者之后的灯不受影响。
            var first = world.LampRoom(from);
            var last = world.LampRoom(final, first);
            if (rise <= 6f || first != null && world.LampTilts(first)) Extinguish(first, from, d, player);
            if (last != first && (rise <= 6f || last != null && world.LampTilts(last))) Extinguish(last, from, d, player);
        }

        // 只给确实能看见这面纸、并有通弹路径的两类岗放行。纸被掀起、灭灯、
        // 换层、搬动或玩家脱离光路后，原版 AI 的残留瞄准也不能继续隔纸射击。
        private bool Sees(Vector3 eye)
        {
            for (int i = 0; i < used; ++i)
            {
                var cast = frames[i];
                if (!cast.Player || !Lit(cast.Home, cast.Lamp)) continue;
                var p = cast.Point;
                bool north = Mathf.Abs(p.z) > Mathf.Abs(p.x);
                Vector3 norm = north ? Vector3.forward * Mathf.Sign(p.z) : Vector3.right * Mathf.Sign(p.x);
                p.y = Mathf.Clamp(p.y, .63f, 2.67f);
                p += cast.Home.Position;
                if (Vector3.Dot(eye - p, norm) <= .08f) continue;
                if (!Physics.Linecast(eye, p + norm * .11f, solid, QueryTriggerInteraction.Ignore)) return true;
            }
            return false;
        }

        private static bool Marksman(MyriadRoster.Post p)
        {
            return p.Slot.Post == MyriadPost.Marksman || p.Slot.Chief == MyriadChief.Shadow;
        }

        // 官方枪口离地约 .70 米，瞄准鸭子的肩颈，不能套用人的视线高度。
        private static Vector3 Aim(CharacterMainControl actor)
        {
            var model = actor.characterModel;
            Vector3 at = actor.transform.position;
            at.y = model && model.HelmatSocket ?
                Mathf.Clamp(model.HelmatSocket.position.y - .12f, at.y + .58f, at.y + 1.28f) : at.y + .81f;
            return at;
        }

        private float ShadowRange(MyriadRoster.Post post)
        {
            return world.Sight != null ? world.Sight.Glimpse(post.AI) : Mathf.Min(post.AI.sightDistance, MyriadSight.Torch);
        }

        // 檐上不投纸影，也须判断实墙。只有隔窗手在看见窗上真影时才可以超出裸眼范围。
        internal bool HasLine(MyriadRoster.Post post, CharacterMainControl main, bool direct)
        {
            if (post.Slot.Post == MyriadPost.Guard && world.InkUnseen) return false;
            bool shadow = Marksman(post) && deck == world.Current && post.Home.Deck == deck && !world.HoldWindowShots;
            if (!direct && !shadow) return false;
            var eye = Aim(post.Actor);
            var aim = Aim(main);
            if (Physics.Linecast(eye, aim, solid, QueryTriggerInteraction.Ignore)) return false;
            if (!Physics.Linecast(eye, aim, paper, QueryTriggerInteraction.Collide)) return direct;
            if (!shadow || !Sees(eye)) return false;
            var gun = post.Actor.GetGun();
            float range = ShadowRange(post);
            return gun && gun.muzzle && (aim - gun.muzzle.position).sqrMagnitude <= range * range;
        }

        internal bool Blocked(CharacterMainControl who, bool pressing = false)
        {
            if (!who || who.IsMainCharacter || !actors.TryGetValue(who, out var post)) return false;
            var eye = Aim(who);
            var main = CharacterMainControl.Main;
            if (!main || !Physics.Linecast(eye, Aim(main), paper, QueryTriggerInteraction.Collide))
                return false;
            if (world.HoldWindowShots || !Marksman(post) || deck != world.Current || !Sees(eye)) return true;
            var gun = who.GetGun();
            if (!gun || !gun.muzzle) return false;
            float range = ShadowRange(post);
            return pressing && (gun.GunState == ItemAgent_Gun.GunStates.shootCooling ||
                gun.GunState == ItemAgent_Gun.GunStates.burstEachShotCooling) ||
                (gun.muzzle.position - Aim(main)).sqrMagnitude > range * range;
        }

        // 隔窗手主动按扳机时可以没有 AI 目标。官方组三连的后两发直接进 TransToFire，
        // 即使已经松开扳机、换层清掉 actors，也要逐弹确认原来的射手仍看得见亮窗上的人影。
        internal bool StopWindowBurst(ItemAgent_Gun gun, int fired)
        {
            var who = gun.Holder;
            if (!who || who.IsMainCharacter) return false;
            bool repeat = windowBursts.TryGetValue(gun, out var post);
            if (repeat)
            {
                windowBursts.Remove(gun);
                repeat = gun.GunState == ItemAgent_Gun.GunStates.burstEachShotCooling && post.Actor == who;
            }
            if (!repeat && (!actors.TryGetValue(who, out post) || !Marksman(post))) return false;
            bool aimed = repeat || triggered[post.Slot.Id] == who;
            var main = CharacterMainControl.Main;
            if (!main || !gun.muzzle || world.HoldWindowShots || deck != world.Current ||
                post.Home.Deck != deck || post.Away || post.Below || !post.Alive) return aimed;
            var from = gun.muzzle.position;
            var aim = Aim(main);
            if (!Physics.Linecast(from, aim, paper, QueryTriggerInteraction.Collide)) return aimed;
            float range = ShadowRange(post);
            if ((from - aim).sqrMagnitude > range * range || !Sees(Aim(who)) ||
                Physics.Linecast(from, aim, solid, QueryTriggerInteraction.Ignore)) return true;
            if (fired + 1 < gun.BurstCount) windowBursts[gun] = post;
            return false;
        }

        private void Shoot(MyriadRoster.Post post, Vector3 aim)
        {
            var who = post.Actor;
            var gun = who.GetGun();
            if (!gun || gun.IsReloading() || !gun.muzzle || Time.time < cool[post.Slot.Id]) return;
            Vector3 from = gun.muzzle.position;
            float range = ShadowRange(post);
            if ((aim-from).sqrMagnitude > range*range ||
                !Sees(Aim(who)) || !Physics.Linecast(from, aim, paper, QueryTriggerInteraction.Collide)) return;
            who.SetAimPoint(aim);
            if (Physics.Linecast(from, aim, solid, QueryTriggerInteraction.Ignore)) return;
            if (gun.BulletCount == 0) { who.TryToReload(); return; }
            // 半自动枪在冷却中收到按键会把下一发存进 triggerBuffer。等原枪就绪再按，
            // 免得灯灭或移排后仍响一枪。空仓换弹与已经开始的一组连发各走原来的状态机。
            if (gun.GunState != ItemAgent_Gun.GunStates.ready) return;
            if (post.Slot.Post == MyriadPost.Marksman) world.CombatLine(post, "CALL.Marksman");
            who.Trigger(true, true, false);
            triggered[post.Slot.Id] = who;
            triggerHeld = true;
            cool[post.Slot.Id] = Time.time + Mathf.Max(post.AI.shootDelay, post.AI.reactionTime);
        }

        internal void ReleaseTriggers()
        {
            if (!triggerHeld) return;
            triggerHeld = false;
            for (int i = 0; i < triggered.Length; ++i)
            {
                var who = triggered[i];
                if (who) who.Trigger(false, false, true);
                triggered[i] = null;
            }
        }

        internal void Tick(Vector3 feet)
        {
            if (closed) return;
            // 异层挪排沿用原来的停火，投影仍随脚点和枪口刷新。玩家打灯不受影响。
            bool imagesOnly = world.SlideImagesOnly;
            bool quiet = world.QuietPaperGuns || imagesOnly;
            if (quiet) ReleaseTriggers();
            if (!imagesOnly) PreparePane();
            if (!imagesOnly && relight && master.Dead) relight = false;
            if (!imagesOnly && relight && master.Alive && !master.Away)
            {
                MyriadHouse theater = world.ById[(int)MyriadDeck.Gallery,31];
                var before = lights[(int)MyriadDeck.Gallery,31];
                lights[(int)MyriadDeck.Gallery,31].Relight(Time.time);
                relight = false;
                for (int i = 0; i < 4; ++i)
                {
                    if (!lights[(int)MyriadDeck.Gallery,31].Lit(i)) relight = true;
                    else if (!before.Lit(i)) ChangeLight(theater);
                }
            }
            if (Time.time < exposeAt && deck == world.Current) return;
            ReleaseTriggers();
            exposeAt = Time.time + .064f;
            deck = world.Current;
            if (redWindows && deck==MyriadDeck.Gallery)
                for (int i=0; i<48; ++i) RefreshPane(world.ById[(int)MyriadDeck.Gallery,i]);
            foreach (var sheet in holes) sheet.Refresh(deck, feet);
            pending = 0;
            used = 0;
            exposure.Clear();
            actors.Clear();
            var actor = CharacterMainControl.Main;
            if (actor && deck != MyriadDeck.Eaves)
            {
                Project(actor, feet);
                if (deck==MyriadDeck.Gallery)
                {
                    var rival=world.WholeShadow(false);
                    if (rival) Project(rival,feet);
                    var keeper=world.WholeShadow(true);
                    if (keeper) Project(keeper,feet);
                }
                Vector3 aim = Aim(actor);
                foreach (var post in world.Enemies.Posts)
                {
                    if (!post.Alive || post.Away || !post.AI || post.Home.Deck != deck) continue;
                    actors[post.Actor] = post;
                    if ((post.Actor.transform.position - feet).sqrMagnitude > 1681f) continue;
                    if (!quiet && Marksman(post)) Shoot(post, aim);
                    if (used < Slots) Project(post.Actor, feet);
                }
            }
            Receive();
        }

        public void Dispose()
        {
            if (closed) return;
            closed = true;
            foreach (var mesh in bloodPanes.Values) if (mesh) Object.Destroy(mesh);
            bloodPanes.Clear();
            fibres.Clear();
            ReleaseTriggers();
            used = 0;
            Receive();
            foreach (var sheet in holes) sheet.Dispose();
            holes.Clear();
            foreach (var mat in projectors) if (mat) Object.Destroy(mat);
            caster = null;
            worn.Clear();
            skin.Clear();
            rigid.Clear();
            if (atlas)
            {
                if (world.Library.Material) world.Library.Material.SetTexture(Figures, null);
                Array.Clear(data, 0, data.Length);
                Shader.SetGlobalVectorArray(Casts, data);
                atlas.Release();
                Object.Destroy(atlas);
            }
            pending = 0;
            foreach (var commands in deferred) commands?.Release();
            foreach (var mesh in poses) if (mesh) Object.Destroy(mesh);
            poses.Clear();
            exposure.Clear();
            foreach (var mesh in accessories.Values) if (mesh) Object.Destroy(mesh);
            accessories.Clear();
            slotBuffer = null;
            buffer?.Release();
            actors.Clear();
            windowBursts.Clear();
            passed.Clear();
            LampOut = Kill = null;
        }
    }

    // 每次扣弹只算一次，散布、连发、弹丸与障碍仍由官方枪械处理。枪本来就有指定目标时不接管。
    [BossRushPack(BossRushPackIds.Myriad)]
    [HarmonyPatch(typeof(ItemAgent_Gun), "TransToFire", new Type[] { typeof(bool) })]
    internal static class MyriadLampAim
    {
        [HarmonyPrefix]
        private static bool Prefix(ItemAgent_Gun __instance, ref bool ___overrideShootPoint,
            ref Vector3 ___overrideShootTargetPoint, out Vector3? __state,
            ref ItemAgent_Gun.GunStates ___gunState, ref int ___burstCounter, ref float ___stateTimer)
        {
            __state = null;
            var paper = MyriadWorld.LivePaper;
            if (paper == null) return true;
            if (paper.StopWindowBurst(__instance, ___burstCounter) || MyriadRoster.Live?.Sight?.LostAim(__instance.Holder) == true)
            {
                // 官方 burstEachShotCooling 到点会每帧重试。丢失视线就结束这一轮，走正常组间冷却。
                if (___gunState == ItemAgent_Gun.GunStates.burstEachShotCooling)
                {
                    ___gunState = ItemAgent_Gun.GunStates.shootCooling;
                    ___burstCounter = 0;
                    ___stateTimer = 0;
                }
                return false;
            }
            if (___overrideShootPoint || !paper.AimLantern(__instance, out var hit)) return true;
            __state = ___overrideShootTargetPoint;
            ___overrideShootTargetPoint = hit;
            ___overrideShootPoint = true;
            return true;
        }

        [HarmonyFinalizer]
        private static void Finalizer(ref bool ___overrideShootPoint, ref Vector3 ___overrideShootTargetPoint,
            Vector3? __state)
        {
            if (!__state.HasValue) return;
            ___overrideShootPoint = false;
            ___overrideShootTargetPoint = __state.Value;
        }
    }

    [BossRushPack(BossRushPackIds.Myriad)]
    [HarmonyPatch(typeof(Projectile), "UpdateMoveAndCheck", new Type[] {})]
    internal static class MyriadPaperShot
    {
        [HarmonyPrefix]
        private static void Prefix(Projectile __instance, bool ___firstFrame, out Vector3? __state)
        {
            var paper = MyriadWorld.LivePaper;
            __state = default;
            if (paper == null || !__instance) return;
            __state = __instance.transform.position;
            paper.Begin(__instance, ___firstFrame);
        }

        [HarmonyPostfix]
        [HarmonyPriority(Priority.First)]
        private static void Postfix(Projectile __instance, Vector3? __state, bool ___dead)
        {
            // 闸拦弹时 Harmony 可能跳过这一对的前置调用。不能从世界原点补画一条弹道。
            if (!__state.HasValue) return;
            var paper = MyriadWorld.LivePaper;
            if (paper != null && __instance) paper.End(__instance, __state.Value, ___dead);
        }
    }

    [BossRushPack(BossRushPackIds.Myriad)]
    [HarmonyPatch(typeof(CharacterMainControl), nameof(CharacterMainControl.Trigger),
        new Type[] {typeof(bool), typeof(bool), typeof(bool)})]
    internal static class MyriadPaperTrigger
    {
        [HarmonyPrefix]
        private static void Prefix(CharacterMainControl __instance, ref bool trigger, ref bool triggerThisFrame)
        {
            if ((trigger || triggerThisFrame) && (MyriadRoster.Live?.Sight?.LostAim(__instance) == true ||
                MyriadWorld.LivePaper?.Blocked(__instance, true) == true ||
                MyriadRoster.Live?.FetchingGun(__instance) == true))
                trigger = triggerThisFrame = false;
        }
    }
}
