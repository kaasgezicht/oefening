#!/usr/bin/env node
'use strict';
// tools/bugload.js — open a bug report saved with the 🐞 button (4.65.0, plan A9) and put the game back in that moment: the same world
// and save, the same screen size, the camera where it was, and what was being driven or flown (road vehicle, aircraft, boat, the mine).
// Writes to <outdir>: report-shot.jpg (the player's screenshot), report-marked.jpg (with their drawing, if any), repro.png (the game
// now, from the same camera), sheet.png (all side by side, when python3 with Pillow is there) and summary.txt; prints the summary:
// the note, version, device, state, the self-check findings, the errors and warnings in the log, the last inputs.
// Usage: node tools/bugload.js <trein-bug-….json> [outdir]
const { chromium } = require('playwright');const path=require('path'),fs=require('fs'),{execFileSync}=require('child_process');
const [,,file,outArg]=process.argv;if(!file){console.error('usage: node tools/bugload.js <report.json> [outdir]');process.exit(2);}
const rep=JSON.parse(fs.readFileSync(file,'utf8'));const out=outArg||path.join(__dirname,'out','bug-'+path.basename(file,'.json'));fs.mkdirSync(out,{recursive:true});
const ROOT=path.resolve(__dirname,'..'),lines=[],say=s=>{console.log(s);lines.push(s);};
const img=(d,n)=>{if(!d||!d.startsWith('data:'))return null;const f=path.join(out,n);fs.writeFileSync(f,Buffer.from(d.split(',')[1],'base64'));return f;};
(async()=>{const st=rep.state||{},dev=rep.device||{};
  say(`Bug report from ${rep.when} · game ${rep.version}`);say(`Note: ${rep.note?'"'+rep.note+'"':'(none)'}`);
  say(`Device: ${dev.screen?dev.screen.join('×'):'?'} css px, dpr ${dev.dpr}, ${dev.touch?'touch':'mouse'}, GPU ${dev.gpu||'?'}`);
  say(`State: ${JSON.stringify(st)}`);
  const fr=(rep.perf&&rep.perf.frames)||[];if(fr.length){const s=fr.slice().sort((a,b)=>a-b);say(`Frames (last ${fr.length}): median ${s[s.length>>1]} ms, worst ${s[s.length-1]} ms, draws ${rep.perf.draws}, triangles ${Math.round((rep.perf.tris||0)/1000)}k`);}
  say(`\nSelf-check findings (${(rep.findings||[]).length}):`);for(const f of rep.findings||[])say(`  ${f.sev==='err'?'ERROR':'warn '} ${f.what}${f.n>1?` (×${f.n})`:''}${f.at?' at '+f.at.join(','):''}`);
  const bad=(rep.log||[]).filter(l=>/ (ERR|WRN) /.test(l));say(`\nErrors and warnings in the log (${bad.length}):`);for(const l of bad.slice(-25))say('  '+l.slice(0,220));
  say(`\nOpen on the screen:`);for(const e of rep.screen||[])say(`  #${e.id||'-'} .${e.cls||''}: ${e.text.slice(0,140)}`);
  const inp=rep.inputs||[],t1=inp.length?inp[inp.length-1].t:0;say(`\nLast inputs (${inp.length} in ${inp.length?((t1-inp[0].t)/1000).toFixed(0):0} s; newest last):`);
  for(const e of inp.filter(e=>e.type!=='p-move').slice(-30))say(`  -${((t1-e.t)/1000).toFixed(1)} s ${e.type}${e.x!=null?` ${e.x},${e.y}`:''}${e.key?' '+e.key:''}${e.on?' on '+e.on:''}${e.s?' '+e.s:''}${e.msg?' "'+e.msg+'"':''}`);
  const shot=img(rep.shot,'report-shot.jpg'),marked=img(rep.marked,'report-marked.jpg');
  // ---- put the game back in that moment
  const W=Math.min(1600,(dev.screen||[412,860])[0]),H=Math.min(1600,(dev.screen||[412,860])[1]);
  const b=await chromium.launch({args:['--use-gl=angle','--use-angle=swiftshader','--enable-unsafe-swiftshader']});const ctx=await b.newContext({viewport:{width:W,height:H},isMobile:!!dev.touch,hasTouch:!!dev.touch});
  const save=rep.save;if(save&&save.params){save.params.worldFile=0;save.params.worldCache=0;save.params.autoRes=0;}
  await ctx.addInitScript(s=>{if(sessionStorage.getItem('bug'))return;sessionStorage.setItem('bug',1);localStorage.clear();if(s)localStorage.setItem('trein.save.v1',s);},save?JSON.stringify(save):null);
  const p=await ctx.newPage(),errs=[];p.on('pageerror',e=>errs.push(e.message));
  await p.goto('file://'+path.join(ROOT,'trein.html')+'?nomenu');await p.waitForFunction(()=>window.TREIN&&TREIN.App.T&&!TREIN.App.busy&&typeof Coast!=='undefined'&&Coast.H,null,{timeout:900000});
  const how=await p.evaluate(st=>{App.hold=true;const done=[];const c=st.cam||{};
    try{if(st.mine){const m=(Life.mines||[]).find(q=>Mine.keyOf(q)===st.mine.key);if(m){Fleet.unlocks.drill=true;m.v.mineOwned=true;Mine.enter(m);Object.assign(Mine.dr,{x:st.mine.x,y:st.mine.y,z:st.mine.z,h:st.mine.h,pitch:st.mine.pitch||0});Mine.view=st.mine.view||'iso';Mine.it=null;Mine.cutY=null;done.push('in the mine');}}
      else if(st.plane){Plane.spawn(null,st.plane.kind);if(Plane.st){Plane.st.p=st.plane.p.slice();Plane.st.v=st.plane.v.slice();Plane.st.q=st.plane.q.slice();Plane.cam=st.plane.cam;Cam.setMode('plane');done.push('flying the '+st.plane.kind);}}
      else if(st.road){let bb=Buses.list.find(q=>q.name===st.road.name&&(!st.road.type||q.type===st.road.type)),made='';
        if(!bb){bb=Buses.make(st.road.type!=='bus'&&st.road.type!=='dd',st.road.name,[]);Object.assign(bb,{type:st.road.type||bb.type,st:'dwell',wait:1e9,v:0,stops:[]});Buses.list.push(bb);made=' (not in the save, so a new one was put there)';}
        Object.assign(bb,{x:st.road.x,z:st.road.z,rot:st.road.rot});RoadVeh.startDriving(bb);RoadVeh.setCam(st.road.cam);done.push('driving '+bb.name+made);}
      else if(st.boat){const H=Coast.H.slice().sort((a,q)=>Math.hypot(a.x-st.boat.x,a.z-st.boat.z)-Math.hypot(q.x-st.boat.x,q.z-st.boat.z))[0];if(H){Fish.take(H);Object.assign(Fish.drv,{x:st.boat.x,z:st.boat.z,hd:st.boat.hd});Fish.cam=st.boat.cam;done.push('on a fishing boat');}}
      if(!st.plane&&!st.road&&!st.boat&&!st.mine&&c.target){Cam.setMode(c.mode==='road'?'free':c.mode||'free');Cam.anim=null;Cam.target=c.target.slice();Cam.dist=c.dist;Cam.yaw=c.yaw;Cam.pitch=c.pitch;done.push('camera '+c.mode);}
      if(st.map)MapView.open();}catch(e){done.push('restore failed: '+e.message);}
    for(let k=0;k<8;k++)Sim.run(0.05,0.05);Sim.render();return done.join(', ')||'the saved camera';},st);
  await p.waitForTimeout(500);await p.screenshot({path:path.join(out,'repro.png'),timeout:300000});
  say(`\nReproduced: ${how}${errs.length?' · page errors: '+errs.slice(0,3).join(' | '):''}`);
  try{execFileSync('python3',['-c',`
import sys
from PIL import Image
fs=[f for f in sys.argv[2:] if f]
ims=[Image.open(f).convert('RGB') for f in fs];h=600
ims=[i.resize((int(i.width*h/i.height),h)) for i in ims]
S=Image.new('RGB',(sum(i.width for i in ims)+10*(len(ims)-1),h),(255,255,255));x=0
for i in ims:S.paste(i,(x,0));x+=i.width+10
S.save(sys.argv[1])`,path.join(out,'sheet.png'),...[marked||shot,path.join(out,'repro.png')].filter(Boolean)]);say(`Pictures: ${path.join(out,'sheet.png')} (the player's picture | the game now)`);}catch(e){say('Pictures: '+out+' (no side-by-side sheet: '+String(e.message).split('\n')[0]+')');}
  fs.writeFileSync(path.join(out,'summary.txt'),lines.join('\n')+'\n');await b.close();})().catch(e=>{console.error('FAIL',e);process.exit(1);});
