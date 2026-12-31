using System;
using System.Collections.Generic;
using BossRush.Utils;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BossRush
{
    internal static partial class MyriadItemRuntime
    {
        internal static void Sip(CharacterMainControl who)
        {
            Stamina(who) = Mathf.Min(who.MaxStamina, who.CurrentStamina + 15f);
        }
    }

    internal sealed partial class MyriadWorld
    {
        private readonly List<Mesh> utensils = new List<Mesh>();
        private readonly Transform[] dyeTips = new Transform[3];
        private Transform copper, chessman, chessDrawer, writing, shuttle, cloth, saucer, ladle;
        private MyriadEcho watcher, puppet;
        private Material ink;
        private MyriadHouse lookout, wellhead;
        private MyriadTalk tea, jar, cageCall;
        private float dropping, poured, weaving, writingAt, thinking, echoAt, peeking;
        private float chessSide, clothLength = .23f;
        private int calls;
        private bool winning, curtainOpen, returned;
        private Transform sipModel;
        private Vector3 sipOffset, sipOrigin;
        private Quaternion sipPose;

        private Transform Utensil(Transform home, string key, Vector3 offset, Action<MyriadJoinery> make)
        {
            var g = new MyriadJoinery();
            make(g);
            var mesh = g.Complete(key);
            utensils.Add(mesh);
            mesh.UploadMeshData(true);
            var part = Plume(home, key, mesh, Library.Material);
            part.localPosition = offset;
            return part;
        }

        private MyriadTalk Reach(MyriadHouse room, int i, float x, float z, int option = 0)
        {
            string key = "TOUCH." + i.ToString("D2");
            var point = new Vector3(x, .78f, z);
            var site = NPCInteractionGroupHelper.GetOrCreateStandaloneInteractable<MyriadTalk>(
                room.Root, "Touch_" + i + "_" + option, point, marker =>
                {
                    marker.BindLine(key, key,
                        () => AtPage(room, marker) && CanTouch(i),
                        () => Touch(i, room, marker, option));
                    var sensor = marker.GetComponent<SphereCollider>();
                    sensor.radius = 1.54f;
                    sensor.isTrigger = true;
                });
            if (!site) throw new InvalidOperationException(key);
            return site;
        }

        private bool CanTouch(int i)
        {
            return Session && Session.Ready && !seated && !sipModel && (i == 11 || !jarModel) &&
                (i != 3 || !copper) && (i != 5 || thinking == 0 && !winning) &&
                (i != 6 || !writing.gameObject.activeSelf) && (i != 7 || weaving == 0 && loomSteps < 3) &&
                (i != 10 || echoAt == 0) && (i != 12 || !catGoal);
        }

        // 各处动作共用官方交互。灯由撤离点管理。另两处同名茶凳、鸟笼各有剧情用途。
        private void InstallMoments()
        {
            foreach (var home in Rooms)
            {
                if (home == null) continue;
                if (home.Front == "roof11") { lookout = home; Reach(home, 2, 2.26f, 4); }
                if (home.Front == "hall36" || home.Front == "hall37") Reach(home, 3, 0, -3.61f);
            }
            tea = Reach(Hall(19), 4, -4, -5.41f);
            saucer = Utensil(Hall(19).Visual, "TeaCup", new Vector3(-4, .725f, -4.78f), g =>
            {
                g.Round(0,0,0,.116f,0,.028f,0xB8E1CD,26);
                g.Round(0,.072f,0,.142f,.119f,.127f,0xD4E8D4,26);
                g.Round(0,.11f,0,.119f,0,.01f,0xA85521,26);
            });
            SetTeaBoard(Hall(19));
            if (states.Current(MyriadSite.Chess).Baseline) SetBoard();
            Reach(Hall(23), 6, 4.5f, 8.14f);
            var panel = Utensil(Hall(23).Visual,"SchoolSlate",new Vector3(4.5f,1.75f,9.24f),g =>
            {
                g.Rail(0,0,0,3.46f,1.94f,.107f,MyriadJoinery.Walnut);
                g.Rail(0,0,-.07f,3.25f,1.72f,.08f,0x223F3B,6);
                g.Rail(0,-.92f,-.14f,3.5f,.09f,.32f,MyriadJoinery.Brass);
                g.Rail(-1.17f,-.834f,-.221f,.192f,.064f,.06f,0xECE4C2);
            });
            writing = Utensil(panel,"Chalk",new Vector3(-.67f,0,-.125f),g =>
            {
                // 先生在第二个火字上补了一横。练习页和地上的粉笔门也用这组笔画。
                for (int i=0;i<2;++i)
                {
                    float x=i==0 ? -.12f : 1.46f;
                    const int chalk=0xF9EBCD;
                    g.Rail(x-.098f,-.078f,0,.074f,.79f,.01f,chalk,6,0,-17);
                    g.Rail(x+.13f,-.235f,0,.078f,.58f,.01f,chalk,6,0,39);
                    g.Rail(x-.32f,.056f,0,.072f,.24f,.01f,chalk,6,0,23);
                    g.Rail(x+.29f,.084f,0,.074f,.26f,.01f,chalk,6,0,-38);
                }
                g.Rail(1.46f,.439f,-.004f,1.02f,.076f,.012f,0xFFE179,6,0,2);
                g.Rail(.67f,0,0,.40f,.045f,.01f,0xE3DDC3,6);
                g.Rail(.80f,.052f,0,.18f,.04f,.01f,0xE3DDC3,6,0,-37);
                g.Rail(.80f,-.052f,0,.18f,.04f,.01f,0xE3DDC3,6,0,37);
            });
            writing.gameObject.SetActive(false);
            loomPedal = Reach(Hall(MyriadLoom.Weaver), 7, -5, .74f);
            cloth = Utensil(Hall(17).Visual,"Warp",new Vector3(-5,1.26f,1.03f),g =>
            {
                g.Rail(0,-.5f,0,1.68f,1,.044f,0x884339,8);
                for(int i=-3; i<=3; ++i) g.Rail(.24f*i,-.5f,-.027f,.025f,1,.008f,0xE6C973,8);
            });
            cloth.localScale = new Vector3(1,clothLength,1);
            shuttle = Utensil(cloth.parent,"Shuttle",new Vector3(-5.66f,1.33f,1.03f),g =>
            {
                g.Rail(0,0,0,.43f,.113f,.15f,0xAE6431);
                g.Rail(0,0,0,.183f,.127f,.163f,0xE4BD81,8);
            });
            Reach(Hall(18), 8, -4, 2.23f);
            Reach(Hall(18), 8, 4, 2.23f, 1);
            Reach(Hall(18), 8, 0, -5.77f, 2);
            if (states.Current(MyriadSite.Stage).Baseline)
            {
                Reach(Hall(10), 9, -4, 7.4f);
                Reach(Hall(10), 9, 4, 7.4f, 1);
            }
            cageCall = Reach(Hall(15), 10, 4, 2.98f);
            if (!states.Current(MyriadSite.Water).Baseline) jar = Reach(Hall(3), 11, -5, 3.71f);
            InstallCalico();
        }

        // 两种茶室的东南石桌都在 (4,-4)，桌面 y=1.116。残局下露一角带茶渍的配方。
        // 只占用已有桌面的范围。棋室的两步残局、抽屉与本趟箱子名额均独立。
        private void SetTeaBoard(MyriadHouse room)
        {
            var center = new Vector3(3.858f, 1.114f, -4.003f);
            Utensil(room.Visual, "TeaBoard", center, g =>
            {
                g.Rail(0,.023f,0,1.048f,.046f,1.048f,MyriadJoinery.Walnut);
                g.Rail(0,.055f,0,1.022f,.022f,1.022f,0xDB9953);
                for(int n=-4;n<=4;++n)
                {
                    g.Rail(n*.115f,.067f,0,.007f,.003f,.929f,0x562B1B,26);
                    g.Rail(0,.068f,n*.115f,.929f,.003f,.007f,0x562B1B,26);
                }
                int[] black={20,30,40,50,44,55,65},white={10,13,31,39,41,57,67};
                foreach(int n in black)g.Round(.115f*(n%9-4),.086f,.115f*(n/9-4),.048f,0,.033f,0x212127,26);
                foreach(int n in white)g.Round(.115f*(n%9-4),.086f,.115f*(n/9-4),.048f,0,.033f,0xF1E6D4,26);
            });
            const int recipe=BossRushItemIds.MyriadRestoringTeaRecipe;
            if ((Story.Plans & 16)!=0 || MyriadItemRuntime.Count(recipe)!=0) return;
            var page=Utensil(room.Visual,"TeaRecipe",center,g=>
            {
                g.Rail(.59f,.009f,-.09f,.48f,.016f,.392f,0xD6B47A,26);
                g.Rail(.586f,.019f,-.078f,.477f,.008f,.395f,0xF6DFAC,26);
                g.Round(.523f,.024f,-.084f,.124f,.108f,.002f,0xB78143,26);
                g.Rail(.785f,.024f,-.078f,.024f,.003f,.395f,0xB44026,26);
            });
            bool taking=false;
            var site=NPCInteractionGroupHelper.GetOrCreateStandaloneInteractable<MyriadTalk>(
                room.Root,"TeaBoardPaper",center+new Vector3(.764f,.023f,-.08f),marker=>
                {
                    marker.BindLine("TeaRecipe","I500578.name",
                        ()=>!taking && page && page.gameObject.activeSelf && AtPage(room,marker) &&
                            CanTouch(4) && MyriadItemRuntime.Count(recipe)==0,()=>
                        {
                            taking=true;
                            try
                            {
                                if(!GrantDoseOrMeal(recipe,CharacterMainControl.Main))return;
                                page.gameObject.SetActive(false);
                                marker.gameObject.SetActive(false);
                            }
                            finally { taking=false; }
                        });
                    var sensor=marker.GetComponent<SphereCollider>();
                    sensor.radius=1.54f;
                    sensor.isTrigger=true;
                });
            if (!site) throw new InvalidOperationException("Myriad tea recipe");
        }

        // 盘面由 myriad_interiors.boardgame 烘出。南侧两着均空，右首 (2,-4) 接成黑子斜五。
        private void SetBoard()
        {
            var room = Hall(20);
            Reach(room,5,-1.28f,-1.97f);
            Reach(room,5,1.28f,-1.97f,1);
            chessDrawer = Utensil(room.Visual,"ChessDrawer",new Vector3(0,.71f,-1.44f),g =>
            {
                g.Rail(0,0,-.26f,1.37f,.33f,.089f,0x81351E);
                g.Rail(0,-.11f,.29f,1.3f,.07f,1.13f,0x964823);
                g.Rail(0,0,-.34f,.23f,.109f,.12f,0xD0A14B,26);
                foreach (int x in new[]{-1,1}) g.Rail(x*.63f,.034f,.29f,.062f,.27f,1.09f,0x6A3427);
                for (int j=0;j<11;++j)
                    g.Round(.231f*(j%5-2),-.02f,.04f+.257f*(j/5),.103f,0,.081f,
                        j%2==0 ? 0xE6DFC7 : 0x393431,26);
            });
            chessman = Utensil(room.Visual,"LastStone",new Vector3(0,1.056f,-1.39f),g =>
            {
                g.Round(0,0,0,.109f,0,.079f,0x262528,26);
                g.Round(0,.042f,0,.086f,0,.012f,0x373538,26);
            });
        }

        private void Touch(int i, MyriadHouse room, MyriadTalk at, int option)
        {
            var who = CharacterMainControl.Main;
            if (!AtPage(room, at) || !CanTouch(i)) return;
            float now = Time.time;
            switch (i)
            {
                case 2:
                    if (watcher == null) watcher = MyriadEcho.Capture(who, room.Visual, false);
                    watcher?.WatchEast();
                    peeking = now + 5f;
                    break;
                case 3:
                    wellhead = room;
                    dropping = now;
                    returned = false;
                    if (!coinMesh)
                    {
                        var g = new MyriadJoinery();
                        g.Round(0,0,0,.138f,.042f,.024f,0xBB7831,26);
                        g.Round(0,0,0,.14f,.116f,.032f,0xE8B952,26);
                        coinMesh = g.Complete("Copper");
                        utensils.Add(coinMesh);
                    }
                    copper = Plume(room.Visual, "Penny", coinMesh, Library.Material);
                    copper.localPosition = new Vector3(0,1.7f,-2.93f);
                    sounds.Play("V07",copper);
                    break;
                case 4:
                    if (!who.modelRoot) return;
                    poured = now;
                    sipOrigin = who.transform.position;
                    sipModel = who.modelRoot;
                    sipOffset = sipModel.localPosition;
                    sipPose = sipModel.localRotation;
                    sounds.Play("H10",at.transform);
                    break;
                case 5:
                    thinking = now;
                    chessSide = option == 1 ? 2 : -4;
                    break;
                case 6:
                    LearnInk();
                    writing.localScale = new Vector3(.01f,1,1);
                    writing.gameObject.SetActive(true);
                    writingAt = now;
                    break;
                case 7:
                    weaving = now;
                    WeaveStep();
                    sounds.Play("H06",shuttle);
                    break;
                case 8: Dip(who,option); sounds.Play("H04",at.transform); break;
                case 9: Curtain(who); break;
                case 10: calls=0; echoAt=now+1.46f; sounds.Play("H08",who.transform); break;
                case 11: if (jarModel) LeaveJar(); else GoInJar(who); break;
                case 12: Pet(who); break;
            }
        }

        private Mesh coinMesh;
        private void Toss(float t)
        {
            if (t >= 3.93f)
            {
                Object.Destroy(copper.gameObject);
                copper = null;
                return;
            }
            if (t < 2.03f)
            {
                copper.localPosition = new Vector3(.1f*t,1.7f+1.6f*t-4.905f*t*t,Mathf.Min(-.38f,-2.93f+t*3.51f));
            }
            else
            {
                float fall=t-2.03f, bounce=Mathf.Max(0,fall-1.422f);
                float h=fall<1.422f ? 10-4.905f*fall*fall : .086f+Mathf.Max(0,1.95f*bounce-4.905f*bounce*bounce);
                copper.localPosition = new Vector3(.2f+bounce*1.37f,h,-3.68f-.2f*fall);
                if (!returned && fall>=1.322f)
                {
                    returned=true;
                    sounds.Play("V08",copper.position);
                    RememberPenny();
                }
            }
            copper.localRotation = Quaternion.Euler(594*t,37*t,13);
        }

        private void SipTea(CharacterMainControl who, float t)
        {
            bool stop=!who || !sipModel || Current != MyriadDeck.Gallery || FloorMoving || Traveling ||
                (who.transform.position-sipOrigin).sqrMagnitude>.12f;
            if (stop || t>2.21f)
            {
                if (!stop) MyriadItemRuntime.Sip(who);
                if (sipModel) { sipModel.localRotation=sipPose; sipModel.localPosition=sipOffset; }
                sipModel=null;
                poured=0;
                if (tea) sounds?.Stop("H10",tea.transform);
                if (saucer)
                {
                    saucer.localPosition=new Vector3(-4,.725f,-4.78f);
                    saucer.localRotation=Quaternion.identity;
                    if (!stop) sounds.Play("H11",saucer);
                }
                return;
            }
            float sip = Mathf.SmoothStep(0,1,Mathf.Min(t,2.21f-t)*1.8f);
            sipModel.localPosition=sipOffset-Vector3.up*(.24f*sip);
            sipModel.localRotation=sipPose*Quaternion.Euler(11*sip,0,0);
            var mouth=who.transform.position+Vector3.up*.94f+who.modelRoot.forward*.36f;
            saucer.position=Vector3.Lerp(saucer.parent.TransformPoint(-4,.725f,-4.78f),mouth,sip);
            saucer.localRotation=Quaternion.Euler(-22*sip,0,0);
        }

        private void Think(float t)
        {
            float move = Mathf.Min(1,t*2.6f);
            if (chessSide<0 && t>.89f) move=Mathf.Max(0,1-(t-.89f)*3.2f);
            chessman.localPosition = new Vector3(.27767f*chessSide*move,
                1.049f+Mathf.Sin(move*Mathf.PI)*.28f,-1.39f+.279f*move);
            if (move==1 && !stoneDown)
            {
                sounds.Play("H14",chessman);
                stoneDown=true;
                if (chessSide>0) { winning=true; sounds.Play("H12",chessDrawer); }
            }
            if (winning) chessDrawer.localPosition=new Vector3(0,.71f,-1.44f-Mathf.SmoothStep(0,1, (t-.43f)*1.56f));
            if (t>1.22f)
            {
                if (!winning) sounds.Play("H15",chessman);
                thinking=0;
                stoneDown=false;
            }
        }
        private bool stoneDown;

        private void Dip(CharacterMainControl who, int choice)
        {
            var hand=who.characterModel ? who.characterModel.LefthandSocket : null;
            if (!hand) return;
            for (int j=0; j<3; ++j) if (dyeTips[j]) dyeTips[j].gameObject.SetActive(j==choice);
            if (dyeTips[choice]) return;
            int rgb=choice==0 ? 0x457875 : choice==1 ? 0xC23C26 : 0x32496D;
            dyeTips[choice]=Utensil(hand,"WingDye",Vector3.zero,g=>
            {
                for (int i=-1;i<=1;++i)
                {
                    float span=i==0 ? .19f : .137f;
                    g.Rail(i*.046f,-span*.22f,0,.065f,span,.085f,rgb,8,0,i*14);
                    g.Rail(i*.043f,-span*.7f,0,.047f,.047f,.067f,rgb,8,0,i*14);
                }
            });
        }

        private void Curtain(CharacterMainControl who)
        {
            if (puppet == null)
            {
                puppet = MyriadEcho.Capture(who,Hall(10).Visual,true);
                if (puppet == null) return;
                if (!ink) ink = new Material(CollectibleShowcaseModels.MaterialTemplate());
                ink.mainTexture = Texture2D.whiteTexture;
                var soot = new Color(.055f,.031f,.024f,1);
                if (ink.HasProperty("_MainTex")) ink.SetTexture("_MainTex",Texture2D.whiteTexture);
                if (ink.HasProperty("_Color")) ink.SetColor("_Color",soot);
                if (ink.HasProperty("_BaseColor")) ink.SetColor("_BaseColor",soot);
                puppet.Blacken(ink);
            }
            curtainOpen = true;
            puppet.BehindCurtain(who.transform.position-Hall(10).Position,who.characterModel.transform.rotation);
        }

        private CharacterMainControl hider;
        private Transform jarModel;
        private Vector3 jarOffset, jarOrigin;
        private float dipAt, nextScoop, dripTime;
        private readonly MoonwatchGear.Adjustment shade = new MoonwatchGear.Adjustment();
        private Spectator thirsty;

        private void GoInJar(CharacterMainControl who)
        {
            if (!who.modelRoot || !who.Health) return;
            jarOrigin = who.transform.position;
            jarModel = who.modelRoot;
            jarOffset = jarModel.localPosition;
            jarModel.position = Hall(3).Position+new Vector3(-5,-.48f,5);
            hider = who;
            jar.RenameLine("ACT.jar", "ACT.jar");
            who.Health.OnHurtEvent.AddListener(StruckPot);
            who.OnShootEvent += FiredInJar;
            shade.Apply(who.CharacterItem,"VisableDistanceFactor",-.97f,true);
            nextScoop = Time.time+.68f;
            sounds.Play("H05",jar.transform);
        }

        private void StruckPot(DamageInfo info) { LeaveJar(); }
        private void FiredInJar(DuckovItemAgent agent) { LeaveJar(); }

        private void SendAway()
        {
            if (ladle) ladle.gameObject.SetActive(false);
            if (thirsty == null) return;
            var p=thirsty.Post;
            if (p.AI)
            {
                p.AI.patrolPosition=thirsty.Home.Position+thirsty.Patrol;
                if (!disposed && !shifting && p.Alive && !p.Away && !p.AI.searchedEnemy && Navigation.Ready)
                    p.AI.MoveToPos(p.AI.patrolPosition);
            }
            thirsty=null;
            dipAt=0;
        }

        private void LeaveJar()
        {
            if (jar && !disposed && (hider || jarModel))
                jar.RenameLine("TOUCH.11", "TOUCH.11");
            if (hider)
            {
                if (hider.Health) hider.Health.OnHurtEvent.RemoveListener(StruckPot);
                hider.OnShootEvent -= FiredInJar;
            }
            hider=null;
            if (jarModel) jarModel.localPosition=jarOffset;
            jarModel=null;
            shade.Remove();
            SendAway();
        }

        private void Scoop(CharacterMainControl who,float now)
        {
            var room=Hall(3);
            if (!who || !jarModel || who!=hider || !who.Health || who.Health.IsDead || FloorMoving || Traveling ||
                Current!=MyriadDeck.Gallery || (who.transform.position-jarOrigin).sqrMagnitude>.12f)
            {
                LeaveJar();
                return;
            }
            if (Enemies==null || !Navigation.Ready || now<nextScoop) return;
            var spot=NearFree(room,new Vector3(-3.16f,0,5.21f));
            if (thirsty==null)
            {
                nextScoop=now+.84f;
                if (Showing>0) return;
                foreach(var p in Enemies.Posts)
                {
                    if (p.Home!=room || p.Slot.Post!=MyriadPost.Guard || !AtEase(p)) continue;
                    var home=Find(MyriadDeck.Gallery,p.AI.patrolPosition) ?? p.Home;
                    thirsty=new Spectator { Post=p, Home=home, Patrol=p.AI.patrolPosition-home.Position };
                    break;
                }
                if (thirsty==null) return;
            }
            var guest=thirsty.Post;
            if (!AtEase(guest) || Showing>0) { SendAway(); return; }
            if (dipAt==0 && (guest.Actor.transform.position-spot).sqrMagnitude>1.6f)
            {
                guest.AI.patrolPosition=spot;
                guest.AI.MoveToPos(spot);
                nextScoop=now+.63f;
                return;
            }
            if (dipAt==0)
            {
                dipAt=now;
                nextScoop=now;
                if (!ladle) ladle=Utensil(room.Visual,"Dipper",new Vector3(-4,1.6f,5),g=>{
                    g.Rail(.52f,0,0,1.07f,.047f,.058f,0xAB7947);
                    g.Round(0,-.06f,0,.19f,.158f,.126f,0x864721,26);
                    g.Round(0,-.13f,0,.19f,0,.028f,0x864721,26);
                });
                ladle.gameObject.SetActive(true);
            }
            float t=now-dipAt;
            float deep=Mathf.Sin(Mathf.PI*Mathf.Min(1,t/1.45f));
            ladle.localPosition=new Vector3(-4.07f-.61f*deep,1.63f-.58f*deep,5.2f);
            ladle.localRotation=Quaternion.Euler(0,0,42*deep-12);
            if (t>=.66f && !knocked) { sounds.Play("H05",ladle); knocked=true; }
            if (t>=1.45f) { knocked=false; SendAway(); nextScoop=now+27f; }
        }

        private bool knocked;
        private static bool AtEase(MyriadRoster.Post p)
        {
            return p != null && p.Alive && !p.Away && p.AI && !p.AI.searchedEnemy &&
                p.Actor.gameObject.activeInHierarchy;
        }

        private Transform calico, catGoal;
        private float stroked, catRun, catStay;
        private Vector3 catOrigin;
        private MyriadTalk catAction;

        private void InstallCalico()
        {
            var home=Hall(11);
            catAction=Reach(home,12,4.91f,1.6f);
        }

        private void Pet(CharacterMainControl who)
        {
            catGoal=Loot.CalicoGoal(11,calico.position);
            sounds.Play("H19",calico);
            if (!catGoal) return;
            stroked=Time.time;
            catOrigin=calico.localPosition;
            catRun=catStay=0;
            calico.LookAt(new Vector3(who.transform.position.x,calico.position.y,who.transform.position.z));
        }

        private void WalkCat(CharacterMainControl who,float now)
        {
            if (!catGoal || !calico) return;
            bool cancel=!who || !catGoal.gameObject.activeSelf || Current!=MyriadDeck.Gallery;
            if (catRun==0 && !cancel)
            {
                cancel=(who.transform.position-calico.position).sqrMagnitude>5;
                float t=now-stroked;
                if (!cancel && t<1.26f)
                {
                    float lift=Mathf.Sin(t*9.973f)*.063f;
                    calico.localScale = new Vector3(1+lift,1-lift,1);
                    return;
                }
                catRun=now;
                if (!cancel) sounds.Play("H20",calico);
            }
            calico.localScale=Vector3.one;
            if (!cancel)
            {
                var delta=catGoal.localPosition-catOrigin;
                delta.y=0;
                float distance=Mathf.Max(.01f,delta.magnitude-1.17f);
                float walked=Mathf.Min(distance,3.74f*(now-catRun));
                float bounce=walked==distance ? 0 : Mathf.Abs(Mathf.Sin(walked*5.6f));
                if (delta.sqrMagnitude>.001f) calico.localRotation=Quaternion.LookRotation(delta)*Quaternion.Euler(8*bounce,0,0);
                calico.localPosition=catOrigin+delta.normalized*walked+Vector3.up*(bounce*.031f);
                StepCalico(now,walked,walked<distance);
                if (walked<distance) return;
                if (catStay==0) { catStay=now; sounds.Play("H19",calico); }
                if (now-catStay<2f) return;
            }
            var here=calico.localPosition;
            catAction.transform.localPosition=new Vector3(here.x,.78f,here.z);
            catGoal=null;
        }

        // 两位仍在本层、没进战斗的在岗角色轮流说。只在 HUD 出字幕，听完答句才记入笔记。
        private readonly int[] exchange = new int[6];
        private readonly float[] chatReady = new float[6];
        private MyriadRoster.Post speaker, listener;
        private int heardSite=-1;
        private MyriadHouse chatRoom;
        private float checkChat;
        private static int Topic(MyriadHouse room)
        {
            if (room==null) return -1;
            if (room.Front=="roof09") return 0;
            if (room.Deck==MyriadDeck.Well) return 5;
            if (room.Deck!=MyriadDeck.Gallery) return -1;
            switch(room.Id)
            {
                case 2: return 1;
                case 11: return 2;
                case 17: return 3;
                case 9: return 4;
                default: return -1;
            }
        }

        private static bool StillHere(MyriadHouse home, MyriadRoster.Post post)
        {
            return AtEase(post) && post.Home.Deck==home.Deck &&
                (post.Actor.transform.position-home.Position).sqrMagnitude<36f*36f;
        }

        private MyriadRoster.Post Speaker(MyriadHouse room,MyriadPost role,MyriadRoster.Post omit)
        {
            float distance=36f*36f;
            MyriadRoster.Post result=null;
            foreach(var p in Enemies.Posts)
            {
                if (p==omit || p.Slot.Post!=role || p.Home.Deck!=room.Deck || !AtEase(p)) continue;
                float d=(p.Actor.transform.position-room.Position).sqrMagnitude;
                if (d>=distance) continue;
                result=p;
                distance=d;
            }
            return result;
        }

        private void Eavesdrop(CharacterMainControl who,float now)
        {
            if (Enemies==null || !who || FloorMoving || Traveling || InCloset || TokenBusy || !Session || !Session.Ready ||
                WholeUnmasked || BranchCinematic || Narrating || DialogueManager.IsDialogueActive || Dialogues.DialogueUI.Active)
            {
                heardSite=-1;
                return;
            }
            if (now<checkChat || !battleCalls.Quiet(now)) return;
            checkChat=now+.41f;
            var room=Find(Current,who.transform.position);
            int i=Topic(room);
            if (heardSite>=0)
            {
                int index=heardSite;
                heardSite=-1;
                if (index!=i || chatRoom!=room || !StillHere(room,speaker) || !StillHere(room,listener)) return;
                Duckov.UI.NotificationText.Push(MyriadLines.Text("CHAT0"+(i+1)+"."+(exchange[i]%3+1)+"b"));
                ++exchange[i];
                Overheard(i);
                chatReady[i]=now+17f;
                checkChat=now+3.9f;
            }
            else if (i>=0 && now>=chatReady[i])
            {
                MyriadPost role=i==0 ? MyriadPost.Ranger : i==5 ? MyriadPost.Artisan : MyriadPost.Guard;
                speaker=Speaker(room,i==4?MyriadPost.Watchman:role,null);
                if (speaker==null) return;
                listener=Speaker(room,role,speaker);
                if (listener==null) return;
                heardSite=i;
                chatRoom=room;
                Duckov.UI.NotificationText.Push(MyriadLines.Text("CHAT0"+(i+1)+"."+(exchange[i]%3+1)+"a"));
                checkChat=now+2.66f;
            }
        }

        private void TickMoments()
        {
            var who=CharacterMainControl.Main;
            float now=Time.time;
            if (loomSteps > 0) TickLoom(who);
            TickInk(who);
            if (peeking!=0 && (Current!=MyriadDeck.Eaves || now>=peeking || !who ||
                (lookout.Position+new Vector3(2.26f,0,4)-who.transform.position).sqrMagnitude>11))
            {
                peeking=0;
                watcher?.Visible(false);
            }
            if (copper) Toss(now-dropping);
            if (poured!=0) SipTea(who,now-poured);
            if (thinking!=0) Think(now-thinking);
            if (writingAt!=0)
            {
                float fraction=Mathf.Clamp01((now-writingAt)/.76f);
                writing.localScale=new Vector3(fraction,1,1);
                if (fraction==1) writingAt=0;
            }
            if (weaving!=0)
            {
                float t=Mathf.Clamp01((now-weaving)*1.72f);
                shuttle.localPosition=new Vector3(-5.66f+1.32f*Mathf.Sin(Mathf.PI*t),1.33f,1.03f);
                cloth.localScale=new Vector3(1,clothLength+.033f*t,1);
                if (t>=1)
                {
                    weaving=0;
                    clothLength+=.033f;
                    sounds.Play("H07",shuttle);
                }
            }
            if (echoAt!=0 && now>=echoAt)
            {
                var h=Hall(15);
                var point=calls==0 ? new Vector3(-5,1.64f,4) : calls==1 ? new Vector3(4,1.63f,4)
                    : calls==2 ? new Vector3(-4,1.32f,-4) : new Vector3(5,1.47f,-4);
                sounds.Play("H08",h.Position+point);
                ++calls;
                echoAt=calls>=4?0:now+.88f;
            }
            if (hider || jarModel) Scoop(who,now);
            if (!jar && Current==MyriadDeck.Gallery && now>=dripTime)
            {
                dripTime=now+4.19f+Mathf.Repeat(now,3.83f);
                sounds.Play("H03",Hall(3).Position+new Vector3(-5,1.2f,5));
            }
            if (catGoal) WalkCat(who,now);
            else if (calico && Current==MyriadDeck.Gallery && now>=catRest)
            {
                bool close=who && (calico.position-who.transform.position).sqrMagnitude<196;
                catRest=now+(close ? .045f : .6f);
                if (close) StepCalico(now,0,false);
            }
            Eavesdrop(who,now);
        }

        private void DisposeMoments()
        {
            inkTwin?.Dispose();
            if (poured!=0) SipTea(null,0);
            LeaveJar();
            foreach (var tip in dyeTips) if (tip) Object.Destroy(tip.gameObject);
            puppet?.Dispose();
            watcher?.Dispose();
            if (ink) Object.Destroy(ink);
            if (calico) Object.Destroy(calico.gameObject);
            foreach (var mesh in utensils) if (mesh) Object.Destroy(mesh);
            utensils.Clear();
        }
    }
}
