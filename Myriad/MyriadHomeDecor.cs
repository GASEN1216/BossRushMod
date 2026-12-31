using UnityEngine;

namespace BossRush
{
    // 沿用纸门的木、铜、漆、透光纸。灯、扇、徽饰各只用一个网格和一份共享材质。
    internal sealed partial class MyriadJoinery
    {
        // 两盏旧侧灯之间，挂在正中檐梁上，穗尖高于月窗掌印。
        internal static Mesh LandlordLantern()
        {
            var g = new MyriadJoinery();
            g.Rail(0,.395f,.212f,.073f,.069f,.49f,Walnut);
            g.Rail(0,.417f,.19f,.041f,.032f,.486f,Brass,1);
            g.Rail(0,.317f,.225f,.052f,.049f,.34f,Rose,26,25);
            g.Round(0,.315f,0,.023f,.001f,.174f,Brass,1);
            // 绢面沿纬线收口，每隔一折压一根暗金竹篾，赤纸向灯腹渐亮。
            float[] height = {-.204f,-.168f,-.109f,-.031f,.031f,.109f,.168f,.204f};
            float[] radius = {.129f,.206f,.251f,.269f,.269f,.251f,.206f,.129f};
            int[] paper = {0x8B170F,0xB52014,0xD62E18,0xED4221,0xD62E18,0xB52014,0x8B170F};
            const int ribs = 16;
            for (int k=0;k<ribs;++k)
            {
                float a = 2*Mathf.PI*k/ribs;
                for (int i=0;i<height.Length-1;++i)
                {
                    Vector3 At(float turn,int row,float extra)
                    {
                        float r = radius[row]+extra;
                        return new Vector3(Mathf.Sin(turn)*r,height[row],Mathf.Cos(turn)*r);
                    }
                    float b = a + Mathf.PI/ribs, c = a + 2*Mathf.PI/ribs;
                    g.Face(At(a,i,0),At(b,i,.004f),At(b,i+1,.004f),At(a,i+1,0),Dye(paper[i],27));
                    g.Face(At(b,i,.004f),At(c,i,0),At(c,i+1,0),At(b,i+1,.004f),Dye(paper[i],27));
                    g.Face(At(a-.017f,i,.002f),At(a+.017f,i,.002f),At(a+.017f,i+1,.002f),
                        At(a-.017f,i+1,.002f),Dye(k%4==0 ? Brass : 0x843317,1));
                }
            }
            for (int s=-1;s<=1;s+=2)
            {
                g.Round(0,s*.206f,0,.142f,.001f,.021f,Brass,1);
                g.Round(0,s*.225f,0,.117f,.001f,.029f,Rose,26);
                g.Round(0,s*.244f,0,.093f,.001f,.012f,Brass,1);
            }
            g.Round(0,-.278f,0,.018f,.001f,.064f,Walnut,3);
            g.Rail(0,-.301f,0,.061f,.061f,.058f,Jade,26,0,45);
            g.Round(0,-.358f,0,.039f,.001f,.047f,Brass,1);
            for (int s=-3;s<=3;++s)
                g.Rail(.012f*s,-.467f,0,.012f,.182f-.006f*Mathf.Abs(s),.022f,s%2==0 ? Rose : 0xDC4222,26,0,2*s);
            return g.Complete("LandlordLantern");
        }

        // 楼模的屋脊夹座。三枚铜包边红漆花瓣围一颗嵌玉，侧面能看到独立的厚度。
        internal static Mesh EndingCharm()
        {
            var g = new MyriadJoinery();
            g.Rail(0,0,-.781f,1.85f,.51f,.203f,Rose,26);
            g.Rail(0,0,-.644f,1.43f,.431f,.083f,Brass,1);
            g.Round(0,0,0,.882f,.001f,.241f,0x9A251A,26);
            g.Round(0,0,0,.962f,.853f,.288f,Brass,1);
            g.Round(0,0,0,.822f,.791f,.264f,0xEBB164,1);
            for (int k=0;k<3;++k)
            {
                float angle = k*2*Mathf.PI/3;
                float x = .461f*Mathf.Sin(angle), z = .461f*Mathf.Cos(angle);
                g.Round(x,.149f,z,.257f,.001f,.089f,Brass,1);
                g.Round(x,.191f,z,.203f,.001f,.085f,0xD83A21,26);
                g.Round(x,.231f,z,.077f,.001f,.046f,0xFFE391,27);
            }
            g.Round(0,.18f,0,.232f,.001f,.189f,Brass,1);
            g.Round(0,.253f,0,.155f,.001f,.123f,Jade,26);
            return g.Complete("ThreeLacquerSeals");
        }

        internal static Mesh HuangFan()
        {
            var g = new MyriadJoinery();
            // 折纹迎光、背光两面用不同的宣纸色，扇骨向掌心铜钉收束。
            const int folds = 24;
            Vector3 Edge(int i,float r)
            {
                float a = (i-folds*.5f)*.079f;
                return new Vector3(Mathf.Sin(a)*r,Mathf.Cos(a)*r,(i%2==0?.013f:-.013f)*r/.34f);
            }
            for (int i=0;i<folds;++i)
            {
                void Band(float low,float high,int dye,int recipe)
                {
                    var a=Edge(i,low); var b=Edge(i,high); var c=Edge(i+1,high); var d=Edge(i+1,low);
                    var tint=Dye(dye,recipe);
                    g.Face(a,b,c,d,tint);
                    g.Face(d,c,b,a,tint);
                }
                Band(.117f,.129f,Brass,1);
                Band(.129f,.258f,i%2==0?0xE2BA79:0xF1CE92,8);
                Band(.258f,.281f,Jade,26);
                Band(.281f,.32f,0xF5D695,8);
                Band(.32f,.333f,Rose,26);
            }
            for (int i=0;i<=folds;i+=2)
            {
                bool rim = i==0 || i==folds;
                float r=rim?.334f:.133f, a=(i-folds*.5f)*.079f;
                g.Rail(.5f*r*Mathf.Sin(a),.5f*r*Mathf.Cos(a),.001f,rim?.012f:.007f,r,.012f,
                    rim?Rose:Walnut,rim?26:3,0,-a*Mathf.Rad2Deg);
            }
            g.Rail(0,-.027f,0,.03f,.082f,.034f,Walnut);
            g.Rail(0,0,0,.037f,.037f,.042f,Brass,1,0,45);
            return g.Complete("HuangFoldingFan");
        }
    }
}
