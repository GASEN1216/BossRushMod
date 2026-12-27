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

def lines(path):
    return (ROOT / path).read_text(encoding="utf-8-sig").splitlines()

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
    assert "|| (!BossRushCoop.HasWorldAuthority && bait.TypeID != BestiaryItemIds.CrowncapWorm) ||" in fishing.split("LastTier = BestiaryFishingTier.Official;")[0], "co-op clients keep official fishing (the crowncap worm fizzles instead)"
    assert "bool championReady = BossRushCoop.HasWorldAuthority && farmSpot" in fishing, "only world authority hooks the champion"
    bus = body("Moonwatch/MoonwatchRuntimeModule.cs", "protected override void OnInteractCompleted()")
    assert "if (BossRushCoop.IsConnected)" in bus and bus.index("if (BossRushCoop.IsConnected)") < bus.index("RaidTierSelectionUI.ShowModal("), \
        "Moonwatch has no co-op adapter and must refuse boarding while connected"
    # 2026-12-25 联机版同步主线 2.9.0：三只 Boss 的招牌打法、岚使、岚化巢穴主新招、岚化首领风刃、流沙葬都来自单机，
    # 演出是出招那台机器上的本地舞台，落刀与拖拽只认本机主角，没有联机适配。联机房间里由
    # BossSignatureStrike.Available 一个开关整体停用：三只 Boss 走老打法，岚使与风柱不出场，巢穴主只用旧招。
    strike = "Integration/BossSignature/BossSignatureStrike.cs"
    assert "return !BossRushCoop.IsConnected;" in body(strike, "internal static bool Available"), "signature moves are solo-only"
    assert "return Available && target != null && ReferenceEquals(target, CharacterMainControl.Main)" in body(strike, "internal static bool IsPlayer("), \
        "every signature entry asks IsPlayer, which is false in a co-op room"
    for path, signature in (("Integration/DragonDescendant/DragonDescendantAbilities_Signature.cs", "private bool FightingPlayer()"),
                            ("Integration/DragonKing/DragonKingAbilityController_Signature.cs", "private bool FightingPlayer()"),
                            ("Integration/PhantomWitch/PhantomWitchAbilityController_Signature.cs", "private bool FightingPlayer(CharacterMainControl target)")):
        assert "BossSignatureStrike.IsPlayer(" in body(path, signature), "boss signature gate goes through IsPlayer: " + path
    storm = "Integration/BossSignature/Storm/"
    assert "!BossSignatureStrike.IsPlayer(player)" in body(storm + "StormHeadGale.cs", "private bool Ready()"), "stormed head gale is solo-only"
    call = body(storm + "StormSurgeCall.cs", "internal void Tick(")
    assert "bool solo = BossSignatureStrike.Available;" in call and "if (!solo) Hush(); else if (" in call and call.index("if (!solo) Hush();") < call.index("Call(player);") \
        and "else if (solo && lordHere &&" in call, "no envoy and no storm lord gate in a co-op room"
    hush = body(storm + "StormSurgeCall.cs", "private void Hush()")
    assert "came = true;" in hush and "NotificationText.Push(L10n.T(" in hush and "SpawnAsync" not in hush, "the host hears once why the envoy stays away"
    pilot = body(storm + "StormBossPilot.cs", "internal static StormBossPilot For(")
    assert 0 <= pilot.find("if (!BossSignatureStrike.Available) return null;") < pilot.index("new StormBossActor("), "stormed lair boss keeps old moves in a co-op room"
    assert "if (!engaged || !BossSignatureStrike.Available)" in body(storm + "StormBossPilot.cs", "internal bool Drive("), "a pilot made before connecting stops picking moves"
    burial = body(storm + "StormChampionBurial.cs", "internal static StormChampionBurial For(")
    assert 0 <= burial.find("if (!BossSignatureStrike.Available) return null;") < burial.index("new StormChampionBurial("), "no quicksand burial in a co-op room"
    assert "!BossSignatureStrike.Available) return false;" in body(storm + "StormChampionBurial.cs", "internal bool Due("), "a burial made before connecting never comes due"
    # 进图以后才开的房间：已经请出来的岚使、立着的风柱、在场的岚君都请回去，不留一只不还手还照样掉落的靶子；
    # 在途的生成、风柱睁眼、召岚铃、岚君正式出场各自再看一次开关；望月川在真正出发前再挡一次。
    assert call.index("bool solo = BossSignatureStrike.Available;") < call.index("if (!solo && landed) Dismiss();") < call.index("if (den != null)"), \
        "an envoy or gate raised before connecting is dismissed"
    dismiss = body(storm + "StormSurgeCall.cs", "private void Dismiss()")
    assert "!envoy.Dying" in dismiss and "Health.IsDead" in dismiss and "UnityEngine.Object.Destroy(envoy.gameObject);" in dismiss \
        and "UnityEngine.Object.Destroy(gate.gameObject);" in dismiss and "Pay(" not in dismiss and "Beat(" not in dismiss, "dismissal pays nothing and spares one already falling"
    assert "() => !disposed && BossSignatureStrike.Available);" in body(storm + "StormSurgeCall.cs", "private async UniTaskVoid Bring("), "an envoy still spawning is cancelled"
    assert "StormLordGate.Open(() => !disposed && BossSignatureStrike.Available);" in body(storm + "StormSurgeCall.cs", "private void Raise("), "a storm lord called through the gate is cancelled"
    gate_update = [line for line in lines(storm + "StormSurgeCall.cs") if line.rstrip().endswith(") Wake();")]
    assert len(gate_update) == 1 and "&& BossSignatureStrike.Available) Wake();" in gate_update[0], "a standing gate never wakes in a co-op room"
    welcome = body("Integration/NewWeapons/StormArms/StormBell.cs", "internal static bool Welcome(CharacterMainControl main)")
    assert 0 <= welcome.find("if (!BossSignatureStrike.Available) return false;") < welcome.index("return !Physics.Raycast("), "the storm bell stays silent (and unspent) in a co-op room"
    still = [line for line in lines(storm + "StormLordHost.cs") if "bool Still() =>" in line]
    assert len(still) == 1 and "prepareOnly ||" in still[0] and "&& BossSignatureStrike.Available)" in still[0], "the storm lord never takes the stage in a co-op room"
    lord = body(storm + "StormLord.cs", "private void Update()")
    assert lord.index("else if (lost || RoofExpired) Leave();") < lord.index("else if (!BossSignatureStrike.Available)") < lord.index("moved = held ="), \
        "a storm lord already fighting leaves without loot once a room opens"
    enter = body("Moonwatch/MoonwatchSession.cs", "internal static bool CanEnter(ModBehaviour owner, out string reason)")
    assert "if (BossRushCoop.IsConnected) { reason = CoopRefusal; return false; }" in enter and "MoonwatchSession.CoopRefusal" in bus, \
        "Moonwatch is refused again right before departure, with the same words as the bus"
    build = body("Moonwatch/MoonwatchSession.cs", "private IEnumerator Build(Action<RaidOfficialLighting> prepareLighting)")
    late = "if (BossRushCoop.IsConnected) throw new InvalidOperationException(CoopRefusal);"
    assert build.index("while (lease.StepPreparation()) yield return null;") < build.index(late) < build.index("loadStarted = true;") < build.index("lease.BeginLoad();"), \
        "a room joined while Moonwatch is still preloading cancels the departure before any scene load"
    # 客机手里的武器：联机模组 1.4 起，客机打敌人不在本机结算（只上报，由房主以那位玩家的名义再走一遍 Hurt），
    # 敌人复刻的位置每帧被房主的同步盖掉。所以「本机当场掉血才算砍中」的判定在客机要放行，推、拉、击退要交给房主。
    zheyue = body("Integration/NewWeapons/Zheyue/ZheyueCombat.cs", "private static bool Hurt(")
    assert "if (!BossRushCoop.IsClient && (simple ? prop != null && prop.HealthValue >= before : health.CurrentHealth >= before)) return false;" in zheyue, \
        "Zheyue hits count for co-op clients, whose replicas never lose health locally"
    shove = "Integration/Coop/CoopEnemyShove.cs"
    assert "host.Register(new CoopEnemyShoveRuntimeModule());" in body("Common/Coop/BossRushCoop.cs", "internal static void RegisterModules("), "shove relay module is registered"
    assert "return BossRushCoop.IsClient && CoopEnemyShoveRuntimeModule.Want(who, velocity, seconds, fade);" in body(shove, "internal static bool Relay("), \
        "only co-op clients hand a shove to the host"
    for path, signature, relay in (
            ("Integration/Bestiary/BestiaryWeaponTraits.cs", "internal static void StartShove(", "if (CoopEnemyShove.Relay(who, velocity, until - Time.time, false)) return;"),
            ("Integration/NewWeapons/Zheyue/ZheyueCombat.cs", "private static void Push(", "if (CoopEnemyShove.Relay(victim, velocity, ZheyueConfig.KnockSeconds, true)) return;"),
            ("Integration/DragonKing/Weapons/DragonKingBossGunSpecialAmmo.cs", "private void ApplyPull()", "if (CoopEnemyShove.Relay(character, velocity, 0.1f, false)) continue;"),
            ("Integration/DragonKing/Weapons/FenHuangComboManager.cs", "private static void ApplyPull(", "if (CoopEnemyShove.Relay(targetChar, pullDir * (2f * distance / PullSeconds), PullSeconds, true))"),
            ("Integration/DragonKing/Weapons/FenHuangComboManager.cs", "private static void ApplyLaunch(", "if (CoopEnemyShove.Relay(targetChar, knockDir * (2f * LaunchPushDistance / LaunchSeconds), LaunchSeconds, true))"),
            ("Integration/NewWeapons/AstralStaff/AstralStaffController.cs", "private void AddKnockback(","if (CoopEnemyShove.Relay(victim, velocity, AstralStaffConfig.KnockbackSeconds, true)) return;")):
        assert relay in body(path, signature), "client shove goes to the host: " + path
    receive = body(shove, "private void Receive(BossRushCoopMessage message)")
    assert receive.startswith("{ if (!BossRushCoop.IsHost || !BossRushCoop.HasBoundScene || message.IsFromHost) return;"), "only the host applies relayed shoves"
    for token in ("sender.IsLocal", "!sender.IsAlive", "!Allow(sender.Id)", "batch.Scene != BossRushCoop.SceneGeneration", "BossRushCoop.RunId", "BossRushCoop.SceneToken",
                  "n > CoopEnemyShoveRules.MostPerMessage", "CoopEnemyShoveRules.Accept(ref x, ref z, ref seconds)", "Pushable(sender.Character, who, from, fade)"):
        assert token in receive, "relayed shove is validated on the host: " + token
    pushable = body(shove, "private static bool Pushable(")
    for token in ("who.Health.IsDead", "BossRushCoop.IsPlayer(who)", "!Team.IsEnemy(", "!fade && BestiaryWeaponTraits.IsBoss(who)", "CoopEnemyShoveRules.FarthestMeters"):
        assert token in pushable, "host only shoves live enemies within reach: " + token
    accept = body(shove, "internal static bool Accept(ref float x, ref float z, ref float seconds)")
    assert "float.IsNaN(x)" in accept and "seconds <= 0f" in accept and "speed > FastestSpeed" in accept and "seconds > LongestSeconds" in accept, "relayed speed and duration are clamped"
    idle = body(shove, "public override void OnUpdate(float deltaTime, float unscaledDeltaTime)")
    assert idle.startswith("{ if (wishes.Count == 0 && pushes.Count == 0) return;"), "shove relay costs one empty check per frame when idle"
    destroy = body(shove, "public override void OnDestroy()")
    assert "BossRushCoop.SessionChanged -= Clear;" in destroy and "BossRushCoop.PlayerDisconnected -= Forget;" in destroy and "subscription.Dispose();" in destroy, "shove relay unsubscribes"
    # 百兽志联机：怪和招式只在房主这台机器上跑。招式要打得到队友，队友要看得见落点，房主倒下后巢穴主不能站着挨打，击杀按人记账。
    effects = "Bestiary/BestiaryEcologyAbilityEffects.cs"
    abilities = "Bestiary/BestiaryEcologyAbilities.cs"
    assert body(effects, "private static bool Teammate(CharacterMainControl c)") == "{ return BossRushCoop.IsHost && c != null && !c.IsMainCharacter && BossRushCoop.IsPlayer(c); }", \
        "a teammate is another player's proxy on the host, never anything in solo play"
    hit_area = body(effects, "private int HitArea(")
    assert "if (teammates && BossRushCoop.IsHost) hits += HitTeammates(a, team, source, might, center, r2, dodgeable, now, lairVictim);" in hit_area, "host abilities also resolve against teammates"
    assert "if (p != null && (teammates || !Teammate(p)) && Hittable(p, team, center, r2)" in hit_area and "(teammates || !Teammate(lairVictim))" in hit_area, \
        "areas teammates cannot see never hurt them, stand-in or lair target included"
    mates = body(effects, "private int HitTeammates(")
    assert "if (all[i].IsLocal || c == null || ReferenceEquals(c, player) || ReferenceEquals(c, source) || ReferenceEquals(c, lairVictim) || !c.gameObject.activeInHierarchy) continue;" in mates, \
        "each teammate is resolved once: not the local player, the caster, or anyone an earlier pass already hit"
    hit_one = body(effects, "private bool HitOne(")
    assert "bool mate = Teammate(victim); bool local = isPlayer && !mate; isPlayer = isPlayer || mate;" in hit_one \
        and "if (local) damage *= BestiaryBanners.TakenScale(source);" in hit_one and "if (local && damage > 0f) PlayerHitFeel(" in hit_one, \
        "teammates take player-scale damage; banner relief and hit feel stay with the local player"
    hurt = body(effects, "private static void Hurt(")
    assert "if (Teammate(victim)) { DamageReceiver body = victim.mainDamageReceiver; if (body != null) body.Hurt(info); return; } h.Hurt(info);" in hurt, \
        "damage to a teammate goes through the damage receiver, the only path the native mod forwards"
    pull = body(effects, "private static void PullPlayer(")
    assert pull.index("if (Teammate(p))") < pull.index("DragonKingCoopContactRuntimeModule.Push(p, dir * (2f * travel / seconds),") < pull.index("return; }") < pull.index("BestiaryWeaponTraits.StartShove("), \
        "a teammate is pulled on their own machine, not by moving the proxy"
    assert body(effects, "private static void ShowTelegraph(") == "{ if (BossRushCoop.IsHost) BestiaryFxTelegraph.PlayTimed(at, radius, (int)style, seconds); }", "telegraphs are projected by the host only"
    show_area = body(effects, "private static bool ShowArea(")
    assert show_area == "{ if (follow != null) return false; if (!quiet && BossRushCoop.IsHost) BestiaryFxField.PlayTimed(at, radius, (int)style, seconds); return true; }", \
        "only areas that stay put are projected; following auras are reported as unseen"
    ability_source = clean_source((ROOT / abilities).read_text(encoding="utf-8-sig"))
    assert ability_source.count("BestiaryFxTelegraph.Create(") == 2 and ability_source.count("ShowTelegraph(") == 2, "every telegraph the host builds is projected"
    for built, shown in (("c.Telegraph = BestiaryFxTelegraph.Create(center, BestiaryAbilityRules.CastRadius(a), a.Style);", "ShowTelegraph(center, BestiaryAbilityRules.CastRadius(a), a.Style, c.End - now);"),
                         ("c.Telegraph = BestiaryFxTelegraph.Create(c.To, a.Radius, a.Style);", "ShowTelegraph(c.To, a.Radius, a.Style, flight);")):
        at = ability_source.index(built)
        assert re.sub(r"\s+", " ", ability_source[at:at + len(built) + 200]).startswith(built + " " + shown), "telegraph projection sits right after its creation: " + shown
    assert "s.Shown = ShowArea(center, radius, a.Style, follow, quiet, until - now);" in body(abilities, "private BestiaryAbilityArea CreateArea("), "area visibility is decided where the area is made"
    assert "now, s.LairVictim, s.Shown)" in body(abilities, "private void FrameAreas(float now)"), "area ticks hurt teammates only when the area was projected"
    for fx, cap in (("Bestiary/Fx/BestiaryFxTelegraph.cs", "SafetySeconds"), ("Bestiary/Fx/BestiaryFxField.cs", "MostReplaySeconds")):
        timed = body(fx, "internal static void PlayTimed(Vector3 at, float radius, int style, float seconds)")
        assert timed.startswith("{ if (!BossRushCoopFxRuntimeModule.Replaying) return; if (!Enum.IsDefined(typeof(BestiaryFxStyle), style) || !(radius > 0f) || !(seconds > 0f)) return;"), \
            "projection entry draws only on replay and rejects bad packets: " + fx
        assert "autoSeconds = Mathf.Min(seconds, " + cap + ");" in timed, "replayed lifetime is capped: " + fx
        assert "autoSeconds > 0f" in body(fx, "private void Update()"), "the replayed copy ends itself: " + fx
    fx_module = "Integration/Coop/BossRushCoopFxRuntimeModule.cs"
    visual = body(fx_module, "private static bool IsVisualMethod(")
    assert 'if (HostOnly(type)) return method.Name == "PlayTimed" || method.Name == "Landed";' in visual \
        and 'if (type == typeof(ZheyueDragonFx)) return method.Name == "Contact" || method.Name == "Cleave";' in visual \
        and 'if (type == typeof(BestiaryAbilityFx)) return method.Name == "GaitLeap" || method.Name == "GaitCasterBlink" || method.Name == "GaitMount";' in visual \
        and "if (type == typeof(PhantomWitchAssetManager)) return WitchVisual(method.Name);" in visual, "projection whitelist"
    assert body(fx_module, "private static bool HostOnly(Type type)") == "{ return type == typeof(BestiaryFxTelegraph) || type == typeof(BestiaryFxField) || type == typeof(BestiaryAbilityFx) || type == typeof(DragonKingAbilityController); }", "host-only presentation types"
    # 对端那圈预警到点只淡出；爆发由房主真的结算那一下整个投影一次，被打断的、改放区域的招不会在队友那边误爆。
    telegraph = "Bestiary/Fx/BestiaryFxTelegraph.cs"
    timed_end = body(telegraph, "private void Update()")
    assert "if (age >= autoSeconds) { End(0.25f); return; }" in timed_end and "Fire()" not in timed_end, "a replayed telegraph fades and never bursts by itself"
    assert "Landed(at, radius, (int)style);" in body(telegraph, "internal void Fire()"), "a resolved telegraph is projected as one landing"
    assert "else BestiaryFxTelegraph.Landed(c.To, a.Radius, (int)a.Style);" in body(abilities, "private void ResolveCast("), "a cast without a telegraph lands through the same projection"
    awake = body(fx_module, "public override void OnAwake(ModBehaviour owner)")
    assert "typeof(ZheyueDragonFx), typeof(BestiaryFxTelegraph), typeof(BestiaryFxField) }" in awake \
        and "typeof(PhantomWitchAssetManager), typeof(BestiaryAbilityFx)," in awake, "projected types are patched"
    on_fx = body(fx_module, "private void OnMessage(BossRushCoopMessage message)")
    assert on_fx.index("if (BossRushCoop.IsHost && HostOnly(method.DeclaringType)) return;") < on_fx.index("BossRushCoop.Broadcast(Topic, packet);"), \
        "the host neither replays nor relays host-only presentation sent by a client"
    assert on_fx.index('PlayNearOwner(args[0] as string, packet.origin)) return;') < on_fx.index("replaying = true;"), "Zheyue sounds are placed on their owner before the generic replay"
    near = body(fx_module, "private static bool PlayNearOwner(string file, string origin)")
    assert near.startswith("{ if (string.IsNullOrEmpty(file) || !file.StartsWith(OwnedSoundPrefix, StringComparison.Ordinal)) return false;"), "only Zheyue sounds are rerouted"
    for token in ("file.IndexOf('/') >= 0", "file.IndexOf(\"..\", StringComparison.Ordinal) >= 0", "BossRushCoop.FindPlayer(origin)", "OwnedSoundMeters * OwnedSoundMeters",
                  "BossRushOfficialAudio.TryPostCustomSfx(path, who.gameObject, false, out handle, out error)"):
        assert token in near, "teammate Zheyue sound is validated and played on the owner: " + token
    decode = body(fx_module, "private static object Decode(")
    assert "if (cut != v[0] || !Enum.IsDefined(typeof(ZheyueCut), cut)) throw new FormatException(" in decode, "a cut outside the enum is dropped"
    drive = body("Bestiary/BestiaryRaid.cs", "private void DriveForTeammates(float now, int playerScene)")
    assert drive.startswith("{ if (!BossRushCoop.IsHost || SceneLoader.IsSceneLoading) return; CharacterMainControl main = CharacterMainControl.Main; if (main != null && main.Health != null && !main.Health.IsDead) return;"), \
        "the stand-in drive runs only for a host who is down"
    assert "ecology.Tick(mate, now);" in drive and "lairs.Tick(null, playerScene);" in drive, "abilities and lair bosses keep running for the teammates"
    raid_tick = body("Bestiary/BestiaryRaid.cs", "internal void Tick(CharacterMainControl player, float now)")
    assert "if (player == null) { DriveForTeammates(now, playerScene); if (frozen) RecallUnengaged(CharacterMainControl.Main, playerScene); return; }" in raid_tick, \
        "the stand-in drive is the null-player branch of the raid tick"
    assert "&& !BossRushCoop.IsPlayer(target))" in body("Bestiary/Lair/BestiaryLairs.cs", "internal static bool CanTarget("), "lair bosses may lock onto a teammate's proxy"
    assert body("Bestiary/BestiaryEcology.cs", "private void KillFeel(").startswith("{ if (player == null || info.fromCharacter != player || !player.IsMainCharacter) return;"), "kill feel is for the local camera only"
    assert "CloseVeil(); if (player == null || !player.IsMainCharacter) return;" in body("Bestiary/Mechanics/BestiaryEcologyMechanicEffects.cs", "private void ShowVeil("), "the latch veil covers the local screen only"
    thief = body("Bestiary/Mechanics/BestiaryEcologyMechanics.cs", "private void TickThief(")
    assert "if (Lost == null || !hasPlayer || p == null || !p.IsMainCharacter || m.Mode == BestiaryEcoMode.Flee) return;" in thief \
        and thief.index("!p.IsMainCharacter") < thief.index("Pickpocket("), "thieves never pick a teammate proxy's inventory copy"
    # 队友的攻击直进 Health：受击体层放过、Health 层补算，每一下只折一次；持续伤害两层都不碰。
    member = "Bestiary/BestiaryMember.cs"
    assert body(member, "private float ScaleIncoming(").startswith("{ if (TeammateDirectHit(info)) return 1f; "), "the receiver layer leaves teammate hits to the health layer"
    assert body(member, "internal static bool TeammateDirectHit(") == "{ return BossRushCoop.IsHost && !info.isFromBuffOrEffect && info.fromCharacter != null " \
        "&& !info.fromCharacter.IsMainCharacter && BossRushCoop.IsPlayer(info.fromCharacter); }", "only a teammate's own direct hit is guarded at the health layer"
    damage_runtime = "ZombieMode/ZombieModeDamageRuntime.cs"
    guard_hit = body(damage_runtime, "internal static void ModifyFinalDamage(")
    assert guard_hit.startswith("{ if (!ReceiverDamageScaling.IsArmed || !BestiaryMember.TeammateDirectHit(info)) return;") \
        and "float scale = member.CoopGuardScale(info); if (scale >= 0f && scale < 1f) info.finalDamage *= scale;" in guard_hit, "beast guards apply to teammate hits once"
    reduce = body(damage_runtime, "internal static void ReduceFinalDamage(")
    assert reduce.index("BestiaryCoopGuard.ModifyFinalDamage(health, ref info);") < reduce.index("if (owner == null || !owner.IsZombieModeActive"), \
        "beast guards run outside zombie mode"
    kills = "Integration/Coop/CoopBestiaryKills.cs"
    settle = body(kills, "internal static bool Settle(")
    assert settle.startswith("{ if (!BossRushCoop.IsConnected) return true; if (!BossRushCoop.IsHost) return false;"), "solo records locally, clients only take what the host hands out"
    for token in ("if (who == null || (i >= 0 && who == by)) continue;", "if (who == local) mine = true; else CoopPersonalProgressRuntimeModule.BestiaryKill(who, id, storm);",
                  "if (mine || !claimed) return true; CoopPersonalProgressRuntimeModule.BestiaryTeamDown(BestiaryLedgerRules.FirstKillKey(id, storm)); return false;"):
        assert token in settle, "the host splits a beast kill per player: " + token
    touch = body(kills, "internal static void Touch(")
    assert touch.startswith("{ if (!BossRushCoop.IsHost || member == null) return;") and "touchers.Count >= MostTouchers || touchers.Contains(who)" in touch, "touchers are recorded by the host only, bounded and unique"
    apply = body(kills, "internal static bool Apply(")
    assert apply.index("if (family == null) return true;") < apply.index("if (BestiaryLedger.Data == null) return false;") < apply.index("BestiaryLedger.RecordKill(id, storm, slot, false); return true;"), \
        "the receiving side validates the family, defers only while the ledger is unread, never asks for endless resends, and keeps its own first-kill blueprint"
    assert "if (c.IsMainCharacter) return BossRushCoop.LocalPlayerId; if (PetNestCompanionAgent.IsCompanionHealth(c.Health)) { PetNestCompanionAgent pet = c.GetComponent<PetNestCompanionAgent>(); return pet != null ? BossRushCoop.GetPlayerId(pet.Master) : null; } return BossRushCoop.GetPlayerId(c);" \
        in body(kills, "private static string OwnerOf("), "a companion's hits and kills belong to its master, not to the host"
    assert "if (member.PlayerTouched && member.FirstPlayerHitAt < Time.time) touchers.Add(BossRushCoop.LocalPlayerId);" in touch \
        and "bool mine = member != null && member.PlayerTouched && touchers == null, claimed = mine;" in settle, "a beast the host hit before opening the room still counts for the host"
    collect = body("Bestiary/Save/BestiaryLedger.cs", "internal static void CollectKill(")
    assert collect.index("if (!touched && CoopBestiaryKills.ByTeammate(killer)) touched = true;") < collect.index("if (!byPlayerSide && !touched) return;") \
        < collect.index("countedInstances.Add(victimId)") < collect.index("if (!CoopBestiaryKills.Settle(member, killer, member.FamilyId, member.Storm)) return;"), \
        "teammate kills pass the same filters and are split after them"
    react = body("Bestiary/BestiaryEcology.cs", "private void ReactToHurt(")
    assert "m.FirstPlayerHitAt = now; } CoopBestiaryKills.Touch(m, attacker);" in react, "every hit records its player, not only the first one"
    progress = "Integration/CoopPersonalProgressRuntimeModule.cs"
    assert 'beasts = new CoopPersonalDelivery<BeastKill>("bestiary", ApplyBeastKill);' in body(progress, "public override void OnAwake(ModBehaviour owner)"), "beast kills use the personal receipt channel"
    assert "beasts.Tick(unscaledDeltaTime);" in body(progress, "public override void OnUpdate(float deltaTime, float unscaledDeltaTime)") \
        and "beasts.Dispose();" in body(progress, "public override void OnDestroy()") and "teamBeasts.Clear();" in body(progress, "private void RefreshStatsSession()"), \
        "beast kill delivery is ticked, disposed, and the room memory is dropped with the room"
    assert "(d.FirstKills.Contains(familyId) || CoopBestiaryKills.TeamDowned(familyId))" in body("Integration/Bestiary/BestiaryItemFacts.cs", "internal static bool HasKilled(string familyId)"), \
        "a first-kill drop the team already took is not repeated for a host who never joined the fight"
    print("CoopCompatibilityGuard: PASS")

if __name__ == "__main__":
    try:
        main()
    except AssertionError as error:
        print("CoopCompatibilityGuard: FAIL -", error)
        raise SystemExit(1)
