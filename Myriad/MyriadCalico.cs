using UnityEngine;

namespace BossRush
{
    // 客栈的猫独立走路。纸箱猫原网格的下半身是箱子，无法伸腿转身，因此只沿用万间的织物和漆色。
    internal sealed partial class MyriadJoinery
    {
        private const int White = 0xFFF1D2, Marmalade = 0xE9863C, Black = 0x392E32;

        private static int Fur(Vector3 p, bool face)
        {
            float edge=.009f*Mathf.Sin(p.z*58f+p.x*42f);
            if (face)
            {
                if (p.y<-.013f+edge || p.z>.03f && Mathf.Abs(p.x)<.052f-p.y*.39f+edge) return White;
                if (p.x+edge<-.016f || p.z<-.055f && p.x<.058f) return Black;
                return p.y>.055f && Mathf.Abs(p.x-.086f+edge)<.013f ? 0xAB4D21 : Marmalade;
            }
            if (p.y<.227f+edge || p.z>.202f) return White;
            if (p.z<-.141f+.035f*Mathf.Sin(p.x*31f) || p.x<-.049f && p.z>-.103f &&
                p.z<.036f+edge && p.y>.285f) return Black;
            if (p.z<.141f-p.x*.15f+edge && p.y>.24f+.035f*Mathf.Cos(37*p.z)) return Marmalade;
            return White;
        }

        // 椭球表面沿经纬线缝合。顶点着色保留鼻梁白线、左右阴阳脸以及后背三处不对称色块。
        private void Coat(float x,float y,float z,float w,float h,float d,int color,int rings=6,float pitch=0)
        {
            int n=rings*2;
            var rot=Quaternion.Euler(pitch,0,0);
            for(int row=0;row<=rings;++row)
            {
                float phi=Mathf.PI*(row/(float)rings-.5f);
                float radius=Mathf.Cos(phi);
                for(int i=0;i<n;++i)
                {
                    float theta=2*Mathf.PI*i/n;
                    var p=new Vector3(x,y,z)+rot*new Vector3(w*radius*Mathf.Sin(theta),
                        h*Mathf.Sin(phi),d*radius*Mathf.Cos(theta));
                    int k=points.Count;
                    points.Add(p);
                    colors.Add(Dye(color<0 ? Fur(p,color==-2) : color, 8));
                    if(row==0)continue;
                    int next=i+1==n?k-n+1:k+1;
                    if(row>1){indices.Add(k-n);indices.Add(next-n);indices.Add(k);}
                    if(row<rings){indices.Add(next-n);indices.Add(next);indices.Add(k);}
                }
            }
        }

        private void Ear(int side)
        {
            int tint=side<0 ? Black : Marmalade;
            var a=new Vector3(.046f*side,.108f,.046f);
            var b=new Vector3(.163f*side,.053f,.054f);
            var c=new Vector3(.149f*side,.215f,.006f);
            var back=new Vector3(.108f*side,.065f,-.061f);
            int start=points.Count;
            foreach(var p in new[]{a,b,c,back}){points.Add(p);colors.Add(Dye(tint,8));}
            var offset=Vector3.forward*.004f;
            var center=(a+b+c)/3f;
            foreach(var p in new[]{a,b,c}){points.Add(Vector3.Lerp(p,center,.32f)+offset);colors.Add(Dye(0xEF9787,8));}
            int[] triangles={0,1,2, 1,3,2, 3,0,2, 0,3,1, 4,5,6};
            for(int j=0;j<triangles.Length;++j)
                indices.Add(start+triangles[side==1 ? j : j/3*3+2-j%3]);
        }

