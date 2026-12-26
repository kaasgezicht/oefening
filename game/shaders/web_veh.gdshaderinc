// The web version's vehicle shader (js/objshaders.js VS_VEH/FS_VEH), materials and moving parts; lighting is Godot's.
global uniform vec3 world_origin;   // the floating origin: world = local + world_origin
// CUSTOM0: colour, material · CUSTOM1: moving part (x type, y/z pivot or crank radius, w wheel radius) · INSTANCE_CUSTOM: x distance
// run (m, turns the wheels), y lamps on (0..1), z seats taken (0..1, coach windows) or how full a wagon is, w spare.
// Materials: 0 paint (matte), 1 metal, 2 glass, 4 lamp, 5 planks, 6 boards, 7 interior, 8 grain, 9 weathered steel, 10 chrome,
// 11 glossy paint, 12 propeller disc, 13 cabin glass. Moving parts 1 (wheels) and 2/3 (coupling rods) move; the valve gear (4-10) stands still, 12 loose cargo, 13 layers of cargo.
vec3 L(vec3 c){return c*c*(c*.31+.69);}
float h12(vec2 p){p=fract(p*vec2(123.34,456.21));p+=dot(p,p+45.32);return fract(p.x*p.y);}
float vn(vec2 p){vec2 i=floor(p),f=fract(p);f=f*f*(3.-2.*f);return mix(mix(h12(i),h12(i+vec2(1.,0.)),f.x),mix(h12(i+vec2(0.,1.)),h12(i+vec2(1.,1.)),f.x),f.y);}
float person(vec2 q){return 1.-smoothstep(0.,.025,min(length(q-vec2(0.,.12))-.11,length(vec2(q.x/.22,(q.y+.24)/.17))*.17-.17));}
varying vec3 vL;varying vec3 vW;varying flat float vMat;varying vec3 vC;varying flat vec4 vI;
void vertex(){vec3 p=VERTEX,n=NORMAL;vec4 A=CUSTOM1;int ty=int(A.x+.5);float dist=INSTANCE_CUSTOM.x;
  if(ty==1){float a=-dist/A.w,c=cos(a),s=sin(a);vec2 d=p.xy-A.yz;p.xy=A.yz+vec2(c*d.x-s*d.y,s*d.x+c*d.y);n.xy=vec2(c*n.x-s*n.y,s*n.x+c*n.y);}
  else if(ty==2||ty==3){float a=-dist/A.w+(ty==3?1.5708:0.);p.x+=cos(a)*A.y;p.y+=sin(a)*A.y;}
  else if(ty==12)p.y=max(A.y-.02,mix(A.z,p.y,INSTANCE_CUSTOM.z));   // loose cargo rises with the load, above the floor of the wagon (A.y) under it
  else if(ty==13&&INSTANCE_CUSTOM.z<A.y)p=vec3(0.,A.z,0.);   // a layer of cargo is there from a certain load on
  VERTEX=p;NORMAL=n;vL=p;vW=(MODEL_MATRIX*vec4(p,1.)).xyz+world_origin;vMat=CUSTOM0.w;vC=CUSTOM0.rgb;vI=INSTANCE_CUSTOM;}
void fragment(){if(dot(NORMAL,VIEW)<0.)NORMAL=-NORMAL;   // (double-sided: the side facing us)
  int m=int(vMat+.5);bool pg=m==13;if(pg)m=2;vec3 c=L(vC);vec3 em=vec3(0);float sil=0.;float rough=.8,metal=0.;
  if(m==2&&vI.z>0.&&abs(vL.z)>1.39){float wi=floor((vL.x+6.97)/1.74),sd=sign(vL.z),wx=-6.1+wi*1.74;
    for(int k=0;k<2;k++){float h=fract(sin(wi*12.9898+sd*78.233+float(k)*5.17)*43758.5453);if(h<vI.z)sil=max(sil,person(vec2(vL.x-wx-(float(k)-.5)*.5-(fract(h*7.)-.5)*.12,vL.y-2.55)));}
    c=mix(c,L(vec3(.10,.09,.08)),sil*.85);}
  if(m==1){rough=.38;metal=.45;}
  if(m==5){float pl=fract(vW.x*.035+floor(vW.z*.06)*.37);c*=.86+.18*smoothstep(.0,.08,pl)*smoothstep(1.,.92,pl);}
  if(m==6){float pl=fract(vW.z*.012);float r=h12(vec2(floor(vW.z*.012),1.));c*=(.82+.2*r)*(.9+.1*smoothstep(0.,.02,pl));}
  if(m==8){vec3 g=floor(vL*vec3(26.,44.,26.));float h=h12(g.xz+g.y*1.73);c*=.78+.34*h;c*=.92+.08*vn(vL.xz*3.);}
  if(m==9){vec2 uv=vec2(vL.x+vL.z*.37,vL.y);float n=vn(uv*1.4)*.6+vn(uv*4.3)*.4;c=mix(c,L(vec3(.45,.38,.34)),smoothstep(.6,.8,n)*.45);
    c*=.86+.14*vn(vec2(vL.x*7.,vL.y*.5));c*=mix(.82,1.,smoothstep(1.2,2.6,vL.y));}
  if(m==7){rough=1.;c*=.55;em=c*.15+vec3(1.,.82,.55)*vI.y*.25*c;}
  if(m==10){metal=1.;rough=.14;}
  if(m==11){rough=.22;}
  if(m==4)em=vC*(1.2+4.*vI.y);
  if(m==2&&!pg)em=L(vec3(1.,.80,.48))*vI.y*1.8*(1.-sil*.85);
  ALBEDO=c;ROUGHNESS=m==2?.05:rough;METALLIC=metal;EMISSION=em;SPECULAR=m==2?.8:.5;
#ifdef GLASS
  float F=pow(1.-clamp(dot(NORMAL,VIEW),0.,1.),4.);
  ALPHA=m==12?.3:pg?clamp(.45+.5*F,0.,.95):clamp(.14+.75*F+vI.y*.1,0.,.95);
#endif
}
