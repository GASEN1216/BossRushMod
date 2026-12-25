using System.Threading.Tasks;
namespace BossRush
{
    // 潮闸镇、末班编组站、望月川共用的租约（ModRaidLease）要的宿主边界。加载器、场景、结算页都沿用 Stubs.cs 里那一份。
    internal sealed class ModRaidSceneIdentity
    {
        internal readonly string SceneId, ScenePath, SceneName, LogTag;
        internal ModRaidSceneIdentity(string id, string path)
        { SceneId = id; ScenePath = path; SceneName = System.IO.Path.GetFileNameWithoutExtension(path); LogTag = "[" + id + "]"; }
    }

    internal static class ModRaidSceneBridge
    {
        internal static object Owner;
        internal static Eflatun.SceneReference.SceneReference ReferenceOf(ModRaidSceneIdentity identity)
        { return new Eflatun.SceneReference.SceneReference { Name = identity.SceneName }; }
        internal static bool Register(ModRaidSceneIdentity identity) { return true; }
        internal static void BeginInitialization(object owner, ModRaidSceneIdentity identity) { Owner = owner; }
        internal static void BindInitializationScene(object owner, UnityEngine.SceneManagement.Scene scene) { }
        internal static void AbortInitialization(object owner, string reason) { }
        internal static void EndInitialization(object owner) { if (ReferenceEquals(Owner, owner)) Owner = null; }
        internal static bool HasPendingInitializationLoad(object owner) { return false; }
        internal static void BeginLoadVisuals(object owner, Eflatun.SceneReference.SceneReference target, bool preservePreviousTargetSnapshot = false) { }
        internal static Task EndLoadVisuals(object owner) { return Task.CompletedTask; }
    }

    internal static class ModRaidOfficialContract
    {
        internal static bool VerifyBeforeActivation(ModRaidProfile profile, UnityEngine.SceneManagement.Scene scene,
            UnityEngine.GameObject services, UnityEngine.GameObject world, out string reason) { reason = null; return true; }
    }
}
