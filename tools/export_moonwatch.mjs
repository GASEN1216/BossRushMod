// Node 原生计算碰撞、布局和每张栅格。浏览器负责 Canvas 招牌及带贴图的 GLB。
// 两端在各自的 V8 里独立执行同一个入口，校验全套逻辑数据以后才提交清单。
import fs from 'node:fs';
import path from 'node:path';
import {spawn} from 'node:child_process';
import {createHash} from 'node:crypto';
import {Worker,isMainThread,parentPort} from 'node:worker_threads';
import L from '../docs/design/moonwatch-dam/layout.js';
import analyze from '../docs/design/moonwatch-dam/sketch/analyze.js';
import outer from '../docs/design/moonwatch-dam/sketch/analyze_outer.js';
import {packOuter} from '../docs/design/moonwatch-dam/proto/outer-data.mjs';
import {exportForBlender} from '../docs/design/moonwatch-dam/proto/export.mjs';

const out=process.argv.indexOf('--out');
if(out>=0&&!process.argv[out+1]?.trim())throw Error('--out 缺少目录');
const dest=path.resolve(out<0?'ArtSource/Moonwatch/export':process.argv[out+1]);
const scratch=out<0?'Build':path.dirname(dest);
const sha=b=>createHash('sha256').update(b).digest('hex');
const host='http://127.0.0.1:5486/moonwatch-dam/prototype.html';
const sleep=ms=>new Promise(done=>setTimeout(done,ms));
async function browserExport(){
  const temp=fs.mkdtempSync(path.resolve(scratch,'mwd-chrome-'));
  const browser=spawn(process.env.CHROME||'C:/Program Files/Google/Chrome/Application/chrome.exe',
    ['--headless','--no-first-run','--no-default-browser-check','--use-angle=swiftshader','--enable-unsafe-swiftshader',
      '--remote-debugging-pipe','--user-data-dir='+temp,'about:blank'],{stdio:['ignore','ignore','ignore','pipe','pipe'],windowsHide:true});
  let seq=0,sessionId,buf='';const wait=new Map();
  const send=(method,params={})=>new Promise((ok,fail)=>{
    const id=++seq;wait.set(id,m=>m.error?fail(Error(m.error.message)):ok(m.result));
    browser.stdio[3].write(JSON.stringify({id,sessionId,method,params})+'\0');
  });
  browser.stdio[4].setEncoding('utf8').on('data',s=>{
    buf+=s;let stop;
    while((stop=buf.indexOf('\0'))>=0){
      const m=JSON.parse(buf.slice(0,stop));buf=buf.slice(stop+1);
      if(wait.has(m.id)){wait.get(m.id)(m);wait.delete(m.id);}
      if(m.method==='Runtime.exceptionThrown')console.error(m.params.exceptionDetails.exception?.description);
    }
  });
  browser.on('exit',()=>{for(const fn of wait.values())fn({error:{message:'Chrome 已退出'}});});
  async function js(expression){
    const r=await send('Runtime.evaluate',{expression,returnByValue:true,awaitPromise:true});
    if(r.exceptionDetails)throw Error(r.exceptionDetails.exception?.description||r.exceptionDetails.text);
    return r.result.value;
  }
  try{
    const {targetId}=await send('Target.createTarget',{url:'about:blank'});
    sessionId=(await send('Target.attachToTarget',{targetId,flatten:true})).sessionId;
    await send('Runtime.enable');await send('Page.enable');await send('Page.navigate',{url:host});
    for(let i=0;!await js('!!window.__mwd?.game');i++){
      if(i>600)throw Error('原型未就绪');await sleep(300);
    }
    await js(`(()=>{
      window.requestAnimationFrame=()=>0;
      window.transfer={};
      const write=(key,body)=>new Promise(resolve=>{transfer={key,body,resolve};window.transfer=transfer});
      __mwd.exportForBlender({write}).then(m=>window.transfer={done:true},e=>window.transfer={error:e.stack});
    })()`);
    let manifest;
    while(true){
      const info=await js('({key:transfer.key,size:transfer.body?.byteLength,done:transfer.done,error:transfer.error})');
      if(info.error)throw Error(info.error);
      if(info.done)return manifest;
      if(!info.key){await sleep(100);continue;}
      if(!/^(tex\/)?[a-zA-Z0-9_]+\.[a-z0-9]+$/.test(info.key))throw Error(info.key);
      const parts=[];
      for(let off=0;off<info.size;off+=2097152){
        const s=await js(`(async()=>{const reader=new FileReader();reader.readAsDataURL(new Blob([transfer.body.subarray(${off},${off+2097152})]));return await new Promise(ok=>reader.onload=()=>ok(reader.result.split(',')[1]))})()`);
        parts.push(Buffer.from(s,'base64'));
      }
      const data=Buffer.concat(parts);if(data.length!==info.size)throw Error(info.key);
      if(info.key==='manifest.json')manifest=JSON.parse(data);
      else fs.writeFileSync(path.join(dest,info.key),data);
      if(!info.key.startsWith('tex/'))console.log(info.key,data.length);
      await js('transfer.resolve();window.transfer={}');
    }
  }finally{browser.kill();}
}

async function build(){
  fs.mkdirSync(dest+'/tex',{recursive:true});fs.mkdirSync(scratch,{recursive:true});
  const available=async()=>{try{return (await fetch(host)).ok;}catch{return false;}};
  let server;
  if(!await available()){
    server=spawn('python',['tools/tidegate_dev_server.py','5486','docs/design',dest],{windowsHide:true});
    for(let i=0;i<30&&!await available();i++)await sleep(200);
  }
  try{
    const worker=new Worker(new URL(import.meta.url),{argv:process.argv.slice(2)});
    const nodeData=new Promise((ok,fail)=>worker.once('message',ok).once('error',fail));
    const [node,m]=await Promise.all([nodeData,browserExport()]);
    fs.writeFileSync(scratch+'/moonwatch-browser.json',JSON.stringify(m));
    if(node.source!==m.source||node.dataHash!==m.dataHash){
      throw Error('双端摘要不一致 '+JSON.stringify(Object.keys(node.files).filter(k=>node.files[k].sha256!==m.files[k].sha256)));
    }
    for(const [file,record] of Object.entries(m.files))if(sha(fs.readFileSync(path.join(dest,file)))!==record.sha256)throw Error(file);
    const src='docs/design/moonwatch-dam/';
    const inputs=['layout.js',...['kit','proto','sketch'].flatMap(d=>fs.readdirSync(src+d).filter(f=>/\.(m?js)$/.test(f)).map(f=>d+'/'+f))].sort();
    m.sources=Object.fromEntries(inputs.map(f=>[src+f,sha(fs.readFileSync(src+f))]));
    m.sourceSha256=sha(JSON.stringify(m.sources));
    m.nodeDataHash=node.dataHash;
    fs.writeFileSync(dest+'/manifest.json',JSON.stringify(m,null,2));
    console.log('MOONWATCH_EXPORT_OK',m.source,m.dataHash,m.counts,m.instances);
  }finally{server?.kill();}
}

if(isMainThread)await build();
else{
  const survey=analyze.analyze(L);survey.outer=packOuter(outer.analyzeOuter(L));
  parentPort.postMessage(await exportForBlender(L,survey,{onlyData:true,write:(key,data)=>{
    if(key.endsWith('.json'))fs.writeFileSync(scratch+'/moonwatch-node-'+key,data);
  }}));
}
