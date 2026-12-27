// Observe native scene-reference requests separately from offline LoadBaseScene calls.
namespace Cysharp.Threading.Tasks { }
namespace Duckov.Utilities
{
    internal static class GameplayDataSettings
    {
        internal static class SceneManagement
        {
            internal static readonly object BaseScene = new object();
            internal static readonly object EvacuateScreenScene = new object();
        }
    }
}
namespace BossRush
{
    internal sealed partial class SceneLoader
    {
        internal static readonly SceneLoader Instance = new SceneLoader();
        internal static bool IsSceneLoading;
        internal static int Votes, FailureVotes;

        internal struct Request { internal void Forget() { } }

        internal Request LoadScene(object destination, object curtain, bool clickToConinue,
            bool notifyEvacuation, bool saveToFile)
        {
            if (destination != Duckov.Utilities.GameplayDataSettings.SceneManagement.BaseScene ||
                curtain != (notifyEvacuation ? Duckov.Utilities.GameplayDataSettings.SceneManagement.EvacuateScreenScene : null) ||
                clickToConinue || !saveToFile)
                throw new System.InvalidOperationException("Incorrect cooperative extraction request");
            if (notifyEvacuation) Votes++;
            else FailureVotes++;
            return new Request();
        }
    }
}
