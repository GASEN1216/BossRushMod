using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BossRush
{
    // 楼模与床品均在局部坐标造型。楼模以一间为单位，床品按床架实测尺寸缩放。
    internal sealed partial class MyriadJoinery
    {
        internal const int Walnut = 0x572E23, Rose = 0x963A27, Brass = 0xD79948, Jade = 0x46726D, Slate = 0x35444D;
        private readonly List<Vector3> points = new List<Vector3>();
        private readonly List<int> indices = new List<int>();
        private readonly List<Color> colors = new List<Color>();

        private static Color Dye(int rgb, int recipe)
        {
            var dye = new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, (byte)recipe);
            return ((Color)dye).linear;
        }

        private void Face(Vector3 c, Vector3 u, Vector3 v, Color dye)
        {
            Face(c - u - v, c + u - v, c + u + v, c - u + v, dye);
        }

        private void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color dye)
        {
            int j = points.Count;
            points.Add(a); points.Add(b); points.Add(c); points.Add(d);
            for (int k = 0; k < 4; ++k) colors.Add(dye);
            indices.Add(j); indices.Add(j + 1); indices.Add(j + 2);
            indices.Add(j); indices.Add(j + 2); indices.Add(j + 3);
        }

        internal void Rail(float x, float y, float z, float width, float height, float depth, int tint, int k = 3,
            float slope = 0, float roll = 0)
        {
            var c = new Vector3(x,y,z);
            var q = Quaternion.Euler(slope,0,roll);
            var a = q * Vector3.right * (.5f * width);
            var b = q * Vector3.up * (.5f * height);
            var d = q * Vector3.forward * (.5f * depth);
            var dye = Dye(tint, k);
            Face(c + a, b, d, dye); Face(c - a, d, b, dye);
            Face(c + b, d, a, dye); Face(c - b, a, d, dye);
            Face(c + d, a, b, dye); Face(c - d, b, a, dye);
        }

        // 有孔的钱、实心棋子。钱的内外圈和侧边分开缝合，斜看仍有厚度。
        internal void Round(float x,float y,float z,float r,float hole,float h,int tint,int recipe)
        {
            const int n = 20;
            Color dye = Dye(tint, recipe);
            for (int i=0; i<n; ++i)
            {
                float a=-i*(2*Mathf.PI/n);
                var v=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                int j=points.Count;
                for (int side=0;side<2;++side)
                {
                    var c=new Vector3(x,y+h*(side-.5f),z);
                    points.Add(c+v*r); colors.Add(dye);
                    points.Add(c+v*hole); colors.Add(dye);
                }
                int k=i==n-1 ? j-4*(n-1) : j+4;
                indices.AddRange(new[]{ j,j+1,k, k,j+1,k+1, j+2,k+2,j+3, k+2,k+3,j+3,
                    j,k,j+2, k,k+2,j+2, j+1,j+3,k+1, k+1,j+3,k+3 });
            }
        }

        // 沿鼓面收笔，每段与上一段使用同一对端点。封两端后每朵云纹 204 面。
        internal void DrumCloud(float angle)
        {
            const int steps = 25;
            var center = new Vector3(.884f*Mathf.Cos(angle), 1.1225f, .884f*Mathf.Sin(angle));
            var down = Vector3.down * .021f;
            var dye = Dye(Rose, 26);
            var outer = center;
            var inner = center;
            for (int j = 0; j <= steps; ++j)
            {
                float t = (float)j / steps;
                float b = angle + .75f - 5.28f*t;
                float r = .476f - .288f*t, half = .062f - .024f*t;
                var ray = new Vector3(Mathf.Cos(b), 0, Mathf.Sin(b));
                var a = center + ray * (r + half);
                var z = center + ray * (r - half);
                if (j == 0)
                    Face(a, z, z + down, a + down, dye);
                else
                {
                    Face(outer, a, z, inner, dye);
                    Face(inner + down, z + down, a + down, outer + down, dye);
                    Face(outer, outer + down, a + down, a, dye);
                    Face(inner, z, z + down, inner + down, dye);
                }
                outer = a;
                inner = z;
            }
            Face(inner, outer, outer + down, inner + down, dye);
        }

        // 井底檐口依 port_wall 的 10 段坡瓦和 opening 的 5.6 米门洞放样。
        // 影壳只取背光天际线，四角起翘，不用平直薄片穿过檐下的开口。
        internal void WellCornice()
        {
            var dye=Dye(Slate,3);
            for (int side=0;side<4;side++)
            {
                Quaternion turn=Quaternion.Euler(0,side*90,0);
                var a=turn*new Vector3(0,3.3f,9.76f);
                Rail(a.x,a.y,a.z,(side&1)==0?5.61f:.62f,.42f,(side&1)==0?.62f:5.61f,Slate);
                Vector3 inner=default,outer=default;
                for (int j=-5;j<=5;j++)
                {
                    float x=j*2;
                    float rise=Mathf.Max(0,Mathf.Abs(x)-6);
                    rise*=.041f*rise;
                    float edge=Mathf.Abs(x);
                    x=Mathf.Sign(x)*(edge>=9.8f ? edge : edge<=1.5f ? edge*(2.8f/1.5f) : 2.8f+(edge-1.5f)*(7f/8.3f));
                    var front=turn*new Vector3(x,3.84f+rise,9.03f);
                    var back=turn*new Vector3(x,3.47f+rise,10.99f);
                    if (j!=-5) Face(inner,outer,back,front,dye);
                    inner=front;
                    outer=back;
                }
            }
        }

        internal Mesh Complete(string name)
        {
            var m = new Mesh { name = name };
            if (points.Count >= 65535) m.indexFormat = IndexFormat.UInt32;
            m.SetVertices(points);
            m.SetColors(colors);
            m.SetTriangles(indices, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        // 檐门路标。穿门箭两面都能认，铜脊两头翘起，收灯后仍靠剪影辨认。
        internal static Mesh EavesMarker(string name)
        {
            var g = new MyriadJoinery();
            g.Rail(0,.082f,0,.66f,.164f,.6f,Slate,24);
            g.Rail(0,.204f,0,.52f,.08f,.48f,Brass,1);
            g.Rail(0,.313f,0,.42f,.138f,.4f,Slate,24);
            g.Rail(0,.76f,0,.25f,.76f,.25f,Rose,26);
            foreach (float y in new[]{.43f,.91f,1.04f})
                g.Rail(0,y,0,.305f,.06f,.305f,Brass,1);
            g.Rail(0,1.15f,0,1.7f,.14f,.36f,Walnut);
            g.Rail(0,1.255f,0,1.82f,.07f,.4f,Brass,1);
            g.Rail(0,1.836f,0,1.32f,1.096f,.154f,0x233E41,26);
            g.Rail(0,2.473f,0,1.86f,.183f,.38f,Walnut);
            g.Rail(0,2.68f,0,.094f,.185f,.55f,Brass,1);
            for (int s=-1;s<=1;s+=2)
            {
                g.Rail(.36f*s,.898f,0,.694f,.118f,.162f,Walnut,3,0,34*s);
                g.Rail(.706f*s,1.854f,0,.158f,1.132f,.3f,Rose,26);
                foreach(float y in new[]{1.341f,2.329f})
                    g.Rail(.706f*s,y,0,.208f,.098f,.365f,Brass,1);
                g.Rail(.472f*s,2.593f,0,.958f,.113f,.648f,Slate,24,0,-10*s);
                g.Rail(.472f*s,2.663f,0,.965f,.039f,.677f,Jade,26,0,-10*s);
                g.Rail(1.044f*s,2.563f,0,.282f,.12f,.65f,Slate,24,0,28*s);
                g.Rail(1.036f*s,2.641f,0,.331f,.043f,.682f,Brass,1,0,28*s);
                // 两面箭身、箭羽和门扇上的铜钉。背向玩家的那面也有完整厚度。
                g.Rail(0,1.768f,.098f*s,.133f,.647f,.069f,0xF6CA73,27);
                g.Rail(0,2.16f,.094f*s,.112f,.112f,.052f,0xF6CA73,27,0,45);
                for(int j=-1;j<=1;j+=2)
                {
                    g.Rail(.163f*j,2.021f,.107f*s,.432f,.115f,.067f,0xF6CA73,27,0,-42*j);
                    g.Rail(.135f*j,1.546f,.104f*s,.259f,.059f,.064f,Brass,1,0,-32*j);
                    g.Rail(.535f*j,1.837f,.093f*s,.044f,.928f,.042f,Jade,26);
                    for(int i=0;i<3;i++)
                        g.Rail(.546f*j,1.48f+.346f*i,.119f*s,.063f,.063f,.038f,Brass,1,0,45);
                }
                for(int j=-4;j<=4;++j)
                    g.Rail(.211f*j,2.639f-.0372f*Mathf.Abs(j),.33f*s,.068f,.08f,.08f,Brass,1,0,-10*Mathf.Sign(j));
            }
            return g.Complete(name);
        }

        internal static Mesh House()
        {
            var g = new MyriadJoinery();
            for (int k = 0; k < 4; k++)
                g.Rail((k % 2 == 0 ? 1 : -1) * 3.64f, .11f, (k < 2 ? 1 : -1) * 1.32f, .52f, .22f, .52f, Brass, 1);
            g.Rail(0,.28f,0,9,.22f,3.8f,Walnut);
            g.Rail(0,.4f,0,8.72f,.078f,3.65f,Brass,1);
            g.Rail(0,3.48f,0,8.18f,6.08f,2.89f,0x754136);
            for (int side = -1; side <= 1; side += 2)
            {
                for (int j = -1; j < 2; j++)
                {
                    g.Rail(side*4.14f,3.48f,j*1.39f,.22f,6.23f,.23f,Rose,26);
                    g.Rail(side*4.14f,.65f,j*1.39f,.26f,.31f,.27f,Brass,1);
                }
                for (int i = 0; i < 6; i++)
                {
                    float mid = .94f + i;
                    g.Rail(side*4.14f,mid,.1f,.14f,.14f,3.12f,Walnut,3);
                    for (int j = -1; j <= 1; j += 2)
                        g.Rail(side*4.15f,mid-.21f,j*.82f,.25f,.19f,.55f,Brass,1);
                }
                // 双坡黑瓦，屋脊两端的鸱尾向上挑。
                g.Rail(0,6.94f,side*.96f,9.19f,.18f,2.25f,Slate,24,side*24);
                for (int j = -16; j <= 16; ++j)
                    g.Rail(j*.275f,7.057f,side*.96f,.12f,.115f,2.24f,j%3==0?0x516368:0x42565B,24,side*24);
                g.Rail(side*4.46f,7.65f,0,.96f,.24f,.42f,Slate,24,0,side*28);
                g.Rail(side*4.82f,7.96f,0,.19f,.44f,.28f,Brass,1,0,side*18);
                g.Rail(0,6.5f,side*1.94f,9.14f,.108f,.18f,Brass,1);
                g.Rail(0,6.48f,side*1.75f,8.78f,.27f,.38f,Rose,26);
            }
            for (int row = 0; row <= 6; ++row)
            {
                g.Rail(0,.48f+row,0,8.67f,.094f,3.59f,0x693925);
                g.Rail(0,.52f+row,-1.79f,8.65f,.065f,.05f,Jade,26);
            }
            g.Rail(0,7.44f,0,8.67f,.23f,.47f,Slate,24);
            g.Rail(0,7.58f,0,8.66f,.07f,.16f,Brass,1);
            return g.Complete("TimberHouse");
        }

        internal static Mesh Bay(int type, bool on)
        {
            var g = new MyriadJoinery();
            var stain = type == 1 ? Jade : type == 2 ? Rose : 0xB17D4E;
            g.Rail(0,0,0,.998f,.88f,.13f,0x52291F);
            g.Rail(0,.01f,-.085f,.83f,.665f,.08f,on ? 0xFFBE5E : 0x3B4A52,on ? 27 : 8);
            g.Rail(0,.39f,-.091f,.968f,.089f,.211f,stain,26);
            g.Rail(0,-.369f,-.097f,.956f,.103f,.236f,stain,26);
            g.Rail(0,.184f,-.193f,.893f,.038f,.046f,Walnut);
            for (int s = -1; s < 2; s += 2)
            {
                g.Rail(.43f*s,0,-.127f,.078f,.786f,.092f,stain,26);
                g.Rail(.43f*s,-.286f,-.142f,.085f,.078f,.125f,Brass,1);
                g.Rail(.238f*s,.025f,-.195f,.031f,.653f,.05f,Walnut);
                if (type == 1) g.Rail(.099f*s,.256f,-.198f,.042f,.186f,.05f,Brass,1,0,34*s);
                if (type == 2) g.Rail(.177f*s,.25f,-.197f,.036f,.171f,.05f,Walnut);
            }
            return g.Complete("Bay" + type + (on ? "Dawn" : "Dusk"));
        }

        // 鸭头与身躯各一圈剪影，偏心扁嘴。深色窗纸前、窗棂后。
        private void Oval(float x,float y,float w,float h,float depth=.151f,int tint=0x120D14)
        {
            int index = points.Count;
            Color ink = Dye(tint, 0);
            for (int i = 0; i < 16; i++)
            {
                float t = -i * Mathf.PI / 8f;
                points.Add(new Vector3(x+w*Mathf.Cos(t),y+h*Mathf.Sin(t),-depth));
                colors.Add(ink);
                if (i > 1) { indices.Add(index); indices.Add(index+i-1); indices.Add(index+i); }
            }
        }

        internal static Mesh Figure()
        {
            var g = new MyriadJoinery();
            g.Oval(-.018f,-.197f,.122f,.132f);
            g.Oval(.019f,-.027f,.117f,.11f);
            g.Oval(.114f,-.052f,.081f,.028f);
            g.Oval(-.071f,.012f,.071f,.048f);
            return g.Complete("BehindPaper");
        }

        // 纸剪正脸。朝两侧转时只挪头、喙和瞳仁，身影仍钉在窗里。
        internal static Mesh Watcher(int glance)
        {
            var g = new MyriadJoinery();
            float turn = glance * .5f;
            float head = .027f * turn;
            g.Oval(0,-.202f,.131f,.132f,.143f);
            g.Oval(head,-.014f,.144f,.126f,.148f);
            g.Oval(head-.037f,.084f,.058f,.036f,.149f);
            g.Oval(head+.024f*turn,-.057f,.075f,.026f,.154f,0x4D3530);
            g.Oval(head+.023f*turn,-.061f,.068f,.006f,.157f);
            for (int side = -1; side <= 1; side += 2)
            {
                float x = head+.069f*side+.014f*turn;
                float y = .010f-.006f*side*turn;
                // 暖灰色纸孔留一道微光，沿用哑光漆，不用自发光。
                g.Oval(x,y,.025f,.020f,.159f,0xBAA888);
                g.Oval(x+.006f*turn,y-.001f,.011f,.015f,.165f);
            }
            return g.Complete("WindowWatcher_"+glance);
        }

        // 菱格两侧回纹绲边。被面含褶皱和点绗，搭到床帮下方。
        internal static Mesh Linen()
        {
            var g = new MyriadJoinery();
            const int nx = 52, nz = 64;
            float Drop(float x, float z)
            {
                float d = Mathf.Max(0, Mathf.Abs(x) - .445f) / .08f;
                float lip = .012f*Mathf.Sin(19*x+z*3)*Mathf.Cos(17*z+x*3);
                return .043f + lip + .015f*Mathf.Cos(11*x) - .149f*d*d;
            }
            for (int j = 0; j <= nz; ++j)
                for (int i = 0; i <= nx; ++i)
                {
                    float x = (i/(float)nx-.5f)*1.05f, z = -.485f + .763f*j/nz;
                    int u = Math.Abs(i - nx/2), v = j % 12;
                    bool rim = u >= 20 || j <= 4 || j >= nz-5;
                    bool line = (u + v) % 12 == 0 || (u-v)%12==0;
                    int c = rim ? u == 20 || u == 23 || j==2 || j==nz-4 ? 0xDAA963 : 0x983B29 :
                        line ? 0xBFA570 : 0x31555B;
                    g.points.Add(new Vector3(x,Drop(x,z),z));
                    g.colors.Add(Dye(c,8));
                    if (i == nx || j == nz) continue;
                    int k = j*(nx+1)+i;
                    g.indices.Add(k); g.indices.Add(k+nx+1); g.indices.Add(k+1);
                    g.indices.Add(k+1); g.indices.Add(k+nx+1); g.indices.Add(k+nx+2);
                }
            g.Rail(0,.066f,.261f,.93f,.036f,.068f,0xE2CB9D,8);
            g.Rail(0,.079f,.24f,.9f,.019f,.008f,0xB36A38,8);
            return g.Complete("TimberQuilt");
        }
    }
}
