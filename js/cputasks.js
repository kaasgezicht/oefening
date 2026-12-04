'use strict';
// ===== cputasks.js — the CPU half of "Would Godot help?": three tasks of the kind the game does on the CPU, written the same way here and in
// the native benchmark app (native/CpuTasks.cs, line for line). Both give the same checksums, so they provably do the same work; only
// the time differs. Only + - * /, floor, sqrt and abs on doubles and 32-bit integer hashes are used, which give the same bits in both languages.
//   terrain: a 512 × 512 height map from 6 octaves of value noise, then 12 passes of erosion (like the world generator)
//   routes:  40 cheapest paths over a 256 × 256 grid of that terrain, A* with a binary heap (like road and route planning)
//   walkers: 3000 people walking to targets on a 160 m square, keeping apart with a spatial grid, 200 steps (like station crowds)
const CpuTasks={
  hash(x,y,s){let h=(Math.imul(x|0,374761393)+Math.imul(y|0,668265263)+Math.imul(s|0,1442695041))|0;h=Math.imul(h^(h>>>13),1274126177);h^=h>>>16;return(h>>>0)/4294967296;},
  round(x){return Math.floor(x+0.5);},
  terrain(N,seed){const H=new Float64Array(N*N);
    for(let o=0;o<6;o++){const f=4*(1<<o),a=1/(1<<o),cs=N/f;
      for(let j=0;j<N;j++){const gy=j/cs,iy=Math.floor(gy);let ty=gy-iy;ty=ty*ty*(3-2*ty);
        for(let i=0;i<N;i++){const gx=i/cs,ix=Math.floor(gx);let tx=gx-ix;tx=tx*tx*(3-2*tx);
          const h00=this.hash(ix,iy,seed+o),h10=this.hash(ix+1,iy,seed+o),h01=this.hash(ix,iy+1,seed+o),h11=this.hash(ix+1,iy+1,seed+o);
          H[j*N+i]+=((h00*(1-tx)+h10*tx)*(1-ty)+(h01*(1-tx)+h11*tx)*ty)*a*300;}}}
    const D=new Float64Array(N*N);
    for(let pass=0;pass<12;pass++){D.fill(0);
      for(let j=1;j<N-1;j++)for(let i=1;i<N-1;i++){const k=j*N+i,h=H[k];let lo=k,lh=h;
        if(H[k-1]<lh){lh=H[k-1];lo=k-1;}if(H[k+1]<lh){lh=H[k+1];lo=k+1;}if(H[k-N]<lh){lh=H[k-N];lo=k-N;}if(H[k+N]<lh){lh=H[k+N];lo=k+N;}
        const d=h-lh;if(d>0.6){const m=(d-0.6)*0.25;D[k]-=m;D[lo]+=m;}}
      for(let k=0;k<N*N;k++)H[k]+=D[k];}
    let sum=0;for(let k=0;k<N*N;k++)sum+=H[k];return{H,check:sum.toFixed(3)};},
  routes(H,N,count,seed){const M=N/2,G=new Float64Array(M*M);for(let j=0;j<M;j++)for(let i=0;i<M;i++)G[j*M+i]=H[(j*2)*N+i*2];
    const cost=new Int32Array(M*M),from=new Int32Array(M*M),stamp=new Int32Array(M*M),heap=new Int32Array(M*M*4),hk=new Int32Array(M*M*4),ho=new Int32Array(M*M*4);
    let total=0,expanded=0,found=0;const dx=[1,-1,0,0],dy=[0,0,1,-1];
    for(let r=0;r<count;r++){const s=Math.floor(this.hash(r,1,seed)*M)+Math.floor(this.hash(r,2,seed)*M)*M,t=Math.floor(this.hash(r,3,seed)*M)+Math.floor(this.hash(r,4,seed)*M)*M,tx=t%M,ty=Math.floor(t/M);
      const run=r+1;let n=0,order=0;
      const push=(node,key)=>{let i=n++;heap[i]=node;hk[i]=key;ho[i]=order++;while(i>0){const p=(i-1)>>1;if(hk[p]<hk[i]||(hk[p]===hk[i]&&ho[p]<ho[i]))break;
        let x=heap[p];heap[p]=heap[i];heap[i]=x;x=hk[p];hk[p]=hk[i];hk[i]=x;x=ho[p];ho[p]=ho[i];ho[i]=x;i=p;}};
      const pop=()=>{const top=heap[0];n--;heap[0]=heap[n];hk[0]=hk[n];ho[0]=ho[n];let i=0;
        for(;;){const a=i*2+1,b=a+1;let m=i;if(a<n&&(hk[a]<hk[m]||(hk[a]===hk[m]&&ho[a]<ho[m])))m=a;if(b<n&&(hk[b]<hk[m]||(hk[b]===hk[m]&&ho[b]<ho[m])))m=b;if(m===i)break;
          let x=heap[m];heap[m]=heap[i];heap[i]=x;x=hk[m];hk[m]=hk[i];hk[i]=x;x=ho[m];ho[m]=ho[i];ho[i]=x;i=m;}return top;};
      stamp[s]=run;cost[s]=0;from[s]=-1;push(s,0);
      while(n>0){const c=pop();if(c===t){total+=cost[c];found++;break;}expanded++;const cx=c%M,cy=Math.floor(c/M);
        for(let d=0;d<4;d++){const x=cx+dx[d],y=cy+dy[d];if(x<0||y<0||x>=M||y>=M)continue;const k=y*M+x;
          const nc=cost[c]+10+this.round(Math.abs(G[k]-G[c])*40);if(stamp[k]===run&&cost[k]<=nc)continue;
          stamp[k]=run;cost[k]=nc;from[k]=c;push(k,nc+(Math.abs(x-tx)+Math.abs(y-ty))*10);}}}
    return{check:`${found} found, cost ${total}, ${expanded} expanded`};},
  walkers(count,steps,seed){const S=160,C=4,GN=S/C,px=new Float64Array(count),py=new Float64Array(count),vx=new Float64Array(count),vy=new Float64Array(count),gx=new Float64Array(count),gy=new Float64Array(count);
    const head=new Int32Array(GN*GN),next=new Int32Array(count);let arrived=0;
    for(let i=0;i<count;i++){px[i]=this.hash(i,1,seed)*S;py[i]=this.hash(i,2,seed)*S;gx[i]=this.hash(i,3,seed)*S;gy[i]=this.hash(i,4,seed)*S;}
    for(let st=0;st<steps;st++){head.fill(-1);
      for(let i=0;i<count;i++){const cx=Math.min(GN-1,Math.max(0,Math.floor(px[i]/C))),cy=Math.min(GN-1,Math.max(0,Math.floor(py[i]/C))),c=cy*GN+cx;next[i]=head[c];head[c]=i;}
      for(let i=0;i<count;i++){let ax=gx[i]-px[i],ay=gy[i]-py[i];const dl=Math.sqrt(ax*ax+ay*ay);
        if(dl<1.5){arrived++;gx[i]=this.hash(i,st+5,seed)*S;gy[i]=this.hash(i,st+6,seed)*S;continue;}
        ax=ax/dl*1.4-vx[i];ay=ay/dl*1.4-vy[i];
        const cx=Math.min(GN-1,Math.max(0,Math.floor(px[i]/C))),cy=Math.min(GN-1,Math.max(0,Math.floor(py[i]/C)));
        for(let y=Math.max(0,cy-1);y<=Math.min(GN-1,cy+1);y++)for(let x=Math.max(0,cx-1);x<=Math.min(GN-1,cx+1);x++)
          for(let j=head[y*GN+x];j>=0;j=next[j]){if(j===i)continue;const ex=px[i]-px[j],ey=py[i]-py[j],d2=ex*ex+ey*ey;if(d2<4&&d2>1e-9){const d=Math.sqrt(d2),f=(2-d)/d*0.8;ax+=ex*f;ay+=ey*f;}}
        vx[i]+=ax*0.25;vy[i]+=ay*0.25;}
      for(let i=0;i<count;i++){px[i]+=vx[i]*0.2;py[i]+=vy[i]*0.2;}}
    let sum=0;for(let i=0;i<count;i++)sum+=px[i]+py[i];return{check:`${arrived} arrivals, ${sum.toFixed(3)}`};},
  // each task 1 + runs times (the first one warms up); median milliseconds and the checksum
  run(runs=3){const med=a=>{const s=[...a].sort((x,y)=>x-y);return s[s.length>>1];},out={};let T=null;
    const time=(name,f)=>{const ms=[];let r;for(let k=0;k<=runs;k++){const t=performance.now();r=f();if(k)ms.push(performance.now()-t);}out[name]={ms:med(ms),check:r.check};return r;};
    T=time('terrain',()=>this.terrain(512,7));time('routes',()=>this.routes(T.H,512,40,7));time('walkers',()=>this.walkers(3000,200,7));return out;},
};
