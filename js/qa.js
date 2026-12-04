'use strict';
// ===== qa.js
// ===================================================================
// TESTING THE GAME WITHOUT THE PLAYER (4.65.0, plan trein-pro-plan.md phase A; the user: "an extremely important part is making sure
// Claude will be able to test it properly and spot bugs and issues so I don't have to do so much testing").
//
// Sim  (A0)  the fast test mode: the whole simulation (simStep in bench.js) run in a loop without drawing, thousands of steps a second;
//            a picture only when a test asks for one (Sim.render). Sim.seed makes Math.random repeatable, so a run gives the same result
//            every time.
// QA   (A3)  the game checks itself while it runs, once a game second: things that must always be true. A broken rule becomes a finding
//            (what, where, when, how often); findings go into the bug report and the test runner's report (tools/qa.js). Cheap enough
//            to stay on in normal play; the heavier checks (WebGL errors) only in test runs (QA.deep).
// Snap (A9)  the bug report: the 🐞 button (or F9, or Settings › File) saves one file with a screenshot (you can circle the problem
//            and add a note), the save, the exact camera and what you were driving or flying, your last 60 s of taps, keys and
//            controller input, the recent positions, the log, the self-check findings, settings, device and version.
//            tools/bugload.js loads such a file and puts the game back in that moment.
// ===================================================================
const Sim={running:false,rngOrig:Math.random,
  /* repeatable randomness (mulberry32) for test runs */
  seed(n){let a=(n|0)||1;Math.random=()=>{a|=0;a=a+0x6D2B79F5|0;let t=Math.imul(a^a>>>15,1|a);t=t+Math.imul(t^t>>>7,61|t)^t;return((t^t>>>14)>>>0)/4294967296;};},
  unseed(){Math.random=this.rngOrig;},
  /* run the simulation for `sec` game seconds in steps of `step` (the frame loop is paused meanwhile). Exceptions become findings
     (the run goes on, up to 25 of them). opts.until(): stop early when it returns true; opts.every(t) is called each game second. */
  run(sec,step,opts){step=step||0.1;opts=opts||{};const t0=performance.now(),n=Math.round(sec/step),hold=App.hold;App.hold=true;this.running=true;let k=0,ex=0,acc=0;
    try{for(;k<n;k++){try{simStep(step,step,false);}catch(e){ex++;QA.add('exception:'+String(e&&e.message).slice(0,80),'err',`Exception in the simulation: ${e&&e.message} ${(e&&e.stack||'').split('\n')[1]||''}`,null);if(ex>25)break;}
        acc+=step;if(acc>=1){acc-=1;if(opts.every)opts.every(App.time);}if(opts.until&&opts.until())break;}}
    finally{this.running=false;App.hold=hold;}
    const ms=performance.now()-t0;return{steps:k,gameSec:+(k*step).toFixed(1),ms:Math.round(ms),speed:+((k*step)/(ms/1000)).toFixed(1),exceptions:ex};},
  /* one picture of the current state (the canvas holds it until the task ends) */
  render(){Cam.update(0.016);if(Mine.on)Mine.frame();else if(MapView.on)MapView.draw();else R.frame(Cam,App.time);}};

