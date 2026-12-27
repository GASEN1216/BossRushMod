"""内容表现与危险体只能消费当前实际 Core 的旅行 token。"""
from pathlib import Path
from cs_source_util import clean_source

ROOT = Path(__file__).resolve().parents[1]


def body(source, signature):
    assert source.count(signature) == 1, signature
    start = source.index('{', source.index(signature)); depth = 1; end = start + 1
    while depth:
        depth += (source[end] == '{') - (source[end] == '}'); end += 1
    return source[start + 1:end - 1]


def main():
    source = clean_source((ROOT / 'Integration/Coop/BossRushCoopFxRuntimeModule.cs').read_text(encoding='utf-8-sig'))
    for signature in ('private void Send(MethodInfo method, object[] args)',
                      'private void OnMessage(BossRushCoopMessage message)',
                      'internal static void SubmitHazardHit(Component component, DamageInfo damage)',
                      'private void OnHazardHit(BossRushCoopMessage message)',
                      'public override void OnUpdate(float deltaTime, float unscaledDeltaTime)',
                      'private void OnHazards(BossRushCoopMessage message)'):
        assert '!BossRushCoop.HasBoundScene' in body(source, signature), 'actual scene bound gate: ' + signature
    for signature in ('private void Send(MethodInfo method, object[] args)',
                      'internal static void SubmitHazardHit(Component component, DamageInfo damage)',
                      'public override void OnUpdate(float deltaTime, float unscaledDeltaTime)'):
        assert 'token = BossRushCoop.SceneToken' in body(source, signature), 'actual token producer: ' + signature
    for signature in ('private void OnMessage(BossRushCoopMessage message)',
                      'private void OnHazardHit(BossRushCoopMessage message)',
                      'private void OnHazards(BossRushCoopMessage message)'):
        value = body(source, signature)
        assert 'string.IsNullOrEmpty(packet.token)' in value and 'packet.token != BossRushCoop.SceneToken' in value, 'exact nonempty token consumer: ' + signature
    # 砂身是独立根物体：冠军和沙卫都从登记表取，漏掉一种，对端的可见度就是 0（隐形的敌人）。两端的大小也要一致。
    update = body(source, 'public override void OnUpdate(float deltaTime, float unscaledDeltaTime)')
    assert 'SandstormChampionBody body = SandstormChampionBody.FindForCoop(character);' in update \
        and 'GetComponentInChildren' not in update and 'pair.Value ==' not in update, 'sand bodies come from the registry for every kind'
    assert 'state.kind == "sand-minion" ? 0.56f : CampaignTuning.FinalBossScale' in body(source, 'private void OnHazards(BossRushCoopMessage message)'), 'replica sand body scale'
    marker = clean_source((ROOT / 'Integration/SandstormChampion/SandstormChampionMinionMarker.cs').read_text(encoding='utf-8-sig'))
    assert 'SandstormChampionBody.Attach(_character, 0.56f, true);' in marker, 'host minion scale matches the replica'
    # 只在本机播的作用域：出错也要还原，否则整局的表现都发不出去。
    quiet = ' '.join(body(source, 'internal static void Quietly(Action play)').split())
    assert 'int before = depth; depth = before + 1; try { play(); } finally { depth = before; }' in quiet, 'quiet scope restores the projection depth'
    # 贴图发不出去：带图集编号的按编号还原，认不出编号的在组包之前就放弃。
    send = body(source, 'private void Send(MethodInfo method, object[] args)')
    assert send.index('!WorthSending(method, args)) return;') < send.index('new BossRushCoopFxPacket'), 'useless bursts are dropped before packing'
    assert 'burst.Count <= 0 || (burst.Texture != null && burst.Hand == 0)' in body(source, 'private static bool WorthSending(MethodInfo method, object[] args)'), 'unknown textures are never encoded'
    decode = body(source, 'private static object Decode(BossRushCoopFxArgument arg, Type type)')
    assert decode.index('!Enum.IsDefined(typeof(BestiaryFxTex), burst.Hand)') < decode.index('BestiaryFxAtlas.TextureOf(tex)'), 'texture id is validated before use'
    kit = clean_source((ROOT / 'Common/Effects/BossRushFxKit.cs').read_text(encoding='utf-8-sig'))
    assert '[System.NonSerialized] public Texture Texture;' in kit, 'burst texture never enters the packet'
    atlas = clean_source((ROOT / 'Bestiary/Fx/BestiaryFxAtlas.cs').read_text(encoding='utf-8-sig'))
    assert 'burst.Hand = (int)tex;' in body(atlas, 'internal static void Use(ref BossRushFxBurst burst, BestiaryFxTex tex)'), 'hand-drawn bursts carry their id'
    # 女巫：四种「站在哪会挨打」的提示必须投影；靠控制器收尾的半隐身蓄力不能投影，对端会一直留着。
    witch = body(source, 'private static bool WitchVisual(string name)')
    for name in ('CreateConeTelegraph', 'CreateCurseRealmWarningCircle', 'CreateBossCurseRealmVisual', 'CreateTrackedTeleportMarkerEffect'):
        assert 'case "' + name + '":' in witch, 'witch warning reaches teammates: ' + name
    assert 'CreateSemiStealthWindupEffect' not in witch, 'effects without their own lifetime stay local'
    # 花冠死亡段由房主投影：客机复制体可能没演就被销毁；还在的那具不许再放一遍。
    bloom = clean_source((ROOT / 'Integration/EclipseBloom/EclipseBloomBody.cs').read_text(encoding='utf-8-sig'))
    burst = ' '.join(body(bloom, 'private void Burst(Vector3 position, BossRushFxBurst spec, bool shared = false)').split())
    assert burst.startswith('if (_released) { if (BossRushCoop.IsClient) return; shared = true; } '
                            'ParticleSystem ps = shared ? BossRushFxKit.PlayBurst(position, spec)'), 'eclipse bloom death is projected by the host only'
    dissipate = body(bloom, 'internal void Dissipate()')
    assert dissipate.index('_released = true;') < dissipate.index('Burst('), 'death section starts before its first burst'
    print('CoopFxSceneProjectionGuard: PASS')


if __name__ == '__main__':
    try: main()
    except AssertionError as error:
        print('CoopFxSceneProjectionGuard: FAIL - ' + str(error)); raise SystemExit(1)
