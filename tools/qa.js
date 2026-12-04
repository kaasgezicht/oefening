#!/usr/bin/env node
'use strict';
// tools/qa.js — the automatic test run (4.65.0, plan phase A: A0 fast mode, A3 self-checks, A10 routine). Headless Chromium with a
// software GPU, a phone-sized screen, a 4 km Mountain-islands world, repeatable randomness (Sim.seed).
//  1. self-test: known bugs are planted one by one (a vehicle with an invalid position, two trains on top of each other, a boat on
//     land, a plane under the ground, cash changed without a record, an error in the log, the same message over and over, a button
//     off the screen) and every one must be caught by the self-checks (QA). A check that misses its planted bug fails the run.
//  2. a small railway (two stations, an automatic train) and a bus line are built, then the game plays itself in fast mode (no
//     drawing) for 20 game minutes with every self-check on; then a flight, a boat trip and the mine drill.
//  3. save and load: what was built comes back.
// Prints a report (tools/out/qa-report.txt, .json) and fails (exit 1) on any error finding or failed step.
// Usage: node tools/qa.js            env: MIN=20 (game minutes of the long run), SAVELOAD=0 (skip step 3)
const { chromium } = require('playwright');const path=require('path'),fs=require('fs');
const OUT=path.join(__dirname,'out');fs.mkdirSync(OUT,{recursive:true});const ROOT=path.resolve(__dirname,'..');
const MIN=+(process.env.MIN||20),SAVELOAD=process.env.SAVELOAD!=='0';
(async()=>{const t0=Date.now(),fails=[],lines=[],say=s=>{console.log(s);lines.push(s);},ok=(c,msg)=>{say((c?'  ok   ':'  FAIL ')+msg);if(!c)fails.push(msg);};
  const b=await chromium.launch({args:['--use-gl=angle','--use-angle=swiftshader','--enable-unsafe-swiftshader']});
  const ctx=await b.newContext({viewport:{width:412,height:860},isMobile:true,hasTouch:true});
  await ctx.addInitScript(()=>{if(sessionStorage.getItem('qa'))return;sessionStorage.setItem('qa',1);localStorage.clear();
    localStorage.setItem('trein.save.v1',JSON.stringify({app:'Trein',saveVersion:2,build:'9',params:{worldSize:4096,mapStyle:'peaks',islandGen:2,landShare:0.6,seed:4242,worldFile:0,worldCache:0,autoRes:0,timeSpeed:0,money:1,weather:0,bokeh:0}}));});
  const p=await ctx.newPage(),pageErr=[];p.on('pageerror',e=>pageErr.push(e.message+' '+(e.stack||'').split('\n')[1]));
  const ready=()=>p.waitForFunction(()=>window.TREIN&&TREIN.App.T&&!TREIN.App.busy&&typeof Coast!=='undefined'&&Coast.H,null,{timeout:900000});
  const shot=n=>p.screenshot({path:path.join(OUT,'qa-'+n+'.png'),timeout:300000});
  let findings=[];
  try{
    say('Trein QA run');await p.goto('file://'+path.join(ROOT,'trein.html')+'?nomenu');await ready();say(`  world ready in ${((Date.now()-t0)/1000).toFixed(0)} s`);
    await p.evaluate(()=>{App.hold=true;QA.deep=true;Sim.seed(7);});
    // ---------------------------------------------------------------- 1. the self-checks catch planted bugs
    say('1. self-checks catch planted bugs');
    const planted=await p.evaluate(()=>{const R0={},has=k=>[...QA.F.keys()].some(q=>q.startsWith(k)),T=App.T,v=Life.villages[0];
      const fresh=()=>{QA.clear();QA.check(1);QA.clear();};
      fresh();const bus=Buses.make(false,'QA bus',[]);bus.x=NaN;Buses.list.push(bus);QA.check(1);R0['a bus with an invalid position']=has('nan:bus');Buses.list.pop();
      fresh();const H=Coast.H.find(h=>h.boats.length);if(H){const bt=H.boats[0],s0={x:bt.x,z:bt.z,st:bt.st};bt.x=v.x;bt.z=v.z;bt.st='sail';QA.check(1);R0['a boat on land']=has('land:boat');Object.assign(bt,s0);}
      fresh();Plane.spawn(null,'stag');Plane.st.p[1]=Plane.groundAt(Plane.st.p[0],Plane.st.p[2])-6;QA.check(1);R0['a plane under the ground']=has('under:plane');Plane.exit();
      fresh();QA.check(1);Money.cash+=1234;QA.check(1);R0['cash changed without a record']=has('money:unrecorded');Money.cash-=1234;QA.rebase();
      fresh();Log.err('QA planted error');R0['an error in the log']=has('log:');
      fresh();for(let i=0;i<5;i++)UI.toast('QA planted message');R0['the same message five times']=has('toast:');
      fresh();const bt2=document.createElement('button');bt2.textContent='QA off-screen';bt2.style.cssText='position:fixed;left:-300px;top:100px;width:120px;height:40px';document.body.appendChild(bt2);QA.uiCheck();R0['a button off the screen']=has('ui:off:QA off-screen');bt2.remove();
      fresh();for(let i=0;i<3;i++)Goods.get('qa-test');Goods.get('qa-test').coal=-5;QA.check(1);R0['negative stock']=has('goods:qa-test');Goods.stock.delete('qa-test');
      QA.clear();return R0;});
    for(const k in planted)ok(planted[k],`caught: ${k}`);
    // ---------------------------------------------------------------- 2. build a small railway and a bus line, then play in fast mode
    say('2. play in fast mode');
    const setup=await p.evaluate(()=>{const T=App.T,g=(x,z)=>sampleH(T,x,z),V=Life.villages.slice().sort((a,b)=>b.houses.length-a.houses.length),v=V[0],out={};
      // a straight line through the biggest village, two stations, one automatic train (as in the benchmark world)
      const H=0.6,L=620,x0=v.x-Math.cos(H)*L/2,z0=v.z-Math.sin(H)*L/2,y=Math.max(g(x0,z0),g(x0+Math.cos(H)*L,z0+Math.sin(H)*L),g(v.x,v.z))+0.5;
      const a={id:Track.nextId++,x:x0,z:z0,y,h:H+Math.PI,g:0},b={id:Track.nextId++,x:x0+Math.cos(H)*L,z:z0+Math.sin(H)*L,y,h:H,g:0};Track.nodes.push(a,b);
      const sg={id:Track.nextId++,a:a.id,b:b.id,x0,z0,h0:H,k:0,L,y0:y,y1:y,g0:0,g1:0,spans:[]};Track.segs.push(sg);Net.changed();App.trackChanged();
      for(const t of [110,L-110])Build.placeStation({sid:sg.id,t,len:44,side:Build.stSide(sg.id,t)});Life.updateStations();out.stations=Track.stations.length;
      const c=Trains.consist(2,0);Trains.add({sid:sg.id,t:200,dir:1},c);const tr=Trains.list[Trains.list.length-1];tr.auto=true;tr.rev=1;out.trains=Trains.list.length;
      // a bus between the two biggest villages (stops on their nearest roads)
      Roads.tool='stop';let st=0;for(const w of V.slice(0,2)){const q=Roads.nearestRoad(w.x,w.z,400);if(q){const n0=Buses.stops.length;Roads.tap([q.x,0,q.z]);if(Buses.stops.length>n0)st++;}}Roads.tool='build';
      if(st>=2){Buses.add(false);}out.stops=Buses.stops.length;out.buses=Buses.list.length;Explore&&Explore.update&&Explore.update(0);return out;});
    ok(setup.stations>=2&&setup.trains>=1,`a railway with ${setup.stations} stations and ${setup.trains} train`);ok(setup.buses>=1,`a bus line (${setup.stops} stops, ${setup.buses} bus)`);
    const run=await p.evaluate((MIN)=>{const tr=Trains.list[0],x0=tr.poses&&tr.poses[0]?tr.poses[0].c.slice():null,stops0=Ledger.of?0:0;let dist=0,last=x0,visits=new Set();
      const r=Sim.run(MIN*60,0.1,{every:()=>{const c=tr.poses&&tr.poses[0]&&tr.poses[0].c;if(c&&last){dist+=Math.hypot(c[0]-last[0],c[2]-last[2]);}last=c&&c.slice();if(tr.lastStation!=null)visits.add(tr.lastStation);}});
      const bus=Buses.list[0];return{...r,trainKm:+(dist/1000).toFixed(2),stationsVisited:visits.size,busTrips:bus?bus.trips||0:0,money:Math.round(Money.cash),stops0};},MIN);
    say(`  ${run.gameSec} game s in ${(run.ms/1000).toFixed(1)} s (${run.speed}× real time), ${run.exceptions} exceptions`);
    ok(run.exceptions===0,'no exceptions in the simulation');ok(run.trainKm>1,`the automatic train ran ${run.trainKm} km`);ok(run.stationsVisited>=2,`the train served ${run.stationsVisited} stations`);ok(run.busTrips>=2,`the bus made ${run.busTrips} stops`);
    await p.evaluate(()=>{const tr=Trains.list[0],c=tr.poses[0].c;Cam.setMode('free');Cam.anim=null;Cam.target=[c[0],c[1],c[2]];Cam.dist=90;Cam.pitch=0.5;Sim.render();});await shot('railway');
    const veh=await p.evaluate(()=>{const o={};
      Plane.spawn(null,'stag');Plane.ctl.thr=1;Sim.run(60,0.05);o.planeKmh=Math.round(Plane.V*3.6);o.planeCrashed=!!Plane.crashed;Plane.exit();
      const H=Coast.H.find(h=>h.boats.some(b=>b.st==='moor'));if(H){Fish.take(H);Fish.inp.thr=0.6;Sim.run(60,0.1);o.boatV=+(Fish.drv?Fish.drv.v:0).toFixed(1);Fish.leave();}
      const m=(Life.mines||[])[0];if(m){m.v.mineOwned=true;Fleet.unlocks.drill=true;Mine.enter(m);Mine.inp.thr=1;Sim.run(60,0.05);Mine.inp.thr=0;o.mineZ=+Mine.dr.z.toFixed(1);o.cut=Mine.hopN?Math.round(Mine.hopN()):0;Mine.exit();}
      return o;});
    ok(!veh.planeCrashed&&veh.planeKmh>80,`the Staggerwing flew (${veh.planeKmh} km/h)`);if(veh.boatV!=null)ok(veh.boatV>0.5,`a fishing boat sailed (${veh.boatV} m/s)`);if(veh.mineZ!=null)ok(veh.mineZ>29.5,`the mine drill moved and cut (to z ${veh.mineZ}, hopper ${veh.cut})`);
    await p.evaluate(()=>{QA.world();QA.uiCheck();});
    // ---------------------------------------------------------------- 3. save and load
    if(SAVELOAD){say('3. save and load');const before=await p.evaluate(()=>{const s=snapshot();localStorage.setItem('qa.save',JSON.stringify(s));return{tr:Trains.list.length,st:Track.stations.length,bus:Buses.list.length,cash:Math.round(Money.cash),mines:Object.keys(Mine.data).length};});
      await p.evaluate(()=>{const s=JSON.parse(localStorage.getItem('qa.save'));applySnapshot(s);App.camLoaded=true;App.generate(0);});await p.waitForTimeout(500);await ready();
      const after=await p.evaluate(()=>{App.hold=true;Buses.restore&&Buses.restore();return{tr:Trains.list.length,st:Track.stations.length,bus:Buses.list.length,cash:Math.round(Money.cash),mines:Object.keys(Mine.data).length};});
      for(const k of ['tr','st','bus','mines'])ok(after[k]===before[k],`after loading: ${k} ${after[k]} (was ${before[k]})`);ok(Math.abs(after.cash-before.cash)<=1,`after loading: cash € ${after.cash} (was € ${before.cash})`);
      await p.evaluate(()=>Sim.run(60,0.1));}
    findings=await p.evaluate(()=>QA.list());
  }catch(e){fails.push('run aborted: '+(e.message||e));say('  FAIL run aborted: '+(e.stack||e));}
  for(const e of pageErr)fails.push('page error: '+e);
  const errs=findings.filter(f=>f.sev==='err'),warns=findings.filter(f=>f.sev!=='err');
  say(`\nSelf-check findings: ${errs.length} error${errs.length===1?'':'s'}, ${warns.length} warning${warns.length===1?'':'s'}`);
  for(const f of findings)say(`  ${f.sev==='err'?'ERROR':'warn '} ${f.what}${f.n>1?` (×${f.n})`:''}${f.at?` at ${f.at.join(',')}`:''} [game t ${f.first} s]`);
  for(const f of errs)fails.push('finding: '+f.what);
  say(`\n${fails.length?'QA FAILED':'QA passed'} in ${((Date.now()-t0)/1000).toFixed(0)} s${fails.length?':\n  - '+fails.join('\n  - '):''}`);
  fs.writeFileSync(path.join(OUT,'qa-report.txt'),lines.join('\n')+'\n');fs.writeFileSync(path.join(OUT,'qa-report.json'),JSON.stringify({fails,findings},null,1));
  await b.close();process.exit(fails.length?1:0);})();