const QA={on:true,deep:false,F:new Map(),t:0,ui:0,base:null,toasts:[],
  /* a finding: key (one entry per key: repeats count up), severity err or warn, a sentence, a place [x,y,z] */
  add(key,sev,what,at){let f=this.F.get(key);const now=typeof App!=='undefined'?+(App.time||0).toFixed(1):0;
    if(!f){f={key,sev,what,at:at?at.map(v=>+(+v).toFixed(1)):null,first:now,last:now,n:1,real:typeof performance!=='undefined'?Math.round(performance.now()):0};this.F.set(key,f);if(this.F.size>400){const k0=this.F.keys().next().value;this.F.delete(k0);}}
    else{f.n++;f.last=now;if(at)f.at=at.map(v=>+(+v).toFixed(1));f.what=what;}return f;},
  clear(){this.F.clear();this.base=null;this.toasts=[];for(const b of (typeof Buses!=='undefined'?Buses.list:[]))b._qa=null;for(const t of (typeof Trains!=='undefined'?Trains.list:[]))t._qaStill=0;},
  list(sev){return[...this.F.values()].filter(f=>!sev||f.sev===sev);},
  text(){const L=this.list();if(!L.length)return'no findings';return L.sort((a,b)=>(a.sev===b.sev?0:a.sev==='err'?-1:1)||a.first-b.first).map(f=>`${f.sev==='err'?'ERROR':'warn '} ${f.what}${f.n>1?` (×${f.n})`:''}${f.at?` at ${f.at.join(',')}`:''} [game t ${f.first}${f.last!==f.first?'–'+f.last:''} s]`).join('\n');},
  /* money: cash − loan − (income − expenses) only changes when the year's books are reset or a save is loaded */
  rebase(){this.base=null;},
  tick(sdt){if(!this.on)return;this.t+=sdt;if(typeof Snap!=='undefined'&&!Sim.running)Snap.poll();if(this.t<1)return;const dt=this.t;this.t=0;
    try{this.check(dt);}catch(e){if(!this._err){this._err=1;Log.warn('qa check failed: '+(e.stack||e));}}},
  check(dt){const T=App.T;if(!T||App.busy)return;const fin=v=>typeof v==='number'&&isFinite(v),W=T.W,g=(x,z)=>R.sampleHr(T,clamp(x,0,W),clamp(z,0,W));
    // ---- trains: finite, not overlapping another train, not standing still for 10 game minutes while set to run by themselves
    const TL=Trains.list;for(const tr of TL){const ps=tr.poses||[];const c=ps[0]&&ps[0].c;if(c&&!(fin(c[0])&&fin(c[1])&&fin(c[2])))this.add('nan:train:'+tr.id,'err',`${tr.name} has an invalid position`,null);
      if(!fin(tr.v))this.add('nan:trainv:'+tr.id,'err',`${tr.name} has an invalid speed`,c);
      if(tr.derailed)this.add('derail:'+tr.id,'warn',`${tr.name} is derailed`,c);
      if(tr.auto&&!tr.derailed&&Math.abs(tr.v)<0.05){tr._qaStill=(tr._qaStill||0)+dt;if(tr._qaStill>600)this.add('stuck:train:'+tr.id,'warn',`${tr.name} has stood still for ${Math.round(tr._qaStill/60)} game minutes (${tr.status||'no status'})`,c);}else tr._qaStill=0;}
    for(let i=0;i<TL.length;i++)for(let j=i+1;j<TL.length;j++){const A=TL[i].poses||[],B=TL[j].poses||[];let hit=null;for(const a of A){if(!a)continue;for(const b of B){if(b&&Math.hypot(a.c[0]-b.c[0],a.c[2]-b.c[2])<3&&Math.abs(a.c[1]-b.c[1])<3){hit=a.c;break;}}if(hit)break;}
      if(hit)this.add('overlap:'+TL[i].id+':'+TL[j].id,'err',`${TL[i].name} and ${TL[j].name} overlap`,hit);}
    for(const tr of TL)for(const w of tr.veh)if(w.k==='wagon'&&(!fin(w.n||0)||(w.n||0)<-0.01||(w.n||0)>20.01))this.add('wagon:'+tr.id,'err',`${tr.name}: a wagon holds ${w.n} (must be 0–20)`,null);
    // ---- road vehicles: finite, on the map, not driving through water, not stuck on their route
    for(const b of Buses.list){const at=[b.x,b._gy||0,b.z];if(!fin(b.x)||!fin(b.z)){this.add('nan:bus:'+b.id,'err',`${b.name} has an invalid position`,null);continue;}
      if(b.x<-5||b.z<-5||b.x>W+5||b.z>W+5)this.add('off:bus:'+b.id,'err',`${b.name} is off the map`,at);
      if(!b.manual&&b.type!=='unirail'){const w=sampleWater(T,clamp(b.x,0,W),clamp(b.z,0,W));if(w[1]>0&&w[0]>g(b.x,b.z)+0.6&&!(Life.deckY&&Life.deckY(b.x,b.z,b._gy)>w[0]))this.add('water:bus:'+b.id,'err',`${b.name} drives through water on its route`,at);}
      if(!b.manual&&b.type!=='unirail'&&b.st==='drive'){const q=b._qa;if(!q||Math.hypot(b.x-q.x,b.z-q.z)>0.5)b._qa={x:b.x,z:b.z,t:App.time};else if(App.time-q.t>120)this.add('stuck:bus:'+b.id,'warn',`${b.name} has not moved for ${Math.round((App.time-q.t)/60)} game minutes while driving (${Buses.status(b)})`,at);}else b._qa=null;}
    // ---- boats and ships: not on land
    const sea=T.sea;if(sea!=null){const boat=(o,name,key)=>{if(!fin(o.x)||!fin(o.z)){this.add('nan:'+key,'err',`${name} has an invalid position`,null);return;}const h=g(o.x,o.z);if(h>sea+0.4)this.add('land:'+key,'err',`${name} is on land (${(h-sea).toFixed(1)} m above the sea${o.st?', doing "'+o.st+'"'+(o.leg!=null?' leg '+o.leg:''):''})`,[o.x,h,o.z]);};
      if(typeof Coast!=='undefined'&&Coast.H)Coast.H.forEach((hb,i)=>hb.boats.forEach((b,j)=>{if(b.x!=null&&b.st!=='moor')boat(b,`A fishing boat of ${hb.v?hb.v.name:'harbour '+i}`,'boat:'+i+':'+j);}));
      if(typeof Ships!=='undefined')for(const s of Ships.list)if(s.x!=null)boat(s,s.name||'A collier','ship:'+s.id);}
    // ---- aircraft: finite, not under the ground
    if(Plane.on&&Plane.st){const p=Plane.st.p;if(!p.every(fin))this.add('nan:plane','err','The aircraft has an invalid position',null);else if(!Plane.crashed){const gy=Plane.groundAt(p[0],p[2]);if(p[1]<gy-1.5)this.add('under:plane','err',`The ${Plane.kind} is ${(gy-p[1]).toFixed(1)} m under the ground`,p);}}
    // ---- the mine: the drill not stuck inside the rock
    if(Mine.on&&Mine.dr){const d=Mine.dr;if(![d.x,d.y,d.z].every(fin))this.add('nan:drill','err','The mining drill has an invalid position',null);else if(Mine.dens(d.x,d.y+2,d.z)>=160)this.add('rock:drill','err','The mining drill is inside the rock',[d.x,d.y,d.z]);}
    // ---- the camera
    if(Cam.pos&&!Cam.pos.every(fin))this.add('nan:cam','err','The camera has an invalid position',null);
    // ---- money: every change of cash is recorded (earned, spent, borrowed, repaid)
    if(typeof Money!=='undefined'){const M=Money;if(!fin(M.cash)||!fin(M.loan))this.add('nan:money','err',`Money is invalid (cash ${M.cash}, loan ${M.loan})`,null);
      else{const q=M.cash-M.loan-(M.year.inc-M.year.exp),b=this.base;if(!b||b.T!==T||M.year.inc<b.inc-0.01||M.year.exp<b.exp-0.01)this.base={q,T,inc:M.year.inc,exp:M.year.exp};
        else{if(Math.abs(q-b.q)>1)this.add('money:unrecorded','err',`Cash changed by € ${Math.round(q-b.q)} without being recorded as income or expense`,null);b.q=q;b.inc=M.year.inc;b.exp=M.year.exp;}}}
    // ---- goods: no negative or invalid stock
    if(typeof Goods!=='undefined')for(const [k,S] of Goods.stock)for(const t in S)if(!fin(S[t])||S[t]<-0.01)this.add('goods:'+k+':'+t,'err',`Stock of ${t} at ${k} is ${S[t]}`,null);
    // ---- WebGL errors (test runs only: reading the error state can stall the graphics on a phone)
    if(this.deep&&typeof gl!=='undefined'){const e=gl.getError();if(e)this.add('gl:'+e,'err',`WebGL error 0x${e.toString(16)}`,null);}
    // ---- the interface, every 5 s: buttons off the screen, buttons on top of each other
    if((this.ui+=dt)>=5&&!Sim.running){this.ui=0;this.uiCheck();}},
  uiCheck(){if(typeof document==='undefined')return;const W=innerWidth,H=innerHeight,vis=[];
    for(const e of document.querySelectorAll('button,[role=button]')){if(!e.getClientRects().length)continue;const r=e.getBoundingClientRect();if(r.width<2||r.height<2)continue;const cs=getComputedStyle(e);if(cs.visibility==='hidden'||+cs.opacity===0)continue;vis.push([e,r]);}
    const name=e=>((e.textContent||'').trim()||e.title||e.getAttribute('aria-label')||e.id||e.className||'?').replace(/\s+/g,' ').slice(0,32),where=e=>{const h=e.parentElement&&e.parentElement.closest('[id]');return h?' (in #'+h.id+')':'';};
    const slidAway=e=>{/* a panel slid out of view while closed (Settings): its buttons go with it */for(let p=e.parentElement;p&&p!==document.body;p=p.parentElement){if(getComputedStyle(p).position!=='fixed')continue;const r=p.getBoundingClientRect();if(r.bottom<=0||r.top>=H||r.right<=0||r.left>=W)return true;}return false;};
    const scrolls=e=>{for(let p=e.parentElement;p&&p!==document.body;p=p.parentElement){const cs=getComputedStyle(p);if(/(auto|scroll)/.test(cs.overflowX+cs.overflowY))return true;}return false;};
    for(const [e,r] of vis){const ix=Math.max(0,Math.min(r.right,W)-Math.max(r.left,0)),iy=Math.max(0,Math.min(r.bottom,H)-Math.max(r.top,0)),f=ix*iy/(r.width*r.height);
      if(f<0.75&&!scrolls(e)&&!slidAway(e))this.add('ui:off:'+name(e),'warn',`The button "${name(e)}"${where(e)} is ${f<0.05?'off':'partly off'} the screen (${Math.round(r.left)},${Math.round(r.top)} ${Math.round(r.width)}×${Math.round(r.height)} in a ${W}×${H} screen)`,null);}
    for(let i=0;i<vis.length;i++)for(let j=i+1;j<vis.length;j++){const [a,ra]=vis[i],[b,rb]=vis[j];if(a.contains(b)||b.contains(a)||a.parentElement===b.parentElement||a.closest('[data-over]')||b.closest('[data-over]'))continue;/* panels meant to lie over the game */
      const ox=Math.max(0,Math.min(ra.right,rb.right)-Math.max(ra.left,rb.left)),oy=Math.max(0,Math.min(ra.bottom,rb.bottom)-Math.max(ra.top,rb.top)),m=Math.min(ra.width*ra.height,rb.width*rb.height);
      if(ox*oy>0.4*m)this.add('ui:overlap:'+name(a)+'|'+name(b),'warn',`The buttons "${name(a)}"${where(a)} and "${name(b)}"${where(b)} lie on top of each other`,null);}},
  /* once per world (tests, and from the bug report): houses built over track, roads through houses */
  world(){const T=App.T;if(!T)return;const N=T.N,cs=T.cs;let n=0;
    for(const h of Life.houses){if(h.gone||!h.rect)continue;const k=clamp((h.z/cs)|0,0,N-1)*N+clamp((h.x/cs)|0,0,N-1);if(T.trackMask&&T.trackMask[k]&&n++<20)this.add('house:track:'+Math.round(h.x)+','+Math.round(h.z),'err','A house stands on the track',[h.x,0,h.z]);}
    for(const s of Track.segs){if(s.pend)continue;for(let t=0;t<=s.L;t+=4){const p=segPoint(s,t),y=segY(s,t),gy=R.sampleHr(T,p[0],p[1]);if(!spanAt(s,t)&&y<gy-2.5){this.add('track:buried:'+s.id,'warn',`Track piece ${s.id} runs ${(gy-y).toFixed(1)} m under the ground (not in a tunnel)`,[p[0],y,p[1]]);break;}}}}};

