"""万间造型检查。导出交互式索引与同机位图墙。盲审只隐藏网页图注，俯视图直接取完整模型。"""
from pathlib import Path
import json,sys
import os
os.environ['OPENBLAS_NUM_THREADS']='1'
from myriad_generate import OUT,rooms
from playwright.sync_api import sync_playwright

def render(keys,group):
    p=OUT/(group+'.html')
    template="""<!doctype html><html lang="zh-CN"><meta charset="utf-8"><title>万间 · 三机位审图</title>
    <style>body{background:#191c25;color:#d3b995;font:16px "Microsoft YaHei";margin:0;padding:24px}header{display:flex;align-items:center;gap:12px;position:sticky;top:0;background:#191c25;z-index:2;padding:10px 0}
    h1{font:28px KaiTi;margin:0 24px 0 0}button{padding:9px 18px;background:#2f333d;color:#e0cead;border:1px solid #685648;font-size:16px;cursor:pointer}
    button.on{background:#a4412e;color:#ffeac5}small{color:#a99e8b}main{display:grid;gap:5px;grid-template-columns:repeat(auto-fit,minmax(256px,1fr))}figure{margin:0;background:#23232e;text-align:center;padding:0 0 8px}img{display:block;width:100%;cursor:zoom-in}span{color:#bd9674;font-size:13px;padding-left:14px}
    .hide b{visibility:hidden}dialog{max-width:94vw;border:1px solid #b79571;color:#ddbd96;background:#22222d;text-align:center}dialog img{width:auto;max-width:92vw;max-height:83vh;cursor:zoom-out}dialog::backdrop{background:#191c25de}</style>
    <header><h1>万间 · 房间造型</h1><button data-view="blind">盲审俯视</button><button data-view="top">俯视</button><button data-view="game">游戏角度</button><button data-view="inside">近处</button><button data-view="rear">背面</button><button id="show">显隐房名</button><small>脚本模型 · 离线光影 · 点击放大</small></header><main></main><dialog onclick="this.close()"><img><b></b></dialog>
    <script>const rooms=ROWS,m=document.querySelector('main'),d=document.querySelector('dialog');
    function show(v){m.innerHTML='';m.classList.toggle('hide',v==='blind');for(const [id,n,t] of rooms){
      let f=document.createElement('figure'),path=id+'/'+(v==='blind'?'top':v)+'.png';f.innerHTML='<img src="'+path+'"><b>'+n+'</b> <span>'+id+' · '+t+' 面</span>';m.append(f);
      f.onclick=()=>{d.querySelector('img').src=path;d.querySelector('b').textContent=n;d.showModal()}}
      document.querySelectorAll('button[data-view]').forEach(b=>b.classList.toggle('on',b.dataset.view===v))}
    document.querySelectorAll('button[data-view]').forEach(b=>b.onclick=()=>show(b.dataset.view));document.querySelector('#show').onclick=()=>m.classList.toggle('hide');show('blind')</script>"""
    rows=[]
    for k in keys:
        data=json.loads((OUT/k/'index.json').read_text(encoding='utf8'))
        rows.append([k,data['name']+(' · 第二态' if data['alt'] else ''),sum(data['triangles'].values())])
    p.write_text(template.replace('ROWS',json.dumps(rows,ensure_ascii=False)),encoding='utf8')
    with sync_playwright() as api:
        browser=api.chromium.launch(channel='msedge',headless=True)
        tab=browser.new_page(viewport={'width':1260,'height':960})
        tab.goto(p.as_uri())
        for v in ('blind','game','inside','rear'):
            tab.click('button[data-view="'+v+'"]')
            tab.wait_for_function("Array.from(document.querySelectorAll('main img')).every(i=>i.complete&&i.naturalWidth>0)")
            tab.add_style_tag(content="header{display:none}body{padding:0}main{display:grid;grid-template-columns:repeat(6,1fr)}main img{width:100%}")
            for j in range(0,len(keys),24):
                tab.evaluate("""j=>document.querySelectorAll('figure').forEach((f,i)=>f.style.display=i>=j&&i<j+24?'block':'none')""",j)
                tab.locator('main').screenshot(path=str(OUT/f'{group}-{v}-{j//24}.png'))
            tab.evaluate("document.querySelector('head style:last-child').remove()")
        browser.close()

if __name__=='__main__':
    group=sys.argv[1]
    keys=[k for k,n,_ in rooms() if k.startswith(group)]
    keys+=[k+'_b' for k in keys if (OUT/(k+'_b')).exists()]
    render(keys,group)
    print(group,len(keys))
