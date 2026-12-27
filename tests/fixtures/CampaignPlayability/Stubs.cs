using System;
using System.IO;
using System.Collections.Generic;

namespace UnityEngine
{
    public struct Color { public Color(float r, float g, float b, float a) { } }
}

namespace Duckov.Utilities
{
    public class Tag { public string name; }
}

namespace ItemStatsSystem
{
    public struct ItemMetaData { public int id; public Duckov.Utilities.Tag[] tags; }
    public static class ItemAssetsCollection
    {
        public static ItemMetaData GetMetaData(int id)
        {
            return new ItemMetaData { id = id, tags = new[] {
                new Duckov.Utilities.Tag { name = id == 1 ? "MeleeWeapon" : "Gun" }
            } };
        }
    }
}

public class CharacterMainControl : UnityEngine.Object
{
    public UnityEngine.GameObject gameObject;
    public readonly UnityEngine.Transform transform = new UnityEngine.Transform();
    public static CharacterMainControl Main;
    public Health Health;
    public object mainDamageReceiver;
    public Teams Team;
    public bool IsMainCharacter;
    public bool isBossCharacter;
    public bool Marked;
    public int InstanceId = 1;
    public int GetInstanceID() { return InstanceId; }
    public int PositionCalls;
    internal BossRush.PetNestCompanionAgent PetAgent;
    public T GetComponent<T>() where T : class { return PetAgent as T; }
    public void SetPosition(UnityEngine.Vector3 position) { PositionCalls++; transform.position = position; }
}
public enum Teams { player, wolf, middle }
public static class Team
{
    public static bool IsEnemy(Teams self, Teams other) { return self != Teams.middle && other != Teams.middle && self != other; }
}

public class Health : UnityEngine.Object
{
    public bool IsMainCharacterHealth;
    public bool IsDead;
    public bool Invincible, AcceptHurt = true;
    public float MaxHealth = 100f;
    public int HurtCalls;
    public DeathEvent OnDeadEvent;
    public CharacterMainControl Character;
    public CharacterMainControl TryGetCharacter() { return Character; }
    // 官方边界：无敌、加载中或拒绝伤害时返回 false；真实终章死亡编排仍由生产事件监听执行。
    public bool Hurt(DamageInfo damage)
    {
        HurtCalls++;
        if (Invincible || SceneLoader.IsSceneLoading || IsDead || !AcceptHurt) return false;
        IsDead = true;
        OnDeadEvent.Invoke();
        return true;
    }
}

// F3 终局击杀按真实伤害结算（不吃护甲与元素减免），替身只要有这个字段。
public enum DamageTypes { normal, realDamage }

public struct DamageInfo
{
    public DamageTypes damageType;
    public float finalDamage;
    public float damageValue;
    public bool ignoreArmor;
    public object toDamageReceiver;
    public UnityEngine.Vector3 damagePoint;
    public int fromWeaponItemID;
    public CharacterMainControl fromCharacter;
    public DamageInfo(CharacterMainControl player) : this() { fromCharacter = player; }
}

namespace BossRush
{
    internal abstract class BossRushRuntimeModuleBase
    {
        public virtual string ModuleName { get { return "fixture"; } }
        public virtual void OnAwake(ModBehaviour owner) { }
        public virtual void OnDestroy() { }
        public virtual void OnSceneLoaded(SceneRuntimeContext context) { }
    }
    internal sealed class SceneRuntimeContext { }
    internal static class ModeFStatusHud { internal static void Dispose() { } }
    public partial class ModBehaviour : UnityEngine.Object
    {
        public static ModBehaviour Instance;
        public int Wave { get { return currentEnemyIndex + 1; } set { currentEnemyIndex = value - 1; } }
        public bool modeDActive, modeEActive, modeFActive, modeGActive, bossRushArenaActive, IsActive, infiniteHellMode;
        public int ModeDWaveIndex, infiniteHellWaveIndex, currentEnemyIndex;
        public ZombieModeRunState zombieModeRunState;
        public ModeFState modeFState = new ModeFState();
        private readonly CampaignRuntimeModule campaignRuntime;
        internal CampaignRuntimeModule CampaignRuntime { get { return campaignRuntime; } }
        internal ModeHRuntimeModule ModeHRuntime;
        public ModBehaviour() { campaignRuntime = new CampaignRuntimeModule(this); uiAndSignsRuntime = new UIAndSignsRuntimeModule(this); }
        public bool IsCampaignConfiguredEnabled() { return true; }
        private readonly ModeFRuntimeModule modeFRuntime = new ModeFRuntimeModule();
        private bool HasModeFPlayerBountyKillLatch(int id) { return modeFRuntime.HasPlayerBountyKillLatch(id); }
        private bool ConsumeModeFPlayerBountyKillLatch(int id) { return modeFRuntime.ConsumePlayerBountyKillLatch(id); }
        public void LatchBountyForTest(int id, bool marked) { modeFRuntime.LatchPlayerBountyKill(id, marked); }
        public static void DevLog(string value) { }
        public static void CriticalLog(string key, string value) { }
        public void ShowMessage(string value) { }
    }
    public class ZombieModeRunState { public int LifecyclePhase, CurrentWave, RunId; }
    public class ZombieRun : ZombieModeRunState { }
    public class ModeFState { public Dictionary<int, int> BountyMarksByCharacterId = new Dictionary<int, int>(); }
    internal static class ZombieModeLifecyclePhase { internal const int None = 0; }
    internal enum ModeHLifecycle { None, Active }
    internal sealed class ModeHRun { internal ModeHLifecycle Lifecycle; }
    internal sealed class ModeHRuntimeModule { internal ModeHRun RunState; }
    internal static class ZombieModePhaseGuards { public static bool IsRunActive(int phase) { return phase == 1; } }
    internal static class L10n { internal static bool IsChinese; internal static string T(string cn, string en) { return IsChinese ? cn : en; } }
    internal static class CampaignAssetCache { internal static object GetChapterPoster(int order) { return null; } internal static void ResetStaticCaches() { } }
    internal static class CampaignPersistence { internal static bool HasWriteBarrier, IsStoreFaulted; internal static bool IsCurrentSlotReady = true; internal static void ResetStaticCaches() { } }