/* catch what the game itself reports as broken: errors in the log, the same message shown over and over */
(()=>{const e0=Log.err;Log.err=m=>{e0(m);try{QA.add('log:'+String(m).replace(/[0-9.]+/g,'#').slice(0,90),'err','Error in the log: '+String(m).slice(0,240),null);}catch(e){/* never break logging */}};
  const t0=UI.toast;UI.toast=(msg,...a)=>{try{const now=performance.now(),g=typeof App!=='undefined'?App.time||0:0,L=QA.toasts;L.push([now,msg,g]);while(L.length&&L[0][0]<now-60000)L.shift();const same=L.filter(q=>q[1]===msg&&g-q[2]<60).length;/* within a minute of real time and of game time: fast mode packs many game minutes into one */if(same>3)QA.add('toast:'+String(msg).slice(0,60),'warn',`The message "${String(msg).slice(0,120)}" was shown ${same} times in a minute`,null);Snap.event('toast',{msg:String(msg).slice(0,160)});}catch(e){/* */}return t0(msg,...a);};})();

const Snap={inp:[],states:[],stT:0,padPrev:'',
  /* input history (the last 60 s), from the window's own events, so every tap and key is seen whatever handles it */
  event(type,o){const now=performance.now();this.inp.push(Object.assign({t:Math.round(now),type},o));while(this.inp.length&&this.inp[0].t<now-60000)this.inp.shift();if(this.inp.length>1500)this.inp.shift();},
  init(){if(this.inited||typeof window==='undefined')return;this.inited=true;const tg=e=>{const el=e.target;return el&&el.closest?((el.closest('button,[role=button]')||el).id||(el.closest('button,[role=button]')||el).className||el.tagName||'').toString().slice(0,40)+(el.closest&&el.closest('button')?' "'+(el.closest('button').textContent||'').trim().slice(0,24)+'"':''):'';};
    let mv=0;for(const ty of ['pointerdown','pointerup','pointercancel'])addEventListener(ty,e=>this.event(ty.replace('pointer','p-'),{x:Math.round(e.clientX),y:Math.round(e.clientY),id:e.pointerId,on:tg(e)}),true);
    addEventListener('pointermove',e=>{const n=performance.now();if(e.buttons&&n-mv>100){mv=n;this.event('p-move',{x:Math.round(e.clientX),y:Math.round(e.clientY),id:e.pointerId});}},true);
    addEventListener('wheel',e=>this.event('wheel',{dy:Math.round(e.deltaY),x:Math.round(e.clientX),y:Math.round(e.clientY)}),true);
    for(const ty of ['keydown','keyup'])addEventListener(ty,e=>{if(e.repeat)return;this.event(ty,{key:e.key});if(ty==='keydown'&&e.key==='F9'){e.preventDefault();this.open();}},true);
    const b=document.createElement('button');b.id='bugBtn';b.title='Something is wrong? Save a bug report';b.setAttribute('aria-label','Report a problem');b.textContent='🐞';b.onclick=e=>{e.stopPropagation();this.open();};document.body.appendChild(b);this.btn=b;},
  /* every frame of normal play: controller changes, and once a second where the camera and what you drive are */
  poll(){if(!this.inited)this.init();if(this.btn){const want=+P.bugBtn!==0;if(this.btn.hidden===want)this.btn.hidden=!want;}
    const g=typeof Pad!=='undefined'?Pad.vp:null;if(g){const s=g.buttons.map(x=>(typeof x==='object'?(x.pressed||x.value>0.5):x>0.5)?1:0).join('')+'|'+g.axes.map(a=>Math.round(a*4)).join(',');if(s!==this.padPrev){this.padPrev=s;this.event('pad',{s});}}
    const now=performance.now();if(now-this.stT<1000)return;this.stT=now;this.states.push(this.state());if(this.states.length>60)this.states.shift();},
  state(){const r=v=>v==null?null:Array.isArray(v)?v.map(q=>+(+q).toFixed(2)):+(+v).toFixed(2),o={t:Math.round(performance.now()),game:r(App.time),cam:{mode:Cam.mode,pos:r(Cam.pos),target:r(Cam.target),yaw:r(Cam.yaw),pitch:r(Cam.pitch),dist:r(Cam.dist)}};
    if(RoadVeh.drv){const b=RoadVeh.drv;o.road={name:b.name,type:b.type,x:r(b.x),z:r(b.z),rot:r(b.rot),v:r(b.mv),cam:RoadVeh.cam,rail:b.rail&&b.rail.on?{pos:b.rail.pos}:null};}
    if(Plane.on&&Plane.st)o.plane={kind:Plane.kind,cam:Plane.cam,p:r(Plane.st.p),v:r(Plane.st.v),q:r(Plane.st.q),crashed:!!Plane.crashed};
    if(typeof Fish!=='undefined'&&Fish.drv)o.boat={x:r(Fish.drv.x),z:r(Fish.drv.z),hd:r(Fish.drv.hd),cam:Fish.cam};
    if(Mine.on&&Mine.dr)o.mine={key:Mine.key,view:Mine.view,x:r(Mine.dr.x),y:r(Mine.dr.y),z:r(Mine.dr.z),h:r(Mine.dr.h),pitch:r(Mine.dr.pitch)};
    if(Trains.sel!=null&&Trains.list[Trains.sel])o.train=Trains.list[Trains.sel].name;if(Build.active)o.build=true;if(MapView.on)o.map=true;return o;},
  /* what is open on the screen: the visible panels and their text (the screenshot holds only the 3D view) */
  screen(){const out=[];for(const e of document.body.children){if(e.id==='gl'||e.tagName==='SCRIPT'||!e.getClientRects().length)continue;const cs=getComputedStyle(e);if(cs.display==='none'||cs.visibility==='hidden')continue;
      const t=(e.innerText||'').replace(/\s+/g,' ').trim();if(!t&&!e.id)continue;out.push({id:e.id||'',cls:(e.className||'').toString().slice(0,40),text:t.slice(0,300)});}return out;},
  device(){let gpu='';try{const x=gl.getExtension('WEBGL_debug_renderer_info');gpu=x?gl.getParameter(x.UNMASKED_RENDERER_WEBGL):gl.getParameter(gl.RENDERER);}catch(e){/* */}
    return{ua:navigator.userAgent,screen:[innerWidth,innerHeight],dpr:devicePixelRatio,canvas:[gl.canvas.width,gl.canvas.height],gpu,touch:IS_TOUCH};},
  /* the report: rendered now (the canvas keeps the picture until this task ends), then the dialog */
  open(){if(this.dlg&&!this.dlg.hidden)return;let shot='';try{Sim.render();shot=gl.canvas.toDataURL('image/jpeg',0.85);}catch(e){Log.warn('bug report: no screenshot: '+e);}
    let save=null;try{save=snapshot();}catch(e){Log.warn('bug report: no save: '+e);}
    const pf=App.perf||{},rep={app:'Trein bug report',version:VERSION,when:new Date().toISOString(),device:this.device(),params:{...P},state:this.state(),states:this.states.slice(),inputs:this.inp.slice(),
      screen:this.screen(),findings:QA.list(),log:Log.lines.slice(-250),perf:{frames:(pf.fr||[]).slice(-120).map(v=>Math.round(v)),cpu:pf.cpu,draws:Stats.draws,tris:Stats.tris},save,shot,note:'',marked:''};
    this.rep=rep;this.dialog(shot);},
  dialog(shot){let d=this.dlg;if(!d){d=this.dlg=document.createElement('div');d.id='bugDlg';d.innerHTML=`<div class="bd-box"><div class="bd-h"><b>🐞 Report a problem</b><button data-a="x" aria-label="Close">✕</button></div>
      <div class="bd-img"><img alt="screenshot"><canvas></canvas></div><div class="bd-hint">Draw on the picture to circle the problem (optional).</div>
      <textarea placeholder="What is wrong? (optional, a few words is enough)"></textarea>
      <div class="bd-b"><button data-a="clear">Clear drawing</button><button data-a="share" class="go">Share</button><button data-a="save" class="go">Save file</button></div><div class="bd-info"></div></div>`;document.body.appendChild(d);
      d.addEventListener('click',e=>{const b=e.target.closest('button');if(!b)return;const a=b.dataset.a;if(a==='x')d.hidden=true;else if(a==='clear')this.clearInk();else if(a==='save')this.save(false);else if(a==='share')this.save(true);});
      const cv=d.querySelector('canvas');let draw=false,last=null;const pt=e=>{const r=cv.getBoundingClientRect();return[(e.clientX-r.left)*cv.width/r.width,(e.clientY-r.top)*cv.height/r.height];};
      cv.onpointerdown=e=>{draw=true;last=pt(e);cv.setPointerCapture(e.pointerId);e.preventDefault();};cv.onpointermove=e=>{if(!draw)return;const p=pt(e),c=cv.getContext('2d');c.strokeStyle='#ff2a2a';c.lineWidth=Math.max(4,cv.width/160);c.lineCap='round';c.beginPath();c.moveTo(last[0],last[1]);c.lineTo(p[0],p[1]);c.stroke();last=p;this.inked=true;};
      cv.onpointerup=cv.onpointercancel=()=>{draw=false;};}
    const img=d.querySelector('img'),cv=d.querySelector('canvas');img.src=shot||'';img.onload=()=>{cv.width=img.naturalWidth||640;cv.height=img.naturalHeight||360;this.clearInk();};d.querySelector('textarea').value='';this.inked=false;
    d.querySelector('.bd-info').textContent=`Saved with it: the screenshot, your save, where you are, your last ${Math.round((this.inp.length?(this.inp[this.inp.length-1].t-this.inp[0].t):0)/1000)} s of input, the log and ${QA.F.size} self-check finding${QA.F.size===1?'':'s'}.`;
    d.hidden=false;navigator.share||(d.querySelector('[data-a=share]').hidden=true);},
  clearInk(){const cv=this.dlg&&this.dlg.querySelector('canvas');if(cv)cv.getContext('2d').clearRect(0,0,cv.width,cv.height);this.inked=false;},
  async save(share){const d=this.dlg,rep=this.rep;rep.note=d.querySelector('textarea').value.trim();
    if(this.inked){try{const img=d.querySelector('img'),ink=d.querySelector('canvas'),c=document.createElement('canvas');c.width=ink.width;c.height=ink.height;const x=c.getContext('2d');x.drawImage(img,0,0,c.width,c.height);x.drawImage(ink,0,0);rep.marked=c.toDataURL('image/jpeg',0.85);}catch(e){Log.warn('bug report: drawing not saved: '+e);}}
    const st=new Date(),pad=n=>String(n).padStart(2,'0'),name=`trein-bug-${st.getFullYear()}${pad(st.getMonth()+1)}${pad(st.getDate())}-${pad(st.getHours())}${pad(st.getMinutes())}.json`,blob=new Blob([JSON.stringify(rep)],{type:'application/json'});
    if(share&&navigator.canShare){const f=new File([blob],name,{type:'application/json'});if(navigator.canShare({files:[f]})){try{await navigator.share({files:[f],title:'Trein bug report'});d.hidden=true;UI.toast('Bug report shared');return;}catch(e){if(e&&e.name==='AbortError')return;}}}
    const a=document.createElement('a');a.href=URL.createObjectURL(blob);a.download=name;document.body.appendChild(a);a.click();setTimeout(()=>{URL.revokeObjectURL(a.href);a.remove();},2000);d.hidden=true;
    UI.toast(`Bug report saved as ${name}: send that file to Claude`);Log.info(`bug report saved (${(blob.size/1024).toFixed(0)} kB): ${rep.note||'(no note)'}`);}};
