// js/nativecheck.js — "Would Godot help?" (4.66.0). Measures on this device where the time goes, in the fixed benchmark world, and
// estimates what a native version (Godot: Vulkan, compiled code, several cores) could gain for the same picture:
//   1. a camera flight through the benchmark places in the live game: frame times, CPU time split into game parts, stutters and their cause
//   2. per view: the CPU time to issue a frame (JavaScript + WebGL calls) and the GPU-paced frame time (fences), at 100/75/50 % render size
//      (pixel cost vs fixed cost)
//   3. the browser's cost per draw call (thousands of tiny draws), which native Vulkan does several times cheaper
//   4. the GPU's raw speed in this browser (arithmetic, fill rate): native gets about the same; useful to compare devices
//   5. JavaScript speed: building the world, the simulation per game second
//   6. (full) 4 minutes of play: does the phone slow down when warm?
// The result is a summary in plain words with the numbers, a Copy button and a file to send (share sheet on the phone).
// The estimates use assumptions written in the report (native code 1.5–3× faster than JavaScript, 0.5–2 µs per draw call).
const NativeCheck={busy:false,stop:false,res:null,rec:null,
  // game parts timed during the flight: [object, method, name]; only those that exist are wrapped
  PARTS:()=>[[Trains,'update','trains'],[Life,'update','villages, people, animals'],[Weather,'update','weather'],[Tiles,'update','loading ground detail'],
    [Grass,'update','tall grass'],[RoadVeh,'update','road vehicles'],[Sky,'refresh','sky'],[Goods,'tick','goods'],
    [R,'updateVegLists','tree lists'],[R,'drawKit','drawing buildings'],[R,'drawTerrain','drawing ground'],[R,'drawVeg','drawing trees'],[R,'drawTrack','drawing track'],
    [R,'buildKitMeshes','building house meshes'],[R,'refreshGround','rebuilding ground']],
  css(){if($('#ncCss'))return;const s=document.createElement('style');s.id='ncCss';s.textContent=`
#ncBox{position:fixed;left:8px;right:8px;top:calc(env(safe-area-inset-top,0px) + 54px);z-index:9000;background:rgba(18,24,22,.93);color:#eee;border-radius:12px;padding:10px 12px;font:13px/1.35 system-ui,sans-serif;box-shadow:0 4px 18px rgba(0,0,0,.4);max-height:calc(100vh - 140px);display:flex;flex-direction:column}
#ncBox h3{margin:0 0 4px;font-size:15px}#ncBox .bar{height:6px;background:#333;border-radius:3px;margin:6px 0}#ncBox .bar i{display:block;height:100%;background:#e8b04a;border-radius:3px;width:0}
#ncBox pre{white-space:pre-wrap;font:11px/1.35 ui-monospace,monospace;overflow:auto;margin:6px 0;flex:1;min-height:0}#ncBox .row{display:flex;gap:6px;flex-wrap:wrap}
#ncBox button{background:#2d3a35;color:#eee;border:0;border-radius:8px;padding:8px 12px;font:inherit}#ncBox button.pri{background:#e8b04a;color:#222}`;document.head.appendChild(s);},
  box(){this.css();let b=$('#ncBox');if(!b){b=document.createElement('div');b.id='ncBox';b.dataset.over='1';document.body.appendChild(b);}b.hidden=false;return b;},
  show(step,frac){const b=this.box();b.innerHTML=`<h3>Would Godot help? · ${this.mode==='full'?'full':'quick'} check</h3><div>${step}</div><div class="bar"><i style="width:${Math.round((frac||0)*100)}%"></i></div><div style="opacity:.75;font-size:12px">Keep the screen on and the game in front. Don't touch the screen.</div><div class="row" style="margin-top:6px"><button data-a="stop">Stop</button></div>`;
    b.querySelector('[data-a=stop]').onclick=()=>{this.stop=true;};},
  wait(ms){return new Promise(r=>setTimeout(r,ms));},
  med(a){if(!a.length)return 0;const s=a.slice().sort((x,y)=>x-y);return s[s.length>>1];},
  pct(a,p){if(!a.length)return 0;const s=a.slice().sort((x,y)=>x-y);return s[Math.min(s.length-1,Math.floor(s.length*p))];},
  // ---- wrapping: every frame of the live loop gets {dt, cpu, sim, draw, parts}
  hook(){const self=this,undo=[];this.undo=undo;let cur=null,last=0;
    const wrap=(o,k,name)=>{const f=o&&o[k];if(typeof f!=='function')return;o[k]=function(...a){const t=performance.now();try{return f.apply(this,a);}finally{if(cur)cur.parts[name]=(cur.parts[name]||0)+performance.now()-t;}};undo.push(()=>{o[k]=f;});};
    for(const [o,k,name] of this.PARTS())wrap(o,k,name);
    const S0=window.simStep,F0=R.frame;
    window.simStep=function(dt,sdt,real){if(!real)return S0(dt,sdt,real);const t=performance.now();
      if(cur&&self.rec)self.rec.push(cur);cur={dt:last?t-last:0,t0:t,sim:0,draw:0,parts:{}};last=t;
      if(self.ctl)try{self.ctl(dt);}catch(e){Log.warn('godot check: '+e);}
      S0(dt,sdt,real);cur.sim=performance.now()-t;};
    R.frame=function(...a){const t=performance.now();try{return F0.apply(this,a);}finally{if(cur){cur.draw+=performance.now()-t;cur.cpu=performance.now()-cur.t0;}}};
    undo.push(()=>{window.simStep=S0;R.frame=F0;});},
  unhook(){for(const f of (this.undo||[]).reverse())try{f();}catch(e){}this.undo=null;this.ctl=null;},
  // ---- 1. live flight: each place for `sec` seconds, the camera turning slowly so new things come into view
  async fly(places,sec,frac0,frac1){const out=[];
    for(let i=0;i<places.length&&!this.stop;i++){const pl=places[i];Bench.go(pl);Bench.syncCam();this.rec=[];
      this.ctl=dt=>{Cam.yaw+=Math.min(dt,0.1)*0.22;};this.show(`1/5 Flying through the world: ${pl.name} (${i+1}/${places.length})`,frac0+(frac1-frac0)*i/places.length);
      await this.wait(sec*1000);const fr=this.rec.slice(1);this.rec=null;this.ctl=null;out.push({place:pl.name,frames:fr});}
    return out;},
  // ---- 2. one view held still: CPU time to issue a frame, and the GPU-paced frame time
  async view(pl,scales){Bench.go(pl);Bench.syncCam();const keep=P.renderScale,r={place:pl.name};
    try{for(const sc of scales){P.renderScale=sc;resizeCanvas();R.ensureTargets(R.rtW||gl.canvas.width,R.rtH||gl.canvas.height);
        for(let k=0;k<3;k++)R.frame(Cam,App.time);await R.benchFence();
        const cpu=[];for(let k=0;k<5;k++){const t=performance.now();R.frame(Cam,App.time);cpu.push(performance.now()-t);await R.benchFence();}
        const gp=[];for(let k=0;k<2;k++)gp.push(await R.benchThroughput(App.time,8));
        r['s'+sc]={cpu:this.med(cpu),frame:Math.min(...gp),w:R.tw,h:R.th,draws:Stats.draws,tris:Stats.tris};}
    }finally{P.renderScale=keep;resizeCanvas();R.ensureTargets(R.rtW||gl.canvas.width,R.rtH||gl.canvas.height);}
    return r;},
  // ---- 3 + 4. small WebGL tests in an offscreen target: draw-call cost, arithmetic, fill rate
  async micro(){const g=gl,res={};const sh=(t,s)=>{const o=g.createShader(t);g.shaderSource(o,s);g.compileShader(o);if(!g.getShaderParameter(o,g.COMPILE_STATUS))throw new Error(g.getShaderInfoLog(o));return o;};
    const prog=(vs,fs)=>{const p=g.createProgram();g.attachShader(p,sh(g.VERTEX_SHADER,vs));g.attachShader(p,sh(g.FRAGMENT_SHADER,fs));g.linkProgram(p);if(!g.getProgramParameter(p,g.LINK_STATUS))throw new Error(g.getProgramInfoLog(p));return p;};
    const keep={fb:g.getParameter(g.FRAMEBUFFER_BINDING),vp:g.getParameter(g.VIEWPORT),prog:g.getParameter(g.CURRENT_PROGRAM),vao:g.getParameter(g.VERTEX_ARRAY_BINDING),en:{}};
    for(const c of [g.CULL_FACE,g.DEPTH_TEST,g.BLEND,g.SCISSOR_TEST,g.STENCIL_TEST])keep.en[c]=g.isEnabled(c);const cm=g.getParameter(g.COLOR_WRITEMASK);
    const tex=g.createTexture(),fb=g.createFramebuffer(),made=[],bufs=[];
    const target=n=>{g.bindTexture(g.TEXTURE_2D,tex);g.texImage2D(g.TEXTURE_2D,0,g.RGBA8,n,n,0,g.RGBA,g.UNSIGNED_BYTE,null);g.bindFramebuffer(g.FRAMEBUFFER,fb);g.framebufferTexture2D(g.FRAMEBUFFER,g.COLOR_ATTACHMENT0,g.TEXTURE_2D,tex,0);g.viewport(0,0,n,n);};
    const vao=(pts)=>{const v=g.createVertexArray(),b=g.createBuffer();g.bindVertexArray(v);g.bindBuffer(g.ARRAY_BUFFER,b);g.bufferData(g.ARRAY_BUFFER,new Float32Array(pts),g.STATIC_DRAW);g.enableVertexAttribArray(0);g.vertexAttribPointer(0,2,g.FLOAT,false,0,0);bufs.push(b);made.push(v);return v;};
    try{for(const c of [g.CULL_FACE,g.DEPTH_TEST,g.BLEND,g.SCISSOR_TEST,g.STENCIL_TEST])g.disable(c);g.colorMask(true,true,true,true);
      const VS='#version 300 es\nlayout(location=0) in vec2 p;uniform vec4 o;void main(){gl_Position=vec4(p*0.02+o.xy,0.,1.);}';
      const FS='#version 300 es\nprecision mediump float;uniform highp vec4 o;out vec4 c;void main(){c=vec4(o.zw,.5,1.);}';
      const p1=prog(VS,FS),p2=prog(VS,FS.replace('.5,1.','.25,1.')),u1=g.getUniformLocation(p1,'o'),u2=g.getUniformLocation(p2,'o'),v1=vao([0,0,1,0,0,1]),v2=vao([0,0,1,1,0,1]);
      target(256);const N=2000;
      const draws=async swap=>{const js=[],all=[];for(let r=0;r<5;r++){await R.benchFence();const t=performance.now();g.useProgram(p1);g.bindVertexArray(v1);
          for(let i=0;i<N;i++){if(swap&&(i&1)){g.useProgram(i&2?p1:p2);g.bindVertexArray(i&2?v1:v2);}g.uniform4f(swap&&(i&1)&&!(i&2)?u2:u1,((i*37)%97)/48-1,((i*61)%89)/44-1,i/N,0.5);g.drawArrays(g.TRIANGLES,0,3);}
          const t1=performance.now();await R.benchFence();js.push(t1-t);all.push(performance.now()-t);}return{js:this.med(js)*1000/N,all:this.med(all)*1000/N};};
      res.draw=await draws(false);res.drawSwap=await draws(true);if(this.stop)return res;
      // arithmetic: a full-screen triangle, each pixel runs n steps of a vec4 multiply-add (8 floating-point operations each)
      const pa=prog('#version 300 es\nlayout(location=0) in vec2 p;void main(){gl_Position=vec4(p,0.,1.);}',
        '#version 300 es\nprecision highp float;uniform int n;uniform vec4 k;out vec4 c;void main(){vec4 a=vec4(gl_FragCoord.xy*1e-3,k.z,1.);for(int i=0;i<n;i++){a=a*k.x+k.y;}c=a;}'),
        vf=vao([-1,-1,3,-1,-1,3]);target(512);g.useProgram(pa);g.bindVertexArray(vf);g.uniform1i(g.getUniformLocation(pa,'n'),512);g.uniform4f(g.getUniformLocation(pa,'k'),0.999,0.001,0.5,0);
      const timeDraws=async(K)=>{g.drawArrays(g.TRIANGLES,0,3);await R.benchFence();let best=1e9;for(let r=0;r<3;r++){const t=performance.now();for(let i=0;i<K;i++)g.drawArrays(g.TRIANGLES,0,3);await R.benchFence();best=Math.min(best,performance.now()-t);}return best;};
      const ta=await timeDraws(6);res.gflops=512*512*512*8*6/(ta/1000)/1e9;if(this.stop)return res;
      // fill rate: full-screen triangles with blending into a 1024² target
      const pf=prog('#version 300 es\nlayout(location=0) in vec2 p;void main(){gl_Position=vec4(p,0.,1.);}','#version 300 es\nprecision mediump float;out vec4 c;void main(){c=vec4(.1,.2,.3,.1);}');
      target(1024);g.useProgram(pf);g.enable(g.BLEND);g.blendFunc(g.SRC_ALPHA,g.ONE_MINUS_SRC_ALPHA);const tf=await timeDraws(24);g.disable(g.BLEND);res.gpix=1024*1024*24/(tf/1000)/1e9;
      for(const p of [p1,p2,pa,pf])g.deleteProgram(p);
    }finally{g.bindFramebuffer(g.FRAMEBUFFER,keep.fb);g.viewport(...keep.vp);g.useProgram(keep.prog);g.bindVertexArray(keep.vao);g.colorMask(...cm);
      for(const c in keep.en)(keep.en[c]?g.enable:g.disable).call(g,+c);g.deleteFramebuffer(fb);g.deleteTexture(tex);for(const v of made)g.deleteVertexArray(v);for(const b of bufs)g.deleteBuffer(b);}
    return res;},
  // ---- 5. the simulation alone: benchmark steps (1/30 s of game time each)
  simCost(){const n=150,t=performance.now();for(let i=0;i<n;i++)Bench.step1();return(performance.now()-t)/n*30;/* ms per game second */},
  shot(){try{Sim.render();const c=document.createElement('canvas'),s=Math.min(1,480/gl.canvas.width);c.width=Math.round(gl.canvas.width*s);c.height=Math.round(gl.canvas.height*s);c.getContext('2d').drawImage(gl.canvas,0,0,c.width,c.height);return c.toDataURL('image/jpeg',0.75);}catch(e){return null;}},
  // ---- the whole run
  async run(mode,opt){opt=opt||{};if(this.busy||App.busy||Bench.busy)return;
    if(!opt.auto&&!confirm(`Would Godot help? This ${mode==='full'?'full check takes about 6–8 minutes (with 4 minutes of play to see if the phone slows down when warm)':'quick check takes about 2–3 minutes'}.\n\nIt opens the benchmark world (your game is kept aside; press Exit there to go back), flies through it and measures. Keep the screen on and don't touch it. Ready?`))return;
    this.busy=true;this.stop=false;this.mode=mode;$('#panel').classList.remove('open');let lock=null,res=null;const T0=performance.now();
    try{try{lock=await navigator.wakeLock.request('screen');}catch(e){}
      const bat=async()=>{try{const b=await navigator.getBattery();return{level:b.level,charging:b.charging};}catch(e){return null;}};
      res={kind:'trein-perf',mode,version:VERSION.split(' ')[0],when:new Date().toISOString(),device:{ua:navigator.userAgent,cores:navigator.hardwareConcurrency||0,mem:navigator.deviceMemory||0,
        screen:[innerWidth,innerHeight],dpr:devicePixelRatio||1,gpu:(()=>{try{const e=gl.getExtension('WEBGL_debug_renderer_info');return e?gl.getParameter(e.UNMASKED_RENDERER_WEBGL):'';}catch(e){return'';}})()},battery0:await bat(),shots:{}};
      // the benchmark world, built afresh and timed (JavaScript speed: world generation)
      this.show('Building the benchmark world (timed)',0.02);const G0=App.generate;let gen=0;App.generate=async function(...a){const t=performance.now();try{return await G0.apply(this,a);}finally{gen+=performance.now()-t;}};
      const tb=performance.now();try{if(Bench.on)await Bench.restart();else await Bench.enter(true);}finally{App.generate=G0;}
      if(!Bench.on)throw new Error('the benchmark world did not open');res.world={generate:gen,total:performance.now()-tb};
      res.settings=['preset','renderScale','maxDpr','msaa','shadowRes','kitLod','vegBudget','treeDist','terrainLod','bloom','bokeh','fxUpscale','frameCap','autoRes'].map(k=>k+'='+P[k]).join(' ');
      const places=Bench.places,full=mode==='full';await this.wait(1500);
      this.hook();
      res.flight=await this.fly((full?places:places.filter((p,i)=>i%2===0).slice(0,6)).slice(0,opt.places||99),opt.flySec||(full?8:5),0.05,full?0.35:0.55);
      this.unhook();if(this.stop)throw new Error('stopped');
      // the held views (the loop paused, so only our frames run)
      App.hold=true;const pick=['Grand station','Village from above','Landscape (wide)','Platform with people','Lake shore'].map(n=>places.find(p=>p.name===n)).filter(Boolean).slice(0,opt.views||(full?5:3));
      res.views=[];for(let i=0;i<pick.length&&!this.stop;i++){this.show(`2/5 Measuring views: ${pick[i].name}`,(full?0.36:0.56)+0.2*i/pick.length);const v=await this.view(pick[i],i<2||full?[1,0.75,0.5]:[1]);res.views.push(v);if(i<2)res.shots[pick[i].name]=this.shot();}
      if(this.stop)throw new Error('stopped');
      this.show('3/5 + 4/5 Draw calls and raw GPU speed',full?0.58:0.8);res.micro=await this.micro();
      this.show('5/5 Simulation speed',full?0.62:0.9);await this.wait(50);res.simMsPerGameSec=this.simCost();
      /* the same three CPU tasks as the native app (js/cputasks.js = native/CpuTasks.cs, equal checksums) */this.show('5/5 CPU tasks: terrain, routes, walkers (the screen stops for a few seconds)',full?0.63:0.93);await this.wait(50);res.cpu=opt.cpuRuns===0?null:CpuTasks.run(opt.cpuRuns||3);App.hold=false;
      // 6. heat: 4 minutes of play at the wide landscape, the camera turning; fps per 10 s
      if(full&&!this.stop){const pl=places.find(p=>p.name==='Landscape (wide)')||places[0];this.hook();Bench.go(pl);Bench.syncCam();res.heat=[];const secs=opt.heatSec||240;
        for(let s=0;s<secs&&!this.stop;s+=10){this.rec=[];this.ctl=dt=>{Cam.yaw+=Math.min(dt,0.1)*0.05;};this.show(`6/6 Heat test: playing for ${Math.round(secs/60)} minutes (${Math.round(s/10)+1}/${Math.ceil(secs/10)})`,0.64+0.35*s/secs);
          const t0=performance.now();await this.wait(10000);const n=this.rec.length;this.rec=null;res.heat.push(n/((performance.now()-t0)/1000));}/* frames counted in the window */
        this.unhook();}
      res.battery1=await bat();res.seconds=(performance.now()-T0)/1000;res.memMB=performance.memory?Math.round(performance.memory.usedJSHeapSize/1e6):null;
      res.report=this.report(res);this.res=res;Log.info('godot check:\n'+res.report);this.done(res);
    }catch(e){this.unhook();App.hold=false;if(e.message!=='stopped')Log.err('godot check failed: '+(e.stack||e));this.box().innerHTML=`<h3>Would Godot help?</h3><div>${e.message==='stopped'?'Stopped.':'The check failed: '+e.message}</div><div class="row" style="margin-top:8px"><button data-a="close">Close</button></div>`;$('#ncBox [data-a=close]').onclick=()=>{$('#ncBox').hidden=true;};}
    finally{this.unhook();App.hold=false;this.busy=false;this.rec=null;try{if(lock)lock.release();}catch(e){}}
    return res;},
  // ---- the summary: what limits each view, what a native version could gain, stutters and their cause
  report(r){const L=[],f1=x=>(+x).toFixed(1),f0=x=>(+x).toFixed(0),fps=ms=>{const v=1000/Math.max(ms,0.01);return v<10?v.toFixed(1):v.toFixed(0);},D=r.device;
    const frames=r.flight.flatMap(p=>p.frames),dts=frames.map(f=>f.dt).filter(x=>x>0),simMed=this.med(frames.map(f=>f.sim)),cpuMed=this.med(frames.map(f=>f.cpu||f.sim));
    const nat={js:[1.5,3],draw:[0.5,2]};/* assumptions: native code vs JavaScript; µs per draw call with Vulkan */
    const brUs=r.micro&&r.micro.draw?Math.max(r.micro.draw.js,r.micro.draw.all*0.5):5;
    // per view: now = max(CPU, GPU-paced); native = max(native CPU, GPU work); GPU work at least the pixel part, at most the GPU-paced time
    const vs=r.views.map(v=>{const a=v.s1,h=v['s0.5'];const cpu=simMed+a.cpu,now=Math.max(cpu,a.frame);
      let pix=null,fixed=null;if(h&&a.frame>h.frame){pix=(a.frame-h.frame)/0.75;fixed=a.frame-pix;}
      const drawUs=a.draws*brUs/1000,jsDraw=Math.max(0,a.cpu-drawUs);
      const cpuLo=simMed/nat.js[1]+jsDraw/nat.js[1]+a.draws*nat.draw[0]/1000,cpuHi=simMed/nat.js[0]+jsDraw/nat.js[0]+a.draws*nat.draw[1]/1000;
      const gpuLo=a.frame>cpu*1.15?a.frame*0.8:(pix!=null?pix*0.8:0),/* GPU-bound: the same GPU work natively (80–100%); else at least the pixel part */gpuHi=a.frame>cpu*1.15?a.frame:Math.max(gpuLo,a.frame);
      const natLo=Math.max(cpuLo,gpuLo,1),natHi=Math.max(cpuHi,gpuHi,1);
      const lim=a.frame>cpu*1.15?'GPU':cpu>a.frame*0.85?'CPU':'both';return{v,a,h,cpu,now,pix,fixed,lim,natLo,natHi};});
    const gLo=this.med(vs.map(x=>x.now/x.natHi)),gHi=this.med(vs.map(x=>x.now/x.natLo)),nowMs=this.med(vs.map(x=>x.now));
    // stutters: frames over 50 ms in the flight, each blamed on the game part that took most of it
    const GP='GPU or browser (the game\'s own work was short)',long=frames.filter(f=>f.dt>50),cause={};for(const f of long){let best=GP,bm=0;for(const [k,ms] of Object.entries(f.parts))if(ms>bm){bm=ms;best=k;}if(bm<f.dt*0.3)best=(f.cpu||f.sim)>f.dt*0.5?'other game work on the main thread':GP;cause[best]=(cause[best]||0)+1;}
    const causes=Object.entries(cause).sort((a,b)=>b[1]-a[1]);const threadable=new Set(['loading ground detail','building house meshes','rebuilding ground','villages, people, animals','tree lists']);
    if(!vs.length)return'No views were measured.';const lims={};for(const x of vs)lims[x.lim]=(lims[x.lim]||0)+1;const mainLim=Object.entries(lims).sort((a,b)=>b[1]-a[1])[0][0];
    L.push(`Godot check (${r.mode}) · Trein ${r.version} · ${D.gpu||'GPU ?'} · ${D.cores} cores${D.mem?' · '+D.mem+' GB':''} · screen ${D.screen.join('×')} @${f1(D.dpr)}`);
    L.push('','VERDICT');
    L.push(`- What limits the game here: ${mainLim==='GPU'?'the GPU (drawing pixels and shapes)':mainLim==='CPU'?'the CPU (JavaScript and the browser preparing each frame)':'CPU and GPU about equally'} in ${lims[mainLim]} of ${vs.length} views.`);
    L.push(`- The same picture as a native (Godot) version: about ${f1(gLo)}–${f1(gHi)}× as fast in the measured views (now ${fps(nowMs)} fps possible → about ${fps(nowMs/gLo)}–${fps(nowMs/gHi)} fps).`);
    L.push(`- Stutters in the flight: ${long.length} frames over 50 ms (${f1(long.length/Math.max(1,dts.reduce((a,b)=>a+b,0)/1000)*60)} per minute)${causes.length?', mostly: '+causes.slice(0,3).map(([k,n])=>`${k} (${n})`).join(', '):''}.`);
    const thr=long.filter(f=>{let b='',m=0;for(const [k,ms] of Object.entries(f.parts))if(ms>m){m=ms;b=k;}return m>=f.dt*0.3&&threadable.has(b);}).length;
    if(long.length&&!thr)L.push('  None of them come from building or loading work that a native version could move to another CPU core: they come from a slow GPU frame, the browser, or game work on the main thread.');
    else if(long.length)L.push(`  ${thr} of them come from building or loading work that a native version can do on another CPU core, so they would mostly disappear${thr<long.length?`; the other ${long.length-thr} come from a slow GPU frame, the browser, or game work that stays on the main thread`:''}.`);
    const g=gHi<1.3?'little':gLo>1.8?'a lot':'a moderate amount';
    L.push(`- In short: for speed of this picture, Godot would gain ${g}${gHi<1.3?' (the GPU work stays the same natively)':''}. ${thr>=5&&thr>=long.length/2?'It would help most against stutters. ':''}Better lighting costs GPU time in either version; natively there are more ways to do it cheaply (compute shaders, background threads).`);
    L.push('','THE GAME, FLYING THROUGH THE WORLD (live)');
    L.push(`frames: median ${f1(this.med(dts))} ms (${fps(this.med(dts))} fps), 95% under ${f1(this.pct(dts,0.95))} ms, worst ${f0(Math.max(0,...dts))} ms · CPU per frame median ${f1(cpuMed)} ms (simulation and game ${f1(simMed)} ms)`);
    for(const p of r.flight){const d=p.frames.map(f=>f.dt).filter(x=>x>0);L.push(`  ${p.place.padEnd(22)} ${fps(this.med(d)||1e9).padStart(4)} fps  worst ${f0(Math.max(0,...d)).padStart(4)} ms  cpu ${f1(this.med(p.frames.map(f=>f.cpu||0)))} ms`);}
    const tot={};for(const f of frames)for(const [k,ms] of Object.entries(f.parts))tot[k]=(tot[k]||0)+ms;const n=Math.max(1,frames.length);
    L.push('CPU per frame by game part (average):');for(const [k,ms] of Object.entries(tot).sort((a,b)=>b[1]-a[1]).slice(0,9))L.push(`  ${k.padEnd(28)} ${f1(ms/n).padStart(6)} ms`);
    L.push('','VIEWS HELD STILL (CPU = JavaScript + WebGL calls for one frame; frame = paced by the GPU; at 100 / 75 / 50 % render size)');
    for(const x of vs){const v=x.v,s=k=>v[k]?`${f1(v[k].frame)}`:'-';L.push(`  ${v.place.padEnd(20)} ${x.a.w}×${x.a.h}  CPU ${f1(x.a.cpu)} ms  frame ${s('s1')} / ${s('s0.75')} / ${s('s0.5')} ms  ${x.a.draws} draws ${(x.a.tris/1e6).toFixed(2)}M tris → ${x.lim}${x.pix!=null?` · pixels ${f0(100*x.pix/x.a.frame)}% of the frame`:''} · native ≈ ${f1(x.natLo)}–${f1(x.natHi)} ms`);}
    if(r.micro){const m=r.micro;L.push('','BROWSER AND GPU');
      if(m.draw)L.push(`draw call: ${f1(m.draw.js)} µs of JavaScript each, ${f1(m.draw.all)} µs until the GPU is done · with program/shape changes ${f1(m.drawSwap.js)} / ${f1(m.drawSwap.all)} µs (native Vulkan: about ${nat.draw[0]}–${nat.draw[1]} µs)`);
      if(m.gflops)L.push(`GPU arithmetic: ${f0(m.gflops)} GFLOPS · fill rate with blending: ${f1(m.gpix)} Gpixels/s (a native version gets about the same; compare devices with these)`);}
    L.push('','JAVASCRIPT SPEED');
    L.push(`building the 4 km benchmark world: ${f1(r.world.generate/1000)} s (everything incl. settling: ${f1(r.world.total/1000)} s) · native, on several cores: roughly ${f1(r.world.generate/1000/(nat.js[1]*Math.min(4,Math.max(1,D.cores/2))))}–${f1(r.world.generate/1000/nat.js[0])} s`);
    if(r.cpu){L.push('CPU TASKS (the same code as the native app\'s check, in JavaScript; equal checksums = equal work)');for(const [k,v] of Object.entries(r.cpu))L.push(`  ${k.padEnd(8)} ${f1(v.ms).padStart(7)} ms   check ${v.check}`);}
    L.push(`simulation: ${f1(r.simMsPerGameSec)} ms per game second (${f1(r.simMsPerGameSec/10)}% of one core at 1×, ${f1(r.simMsPerGameSec*8/10)}% at 8× fast forward)`);
    if(r.heat&&r.heat.length){const h=r.heat,a=h.slice(0,3),b=h.slice(-3),av=x=>x.reduce((p,q)=>p+q,0)/x.length;L.push('','HEAT (fps per 10 s over the test)');L.push(h.map(f0).join(' '));
      L.push(`first 30 s ${f0(av(a))} fps → last 30 s ${f0(av(b))} fps (${f0(100*(av(b)/av(a)-1))}%)${av(b)<av(a)*0.85?': the phone slows down when warm; a native version heats it the same for the same work, so leave headroom (cap the frame rate)':''}`);}
    if(r.battery0&&r.battery1)L.push(`battery ${f0(r.battery0.level*100)}% → ${f0(r.battery1.level*100)}%${r.battery1.charging?' (charging)':''}`);
    L.push('','ASSUMPTIONS: native code 1.5–3× faster than JavaScript per core; 0.5–2 µs per draw call natively; GPU work for the same picture 80–100% of now. The GPU-paced frame times include the browser\'s own GPU process.');
    L.push(`settings: ${r.settings} · run ${f0(r.seconds)} s${r.memMB?` · JS memory ${r.memMB} MB`:''}`,D.ua);
    return L.join('\n');},
  done(r){const b=this.box();b.innerHTML=`<h3>Would Godot help? · result</h3><pre></pre><div class="row"><button class="pri" data-a="copy">Copy results</button><button data-a="save">Save file</button><button data-a="close">Close</button><button data-a="exit">Back to my game</button></div>`;
    b.querySelector('pre').textContent=r.report;b.querySelector('[data-a=copy]').onclick=async e=>{let ok=false;try{await navigator.clipboard.writeText(r.report);ok=true;}catch(x){}e.target.textContent=ok?'Copied ✓':'Copy failed: use Save file';};
    b.querySelector('[data-a=save]').onclick=()=>this.save(r);b.querySelector('[data-a=close]').onclick=()=>{b.hidden=true;};b.querySelector('[data-a=exit]').onclick=async()=>{b.hidden=true;await Bench.exit();};},
  async save(r){const st=new Date(),pad=n=>String(n).padStart(2,'0'),name=`trein-perf-${st.getFullYear()}${pad(st.getMonth()+1)}${pad(st.getDate())}-${pad(st.getHours())}${pad(st.getMinutes())}.json`;
    // the frames are kept compact: per frame [dt, cpu, sim, draw] and the biggest part
    const slim={...r,flight:r.flight.map(p=>({place:p.place,frames:p.frames.map(f=>{let b='',m=0;for(const [k,ms] of Object.entries(f.parts))if(ms>m){m=ms;b=k;}return[+f.dt.toFixed(1),+(f.cpu||0).toFixed(1),+f.sim.toFixed(1),+f.draw.toFixed(1),b,+m.toFixed(1)];})}))};
    const blob=new Blob([JSON.stringify(slim)],{type:'application/json'});
    if(navigator.canShare){const f=new File([blob],name,{type:'application/json'});if(navigator.canShare({files:[f]})){try{await navigator.share({files:[f],title:'Trein performance check'});UI.toast('Results shared');return;}catch(e){if(e&&e.name==='AbortError')return;}}}
    const a=document.createElement('a');a.href=URL.createObjectURL(blob);a.download=name;document.body.appendChild(a);a.click();setTimeout(()=>{URL.revokeObjectURL(a.href);a.remove();},2000);UI.toast(`Saved as ${name}: send that file to Claude`);}};
