using System;
using System.Collections.Generic;
using BossRush.Utils;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class MyriadHouse
    {
        private Vector2[] lockedWalk;
        private float[] lockedSurface;
        private int[] lockedEdges, lockedPorts;
        private BoxCollider blind;

        // 动态家具和隔墙改动的是本间屋，不改整种套件共用的节点。
        private void ConstrainWalk(Func<Vector2,bool> blocked, Func<Vector2,Vector2,bool> crosses = null)
        {
            var nodes = new List<Vector2>();
            var heights = new List<float>();
            var links = new List<int>();
            var map = new int[kit.Walk.Length];
            for (int i=0; i<map.Length; ++i)
            {
                var point = kit.Walk[i];
                if (blocked(point)) { map[i]=-1; continue; }
                map[i]=nodes.Count;
                nodes.Add(point);
                heights.Add(kit.Surface[i]);
            }
            for (int i=0; i<kit.Edges.Length; i+=2)
            {
                int a=map[kit.Edges[i]], b=map[kit.Edges[i+1]];
                if (a<0 || b<0 || crosses!=null && crosses(nodes[a],nodes[b])) continue;
                links.Add(a);
                links.Add(b);
            }
            lockedPorts=Array.ConvertAll(kit.Ports,n => n<0 ? -1 : map[n]);
            lockedEdges=links.ToArray();
            lockedWalk=nodes.ToArray();
            lockedSurface=heights.ToArray();
        }

        // 百斗柜与西、北外墙围住西北箱位。封闭期间排除内侧落点，避免追兵或跨层落点钻入。
        internal void EncloseStore()
        {
            ConstrainWalk(point => point.x < -3.6f && point.y > 4.6f);
            Shape(hard,new Vector3(-8.93f,1.4f,4.61f),new Vector3(1.62f,2.8f,.19f));
            Shape(hard,new Vector3(-3.60f,1.4f,5.78f),new Vector3(.16f,2.8f,1.26f));
            Shape(hard,new Vector3(-3.60f,1.4f,9.27f),new Vector3(.16f,2.8f,.77f));
            Shape(hard,new Vector3(-3.60f,2.55f,7.65f),new Vector3(.19f,.50f,2.49f));
            blind=Shape(hard,new Vector3(-3.60f,1.15f,7.65f),new Vector3(.115f,2.3f,2.5f));
        }

        internal void RaiseBlind(float amount)
        {
            float bottom=2.3f*amount;
            blind.center=new Vector3(-3.6f,1.15f+bottom*.5f,7.65f);
            blind.size=new Vector3(.115f,Mathf.Max(.01f,2.3f-bottom),2.5f);
            if (amount<1) return;
            blind.enabled=false;
            RestoreWalk();
        }

        internal void RestoreWalk()
        {
            lockedWalk=null;
            lockedSurface=null;
            lockedEdges=lockedPorts=null;
        }
    }

    internal sealed partial class MyriadWorld
    {
        private MyriadHouse store;
        private MyriadTalk storeLock;
        private Transform slats;
        private float unlocking;
        private bool storeUnlocked, storeOpen;

        private void FitStore()
        {
            foreach (var h in Rooms) if (h.Front=="hall26") { store=h; break; }
            if (store==null) throw new InvalidOperationException("Myriad back room missing");
            store.EncloseStore();
            const int wood=0x633022, copper=0xBC854B, lacquer=0x893826, ebony=0x321F21;
            Utensil(store.Visual,"Lattice",Vector3.zero,g =>
            {
                g.Rail(-8.91f,1.38f,4.61f,1.71f,2.76f,.13f,wood);
                for (int i=0;i<7;++i)
                    g.Rail(-9.56f+i*.218f,1.46f,4.51f,.067f,2.48f,.071f,lacquer);
                foreach (float y in new[]{.14f,.81f,2.62f})
                    g.Rail(-8.91f,y,4.49f,1.72f,.115f,.107f,ebony);
                foreach (float z in new[]{5.28f,6.33f,8.96f,9.61f})
                {
                    g.Rail(-3.6f,1.37f,z,.18f,2.74f,.16f,wood);
                    g.Rail(-3.6f,.14f,z,.21f,.28f,.205f,ebony);
                    foreach (float y in new[]{.31f,2.26f})
                        g.Rail(-3.6f,y,z,.192f,.042f,.171f,copper,8);
                }
                foreach (float z in new[]{5.82f,9.275f})
                {
                    float span=z<6?1.04f:.64f;
                    g.Rail(-3.60f,1.34f,z,.073f,2.68f,span,ebony);
                    for (int i=-2;i<=2;++i)
                        g.Rail(-3.54f,1.33f,z+span*i*.155f,.056f,2.54f,.043f,lacquer);
                    foreach(float y in new[]{.12f,.98f,1.86f,2.29f})
                        g.Rail(-3.535f,y,z,.068f,.068f,span,wood);
                }
                g.Rail(-3.6f,2.52f,7.44f,.222f,.424f,4.49f,wood);
                g.Rail(-3.6f,2.76f,7.44f,.307f,.10f,4.54f,ebony);
                g.Rail(-3.6f,2.35f,7.62f,.236f,.028f,2.56f,copper,8);
            });
            slats=Utensil(store.Visual,"RollFront",new Vector3(-3.60f,2.31f,7.65f),g =>
            {
                for(int i=0;i<20;++i)
                    g.Rail(0,-.0575f-i*.115f,0,.092f,.113f,2.50f,i%3==0?wood:lacquer);
                foreach(float z in new[]{-1f,0f,1f})
                {
                    g.Rail(.049f,-1.15f,z,.024f,2.30f,.046f,ebony);
                    foreach(float y in new[]{-.22f,-.95f,-2.14f})
                        g.Rail(.061f,y,z,.026f,.044f,.05f,copper,8);
                }
                g.Rail(.073f,-1.31f,0,.068f,.245f,.325f,copper,8);
                g.Rail(.115f,-1.31f,0,.03f,.098f,.032f,ebony);
                g.Rail(0,-2.23f,0,.145f,.141f,2.51f,wood);
            });
            storeLock=NPCInteractionGroupHelper.GetOrCreateStandaloneInteractable<MyriadTalk>(
                store.Root,"BackRoom",new Vector3(-3.32f,1,7.65f),site =>
                {
                    site.BindLine("ACT.inner","ACT.inner",
                        () => !storeUnlocked && AtPage(store,site),UseDrawerKey);
                    var sensor=site.GetComponent<SphereCollider>();
                    sensor.isTrigger=true;
                    sensor.radius=1.7f;
                });
            if(!storeLock)throw new InvalidOperationException("Myriad keyhole missing");
        }

        private void UseDrawerKey()
        {
            if (storeUnlocked || !AtPage(store,storeLock)) return;
            if (!OpenDrawer(UnlockStore))
                Duckov.UI.NotificationText.Push(MyriadLines.Text("ACT.key"));
        }

        private bool UnlockStore()
        {
            if (storeUnlocked || !Loot.OnStore()) return false;
            storeUnlocked=true;
            unlocking=Time.time;
            sounds.Play("B03",slats);
            return true;
        }

        private void TickStore()
        {
            if (!storeUnlocked || storeOpen) return;
            if (storeLock.gameObject.activeSelf) storeLock.gameObject.SetActive(false);
            if (!Settled) return;
            float u=Mathf.SmoothStep(0,1,(Time.time-unlocking-.09f)/.86f);
            slats.localScale=new Vector3(1,Mathf.Max(.022f,1-u),1);
            slats.localPosition=new Vector3(-3.60f,2.31f+.072f*u,7.65f);
            store.RaiseBlind(u);
            if (u<1) return;
            Navigation.Refresh();
            storeOpen=true;
            sounds.Play("H12",slats);
        }
    }
}
