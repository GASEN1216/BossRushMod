using System;
using System.Linq;
using BossRush;
using UnityEngine;

partial class Program
{
    static void CompatibilityNotice()
    {
        var host = Start(true);
        var native = BossRushCoopTransport.Current;
        var pending = new object();
        BossRushCoopTransport.NativePeers.Add(pending);
        ModBehaviour.Messages.Clear();
        BossRushCoopTransport.NativeNotices.Clear();
        Time.unscaledTime = 1; host.OnUpdate(1, 1);
        Check(!host.Ready && ModBehaviour.Messages.Count == 0, "new native peer blocks readiness without premature missing-installation accusation");
        Time.unscaledTime = 12; host.OnUpdate(11, 11);
        string pendingName = native.NativeId(pending);
        Check(ModBehaviour.Messages.Any(value => value.Contains(pendingName) && value.Contains("handshake is missing")),
            "host sees exactly which native peer has not provided BossRush handshake");
        Check(BossRushCoopTransport.NativeNotices.Count == 1 && BossRushCoopTransport.NativeNotices[0].Contains(pendingName)
            && BossRushCoopTransport.NativeNotices[0].Contains("check installation"), "missing-Mod peer also receives a bilingual native COOP chat notice");
        var notice = native.Sent.Select(BossRushCoopJson.FromJson<BossRushCoopEnvelope>).Last(value => value.topic == "$compatibility");
        var missing = BossRushCoopJson.FromJson<BossRushCoopCompatibilityStatus>(notice.json);
        Check(missing.issues.Length == 1 && missing.issues[0].player == pendingName && missing.issues[0].reason == "handshake_missing",
            "status wire retains exact peer and missing-handshake cause");
        native.Packet(pending, "$hello", new BossRushCoopHello { sequence = 1, manifest = "different", assetId = Guid.NewGuid().ToString("N"), assetRevision = 1 });
        Check(ModBehaviour.Messages.Last().Contains(pendingName) && ModBehaviour.Messages.Last().Contains("version or resources differ"),
            "content mismatch is shown to host with actual peer identity");
        notice = native.Sent.Select(BossRushCoopJson.FromJson<BossRushCoopEnvelope>).Last(value => value.topic == "$compatibility");
        var mismatch = BossRushCoopJson.FromJson<BossRushCoopCompatibilityStatus>(notice.json);
        native.Packet(pending, "$hello", new BossRushCoopHello { sequence = 2, manifest = "same", assetId = Guid.NewGuid().ToString("N"), assetRevision = 1 });
        Time.unscaledTime = 13; host.OnUpdate(1, 1);
        Check(host.Ready && ModBehaviour.Messages.Last().Contains("recovered"), "matching real hello releases block and reports recovery");
        var stranger = new object(); BossRushCoopTransport.NativePeers.Add(stranger);
        Time.unscaledTime = 14; host.OnUpdate(1, 1);
        Time.unscaledTime = 25; host.OnUpdate(11, 11);
        Check(!host.Ready, "later missing peer blocks already established room");
        BossRushCoopTransport.NativePeers.Remove(stranger);
        Time.unscaledTime = 26; host.OnUpdate(1, 1);
        Check(host.Ready && ModBehaviour.Messages.Last().Contains("recovered"), "missing peer departure clears current diagnostics");
        host.OnDestroy();

        var client = Start(false);
        native = BossRushCoopTransport.Current;
        var upstream = new object(); BossRushCoopTransport.NativeHost = upstream; BossRushCoopTransport.NativePeers.Add(upstream);
        ModBehaviour.Messages.Clear();
        native.Packet(new object(), "$compatibility", mismatch);
        Check(ModBehaviour.Messages.Count == 0, "untrusted peer cannot inject compatibility warning");
        native.Packet(upstream, "$compatibility", mismatch);
        Check(ModBehaviour.Messages.Count == 1 && ModBehaviour.Messages[0].Contains(pendingName),
            "joining client sees host diagnostic even before its own welcome");
        native.Packet(upstream, "$compatibility", mismatch);
        Check(ModBehaviour.Messages.Count == 1, "periodic diagnostics do not spam unchanged message");
        native.Packet(upstream, "$compatibility", new BossRushCoopCompatibilityStatus { issues = new BossRushCoopCompatibilityIssue[0] });
        Check(ModBehaviour.Messages.Last().Contains("recovered"), "client sees all-clear after missing peer resolves");
        client.OnDestroy();

        SlowFingerprintHandshake();
        NativePeerReplacement();
    }