        internal void CatHead()
        {
            Coat(0,0,0,.178f,.148f,.15f,-2,14);
            for(int s=-1;s<=1;s+=2)
            {
                Ear(s);
                Coat(.033f*s,-.042f,.131f,.054f,.045f,.045f,White);
                Coat(.071f*s,.019f,.132f,.032f,.038f,.018f,0x223130);
                Coat(.071f*s,.019f,.14f,.027f,.031f,.014f,0xA8CA6D);
                Coat(.071f*s,.021f,.149f,.014f,.028f,.009f,0x17151D);
                Coat(.071f*s-.006f,.037f,.157f,.007f,.008f,.004f,0xFFFEED,4);
                for(int i=-1;i<=1;++i)
                    Rail(.127f*s,-.043f+i*.019f,.154f,.132f,.0037f,.0037f,0xEAD8BB,8,0,s*i*11f);
            }
            Coat(0,-.018f,.173f,.022f,.014f,.012f,0xBC6562);
        }

        internal void CatBody()
        {
            Coat(0,.273f,0,.157f,.15f,.306f,-1,15);
            Coat(0,.301f,.187f,.138f,.148f,.125f,-1,11);
            Coat(0,.251f,.24f,.107f,.110f,.088f,White,9);
        }
        internal void CatLeg(bool front, bool dark)
        {
            Coat(0,-.048f,0,front ? .05f : .066f,.107f,front ? .052f : .078f,dark?Black:Marmalade,7,front?10:-20);
            Coat(0,-.145f,-.005f,.038f,.083f,.039f,White,6,front?-9:16);
            Coat(0,-.214f,.019f,.047f,.031f,.057f,White);
        }
        internal void CatTail()
        {
            for(int i=0;i<12;++i)
            {
                float t=i/11f;
                float bend=t*1.87f;
                float r=.047f-Mathf.Max(0,t-.7f)*.035f;
                int tint=i<3?Black:i<6?Marmalade:i<8?Black:i<10?Marmalade:White;
                Coat(.086f*t*t,.316f*(1-Mathf.Cos(bend)),-.307f*Mathf.Sin(bend),r,r,.057f,tint,5,bend*Mathf.Rad2Deg);
            }
        }
    }

    internal sealed partial class MyriadWorld
    {
        private Transform calicoHead, calicoTail;
        private readonly Transform[] paws=new Transform[4];
        private float catRest;

        private void PrepareCalico()
        {
            calico=MyriadHouse.Child(Hall(11).Visual,"Calico");
            calico.localPosition=new Vector3(4.91f,.013f,1.6f);
            calico.localRotation=Quaternion.Euler(0,-45,0);
            Utensil(calico,"Coat",Vector3.zero,g=>g.CatBody());
            calicoHead=Utensil(calico,"Face",new Vector3(0,.398f,.253f),g=>g.CatHead());
            calicoTail=Utensil(calico,"Tail",new Vector3(0,.315f,-.234f),g=>g.CatTail());
            for(int i=0;i<4;++i)
            {
                bool front=i<2, dark=i==0||i==3;
                var at=new Vector3(i%2==0?-.093f:.093f,.245f,front ? .172f : -.172f);
                paws[i]=Utensil(calico,"Paw"+i,at,g=>g.CatLeg(front,dark));
            }
            StepCalico(Time.time,0,false);
        }

        // 脚步按已走距离换腿，停下时保持四爪着地。头、耳与尾巴跟着视线摆动。
        private void StepCalico(float now,float walked,bool walking)
        {
            float swing=Mathf.Sin(walked*8.1f);
            float nod=Mathf.Sin(now*2.18f);
            calicoHead.localRotation=Quaternion.Euler(walking?3f*swing:-12f+nod*4f,
                walking?0f:Mathf.Sin(now)*21f,nod*4f);
            calicoTail.localRotation=Quaternion.Euler(nod*11f,Mathf.Sin(now*3.17f)*29f,0);
            for(int i=0;i<4;i++)
            {
                float tilt=walking ? swing*(i==0||i==3?39f:-39f) : 0f;
                paws[i].localRotation=Quaternion.Euler(tilt,0,0);
            }
        }
    }
}
