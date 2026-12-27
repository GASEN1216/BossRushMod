using System;
using System.Collections.Generic;
using UnityEngine;

namespace UnityEngine.SceneManagement
{
    public struct Scene { public string name; }
    public enum LoadSceneMode { Single }
}
namespace UnityEngine
{
    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x=x; this.y=y; this.z=z; }
        public static Vector3 operator -(Vector3 a, Vector3 b) { return new Vector3(a.x-b.x,a.y-b.y,a.z-b.z); }
        public float sqrMagnitude { get { return x*x+y*y+z*z; } }
    }
    public class Transform { public Vector3 position; }
    public class GameObject { public SceneManagement.Scene scene; public bool activeInHierarchy=true; }
    internal class Collider
    {
        public InteractableLootbox Box;
        public T GetComponent<T>() where T:class { return Box as T; }
    }
    internal static class LayerMask { public static int NameToLayer(string layer) { return layer == "Interactable" ? 7 : 0; } }
    internal enum QueryTriggerInteraction { Collide }
    internal static class Physics
    {
        internal static Collider[] Interactables;
        internal static Collider[] OverlapSphere(Vector3 position,float radius,int layers,QueryTriggerInteraction triggers)
        {
            if (layers != (1 << 7) || radius != 4f || triggers != QueryTriggerInteraction.Collide)
                throw new Exception("Resolve nearby host interactables, including trigger colliders");
            return Interactables;
        }
    }
}
class InteractableLootbox
{
    internal string name;
    internal GameObject gameObject = new GameObject();
    internal Transform transform = new Transform();
}
namespace BossRush
{
    sealed class BossRushCoopPlayer
    {
        internal bool IsAlive=true;
        internal InteractableLootbox Character=new InteractableLootbox();
    }
    static class BossRushCoop
    {
        internal static bool IsHost=true,HasBoundScene=true;
        internal static string SceneToken="live";
        internal static BossRushCoopPlayer Player=new BossRushCoopPlayer();
        internal static object Payload;
        internal static BossRushCoopPlayer FindPlayer(string id) { return id=="guest"? Player:null; }
        internal static void SendToHost(string topic,object value) { Payload=value; }
    }
    sealed class BossRushCoopMessage
    {
        internal string SenderId;
        internal object Payload;
        internal T Read<T>() where T:class { return Payload as T; }
    }
    static class ModRaidSceneBridge { public static object ActiveIdentity; }
    static class LevelManager { public static bool AfterInit=true; }
    static class SkyIslandSceneReferenceBridge { public static bool IsActiveScene; }
    public partial class ModBehaviour
    {
        internal SkyIslandSession Session;
        public T GetComponent<T>() where T:class { return Session as T; }
    }
    internal sealed partial class SkyIslandSession
    {
        internal SkyIslandScavenging scavenging = new SkyIslandScavenging();
        private bool IsWorldSessionValid() { return true; }
    }
    enum SkyIslandLootTier { Normal, Starworks }
    internal sealed partial class SkyIslandScavenging
    {
        internal class AnchorInfo { public SkyIslandLootTier Tier; }
        internal class Point { public InteractableLootbox Box; public AnchorInfo Anchor=new AnchorInfo(); }
        internal List<Point> points=new List<Point>();
        private bool closed;
    }
    internal static class RaidTierLootRuntime
    {
        internal static int Official, Island;
        internal static void NotifyRemoteCrateOpened(InteractableLootbox b) { Official++; }
        internal static void NotifyModBoxFirstOpened(InteractableLootbox b,int cap)
        {
            if (cap!=CollectibleTuning.SkyIslandQualityCap) throw new Exception("Island raid-tier cap must come from host content");
            Island++;
        }
    }
    internal sealed partial class CollectibleLootRuntime
    {
        private ModBehaviour owner=new ModBehaviour();
        private int officialOpens;
        private static int islandOpens;
        internal static void NotifyModBoxFirstOpened(InteractableLootbox b,CollectibleSeries series,CollectibleBoxTier tier,int cap)
        {
            if (series!=CollectibleSeries.SkyIsland || tier!=CollectibleBoxTier.High || cap!=CollectibleTuning.SkyIslandQualityCap)
                throw new Exception("Island tier and cap must come from host content");
            islandOpens++;
        }
        private void RefreshRaid() {}
        private bool IsOfficialRaid() { return true; }
        private void OnStartLoot(InteractableLootbox b) { if(b!=null)officialOpens++; }
        internal static void VerifyRemoteOpens()
        {
            var host=new CollectibleLootRuntime();
            var box=new InteractableLootbox { name="island-cache" }; box.gameObject.scene.name="raid";
            Physics.Interactables=new[] {new Collider { Box=box }};
            ReportOpen(box,false);
            var request=new BossRushCoopMessage { SenderId="guest",Payload=BossRushCoop.Payload };
            host.OnRemoteOpen(request);
            BossRushCoop.SceneToken="new"; host.OnRemoteOpen(request); BossRushCoop.SceneToken="live";
            BossRushCoop.Player.Character.transform.position=new Vector3(8,0,0); host.OnRemoteOpen(request);
            BossRushCoop.Player.Character.transform.position=new Vector3(0,0,0);
            BossRushCoop.Player.IsAlive=false; host.OnRemoteOpen(request); BossRushCoop.Player.IsAlive=true;
            var opening=(BoxOpen)request.Payload;
            opening.X=float.NaN; host.OnRemoteOpen(request); opening.X=0f;
            opening.Scene="elsewhere"; host.OnRemoteOpen(request); opening.Scene="raid";
            request.SenderId="unknown"; host.OnRemoteOpen(request); request.SenderId="guest";
            BossRushCoop.IsHost=false; host.OnRemoteOpen(request); BossRushCoop.IsHost=true;
            if(host.officialOpens!=1)throw new Exception("Require actual host, current scene, nearby living participant and matching box");
            host.owner.Session=new SkyIslandSession();
            var point=new SkyIslandScavenging.Point {Box=box};point.Anchor.Tier=SkyIslandLootTier.Starworks;
            host.owner.Session.scavenging.points.Add(point);
            ReportOpen(box,true);request.Payload=BossRushCoop.Payload;host.OnRemoteOpen(request);
            SkyIslandSceneReferenceBridge.IsActiveScene=true;host.OnRemoteOpen(request);box.gameObject.activeInHierarchy=false;host.OnRemoteOpen(request);
            if(islandOpens!=1)throw new Exception("Only an active, matching host island cache is eligible");
        }
    }
}