    static void SetCoopField(BossRushCoopRuntimeModule runtime, string name, object value)
    {
        typeof(BossRushCoopRuntimeModule).GetField(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(runtime, value);
    }

    static object GetCoopField(BossRushCoopRuntimeModule runtime, string name)
    {
        return typeof(BossRushCoopRuntimeModule).GetField(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(runtime);
    }

    // 2026-12-25: the content fingerprint can take longer than the 10 s "handshake missing" window, or fail on a locked file.
    static void SlowFingerprintHandshake()
    {
        // Host side: an empty-fingerprint hello means "installed, still hashing". It only pushes the 10 s window forward.
        var host = Start(true);
        var native = BossRushCoopTransport.Current;
        var slow = new object();
        BossRushCoopTransport.NativePeers.Add(slow);
        string slowName = native.NativeId(slow);
        ModBehaviour.Messages.Clear();
        Time.unscaledTime = 1; host.OnUpdate(1, 1);
        Time.unscaledTime = 9; host.OnUpdate(8, 8);
        native.Packet(slow, "$hello", new BossRushCoopHello { sequence = 1, manifest = "", assetId = Id(), assetRevision = 1 });
        Time.unscaledTime = 12; host.OnUpdate(3, 3);
        Check(!host.Ready && !ModBehaviour.Messages.Any(value => value.Contains(slowName)),
            "peer still hashing its content blocks readiness but is not accused of a missing handshake");
        Check(host.Players.Count(player => !player.IsLocal) == 0, "empty-fingerprint hello creates no member");
        Time.unscaledTime = 20.5f; host.OnUpdate(8.5f, 8.5f);
        Check(ModBehaviour.Messages.Any(value => value.Contains(slowName) && value.Contains("handshake is missing")),
            "a hashing peer that then stays silent for 10 s is reported");
        native.Packet(slow, "$hello", new BossRushCoopHello { sequence = 2, manifest = "same", assetId = Id(), assetRevision = 1 });
        Time.unscaledTime = 22; host.OnUpdate(1.5f, 1.5f);
        Check(host.Ready && ModBehaviour.Messages.Last().Contains("recovered"), "real fingerprint after the empty one completes the handshake");
        host.OnDestroy();

        // Host whose own fingerprint is not ready cannot accept any hello: that is not the teammates' fault.
        var blind = Start(true);
        native = BossRushCoopTransport.Current;
        Time.unscaledTime = 0.5f; blind.OnUpdate(0.5f, 0.5f);
        SetCoopField(blind, "manifest", null);
        SetCoopField(blind, "manifestFailed", true);
        SetCoopField(blind, "nextManifestRetry", 1000f);
        var guest = new object();
        BossRushCoopTransport.NativePeers.Add(guest);
        string guestName = native.NativeId(guest);
        ModBehaviour.Messages.Clear();
        Time.unscaledTime = 2; blind.OnUpdate(1.5f, 1.5f);
        Time.unscaledTime = 30; blind.OnUpdate(28, 28);
        Check(!blind.Ready && !ModBehaviour.Messages.Any(value => value.Contains(guestName)),
            "host without its own fingerprint does not blame teammates");
        Check((bool)GetCoopField(blind, "manifestFailed") && GetCoopField(blind, "manifestTask") == null,
            "failed fingerprint is not recomputed before the retry time");
        SetCoopField(blind, "manifest", "same");
        SetCoopField(blind, "manifestFailed", false);
        Time.unscaledTime = 31.5f; blind.OnUpdate(1.5f, 1.5f);
        Time.unscaledTime = 36; blind.OnUpdate(4.5f, 4.5f);
        Check(!ModBehaviour.Messages.Any(value => value.Contains(guestName)), "the 10 s window starts once the host can receive handshakes");
        Time.unscaledTime = 47; blind.OnUpdate(11, 11);
        Check(ModBehaviour.Messages.Any(value => value.Contains(guestName) && value.Contains("handshake is missing")),
            "a silent peer is still reported 10 s after the host became able to receive");
        // Retry: once the retry time passes the failure flag clears and a new computation starts.
        SetCoopField(blind, "manifest", null);
        SetCoopField(blind, "manifestFailed", true);
        SetCoopField(blind, "nextManifestRetry", 50f);
        Time.unscaledTime = 48; blind.OnUpdate(1, 1);
        Check((bool)GetCoopField(blind, "manifestFailed") && GetCoopField(blind, "manifestTask") == null, "no retry before the retry time");
        Time.unscaledTime = 51; blind.OnUpdate(3, 3);
        Check(!(bool)GetCoopField(blind, "manifestFailed") && (GetCoopField(blind, "manifestTask") != null || GetCoopField(blind, "manifest") != null),
            "fingerprint failure retries by itself after 10 s");
        blind.OnDestroy();

        // Client side: while hashing it still reports in (empty fingerprint) but sends no ready.
        object previousHost = BossRushCoopTransport.NativeHost;
        var client = Start(false);
        native = BossRushCoopTransport.Current;
        var upstream = new object(); BossRushCoopTransport.NativeHost = upstream; BossRushCoopTransport.NativePeers.Add(upstream);
        Time.unscaledTime = 0.5f; client.OnUpdate(0.5f, 0.5f);
        var hashing = new System.Threading.Tasks.TaskCompletionSource<string>();
        SetCoopField(client, "manifest", null);
        SetCoopField(client, "manifestTask", hashing.Task);
        native.Sent.Clear();
        Time.unscaledTime = 4; client.OnUpdate(3.5f, 3.5f);
        var sent = native.Sent.Select(BossRushCoopJson.FromJson<BossRushCoopEnvelope>).ToList();
        var hello = sent.Where(value => value.topic == "$hello").Select(value => BossRushCoopJson.FromJson<BossRushCoopHello>(value.json)).LastOrDefault();
        Check(hello != null && string.IsNullOrEmpty(hello.manifest), "client that is still hashing reports in with an empty fingerprint");
        Check(!sent.Any(value => value.topic == "$ready"), "client that is still hashing sends no ready");
        hashing.SetResult("same");
        native.Sent.Clear();
        Time.unscaledTime = 8; client.OnUpdate(4, 4);
        hello = native.Sent.Select(BossRushCoopJson.FromJson<BossRushCoopEnvelope>).Where(value => value.topic == "$hello")
            .Select(value => BossRushCoopJson.FromJson<BossRushCoopHello>(value.json)).LastOrDefault();
        Check(hello != null && hello.manifest == "same", "client sends the real fingerprint once hashing completes");
        client.OnDestroy();
        BossRushCoopTransport.NativeHost = previousHost;
    }

    static void NativePeerReplacement()
    {
        var host = Start(true);
        var native = BossRushCoopTransport.Current;
        var departed = new object();
        var arrived = new object();
        BossRushCoopTransport.NativePeers.Add(departed);
        native.Packet(departed, "$hello", new BossRushCoopHello { sequence = 1, manifest = "same", assetId = Id(), assetRevision = 1 });
        var previousPlayer = host.Players.Single(player => !player.IsLocal);
        Check(host.Ready, "initial native guest is handshaken");

        // Direct can change the native list without a disconnect event before the next poll.
        BossRushCoopTransport.NativePeers.Remove(departed);
        BossRushCoopTransport.NativePeers.Add(arrived);
        Check(previousPlayer.IsConnected && !host.Ready, "native peer replacement cannot inherit a departed peer's readiness");
        int calls = 0;
        using (host.Register("readiness-probe", message => calls++))
        {
            native.Packet(departed, "readiness-probe", new { }, host.SessionId);
            Check(calls == 0, "late packet from departed peer cannot use its cached membership");
            native.Packet(arrived, "$hello", new BossRushCoopHello { sequence = 1, manifest = "same", assetId = Id(), assetRevision = 1 });
            Time.unscaledTime = 1; host.OnUpdate(1, 1);
            native.Packet(arrived, "readiness-probe", new { }, host.SessionId);
            Check(host.Ready && calls == 1, "room accepts only the current handshaken native peer after the replacement");
        }
        host.OnDestroy();
    }

    static void BindingFailure()
    {
        BossRushCoopTransport.BindSucceeds = false;
        BossRushCoopTransport.Started = false;
        ModBehaviour.Messages.Clear();
        var runtime = Start(false);
        Check(!BossRushCoop.IsConnected && BossRushCoop.HasWorldAuthority && BossRushCoop.SessionReady,
            "installed offline adapter failure retains normal single-player authority");
        BossRushCoopTransport.Started = true;
        Time.unscaledTime = .1f; runtime.OnUpdate(.1f, .1f);
        Check(BossRushCoop.IsConnected && BossRushCoop.IsClient && !BossRushCoop.IsHost && !BossRushCoop.HasWorldAuthority,
            "native client is fail-closed even inside one-second binding retry interval");
        Check(!BossRushCoop.SessionReady && !BossRushCoop.HasBoundScene && ModBehaviour.Messages.Count == 1,
            "blocked native connection is visible and cannot enter scene gameplay");
        for (int i = 0; i < 10; i++) runtime.OnUpdate(0, 0);
        Check(ModBehaviour.Messages.Count == 1, "binding failure warning is deduplicated across frames");
        Check(!runtime.SendToHost("command", "{}") && !runtime.SendToPlayer("host", "reward", "{}")
            && !runtime.Broadcast("world", "{}"), "blocked transport cannot dispatch world or reward messages");
        BossRushCoopTransport.Server = true;
        BossRushCoopTransport.StateKnown = false;
        Time.unscaledTime = 2; runtime.OnUpdate(1, 1);
        Check(BossRushCoop.IsClient && !BossRushCoop.HasWorldAuthority,
            "unknown native role is treated as client instead of granting authority");
        BossRushCoopTransport.BindSucceeds = true;
        runtime.OnUpdate(0, 0);
        Check(BossRushCoop.IsClient && !BossRushCoop.HasWorldAuthority,
            "binding success alone cannot override an unreadable native role");
        BossRushCoopTransport.StateKnown = true;
        runtime.OnUpdate(0, 0);
        Check(BossRushCoop.IsHost && BossRushCoop.HasWorldAuthority && runtime.Connected,
            "recovered native host initializes its actual session normally");
        BossRushCoopTransport.BindSucceeds = false;
        runtime.OnUpdate(0, 0);
        Check(BossRushCoop.IsClient && !BossRushCoop.HasWorldAuthority,
            "previous host state cannot leak authority after live binding loss");
        BossRushCoopTransport.Started = false;
        runtime.OnUpdate(0, 0);
        Check(!BossRushCoop.IsConnected && BossRushCoop.HasWorldAuthority,
            "native disconnect restores single-player even while adapter remains unbound");
        runtime.OnDestroy();
        BossRushCoopTransport.BindSucceeds = BossRushCoopTransport.StateKnown = BossRushCoopTransport.Started = true;
    }
}