    internal static class JsonDataRegistry
    {
        internal static bool TryReadDataFile(string directory, string file, out string json)
        {
            json = File.ReadAllText(Path.Combine("Assets", "Data", directory, file));
            return true;
        }
    }

    // Only the persistence sink and selected contract are substituted. All counting,
    // damage filtering, retry and completion decisions execute production sources.
    internal static class CampaignProgressService
    {
        internal static string Active;
        internal static void ResetStaticCaches() { }
        internal static int Notifications;
        internal static bool Reject;
        internal static CampaignChapterState State = CampaignChapterState.ContractActive;
        internal static HashSet<string> Clues = new HashSet<string>();
        internal static bool IsClueUnlocked(string id) { return Clues.Contains(id); }
        internal static CampaignChapterState GetState(string id) { return State; }
        internal static string GetActiveChapterId() { return Active; }
        internal static CampaignChapterDef GetActiveChapterDef() { return CampaignContentCatalog.GetChapter(Active); }
        internal static bool NotifyObjectivesSatisfied(string chapter)
        {
            if (Reject) return false;
            if (chapter != Active) throw new Exception("wrong campaign owner");
            if (State == CampaignChapterState.ReadyToDeliver) return true;
            Notifications++;
            State = CampaignChapterState.ReadyToDeliver;
            return true;
        }
    }
}

namespace Duckov.NoteIndexs
{
    public class Note { public string key; public object image; public bool hide; }
    public class NoteIndex
    {
        public static NoteIndex Instance;
        public static Action<string> onNoteStatusChanged;
        public List<Note> Notes = new List<Note>();
        public HashSet<string> UnlockedNotes = new HashSet<string>();
        public Dictionary<string, Note> Index = new Dictionary<string, Note>();
        public static bool SetNoteDynamic(Note note) { Instance.Index[note.key] = note; return true; }
        public static bool GetNoteUnlocked(string key) { return Instance != null && Instance.UnlockedNotes.Contains(key); }
        public static void SetNoteUnlocked(string key) { if (Instance != null) Instance.UnlockedNotes.Add(key); }
    }
}


namespace BossRush {
 internal static partial class BossRushCoop {
  internal static bool IsPlayer(CharacterMainControl value) { return value != null && (object.ReferenceEquals(value, CharacterMainControl.Main) || Players.Exists(p=>p.IsConnected && p.Character==value)); }
  internal static string GetPlayerId(CharacterMainControl value) { var player=Players.Find(p=>p.Character==value);return player!=null?player.Id:null; }
 }
 internal sealed class PetNestCompanionAgent { internal CharacterMainControl Master; }
 internal static class FrostmourneAction { internal static readonly Dictionary<CharacterMainControl,CharacterMainControl> Owners=new Dictionary<CharacterMainControl,CharacterMainControl>(); internal static bool TryGetSummonOwner(CharacterMainControl actor,out CharacterMainControl owner){return Owners.TryGetValue(actor,out owner);} }
 internal static class SummonStaffAction { internal static readonly Dictionary<CharacterMainControl,CharacterMainControl> Owners=new Dictionary<CharacterMainControl,CharacterMainControl>(); internal static bool TryGetSummonOwner(CharacterMainControl actor,out CharacterMainControl owner){return Owners.TryGetValue(actor,out owner);} }
 public partial class ModBehaviour { internal readonly Dictionary<CharacterMainControl,CharacterMainControl> HiredOwners=new Dictionary<CharacterMainControl,CharacterMainControl>();internal void AttributeModeEHiredBossKillToOwner(ref DamageInfo info){CharacterMainControl owner;if(info.fromCharacter!=null&&HiredOwners.TryGetValue(info.fromCharacter,out owner))info.fromCharacter=owner;} }
 internal sealed partial class CoopArenaEntryAdapter { internal int CoopEntryMode; internal void SetCoopEntryMode(int mode) { CoopEntryMode = mode; } internal System.Collections.IEnumerator SetupCoopClientEntry(UnityEngine.SceneManagement.Scene scene, System.Action entry, System.Action continuation, System.Action rescue) { yield break; } internal void TryCreateArenaRescueTeleport(System.Action rescue) { try { rescue(); } catch { } } }
 public partial class ModBehaviour { private readonly CoopArenaEntryAdapter wavesArenaRuntime = new CoopArenaEntryAdapter(); }
}
