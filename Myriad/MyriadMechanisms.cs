using UnityEngine;

namespace BossRush
{
    internal sealed partial class MyriadHouse
    {
        private static readonly int LatchId=Shader.PropertyToID("_MyriadLatch");
        private static readonly int CutId=Shader.PropertyToID("_MyriadWellCut");
        private MeshRenderer gate;
        private int latchMask;
        private float lintel, gateTravel;

        private void SetRig(MeshRenderer target,int key,Vector4 value)
        {
            if(property==null)property=new MaterialPropertyBlock();
            target.GetPropertyBlock(property);
            property.SetVector(key,value);
            target.SetPropertyBlock(property);
        }

        // 负值专用于下井时遮住玩家的前景，正值仍表示升降斗的实孔。
        internal void RevealInShaft(bool active)
        {
            if (Interior) SetRig(Interior,CutId,active ? new Vector4(0,0,0,-1) : Vector4.zero);
        }

        internal void OpenShaft(Vector3 at,float width)
        {
            Vector3 local=at-Position;
            SetRig(Interior,CutId,width<=0?Vector4.zero:new Vector4(local.x,local.z,width,1));
            shaftOpen=width>0;
            RefreshCast();
        }

        // 逻辑门在鼓点收回。叶片先绕横轴向下折，闸板落锁后才允许整排横移。
        // 归位时由预测的最终朝向反向播放，碰撞和可走面一起在锁销插好时开放。
        internal void StartLatch(int mask)
        {
            StopLatch();
            latchMask=mask & kit.Mask & ~Doors;
            if(latchMask==0)return;
            if(!gate)gate=shutter.GetComponent<MeshRenderer>();
            RefreshCast();
            var limits=shutter.sharedMesh.bounds;
            lintel=limits.max.y+.005f;
            gateTravel=limits.size.y+.015f;
            bridges.sharedMesh=library.Bridge(Deck,Doors|latchMask);
            Crossing.localBounds=new Bounds(new Vector3(0,-1,0),new Vector3(24.4f,3.1f,24.4f));
            gate.localBounds=new Bounds(Vector3.up*3.14f,new Vector3(21,6.5f,21));
        }

        internal void TickLatch(float open)
        {
            if(latchMask==0)return;
            float fold=Mathf.SmoothStep(0,1,open/.91f);
            float lift=Mathf.SmoothStep(0,1,(open-.06f)/.94f);
            // 叶片竖直时收进横梁的槽，先从铰接处伸出，再随转轴展平。撤网格前藏好整条铜边。
            float stored=2.16f*Mathf.SmoothStep(1,0,open/.48f);
            SetRig(Crossing,LatchId,new Vector4(latchMask,Mathf.Lerp(-1.51f,0,fold),stored,0));
            // 檐口和井底的矮闸没有整面墙遮住横枋。木闸保持刚性，槽口从外到内逐渐遮住枋顶。
            // 内外两边进槽量分别为 q² 和 2q−q²，均单调，开合两端全厚度重合。
            bool exposed=Deck==MyriadDeck.Eaves || Deck==MyriadDeck.Well;
            float rise=exposed ? gateTravel*lift*lift : gateTravel*lift;
            float lip=exposed ? 2*gateTravel*lift*(1-lift) : 0;
            SetRig(gate,LatchId,new Vector4(latchMask,lip,rise,lintel));
        }

        internal void StopLatch()
        {
            if(latchMask==0)return;
            latchMask=0;
            SetRig(gate,LatchId,Vector4.zero);
            SetRig(Crossing,LatchId,Vector4.zero);
            bridges.sharedMesh=library.Bridge(Deck,Doors);
            gate.ResetLocalBounds();
            RefreshCast();
            Crossing.ResetLocalBounds();
        }
    }

    internal sealed partial class MyriadWorld
    {
        private bool boltsRaised,boltsClosed;
        private const float CatchTime=.105f;

        // 稳速段的两头按等加速度过渡。两次方向不同的挪排之间也要停稳。
        private static float RailPosition(float t)
        {
            const float span=.14f;
            t=Mathf.Clamp01(t);
            if(t<span)return t*t/(2*span*(1-span));
            if(t>1-span)return 1-(1-t)*(1-t)/(2*span*(1-span));
            return (t-.5f*span)/(1-span);
        }

        // 用整间的最近边，不以屋心截断。远排半桥进入 49 米的可见带后仍须完整地收放。
        // 为收放期间的移动留出余量，屋心只在垂直方向相差一层时也要按地面投影核算。
        private static bool ShowLatch(Vector3 center,Vector3 player)
        {
            return MyriadGrid.Gap(center.x,center.z,player.x,player.z)<54;
        }

        private void Hardware(int layer,float t,Vector3 player)
        {
            if(!boltsClosed)
            {
                for(int i=0;i<48;i++)
                {
                    var house=ById[layer,i];
                    if(t>=CatchTime)house.StopLatch();
                    else house.TickLatch(1-t/CatchTime);
                }
                boltsClosed=t>=CatchTime;
            }
            if(t<1-CatchTime)return;
            for(int i=0;i<48;i++)
            {
                var house=ById[layer,i];
                if(t>=1 && Navigation.Ready){house.StopLatch();continue;}
                if(!boltsRaised && ShowLatch(arrive[i],player))
                {
                    int mask=0;
                    for(int side=1;side<=8;side<<=1)
                        if(after.LinkedRoom(i,side)>=0)mask|=side;
                    house.StartLatch(mask);
                }
                house.TickLatch((t-1+CatchTime)/CatchTime);
            }
            boltsRaised=true;
        }

        private float TrackTime(float t)
        {
            return stages*((t-CatchTime)/(1-2*CatchTime-.052f));
        }

        private Vector3 AlongTrack(int room,float t)
        {
            var at=start[room];
            float phase=TrackTime(t);
            for(int j=0;j<stages;j++)
            {
                if(slideTrack[j,room])at+=deltas[j,room]*RailPosition(phase-j);
                else if(j<finishedStage)at+=deltas[j,room];
            }
            if(t<.19f && slideTrack[0,room])
                at.y-=.095f*Mathf.Sin(Mathf.PI*t/.19f);
            float f=phase/stages;
            if(f>1 && f<1.07f && slideTrack[stages-1,room])
                at+=deltas[stages-1,room].normalized*(.082f*Mathf.Sin((f-1)*Mathf.PI/.07f));
            return at;
        }
    }
}
