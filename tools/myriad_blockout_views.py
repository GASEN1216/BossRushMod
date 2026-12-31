"""从白模的实心盒和桥面高度渲染可放大的总图。"""
import json
from pathlib import Path
from playwright.sync_api import sync_playwright
from myriad_blockout import OUT,rooms
from myriad_preview import draw
import moonwatch_art4_shapes as S
import moonwatch_art4_kinds as K

COLORS=dict(floor='c9c8c1',bridge='65afac',wall='878c92',rail='675b5e',lintel='e2e2de',beam='a6a6ab',chest='e69640')
def preview():
    html=['''<!doctype html><html lang=zh-CN><meta charset=utf-8><title>万间 · 白模</title><style>
body{background:#181c26;color:#e6e7e5;margin:20px auto;width:96vw;font:14px 'Microsoft YaHei',sans-serif}
figure{background:#232835;text-align:center;margin:0;padding-bottom:8px}img{display:block;width:100%}header{font:bold 30px 'SimSun',serif;margin:0 0 16px;border-bottom:1px solid #59616b;padding:8px 0 12px}
main{display:grid;grid-template-columns:repeat(auto-fit,minmax(145px,1fr));gap:5px}span{font:15px 'Microsoft YaHei',sans-serif;margin-left:22px;color:#b5bbc5}
em{color:#8799a3;font-style:normal}button{cursor:pointer;background:#394455;color:#e6e7e5;padding:.5em 1em;float:right;border:1px solid #7c8997}</style>
<header>万间　白模 <span>72 种　·　北朝上　·　<span style="color:#86dbd9">半桥</span>　<span style="color:#ffc980">箱位</span>　白色为掩体</span><button onclick="flip()">看俯视</button></header><main>''']
    layer={'hall':'廊','roof':'檐','well':'井','tower':'鼓'}
    for key,name,_ in rooms():
        raw=json.loads((OUT/(key+'.json')).read_text(encoding='utf8'))
        parts=[]
        for b in raw['blocks']:
            p=K.slab(.055,b['w'],b['h'],b['d'])
            parts.append(S.place(K.paint(p,COLORS.get(b['kind'],'ededee')),(b['x'],b['y']+b['h']/2,b['z'])))
        mesh=S.join(parts)
        for i,(yaw,pitch) in enumerate([(0,58),(0,90)]):
            draw(mesh,OUT/f'{key}-{i}.png',384,352,yaw,pitch,(0,1,0),23.5,ss=1,bg=(35,40,53))
        html.append(f'<figure><a target="_blank" href="{key}-0.png"><img src="{key}-0.png" data-key="{key}" alt="{name}"></a><em>{layer[key[:-2]]}{key[-2:]}</em>　{name}</figure>')
    html.append('''</main><script>let topview=false;function flip(){topview=!topview;for(let img of document.images)img.parentNode.href=img.src=img.dataset.key+(topview?"-1.png":"-0.png");document.querySelector('button').textContent=topview?"看斜视":"看俯视"}</script></html>''')
    path=OUT/'白模.html';path.write_text(''.join(html),encoding='utf8')
    with sync_playwright() as pw:
        browser=pw.chromium.launch(headless=True)
        page=browser.new_page(viewport={'width':1430,'height':1000})
        page.goto(path.as_uri())
        for name in ['斜视','俯视']:
            if name=='俯视':page.click('button')
            assert page.locator('img').count()==72
            page.evaluate('Promise.all([...document.images].map(i=>i.decode()))')
            page.screenshot(path=str(OUT/(name+'.png')),full_page=True)
        browser.close()

if __name__=='__main__':
    preview()
