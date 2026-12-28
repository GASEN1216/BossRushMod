using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace BossRush
{
    /// <summary>
    /// M 图底图：把主角所在那一层的真模型从正上方拍下来。机器、货架、塌方、这一局开着的检修段都在原位，图和脚下永远对得上，不另画一份。
    /// 表面与水面着色器的 <c>MoonwatchMap</c> pass 用固定光，不受昼夜和送电影响；墙顶和被切开的墙身画成剖面线，没切开的层不画洞顶的底面。
    /// 只在打开地图时拍，拍完留在显存里，换层或退图就放掉。
    /// </summary>
    internal sealed class MoonwatchMapPlate : IDisposable
    {
        private const string PassName = "MoonwatchMap";
        /// <summary>每米几个像素；整张图最窄、最宽多少像素。</summary>
        private const float Density = 12f, Narrow = 640f, Wide = 1536f;
        /// <summary>楼里从脚上多高切开；移动的货架、吊车隔多久重拍一次。</summary>
        private const float CutHeight = 2.3f, Fresh = 20f, GalleryDeck = 6.85f, GalleryDoor = 2.6f;
        private static readonly int Band = Shader.PropertyToID("_MoonwatchMapBand"), Decal = Shader.PropertyToID("_Decal"),
            BaseMap = Shader.PropertyToID("_BaseMap");

        private readonly Transform root, regions;
        private Sprite plate;
        private string layer;
        private int revision;
        private float height, takenAt;

        internal MoonwatchMapPlate(Transform world)
        {
            root = world;
            regions = world.Find("Visual/Regions");
            if (!regions) throw new InvalidOperationException("Visual/Regions");
        }

        /// <summary>楼里的几层：头顶有楼板，从脚上两米多切开往下看。</summary>
        private static bool Roofed(string id) { return id == "gallery" || id == "upper" || id == "tower"; }

        /// <summary>带贴图的贴花（标线、井盖、水渍、落叶）四周靠透明度淡掉，地图这个 pass 不混合，画出来是一整块实心方块。</summary>
        private static bool Stamped(Material material)
        {
            return material.HasProperty(Decal) && Mathf.Abs(material.GetFloat(Decal) - 1f) < .5f && material.HasProperty(BaseMap) && material.GetTexture(BaseMap);
        }

        /// <summary>取当前层的底图；层、机关状态、楼层高低都没变，又是刚拍的，就用上一张。</summary>
        internal Sprite Take(string id, int state, Vector3 origin, float width, float depth, Vector3 feet)
        {
            bool roofed = Roofed(id);
            if (plate && layer == id && revision == state && Time.unscaledTime - takenAt < Fresh && (!roofed || Mathf.Abs(feet.y - height) < 1.2f)) return plate;
            Release();
            layer = id;
            revision = state;
            height = feet.y;
            takenAt = Time.unscaledTime;
            Transform region = regions.Find(id);
            // 厂房只拿掉头顶的桥机；露天的几层不切
            // 维修廊道上下差七米多：下门口比长廊低四米，坝顶那头又高三米。站哪儿都从长廊上头切、从下门口起算亮，不然要么长廊是空的，要么画成坝顶的路面
            float ceiling = roofed ? (id == "gallery" ? GalleryDeck : feet.y) + CutHeight : id == "G" ? origin.y + 5.5f : 60f;
            float cut = roofed || id == "G" ? 1f : 0f;
            var band = region ? new Vector4(0f, 0f, 1f, cut) : new Vector4((id == "gallery" ? GalleryDoor : feet.y) - .9f, .2f, .4f, cut);
            plate = Shoot(id, region, origin, width, depth, ceiling, band);
            return plate;
        }

        private Sprite Shoot(string id, Transform region, Vector3 origin, float width, float depth, float ceiling, Vector4 band)
        {
            int w = Mathf.RoundToInt(Mathf.Clamp(width * Density, Narrow, Wide)), h = Mathf.Max(1, Mathf.RoundToInt(w * depth / width));
            var big = RenderTexture.GetTemporary(w * 2, h * 2, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var small = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { useMipMap = true, autoGenerateMips = true };
            var active = RenderTexture.active;
            var commands = new CommandBuffer { name = "MoonwatchMapPlate" };
            int drawn = 0;
            try
            {
                Vector3 middle = new Vector3(origin.x + width * .5f, ceiling, origin.z + depth * .5f);
                var view = Matrix4x4.Scale(new Vector3(1f, 1f, -1f)) * Matrix4x4.TRS(middle, Quaternion.Euler(90f, 0f, 0f), Vector3.one).inverse;
                commands.SetRenderTarget(big);
                commands.ClearRenderTarget(true, true, Color.clear);
                commands.SetViewProjectionMatrices(view, Matrix4x4.Ortho(width * -.5f, width * .5f, depth * -.5f, depth * .5f, .01f, 90f));
                commands.SetGlobalVector(Band, band);
                Transform greens = root.Find("MoonwatchGreens");
                foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(false))
                {
                    // 站在圆顶检修环道上时，圆顶壳是用 forceRenderingOff 藏掉的，画进来会把脚下的环道整圈盖住
                    if (!renderer.enabled || renderer.forceRenderingOff || renderer.shadowCastingMode == ShadowCastingMode.ShadowsOnly) continue;
                    Bounds b = renderer.bounds;
                    if (b.max.x < origin.x || b.min.x > origin.x + width || b.max.z < origin.z || b.min.z > origin.z + depth || b.min.y > ceiling) continue;
                    // 四层观测室上下叠着，别的层不能混进来
                    if (region && renderer.transform.IsChildOf(regions) && !renderer.transform.IsChildOf(region)) continue;
                    // 草木只在镜头周围三十来米才有，画进来就是以人为中心的一团绿
                    if (greens && renderer.transform.IsChildOf(greens)) continue;
                    var filter = renderer.GetComponent<MeshFilter>();
                    Mesh mesh = filter ? filter.sharedMesh : null;
                    if (!mesh) continue;
                    var materials = renderer.sharedMaterials;
                    for (int i = 0; i < mesh.subMeshCount && i < materials.Length; i++)
                    {
                        int pass = materials[i] ? materials[i].FindPass(PassName) : -1;
                        if (pass < 0 || Stamped(materials[i])) continue;
                        commands.DrawMesh(mesh, renderer.localToWorldMatrix, materials[i], i, pass);
                        drawn++;
                    }
                }
                Graphics.ExecuteCommandBuffer(commands);
                Graphics.Blit(big, small);
                RenderTexture.active = active;
                var texture = new Texture2D(w, h, TextureFormat.RGBA32, true, false)
                    { name = "MoonwatchFloor_" + id, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, hideFlags = HideFlags.HideAndDontSave };
                texture.Apply(false, true);
                Graphics.CopyTexture(small, texture);
                var made = Sprite.Create(texture, new Rect(0, 0, w, h), new Vector2(.5f, .5f), w / width, 0, SpriteMeshType.FullRect);
                made.name = texture.name;
                ModBehaviour.DevLog("[Moonwatch] MAP_PLATE " + id + " " + w + "x" + h + " drawn=" + drawn);
                return made;
            }
            finally
            {
                RenderTexture.active = active;
                commands.Release();
                RenderTexture.ReleaseTemporary(big);
                small.Release();
                UnityEngine.Object.Destroy(small);
            }
        }

        internal void Release()
        {
            if (!plate) return;
            UnityEngine.Object.Destroy(plate.texture);
            UnityEngine.Object.Destroy(plate);
            plate = null;
        }

        public void Dispose()
        {
            Release();
            Shader.SetGlobalVector(Band, Vector4.zero);
        }
    }
}
