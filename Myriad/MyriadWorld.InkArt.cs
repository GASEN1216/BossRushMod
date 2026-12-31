using System;
using UnityEngine;
using S = BossRush.MyriadStrokePage;

namespace BossRush
{
    internal sealed partial class MyriadWorld
    {
        // 所有笔画都贴在地面，没有高于人物的实体。投影下面仍然用原来的门和寻路网。
        private Transform inkMouth, inkBar, inkStem, inkLid, inkCold, inkDot;
        private void MakeInkFrame(MyriadHouse home)
        {
            inkFrame = MyriadHouse.Child(home.Root, "ChalkGate");
            var paper = MyriadHouse.Child(inkFrame,"FloorPrint");
            paper.localRotation=Quaternion.Euler(90,0,0);
            const int red=0xD84225, sand=0xFFDD8A, white=0xFFF0C8, rim=0x342332;
            LoomSurface(paper,"Sill",g=>
            {
                // 四角的粉笔折痕标出作用范围。中央的门字随添擦笔显出问、间、闸。
                for(int i=-1;i<=1;i+=2)
                for(int j=-1;j<=1;j+=2)
                {
                    g.Rail(i*1.62f,j*1.86f,0,.54f,.074f,.009f,rim);
                    g.Rail(i*1.86f,j*1.62f,0,.074f,.54f,.009f,rim);
                    g.Rail(i*1.62f,j*1.86f,-.012f,.53f,.042f,.01f,sand);
                    g.Rail(i*1.86f,j*1.62f,-.012f,.042f,.53f,.01f,sand);
                    g.Rail(i*1.64f,j*1.64f,-.02f,.106f,.106f,.02f,red,3,0,45);
                }
                g.Rail(0,0,0,1.44f,1.62f,.01f,rim);
                g.Rail(-.47f,.61f,-.02f,.30f,.11f,.015f,white,3,0,-45);
                g.Rail(-.55f,-.14f,-.02f,.11f,1.15f,.015f,white);
                g.Rail(.145f,.62f,-.02f,.91f,.114f,.015f,white);
                g.Rail(.55f,0,-.02f,.11f,1.32f,.015f,white);
                g.Rail(.48f,-.62f,-.02f,.23f,.105f,.015f,white,3,0,-14);
                // 左下角的火。
                g.Rail(-1.34f,-.14f,-.024f,.068f,.55f,.016f,sand,3,0,-18);
                g.Rail(-1.12f,-.22f,-.024f,.062f,.41f,.016f,sand,3,0,35);
                g.Rail(-1.51f,0,-.024f,.064f,.18f,.016f,sand,3,0,19);
                g.Rail(-1.09f,.03f,-.024f,.064f,.17f,.016f,sand,3,0,-33);
            });
            inkMouth=LoomSurface(paper,"Voice",g=>
            {
                for (int i=-1;i<=1;i+=2)
                {
                    g.Rail(i*.278f,-.025f,-.026f,.085f,.56f,.02f,sand);
                    g.Rail(0,i*.245f-.025f,-.026f,.62f,.085f,.02f,sand);
                }
            });
            inkBar=LoomSurface(paper,"Sun",g=>g.Rail(0,-.023f,-.04f,.52f,.085f,.014f,red));
            inkStem=LoomSurface(paper,"Catch",g=>g.Rail(0,-.17f,-.053f,.082f,.81f,.015f,red));
            inkLid=LoomSurface(paper,"Witness",g=>
            {
                for (int i=-1;i<=1;i+=2)
                {
                    g.Rail(1.3f+i*.24f,0,-.02f,.076f,.73f,.01f,white);
                    g.Rail(1.3f,i*.35f,-.02f,.55f,.075f,.01f,white);
                    g.Rail(1.3f,i*.115f,-.02f,.50f,.07f,.01f,red);
                }
            });
            inkCold=LoomSurface(paper,"Waterline",g=>g.Rail(-1.28f,.23f,-.022f,.68f,.09f,.02f,0x87EAFF));
            inkDot=LoomSurface(paper,"Gone",g=>g.Rail(0,1.24f,-.02f,.21f,.21f,.03f,red,3,0,45));
        }

        private void RefreshInkDrawing()
        {
            if (!inkFrame) return;
            inkBar.gameObject.SetActive(strokes[S.Gate]!='问');
            inkStem.gameObject.SetActive(strokes[S.Gate]=='闸');
            inkLid.gameObject.SetActive(strokes[S.Eye]=='目' || strokes[S.Shadow]=='目');
            inkCold.gameObject.SetActive(strokes[S.Flame]=='灭');
            inkDot.gameObject.SetActive(strokes[S.Tenant]=='尸');
        }
    }
}
