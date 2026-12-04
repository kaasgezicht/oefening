#!/usr/bin/env node
'use strict';
// tools/export-bench-world.js — export the benchmark world (Settings → Experimental → benchmark world) for the native benchmark app
// (native/, Godot). Writes native/data/world.json (+ world.bin.gz, gzip): terrain heights, water levels, the track mesh, the sun and sky, and for
// every benchmark place the camera and exactly what the web version draws there: each instanced draw of buildings, trees, lamps and the
// like is recorded while the web version draws the place (mesh read back from the GPU buffer, instance list read back too), so the
// native app draws the same meshes, levels of detail and instances. Culling is switched off while recording (the native app culls itself).
// Usage: node tools/export-bench-world.js [outdir]   (takes a few minutes: the world is built in a software-rendered browser)
const { chromium } = require('playwright');const path=require('path'),fs=require('fs'),zlib=require('zlib');
const OUT=process.argv[2]||path.join(__dirname,'..','native','data');fs.mkdirSync(OUT,{recursive:true});
(async()=>{const b=await chromium.launch({args:['--use-gl=angle','--use-angle=swiftshader','--enable-unsafe-swiftshader']});
  const ctx=await b.newContext({viewport:{width:412,height:860}});
  await ctx.addInitScript(()=>{if(sessionStorage.getItem('ex'))return;sessionStorage.setItem('ex',1);localStorage.clear();
    localStorage.setItem('trein.save.v1',JSON.stringify({app:'Trein',saveVersion:2,build:'9',params:{worldSize:4096,seed:4242,worldFile:0,worldCache:0,autoRes:0,timeSpeed:0}}));});
  const p=await ctx.newPage();p.on('pageerror',e=>console.log('page error:',e.message));
  await p.goto('file://'+path.resolve(__dirname,'..','trein.html')+'?nomenu');
  await p.waitForFunction(()=>window.TREIN&&TREIN.App.T&&!TREIN.App.busy,null,{timeout:900000});
  console.log('game loaded; building the benchmark world');
  const meta=await p.evaluate(async()=>{await Bench.enter(true);App.hold=true;P.optCull=0;
    const T=App.T,N=T.N,g=gl;const parts=[];let off=0;const put=(arr)=>{const o=off;parts.push(arr);off+=arr.byteLength;return[o,arr.byteLength];};
    // ---- terrain and water
    const H=new Float32Array(T.H);const W=new Float32Array(N*N);for(let n=0;n<N*N;n++)W[n]=T.water[n*4+3]>0?T.water[n*4]:NaN;
    const world={N,cs:T.cs,size:N*T.cs,cells:R.cells,chunkW:R.cw,gridBase:R.gridBase,terrainLod:+P.terrainLod,heights:put(H),water:put(W),tKeys:Object.keys(T)};
    // ---- track: pos3 nrm3 uv2 mat1, indexed → plain triangles pos3 nrm3 mat1
    {const m=buildTrackMesh(Track.segs.filter(s=>!s.pend)),v=m.v,ix=m.i,o=new Float32Array(ix.length*7);for(let k=0;k<ix.length;k++){const a=ix[k]*9;o.set([v[a],v[a+1],v[a+2],v[a+3],v[a+4],v[a+5],v[a+8]],k*7);}world.track=put(o);world.trackTris=ix.length/3;}
    // ---- sun and sky as the web version has them at the benchmark time
    R.benchFrame(App.time);const A=R.A,a=x=>x?Array.from(x).map(v=>+(+v).toFixed(4)):null;
    const U=R.U;const sky={uSunDir:a(U.subarray(52,56)),uSunCol:a(U.subarray(56,60)),uSkyAmb:a(U.subarray(60,64)),uWx:a(U.subarray(84,88)),uSeason:a(U.subarray(92,96)),uLook:a(U.subarray(96,100)),uMisc:a(U.subarray(124,128)),key:a(A.key),keyC:a(A.keyC),skyA:a(A.skyA),gndA:a(A.gndA),zen:a(A.zen),hor:a(A.hor),fog:a(A.fog),fog2:a(A.fog2),day:A.day,timeOfDay:P.timeOfDay,season:P.season};
    // ---- recording the instanced draws of buildings and objects
    const meshes=new Map(),objVbo=R.objVbo,kitVbo=R.kitVbo;let pass=-1,kind=-1,skipped=0,rec=null;
    const D0=R.drawObj,K0=R.drawKit;R.drawObj=function(mk,kd,b2,ps,...r){const k=pass,k2=kind;pass=ps;kind=kd;try{return D0.call(this,mk,kd,b2,ps,...r);}finally{pass=k;kind=k2;}};R.drawKit=function(ps,...r){const k=pass;pass=ps;try{return K0.call(this,ps,...r);}finally{pass=k;}};
    const DI=g.drawArraysInstanced.bind(g);
    const meshOf=(vbo,first,count)=>{const key=(vbo===objVbo?'o':'k')+first+'_'+count;if(meshes.has(key))return key;const keep=g.getParameter(g.ARRAY_BUFFER_BINDING);g.bindBuffer(g.ARRAY_BUFFER,vbo);
      let out;
      if(vbo===objVbo){out=new Float32Array(count*10);g.getBufferSubData(g.ARRAY_BUFFER,first*40,out);}// pos3 nrm3 col3 mat
      else{/* kit: pos3 nrm3 col3 mat uv2 halfSize2 seed aux (the attributes the kit shader reads, unpacked) */out=new Float32Array(count*16);const u=new Uint8Array(count*32);g.getBufferSubData(g.ARRAY_BUFFER,first*32,u);const dv=new DataView(u.buffer);
        for(let i=0;i<count;i++){const q=i*32,o=i*16;out[o]=dv.getFloat32(q,true);out[o+1]=dv.getFloat32(q+4,true);out[o+2]=dv.getFloat32(q+8,true);
          for(let j=0;j<3;j++){out[o+3+j]=Math.max(-1,dv.getInt8(q+12+j)/127);out[o+6+j]=u[q+16+j]/255;}out[o+9]=u[q+19];
          out[o+10]=Math.max(-1,dv.getInt16(q+20,true)/32767);out[o+11]=Math.max(-1,dv.getInt16(q+22,true)/32767);out[o+12]=dv.getUint16(q+24,true)/65535*16;out[o+13]=dv.getUint16(q+26,true)/65535*16;out[o+14]=u[q+28]/255;out[o+15]=u[q+29]/255;}}
      g.bindBuffer(g.ARRAY_BUFFER,keep);meshes.set(key,{key,kind:vbo===objVbo?'obj':'kit',verts:count,data:out});return key;};
    g.drawArraysInstanced=function(mode,first,count,n){
      if(rec&&pass===0&&n>0){const vbo=g.getVertexAttrib(0,g.VERTEX_ATTRIB_ARRAY_BUFFER_BINDING);
        if(vbo===objVbo||vbo===kitVbo){const ib=g.getVertexAttrib(4,g.VERTEX_ATTRIB_ARRAY_BUFFER_BINDING),io=g.getVertexAttribOffset(4,g.VERTEX_ATTRIB_ARRAY_POINTER),st=g.getVertexAttrib(4,g.VERTEX_ATTRIB_ARRAY_STRIDE)||32;
          const keep=g.getParameter(g.ARRAY_BUFFER_BINDING);g.bindBuffer(g.ARRAY_BUFFER,ib);const raw=new Float32Array(n*st/4);g.getBufferSubData(g.ARRAY_BUFFER,io,raw);g.bindBuffer(g.ARRAY_BUFFER,keep);
          const inst=new Float32Array(n*8);for(let i=0;i<n;i++)for(let j=0;j<8;j++)inst[i*8+j]=raw[i*st/4+j];
          rec.push({mesh:meshOf(vbo,first,count),kind:vbo===objVbo?kind:-1,n,inst});}else skipped++;}
      return DI(mode,first,count,n);};
    const places=[];
    for(const pl of Bench.places){Bench.go(pl);Bench.syncCam();R.benchFrame(App.time);/* lists for this camera */rec=[];const st=R.benchFrame(App.time);const list=rec;rec=null;
      const draws=list.map(d=>({mesh:d.mesh,kind:d.kind,n:d.n,inst:put(d.inst)}));
      places.push({name:pl.name,cam:{pos:a(Cam.pos),fwd:a(Cam.fwd),up:a(Cam.up),target:a(Cam.target),fovy:Cam.fovy,near:Cam.near,far:Cam.far},web:{draws:st.draws,tris:st.tris,w:R.tw,h:R.th},draws});}
    g.drawArraysInstanced=DI;R.drawObj=D0;R.drawKit=K0;
    const mlist=[];for(const m of meshes.values())mlist.push({key:m.key,kind:m.kind,verts:m.verts,data:put(m.data)});
    // the binary parts are handed over one by one (base64), the description as JSON
    window.__exParts=parts;return{version:VERSION.split(' ')[0],bench:BENCH,world,sky,places,meshes:mlist,skipped,bytes:off};});
  console.log(`recorded ${meta.places.length} places, ${meta.meshes.length} meshes, ${(meta.bytes/1e6).toFixed(1)} MB (other instanced draws skipped: ${meta.skipped})`);
  const bufs=[];const n=await p.evaluate(()=>window.__exParts.length);
  for(let i=0;i<n;i++){const s=await p.evaluate(i=>{const u=new Uint8Array(window.__exParts[i].buffer,window.__exParts[i].byteOffset,window.__exParts[i].byteLength);let t='';for(let k=0;k<u.length;k+=0x8000)t+=String.fromCharCode.apply(null,u.subarray(k,k+0x8000));return btoa(t);},i);bufs.push(Buffer.from(s,'base64'));}
  fs.writeFileSync(path.join(OUT,'world.bin.gz'),zlib.gzipSync(Buffer.concat(bufs),{level:6}));/* the app reads it with GZipStream */fs.writeFileSync(path.join(OUT,'world.json'),JSON.stringify(meta));
  for(const pl of meta.places){const tris=pl.draws.reduce((s,d)=>s+meta.meshes.find(m=>m.key===d.mesh).verts/3*d.n,0);console.log(`  ${pl.name.padEnd(22)} web: ${pl.web.draws} draws ${(pl.web.tris/1e6).toFixed(2)}M tris · recorded: ${pl.draws.length} instanced draws ${(tris/1e6).toFixed(2)}M tris`);}
  console.log('written',OUT);await b.close();})().catch(e=>{console.error('FAIL',e);process.exit(1);});
