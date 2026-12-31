"""从经过核验的录音清单导出游戏内事件索引。曲目另由 BgmTracks.json 管理。"""
import argparse
import json
from pathlib import Path

ROOT=Path(__file__).resolve().parents[1]
SOURCE=ROOT/'ArtSource/Myriad/Audio/clips.json'
TARGET=ROOT/'Myriad/MyriadSoundCatalog.cs'


def generate(source):
    data=json.loads(source.read_bytes())
    files=data['files']
    rows=[]
    for code,entry in data['uses'].items():
        if entry.get('vibration'):
            assert code in ('D07','D08')
            rows.append(f'            Vibration("{code}");')
        elif 'event' in entry:
            assert entry['event'].startswith('event:/')
            event=entry['event'][7:]
            suffix=', true' if code=='H02' else ''
            rows.append(f'            Official("{code}", "{event}"{suffix});')
        else:
            takes=[files[key] for key in entry['clips']]
            length=max(t['seconds'] for t in takes)
            paths=', '.join('"' + t['file'] + '"' for t in takes)
            assert all(t['loop']==takes[0]['loop'] for t in takes)
            flag='true' if takes[0]['loop'] else 'false'
            rows.append(f'            Recording("{code}", {length:g}f, {flag}, {paths});')
    assert len(rows)==105
    return """// tools/myriad_sound_catalog.py 由 ArtSource/Myriad/Audio/clips.json 导出。
using System;
using System.Collections.Generic;

namespace BossRush
{
    internal sealed partial class MyriadSounds
    {
        private static IReadOnlyDictionary<string, Cue> BuildIndex()
        {
            var index = new Dictionary<string, Cue>(105, StringComparer.Ordinal);
            void Vibration(string id) { index.Add(id, new Cue { Silent = true }); }
            void Official(string id, string path, bool loop = false)
            {
                index.Add(id, new Cue { Event = path, Loop = loop, Seconds = 4f });
            }
            void Recording(string id, float seconds, bool loop, params string[] files)
            {
                index.Add(id, new Cue { Files = files, Loop = loop, Seconds = seconds });
            }
"""+'\n'.join(rows)+"""
            return new System.Collections.ObjectModel.ReadOnlyDictionary<string, Cue>(index);
        }
    }
}
"""


if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--check',action='store_true')
    args=parser.parse_args()
    result=generate(SOURCE)
    if args.check: assert TARGET.read_text(encoding='utf8')==result,TARGET
    else: TARGET.write_bytes(result.encode('utf8'))
    print('MYRIAD_CUES_PASS 105')
