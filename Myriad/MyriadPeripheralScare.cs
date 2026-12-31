using System;
using System.Collections.Generic;
using Duckov.Utilities;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BossRush
{
    internal sealed partial class MyriadKits
    {
        // Interior 合批后已释放 CPU 顶点，两个原件仍由本趟房屋包持有，共用屋坐标且无变换。
        internal Mesh GlimpseFurniture(string key)
        {
            Mesh part;
            return meshes.TryGetValue(key+"_furniture",out part) ? part : null;
        }

        internal Mesh GlimpseSign(int notice) { return signs[notice]; }
    }

    internal sealed partial class MyriadHouse
    {
        internal Mesh LitFrame { get { return lights.sharedMesh; } }
        internal MyriadKits.Kit LitKit { get { return shownKit; } }
    }

    // 观察镜头地面落点、准星与模型转身。只认有实物依托的角，找不到就放弃这一扫。
    internal sealed class MyriadPeripheralScare : IDisposable
    {
        private readonly MyriadWorld world;
        private readonly System.Random draw;
        private readonly int limit;
        private float next, fast, retry, started;
        private int count, style;
        private float span = .55f;
        private bool sampled, shown, still;
        private Vector3 previousGround, previousAim, previousFacing, position;
        private Vector2 direction, sweep, screenFlow, lastView;
        private Texture2D pale, upside, grasp;
        internal Texture2D Grasp { get { return grasp; } }
        private Material grain;
        private BossRushGroundSheet face;
        private MyriadEcho doubleAtDoor;
        /// <summary>门边歪头的那个人站在哪儿。它是真模型，黑里要有光才看得见。</summary>
        internal Vector3? Figure { get { return shown && style == 2 ? position - Vector3.up*.82f : (Vector3?)null; } }
        private List<Vector3> surface;
        private List<int> triangles;
        private Vector3[] features, lampFeatures;

        internal (int Limit,int Count,float Next) Budget { get { return (limit,count,next); } }

        internal MyriadPeripheralScare(MyriadWorld owner, System.Random rng, (int Limit,int Count,float Next) prior)
        {
            world = owner;
            draw = rng;
            count = prior.Count;
            limit = prior.Limit==0 ? draw.Next(2, 4) : prior.Limit;
            next = prior.Limit==0 ? Time.time + 30 : prior.Next;
        }

        // 两张脸、一只按在窗纸上的手，各画一回，每帧描几行。等到要用时再整张画会卡一下。
        private const int Wide = 160, Tall = 208, Rows = 6;
        private Color32[] ink;
        private int inked;

        private void Prepare(int rows)
        {
            if (grasp) return;
            if (ink == null) ink = new Color32[Wide*Tall];
            for (int end = Mathf.Min(Tall, inked+rows); inked < end; ++inked)
                for (int x=0; x<Wide; ++x)
                {
                    float u = (x+.5f)*2/Wide-1, v = (inked+.5f)*2/Tall-1;
                    ink[x+inked*Wide] = upside ? Clutch(u*Wide/Tall,v) : Paint(u,v,pale);
                }
            if (inked < Tall) return;
            var paper = new Texture2D(Wide, Tall, TextureFormat.RGBA32, true)
                { name = upside ? "MyriadGrasp" : pale ? "MyriadLintel" : "MyriadPale", wrapMode = TextureWrapMode.Clamp,
                  mipMapBias = -.45f, filterMode = FilterMode.Trilinear };
            paper.SetPixels32(ink);
            paper.Apply(true,true);
            inked = 0;
            if (!pale) pale = paper;
            else if (!upside) upside = paper;
            else { grasp = paper; ink = null; }
        }

        private static Vector3 Ground(Vector3 v) { v.y = 0; return v; }
        // 以玩家脚下为圆心，俯视相机的高度和平视相机的斜向深度都不参与。
        private static bool InDoorRange(Vector3 feet, Vector3 at)
        {
            return Ground(at - feet).sqrMagnitude <= 13f * 13f;
        }
        private static Vector2 Flat(Camera cam, Vector3 delta)
        {
            return new Vector2(Vector3.Dot(delta, cam.transform.right), Vector3.Dot(delta, cam.transform.up));
        }

        internal void Tick(bool blocked)
        {
            var who = CharacterMainControl.Main;
            Prepare(Rows);
            if (blocked || !who || !who.characterModel || !shown && (count >= limit || Time.time < next))
            {
                if (shown) Hide();
                sampled = false;
                fast = 0;
                return;
            }
            var camera = GameCamera.Instance ? GameCamera.Instance.renderCamera : null;
            float dt = Time.unscaledDeltaTime;
            if (!camera || dt <= 0)
            {
                Hide();
                sampled = false;
                return;
            }
            var p = who.transform.position;
            // 第一人称只转头不移镜头，拿眼前三米的一点来量甩头有多快。
            bool level = MyriadView.EyeLevel(camera);
            var ray = camera.ViewportPointToRay(new Vector3(.5f,.5f,0));
            if (!level && ray.direction.y > -.01f) { Hide(); sampled = false; return; }
            var center = level ? ray.origin + Ground(ray.direction).normalized * Reach : ray.GetPoint((p.y - ray.origin.y) / ray.direction.y);
            var aim = who.GetCurrentAimPoint();
            var facing = Ground(who.characterModel.transform.forward).normalized;
            var motion = Ground(center - previousGround) / dt;
            var pointer = Ground(aim - previousAim) / dt;
            float yaw = Vector3.Angle(facing, previousFacing) / dt;
            var turn = (facing - previousFacing) * (6f / dt);
            previousGround = center;
            previousAim = aim;
            previousFacing = facing;
            if (!sampled) { sampled = true; fast = 0; return; }
            float pan = motion.magnitude / 8.4f;
            float cursor = pointer.magnitude / 23f;
            float spin = yaw / 178f;
            Vector3 dominant = pan >= cursor && pan >= spin ? motion : cursor >= spin ? pointer : turn;
            Vector2 dir = Flat(camera, dominant).normalized;
            if (shown)
            {
                // 准星、转身和相机不一定同向。武器还在朝原方向摆动时，实际画面可能已经回扫。
                // 用生成时预计的划出方向与当前门框的真实屏幕位移独立核对，不能被更快的准星信号盖掉。
                var view=camera.WorldToViewportPoint(position);
                var flow=((Vector2)view-lastView)/dt;
                lastView=view;
                bool back=Reversed(flow,screenFlow);
                float age = (Time.unscaledTime-started) * .55f/span;
                // 第一人称转头快，门框一眨眼就扫到正中。让它再近一些才散，不然只剩两三帧。
                if (back || !InDoorRange(p, position) || Vanish(view, age, dir, direction,
                    dominant.sqrMagnitude > 2.25f, level ? .08f : .20f))
                    Hide();
                else if (face != null && style != 2) { FaceCamera(camera); Fade(age); }
                return;
            }
            if (Mathf.Max(pan, Mathf.Max(cursor, spin)) < 1f || dir.sqrMagnitude < .5f)
            {
                fast = 0;
                return;
            }
            if (Vector2.Dot(dir, sweep) < .45f) fast = 0;
            sweep = dir;
            fast += Mathf.Min(dt, .05f);
            if (fast < .08f || Time.time < retry) return;
            retry = Time.time + .09f;
            int requested = draw.Next(3);
            // 只甩准星或原地转身时镜头几乎不走，门边那一点不会自己滑出画面，就让它少留一会儿。
            still = pan < 1f;
            Vector3 at;
            if (!Choose(camera, p, aim, motion, dir, requested, out at)) return;
            Reveal(camera, who, at, dir, requested);
        }

        private const float Reach = 3f;

        // 照眼下的甩法，十分之一秒后这一点在画面上往哪儿走了多远。
        private static Vector2 Drift(Camera cam, Vector3 at, Vector3 view, Vector3 motion)
        {
            Vector3 later = at - motion*.1f;
            if (MyriadView.EyeLevel(cam))
            {
                var eye = cam.transform;
                float turn = Vector3.Dot(motion, Ground(eye.right).normalized) / Reach * .1f * Mathf.Rad2Deg;
                later = eye.position + Quaternion.AngleAxis(-turn, Vector3.up) * (at - eye.position);
            }
            return (Vector2)(cam.WorldToViewportPoint(later) - view) * 10f;
        }

        private static bool Reversed(Vector2 current,Vector2 original)
        {
            // 每秒不到视口宽度的 4% 属于跟随抖动；与截取落点时相同，按视口速度判断。
            return current.sqrMagnitude>.04f*.04f && Vector2.Dot(current.normalized,original)<-.1f;
        }

        private static bool Vanish(Vector3 v, float age, Vector2 dir, Vector2 born, bool moving, float middle = .20f)
        {
            return age >= .55f || v.z <= 0 || v.x < -.02f || v.x > 1.02f || v.y < -.02f || v.y > 1.02f ||
                Mathf.Abs(v.x-.5f) <= middle && v.y >= .30f && v.y <= .70f ||
                moving && Vector2.Dot(dir, born) < -.1f;
        }

        private bool Choose(Camera cam, Vector3 p, Vector3 aim, Vector3 motion, Vector2 dir, int kind, out Vector3 result)
        {
            result = default;
            float best = float.MaxValue;
            Vector2 cursor = cam.WorldToViewportPoint(aim);
            Vector2 aimVector = Flat(cam, Ground(aim - p));
            bool level = MyriadView.EyeLevel(cam);
            for (int dz = -1; dz <= 1; ++dz)
                for (int dx = -1; dx <= 1; ++dx)
                {
                    var room = world.Find(world.Current, p + new Vector3(dx*24,0,dz*24));
                    if (room == null) continue;
                    for (int wall = 0; wall < 4; ++wall)
                    {
                        if ((room.Doors & ~room.RaisedSide & (1<<wall)) == 0) continue;
                        Vector3 outward = wall == 0 ? Vector3.forward : wall == 1 ? Vector3.right :
                            wall == 2 ? Vector3.back : Vector3.left;
                        for (int edge = -1; edge <= 1; edge += 2)
                        {
                            var across=Vector3.Cross(Vector3.up,outward);
                            float height=kind==1?2.33f:kind==2?.82f:1.23f;
                            Vector3 foot = room.Position + outward*(kind == 2 ? 9.05f : 9.37f) +
                                across * edge * (room.LaneHalf-(kind == 2 ? .53f : .48f));
                            Vector3 at = foot + Vector3.up * height;
                            if(kind!=2 && !level && (room.Deck==MyriadDeck.Gallery || room.Deck==MyriadDeck.Well && room.Front!="well10" &&
                                room.Front!="well11" && room.Front!="well12" && room.Front!="well13"))
                            {
                                // 3 米门楣上方还有 3.53 米的瓦坡。把上沿留在内檐之下，切向仍对齐原门柱。
                                // 若是远侧门，回推会让脸穿到墙外，保持原来靠内的门边点。
                                Vector3 eye=cam.transform.position-room.Position;
                                float t=(3.86f-height)/(eye.y-3.86f);
                                float depth=8.61f+(8.61f-Vector3.Dot(eye,outward))*t;
                                if(depth<9.37f)
                                {
                                    float rim=edge*(room.LaneHalf-.43f);
                                    float side=rim+(rim-Vector3.Dot(eye,across))*t;
                                    if(depth<6.42f || Mathf.Abs(side)>room.LaneHalf+1.3f)continue;
                                    foot=room.Position+outward*depth+across*side;
                                    at=foot+Vector3.up*height;
                                }
                            }
                            if (!InDoorRange(p, foot)) continue;
                            Vector3 v = cam.WorldToViewportPoint(at);
                            if (v.z <= 0 || v.y < .15f || v.y > .85f || v.x < .10f || v.x > .90f ||
                                (v.x > .22f && v.x < .78f) || ((Vector2)v - cursor).sqrMagnitude < .0225f) continue;
                            var offset = new Vector2((v.x-.5f)*cam.aspect, v.y-.5f);
                            bool trailing = Vector2.Dot(offset, dir) < 0;
                            // 沿镜头速度前推，取最先擦过屏幕的一侧。迎面点还须偏离瞄向。
                            Vector2 velocity = Drift(cam, at, v, motion);
                            float exit = Mathf.Min(EdgeTime(v.x, velocity.x), EdgeTime(v.y, velocity.y));
                            bool lingering = still && trailing && exit > .45f;
                            if (exit < .25f || exit > (level ? .7f : .45f) && !lingering) continue;
                            if (!trailing)
                            {
                                // 平视时往前的方向投到画面上是零，夹角要在地面上量。
                                float angle = level ? Vector3.Angle(Ground(aim - p), Ground(at - p)) :
                                    Vector2.Angle(aimVector, Flat(cam, Ground(at - p)));
                                if (angle < 25f || angle > (level ? 46f : 40f)) continue;
                            }
                            float score = lingering ? .2f + offset.magnitude*.1f : Mathf.Abs(.35f-exit);
                            if (score >= best || Physics.Linecast(p+Vector3.up*.91f, at,
                                GameplayDataSettings.Layers.fowBlockLayers.value | (1<<6), QueryTriggerInteraction.Ignore)) continue;
                            // 半扇门背后必须真有支承面，不能把影子架在收起的吊桥上。
                            RaycastHit hit;
                            if (!Physics.Raycast(foot+Vector3.up*.4f,Vector3.down,out hit,.78f,1<<7,
                                QueryTriggerInteraction.Ignore) || hit.rigidbody != room.Body) continue;
                            if (kind == 2 && Physics.CheckCapsule(foot + Vector3.up*.34f, foot + Vector3.up*1.25f,
                                .3f, 1<<6, QueryTriggerInteraction.Ignore)) continue;
                            if (!Exposed(cam,room,at,kind)) continue;
                            best = score;
                            result = at;
                            screenFlow=lingering ? Vector2.zero : velocity.normalized;
                            span=lingering ? .34f : .55f;
                            lastView=v;
                        }
                    }
                }
            return best < float.MaxValue;
        }

        /// <summary>刚演过一出大的，歇一阵再来，别挤在一块儿。</summary>
        internal void Rest(float seconds) { next = Mathf.Max(next, Time.time + seconds); }

        // 孤灯的两个背影同样要在实机镜头里看清头肩。只复用查线缓存，不触发余光抽签、计时或转向。
        internal bool ExposedDouble(Camera camera, MyriadHouse room, Vector3 foot)
        {
            return Exposed(camera, room, foot + Vector3.up*.82f, 2);
        }

        // 角色看得见门，俯视相机却可能只见门楣和瓦檐。对眼窝、裂口及扒住门框的手分别查线。
        // 冷却、禁用及平常行走均不进此路径。只在一个合格候选优于当前结果时读一次本屋网格。
        private bool Exposed(Camera camera,MyriadHouse room,Vector3 at,int kind)
        {
            if (features==null) features=new Vector3[5];
            Vector3 right=camera.transform.right,up=camera.transform.up;
            if(kind==1)
            {
                right*=LintelWidth;up*=LintelHeight;
                features[0]=at-right*.47f+up*.21f;
                features[1]=at+up*.21f;
                features[2]=at-right*.25f-up*.22f;
                features[3]=at+right*.33f+up*.39f;
                features[4]=at+right*.72f+up*.25f;
            }
            else if(kind==0)
            {
                // 湿发、眼窝和裂口本身近黑。把需要保留的额角、两边嘴角和下颌都放进查线范围。
                right*=GrinWidth;up*=GrinHeight;
                features[0]=at-right*.35f+up*.45f;
                features[1]=at+right*.18f+up*.28f;
                features[2]=at-up*.63f;
                features[3]=at-right*.34f-up*.46f;
                features[4]=at+right*.34f-up*.46f;
            }
            else
            {
                features[0]=at-right*.155f+up*.08f;
                features[1]=at+right*.155f+up*.08f;
                features[2]=at+up*.4f;
                features[3]=at-right*.24f-up*.08f;
                features[4]=at+right*.24f-up*.08f;
            }
            var eye=camera.transform.position;
            if(MyriadView.EyeLevel(camera))
            {
                // 人站在同一层平视，直接看有没有东西挡着，不用再管头顶的瓦檐。
                foreach(var v in features)
                    if(Physics.Linecast(eye,v,room.ObstacleLayers|(1<<7),QueryTriggerInteraction.Ignore))return false;
                return true;
            }
            for(int i=0;i<features.Length;i++)
            {
                var v=features[i];var ray=eye-v;
                // 上面一层切走后碰撞依然存在。只取本层至最高梁的镜头射线。
                if(ray.y<1f || Physics.Linecast(v+ray*((room.Position.y+6.7f-v.y)/ray.y),v,
                    room.ObstacleLayers|(1<<7),QueryTriggerInteraction.Ignore))return false;
                features[i]=v-room.Position;
            }
            var origin=eye-room.Position;
            // 着色后的朱窗与合并后的室内都已 UploadMeshData(true)，从原件检查同一组面。
            return ClearMesh(room.Windows,origin,room.WholePaneSource()) &&
                ClearMesh(room.Interior,origin,world.Library.MeshFor(room.Key+"_deck")) &&
                ClearMesh(room.Interior,origin,world.Library.GlimpseFurniture(room.Key)) &&
                ClearLamps(room,origin);
        }

        // 初装时用整副灯，门色启用后用实际组合的铜盏和各边灯纸。反变换五条视线，
        // 不复制网格，不回读已放弃 CPU 副本的合批结果，也不为亮灯屋跳过遮挡。
        private bool ClearLamps(MyriadHouse room,Vector3 eye)
        {
            var lamps=room.Lamps;
            if(!lamps || !lamps.enabled || !lamps.gameObject.activeInHierarchy)return true;
            var frame=room.LitFrame;
            if(!frame || frame.isReadable)return ClearMesh(lamps,eye,frame);
            var kit=room.LitKit;
            if(kit==null || !ClearMesh(lamps,eye,kit.Wicks))return false;
            if(lampFeatures==null)lampFeatures=new Vector3[features.Length];
            for(int side=0;side<4;side++)
            {
                int index=room.Notice(side);
                if(index==0)continue;
                var sign=world.Library.GlimpseSign(index);
                if(!sign || !sign.isReadable)return false;
                var inverse=MyriadKits.LanternPlacement(room.RailLamps,side).inverse;
                for(int i=0;i<features.Length;i++)lampFeatures[i]=inverse.MultiplyPoint3x4(features[i]);
                if(!ClearPart(sign,inverse.MultiplyPoint3x4(eye),lampFeatures))return false;
            }
            return true;
        }

        // 屋身的三个静态网格共用同一原点。只考察能和这束短射线相交的面，不注册碰撞体。
        private bool ClearMesh(MeshRenderer part,Vector3 eye,Mesh mesh)
        {
            if(!part || !part.enabled || !part.gameObject.activeInHierarchy)return true;
            if(!mesh)return true;
            if(!mesh.isReadable)return false;
            return ClearPart(mesh,eye,features);
        }

        private bool ClearPart(Mesh mesh,Vector3 eye,Vector3[] features)
        {
            if(surface==null){surface=new List<Vector3>();triangles=new List<int>();}
            mesh.GetVertices(surface);
            Vector3 min=features[0],max=min;
            float top=mesh.bounds.max.y;
            for(int i=0;i<features.Length;i++)
            {
                var v=features[i];
                var end=v+(eye-v)*Mathf.Clamp01((top-v.y)/(eye.y-v.y));
                min=Vector3.Min(min,Vector3.Min(v,end));
                max=Vector3.Max(max,Vector3.Max(v,end));
            }
            if(top<min.y)return true;
            for(int partId=0;partId<mesh.subMeshCount;partId++)
            {
                mesh.GetTriangles(triangles,partId);
                for(int t=0;t<triangles.Count;t+=3)
                {
                    Vector3 a=surface[triangles[t]],b=surface[triangles[t+1]],c=surface[triangles[t+2]];
                    if(a.x<min.x&&b.x<min.x&&c.x<min.x || a.x>max.x&&b.x>max.x&&c.x>max.x ||
                       a.z<min.z&&b.z<min.z&&c.z<min.z || a.z>max.z&&b.z>max.z&&c.z>max.z ||
                       a.y<min.y&&b.y<min.y&&c.y<min.y)continue;
                    Vector3 u=b-a,v=c-a;
                    for(int i=0;i<features.Length;i++)
                    {
                        Vector3 from=features[i],d=eye-from;
                        Vector3 cross=Vector3.Cross(d,v);
                        float determinant=Vector3.Dot(u,cross);
                        if(Mathf.Abs(determinant)<.000001f)continue;
                        Vector3 delta=from-a;
                        float x=Vector3.Dot(delta,cross)/determinant;
                        if(x<0||x>1)continue;
                        Vector3 normal=Vector3.Cross(delta,u);
                        float z=Vector3.Dot(d,normal)/determinant;
                        if(z<0||x+z>1)continue;
                        float distance=Vector3.Dot(v,normal)/determinant;
                        if(distance>0&&distance<1)return false;
                    }
                }
            }
            return true;
        }

        private static float EdgeTime(float value, float speed)
        {
            if (Mathf.Abs(speed) < .001f) return float.MaxValue;
            return ((speed > 0 ? 1 : 0) - value) / speed;
        }

        private void Reveal(Camera cam, CharacterMainControl who, Vector3 at, Vector2 dir, int requested)
        {
            position = at;
            direction = dir;
            style = requested;
            if (style == 2)
            {
                var facing = Ground(who.transform.position - at);
                if (facing.sqrMagnitude < 1) return;
                doubleAtDoor = MyriadEcho.Capture(who, world.Root, false);
                if (doubleAtDoor == null) return;
                doubleAtDoor.Tilt(45f);
                doubleAtDoor.Place(at - Vector3.up*.82f, Quaternion.LookRotation(facing));
            }
            else
            {
                if (!grain)
                {
                    grain = new Material(BossRushFxMaterials.Get(BossRushFxBlend.Alpha, Texture2D.whiteTexture));
                    face = new BossRushGroundSheet(world.Root, "PaleGrin", grain, 1, 2, 2, 53);
                    face.Uv[0] = Vector2.zero; face.Uv[1] = Vector2.right;
                    face.Uv[2] = Vector2.up; face.Uv[3] = Vector2.one;
                }
                while (style == 1 ? !upside : !pale) Prepare(Tall);
                var sheet = style == 0 ? pale : upside;
                if (grain.HasProperty("_BaseMap")) grain.SetTexture("_BaseMap", sheet);
                if (grain.HasProperty("_MainTex")) grain.SetTexture("_MainTex", sheet);
                FaceCamera(cam);
                Fade(0f);
                face.Shown = true;
            }
            ++count;
            started = Time.unscaledTime;
            shown = true;
            next = Time.time + 180f + (float)draw.NextDouble()*120;
            if (draw.Next(10) == 0) world.sounds.Whisper("P14", at, .15f);
        }

        // 半拍洇出来，末了再洇回纸里。回头去看时照旧一眼都不留。
        private void Fade(float age)
        {
            float alpha = Mathf.SmoothStep(0,1,(age+.012f)/.055f) * Mathf.SmoothStep(0,1,(.55f-age)/.09f);
            face.Fill(new Color(.93f,.97f,1,.97f*alpha).linear);
        }

        // 官方镜头在 1280 宽时约 46 像素/米，倒挂眼窝、四指与甲尖都要能分开读。
        // 半宽、半高与查线共用。手仍藏在门楣下，卷起的指尖没有伸到画面中心。
        private const float LintelWidth=.755f, LintelHeight=.749f, GrinWidth=.54f, GrinHeight=.69f;
        private void FaceCamera(Camera cam)
        {
            Vector3 x = cam.transform.right * (style == 0 ? GrinWidth : LintelWidth);
            Vector3 y = cam.transform.up * (style == 0 ? GrinHeight : LintelHeight);
            face.Points[0] = position - x - y;
            face.Points[1] = position + x - y;
            face.Points[2] = position - x + y;
            face.Points[3] = position + x + y;
            face.Reshape();
        }

        private static float Soft(float from, float to, float x) { return Mathf.SmoothStep(0,1,(x-from)/(to-from)); }
        private static float Bell(float x, float y) { return Mathf.Exp(-x*x-y*y); }
        private static float Bone(float u, float v, float ax, float ay, float bx, float by, float thick, float thin)
        {
            float dx = bx-ax, dy = by-ay, t = Mathf.Clamp01(((u-ax)*dx+(v-ay)*dy)/(dx*dx+dy*dy));
            float x = u-ax-dx*t, y = v-ay-dy*t;
            return Mathf.Sqrt(x*x+y*y) - Mathf.Lerp(thick,thin,t);
        }

        // a 向右，b 向额头。旧纸糊的脸，颧骨下凹进去，眼窝是两团往下淌的墨，嘴是扯开的一道口子。
        private static float Head(float a, float b, out float cover)
        {
            float n = Mathf.PerlinNoise(a*3.1f+11,b*3.7f+5)-.5f, f = Mathf.PerlinNoise(a*17+23,b*21+29)-.5f;
            float wide = Mathf.Abs(a);
            float x = a/(.64f*Mathf.Lerp(1,.70f,Soft(-.05f,-.92f,b))), y = (b+.05f)/.93f, r2 = x*x+y*y;
            cover = Soft(1.02f,.95f,Mathf.Sqrt(r2)+f*.035f);
            float tone = .94f-.29f*r2+n*.20f+f*.12f - .34f*Bell((wide-.42f)/.15f,(b+.26f)/.24f);
            float run = Mathf.PerlinNoise(a*23+31,2.3f);
            for (int s=-1; s<2; s+=2)
            {
                float ex = a-s*.275f, ey = s<0 ? .095f : .125f;
                float qx = ex/(s<0 ? .185f : .165f), qy = (b-ey+s*ex*.24f)/(s<0 ? .108f : .128f);
                float q = Mathf.Sqrt(qx*qx+qy*qy)+n*.30f;
                tone = Mathf.Lerp(tone*.42f,tone,Soft(.8f,2.25f,q));
                tone = Mathf.Lerp(.012f,tone,Soft(.74f,1.12f,q));
                float drip = Soft(.62f,.78f,run)*Soft(.15f,.05f,Mathf.Abs(ex))*Soft(ey-.12f-.62f*run,ey-.02f,b)*Soft(ey+.02f,ey-.08f,b);
                tone = Mathf.Lerp(tone,.06f,drip*.85f);
            }
            tone = Mathf.Lerp(tone,.14f,.5f*Bell((wide-.055f)/.032f,(b+.20f)/.04f));
            float lip = -.50f+.17f*a*a+(Mathf.PerlinNoise(a*7+31,4.1f)-.5f)*.05f;
            float gap = (.012f+.043f*Soft(.26f,0,Mathf.Abs(a+.03f)))*Soft(.53f,.40f,wide);
            float torn = Mathf.Abs(b-lip)+.12f*Soft(.40f,.55f,wide);
            tone = Mathf.Lerp(tone*.55f,tone,Soft(gap,gap+.15f,torn));
            return Mathf.Lerp(.01f,tone,Soft(gap-.012f,gap+.026f,torn));
        }

        // 正着的一张从门边探出来，湿头发盖住半边。倒着的一张从檐下垂下来，颈子和手腕都化进影子里，没有切口。
        private static Color32 Paint(float u, float v, bool hanging)
        {
            float cover, tone, alpha;
            float lank = Mathf.PerlinNoise(u*(hanging ? 8.5f : 7.5f)+41,v*.9f+3);
            float fine = Mathf.PerlinNoise(u*32+47,v*1.5f+13), hair;
            if (!hanging)
            {
                tone = Head(u*.98f,v*.98f+.02f,out cover);
                float side = Mathf.Abs(u+.07f+(Mathf.PerlinNoise(v*2.1f+8,1.7f)-.5f)*.16f);
                hair = Mathf.Max(Soft(.30f,.60f,side+(lank-.5f)*.46f)*Soft(-1.02f,-.55f+.35f*lank,v),
                    Soft(.40f,.66f,v+(lank-.5f)*.46f-u*.22f));
                float crown = Mathf.Max(v,0);
                hair *= Soft(1.04f,.84f,Mathf.Sqrt(u*u*1.085f+crown*crown))*Mathf.Lerp(.72f,1,Soft(.30f,.56f,fine));
                // 额前一束湿发拨向右边，留一片斜弧形的纸白。缩到实机约 30 像素时，
                // 不让发束和两眼连成一整片黑；少数细发跨过额角，眼窝仍留足墨色。
                float part = Soft(-.58f,-.40f,u)*Soft(.25f,.015f,u)*Soft(.10f,.275f,v)*
                    Soft(.80f,.56f,v+.16f*u+(lank-.5f)*.13f);
                float strands=Soft(.655f,.86f,fine);
                hair*=1-part*(.99f-.35f*strands);
                tone=Mathf.Lerp(tone,Mathf.Max(tone,.94f+(fine-.5f)*.10f),part*.86f);
                tone = Mathf.Lerp(tone,.035f+.07f*fine,hair);
                alpha = Mathf.Max(cover,hair*.96f)*Soft(-1,-.80f,v+(lank-.5f)*.25f);
            }
            else
            {
                tone = Head((u+.25f)*1.25f,(.27f-v)*1.18f,out cover);
                float side = Mathf.Abs(u+.25f);
                hair = Soft(-.12f,-.42f,v+(lank-.5f)*.34f)*Soft(.60f,.40f,side+(lank-.5f)*.30f)*Soft(-1,-.70f,v+(lank-.5f)*.62f);
                hair *= Mathf.Lerp(.62f,1,Soft(.28f,.55f,fine));
                float neck = Soft(.36f,.24f,side+(lank-.5f)*.12f)*Soft(.62f,.80f,v)*Soft(1,.86f,v);
                tone = Mathf.Lerp(tone,.04f+.06f*fine,Mathf.Max(hair,neck));
                alpha = Mathf.Max(Mathf.Max(cover*Soft(1,.80f,v),hair*.95f),neck*.9f);
                // 肩头从檐口的阴影里探出来，袖缘绕到腕后，防止在亮地板前只剩一只悬空的手。
                if (v>.43f && u>-.1f)
                {
                    float sleeve=Bone(u,v,.01f,.85f,.52f,.77f,.22f,.165f);
                    float edge=Soft(.035f,-.03f,sleeve)*Soft(1,.84f,v)*Soft(-.10f,.19f,u);
                    tone=Mathf.Lerp(tone,.05f+.09f*fine+.085f*Soft(-.08f,0,sleeve),edge);
                    alpha=Mathf.Max(alpha,edge*.94f);
                }
                if (u > .2f)
                {
                    // 掌根收进檐下，四根指头扒着边沿，长短不一。
                    float d = Bone(u,v,.52f,.90f,.53f,.60f,.195f,.19f), nail = 1;
                    for (int i=0; i<4; ++i)
                    {
                        float x = .32f+.14f*i, knuckle = i==0||i==3 ? .43f : .35f, bend = (i-1.4f)*.034f;
                        float tip = i==0 ? .21f : i==1 ? .10f : i==2 ? .12f : .25f, tx = x+bend*.35f-.015f;
                        d = Mathf.Min(d,Mathf.Min(Bone(u,v,x,.64f,x+bend,knuckle,.069f,.059f),
                            Bone(u,v,x+bend,knuckle,tx,tip,.061f,.036f)));
                        nail = Mathf.Min(nail,Mathf.Sqrt((u-tx)*(u-tx)+(v-tip+.01f)*(v-tip+.01f)*.64f));
                    }
                    float hand = Soft(.018f,-.012f,d)*Soft(1,.82f,v);
                    float skin = .48f+.43f*Mathf.Clamp01(-d/.043f)+(Mathf.PerlinNoise(u*19+3,v*15+37)-.5f)*.2f-.54f*Soft(.72f,.92f,v);
                    tone = Mathf.Lerp(tone,Mathf.Lerp(skin,.05f,Soft(.045f,0,nail)),hand);
                    alpha = Mathf.Max(alpha,hand);
                }
            }
            tone = Mathf.Clamp01(tone);
            return new Color(Mathf.Lerp(.05f,.90f,tone),Mathf.Lerp(.052f,.905f,tone),Mathf.Lerp(.062f,.86f,tone),Mathf.Clamp01(alpha));
        }

        // 隔着窗纸只剩个影子：指节一粒粒鼓出来，指尖收成细甲。按实的指腹和掌心黑，悬着的地方淡。
        private static readonly float[] Fingers =
        {
            -.17f,-.06f,-.29f,.33f,-.335f,.60f,-.37f,.80f,1f,
            -.045f,0f,-.075f,.46f,-.05f,.76f,-.02f,.97f,1.04f,
            .085f,-.02f,.165f,.40f,.215f,.68f,.26f,.88f,1f,
            .19f,-.12f,.36f,.17f,.455f,.39f,.52f,.56f,.86f,
            -.15f,-.44f,-.42f,-.25f,-.575f,-.03f,-.645f,.15f,1.08f
        };

        private static Color32 Clutch(float u, float v)
        {
            float press = Bell((u-.01f)/.22f,(v+.40f)/.22f);
            u += (Mathf.PerlinNoise(u*5+7,v*6+19)-.5f)*.045f;
            v += (Mathf.PerlinNoise(u*5+53,v*6+2)-.5f)*.03f;
            float d = Mathf.Min(Bone(u,v,.05f,-1.1f,.015f,-.62f,.125f,.115f),Bone(u,v,.015f,-.56f,.01f,-.20f,.165f,.215f));
            for (int i=0; i<Fingers.Length; i+=9)
            {
                float bx=Fingers[i+2], by=Fingers[i+3], cx=Fingers[i+4], cy=Fingers[i+5], s=Fingers[i+8];
                d = Mathf.Min(d,Bone(u,v,Fingers[i],Fingers[i+1],bx,by,.066f*s,.047f*s));
                d = Mathf.Min(d,Mathf.Sqrt((u-bx)*(u-bx)+(v-by)*(v-by))-.060f*s);
                d = Mathf.Min(d,Bone(u,v,bx,by,cx,cy,.050f*s,.041f*s));
                d = Mathf.Min(d,Bone(u,v,cx,cy,Fingers[i+6],Fingers[i+7],.036f*s,.004f));
                press = Mathf.Max(press,Bell((u-cx)/.11f,(v-cy)/.11f));
            }
            return new Color(1,1,1,Soft(.016f,-.014f,d)*(.80f+.20f*press)*Soft(-1f,-.72f,v));
        }

        private void Hide()
        {
            if (face != null) face.Shown = false;
            doubleAtDoor?.Visible(false);
            doubleAtDoor?.Dispose();
            doubleAtDoor = null;
            started = fast = 0;
            shown = false;
        }

        public void Dispose()
        {
            Hide();
            face?.Dispose();
            if (grain) Object.Destroy(grain);
            if (pale) Object.Destroy(pale);
            if (upside) Object.Destroy(upside);
            if (grasp) Object.Destroy(grasp);
        }
    }
}
