"""COOP 绑定失败权限、兼容诊断与发送委托复用的生产接线。"""
from pathlib import Path
import re
from cs_source_util import clean_source

ROOT = Path(__file__).resolve().parents[1]

def body(path, signature):
    source = clean_source((ROOT / path).read_text(encoding="utf-8-sig"))
    assert source.count(signature) == 1, signature
    begin = source.index("{", source.index(signature))
    depth = 1
    end = begin + 1
    while depth:
        depth += (source[end] == "{") - (source[end] == "}")
        end += 1
    return re.sub(r"\s+", " ", source[begin:end])

def main():
    transport = "Common/Coop/BossRushCoopTransport.cs"
    runtime = "Common/Coop/BossRushCoopRuntimeModule.cs"
    facade = "Common/Coop/BossRushCoop.cs"
    bind = body(transport, "internal bool TryBind()")
    assert "writerBuilder = Adapt(writerActionType, WriteOutgoing);" in bind, "compile writer once during successful binding"
    for signature in ("internal bool Send(", "private void SendSceneIdentityMarker("):
        method = body(transport, signature)
        assert "Adapt(" not in method and "writerBuilder" in method, "reuse cached native writer: " + signature
        assert "finally { outgoing = previous; }" in method, "restore reentrant/failing native payload: " + signature
    probe = body(transport, "internal bool TryGetNetworkState(")
    assert "if (!(active is bool)) { started = true; return false; }" in probe, "unreadable active connection is not solo"
    assert "if (!(role is bool)) return false;" in probe, "unknown native role cannot grant host authority"
    # 2026-12-17 联机版 1.3.0：COOP 排在 LiteNetLibLoader 前面时它的网络类型永久载入失败，整局不能联网。
    # 只有「异常链里是载入 LiteNetLib 失败」才按离线放行；其余读不到仍按在线封锁。
    assert re.search(r"catch \(Exception e\) \{ if \(BossRushCoopNativeDependency\.IsMissing\(e\)\) \{ NativeDependencyMissing = true; started = false; host = false; return true; \} started = true; return false; \}", probe), \
        "only a missing LiteNetLib load may downgrade an unreadable COOP to offline"
    assert probe.index("LiteNetLibAvailable()") < probe.index("Read(serviceType, service"), "do not touch COOP members before LiteNetLib exists"
    dependency = "Common/Coop/BossRushCoopNativeDependency.cs"  # 按行数预算从传输层拆出的识别与诊断
    missing = body(dependency, "internal static bool IsMissing(")
    assert "e is TypeLoadException" in missing and 'e.Message.IndexOf(AssemblyName, StringComparison.OrdinalIgnoreCase) >= 0' in missing, \
        "offline downgrade needs a load failure that names LiteNetLib"
    assert re.search(r'const string AssemblyName = "LiteNetLib";', (ROOT / dependency).read_text(encoding="utf-8-sig")), "dependency name is LiteNetLib"
    assert "if (NativeDependencyMissing || !LiteNetLibAvailable()) return false;" in bind, "bind waits for LiteNetLib instead of poisoning COOP types"
    assert "BossRushCoopNativeDependency.Describe(e)" in bind, "binding failure log keeps the inner cause"
    entry = body("Common/Infrastructure/CoopModEntry.cs", "protected override void OnAfterSetup()")
    assert entry.index("CoopNativeDependencyPreload.Run();") < entry.index("CoopModActivationGate.Install();") < entry.index("Assembly.LoadFrom(corePath)"), \
        "preload LiteNetLib before the gate and the core"
    preload = body("Common/Infrastructure/CoopModEntry.cs", "internal static void Run()")
    assert 'SavesSystem.LoadGlobal<bool>("ModActive_" + mod.name, false)' in preload, "only preload when LiteNetLibLoader is enabled"
    update = body(runtime, "public override void OnUpdate(")
    assert "transport.TryGetNetworkState(out started, out host)" in update, "probe native state independently of binding"
    assert "NetworkBlocked = started && (!known || !transport.Bound);" in update, "online binding failure stays fail-closed"
    assert update.index("NetworkBlocked =") < update.index("if (!transport.Bound) return;"), "do not return before updating failed-binding authority"
    assert "PublishCompatibilityStatus(now);" in update, "missing peers are diagnosed through real periodic runtime"
    assert "if (!NetworkBlocked && transport.NativeDependencyMissing && !nativeDependencyNoticeShown)" in update \
        and "ShowError(L10n.T(\"联机模组没有加载成功：它需要的 LiteNetLibLoader 没有启用" in update, "players see the mod-order fix"
    assert "Runtime.Connected || Runtime.NetworkBlocked" in body(facade, "public static bool IsConnected"), "online unsupported adapter is not solo"
    assert "!Runtime.NetworkBlocked && Runtime.Host" in body(facade, "public static bool IsHost"), "old host field cannot leak blocked authority"
    assert "IsConnected && !IsHost" in body(facade, "public static bool IsClient"), "unknown role uses client policy"
    hello = body(runtime, "private void OnHello(")
    assert "incompatiblePeers.Add(peer); PublishCompatibilityStatus(Time.unscaledTime, true);" in hello, "mismatch diagnostic reaches the room"
    packet = body(runtime, "private void OnPacket(")
    assert 'envelope.topic == "$compatibility"' in packet and "ApplyCompatibilityStatus(" in packet, "clients consume host compatibility status"
    assert "!incompatiblePeers.Contains(player.Peer)" in body(runtime, "internal bool Ready"), "mismatch cannot remain ready"
    assert "transport.BroadcastCompatibilityNotice(nativeNotice.ToString());" in body(runtime, "private void PublishCompatibilityStatus("), "missing-Mod peers receive native room notice"
    # 2026-12-17 联机版 1.3.0 同步主线 2.8.1：百兽志与望月川来自单机，没有联机适配。
    # 百兽志的怪只由有世界权限的一端刷，客机看联机模组同步的复刻；客机钓鱼不改写；望月川联机时不上车。
    tick = body("Bestiary/BestiaryRuntimeModule.cs", "private void Tick()")
    gate = "if (!BossRushCoop.HasWorldAuthority) { if (raid != null) CloseRaid(); return; }"
    assert gate in tick and tick.index(gate) < tick.index("if (raid == null)") < tick.index("raid.Tick("), "only world authority opens a Bestiary raid"
    fishing = body("Bestiary/Fishing/BestiaryFishing.cs", "internal bool BeforeOfficialSpawn(")
    assert "!BossRushCoop.HasWorldAuthority ||" in fishing.split("LastTier = BestiaryFishingTier.Official;")[0], "co-op clients keep official fishing"
    bus = body("Moonwatch/MoonwatchRuntimeModule.cs", "protected override void OnInteractCompleted()")
    assert "if (BossRushCoop.IsConnected)" in bus and bus.index("if (BossRushCoop.IsConnected)") < bus.index("RaidTierSelectionUI.ShowModal("), \
        "Moonwatch has no co-op adapter and must refuse boarding while connected"
    print("CoopCompatibilityGuard: PASS")

if __name__ == "__main__":
    try:
        main()
    except AssertionError as error:
        print("CoopCompatibilityGuard: FAIL -", error)
        raise SystemExit(1)
