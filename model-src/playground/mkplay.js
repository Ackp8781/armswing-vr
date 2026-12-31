// Writes the horror playground: Partdown parts, the assembly, and layout.json for the game.
// 1 design mm is 1 cm in the game. Z is up, the front of each piece faces -Y.
const fs=require('fs'),P=process.argv[2]+'/',OUT=process.argv[3];
const r=q=>+(+q).toFixed(2), v3=a=>'['+a.map(q=>r(q)+' mm').join(', ')+']';
const sub=(a,b)=>a.map((q,i)=>q-b[i]),add=(a,b)=>a.map((q,i)=>q+b[i]),mul=(a,k)=>a.map(q=>q*k),len=a=>Math.hypot(...a),unit=a=>mul(a,1/len(a));
const cross=(a,b)=>[a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0]];
const D=Math.PI/180;
let seed=5;const rnd=()=>{seed=(seed*16807)%2147483647;return seed/2147483647};
const PARTS={},PIECES={},LAYOUT=[];
class B{constructor(){this.t='';this.n=0}
  poly(a){return 'polygon(['+a.map(([x,y])=>`[${r(x)} mm, ${r(y)} mm]`).join(', ')+'])'}
  ngon(n,a,b,turn=0){return this.poly([...Array(n)].map((_,i)=>{const q=(i+.5)/n*2*Math.PI-Math.PI/2+turn;return [a*Math.cos(q),(b||a)*Math.sin(q)]}))}
  note(s){this.t+=`  // ${s}\n`}
  ext(plane,pts,h){const k=++this.n;this.t+=`  sketch s${k} on ${plane} { outline = ${this.poly(pts)} }\n  e${k} = extrude(s${k}, ${r(h)} mm)\n`}
  box(x0,y0,z0,x1,y1,z1){this.ext(`xy(${r(z0)} mm)`,[[x0,y0],[x1,y0],[x1,y1],[x0,y1]],z1-z0)}
  frame(o,z,x){const k=++this.n;this.t+=`  frame f${k} = place(origin: ${v3(o)}, z: [${z.map(q=>+q.toFixed(5)).join(', ')}], x: [${x.map(q=>+q.toFixed(5)).join(', ')}])\n`;return 'f'+k}
  side(d,hint){hint=hint||(Math.abs(d[2])>.9?[1,0,0]:[0,0,1]);let x=cross(hint,d);if(hint.keep)x=hint;x=sub(x,mul(d,x[0]*d[0]+x[1]*d[1]+x[2]*d[2]));return unit(x)}
  // round-ish beam with n flat sides, r1 at a and r2 at b
  beam(a,b,r1,n=6,r2=r1){const d=unit(sub(b,a)),x=this.side(d);const f=this.frame(a,d,x),k=++this.n;
    if(r1===r2){this.t+=`  sketch s${k} on ${f} { outline = ${this.ngon(n,r1)} }\n  e${k} = extrude(s${k}, ${r(len(sub(b,a)))} mm)\n`;return}
    const g=this.frame(b,d,x);this.t+=`  sketch s${k} on ${f} { outline = ${this.ngon(n,r1)} }\n  sketch q${k} on ${g} { outline = ${this.ngon(n,r2)} }\n  e${k} = loft([s${k}, q${k}])\n`}
  // plank from a to b: w wide (level, sideways), h thick
  plank(a,b,w,h){const d=unit(sub(b,a)),x=this.side(d),k=this.n+2,f=this.frame(a,d,x);this.n=k;
    this.t+=`  sketch s${k} on ${f} { outline = ${this.poly([[-w/2,-h/2],[w/2,-h/2],[w/2,h/2],[-w/2,h/2]])} }\n  e${k} = extrude(s${k}, ${r(len(sub(b,a)))} mm)\n`}
  path(pts,r1,n=5,r2=r1){pts.slice(1).forEach((b,i)=>{const a=pts[i],m=pts.length-1,k1=r1+(r2-r1)*i/m,k2=r1+(r2-r1)*(i+1)/m,d=unit(sub(b,a));this.beam(sub(a,mul(d,k1*.35)),b,k1,n,k2)})}
  // stack of flat outlines [x, y, z, rx, ry], or forward ones [x, z, y, rx, rz]
  rings(list,n=8,fwd){const k=++this.n;list.forEach(([a,b,h,rx,ry],i)=>{const o=[...Array(n)].map((_,j)=>{const q=(j+.5)/n*2*Math.PI-Math.PI/2;return [a+rx*Math.cos(q),b+ry*Math.sin(q)]});
    this.t+=`  sketch s${k}_${i} on ${fwd?`xz(${r(-h)} mm)`:`xy(${r(h)} mm)`} { outline = ${this.poly(o)} }\n`;if(i)this.t+=`  e${k}_${i} = loft([s${k}_${i-1}, s${k}_${i}])\n`})}
  dome(x,z,y,rx,rz,h,n=8){this.rings([[x,z,y+3,rx,rz],[x,z,y-h*.6,rx*.8,rz*.8],[x,z,y-h,rx*.35,rz*.35]],n,true)}
  bar(x0,z0,x1,z1,w,y0,y1){const L=Math.hypot(x1-x0,z1-z0),a=-(z1-z0)/L*w/2,c=(x1-x0)/L*w/2;this.wall([[x0+a,z0+c],[x1+a,z1+c],[x1-a,z1-c],[x0-a,z0-c]].reverse(),y0,y1)}
  wall(pts,y0,y1){this.ext(`xz(${r(-y1)} mm)`,pts,y1-y0)}   // outline in x and z, from y0 back to y1
}
const HEX={red:'#8e3a30',mustard:'#b08a3c',teal:'#4b7a78',cream:'#cdbb98',wood:'#7a5a3e',dark:'#3a2a22',rust:'#7b4a30',steel:'#7d7f7e',skin:'#d3a486',fur:'#6b4830',stone:'#85837c',sand:'#a8946c',bark:'#4a3a30',black:'#14100f',glow:'#ffdf9a',pink:'#b9837c',grass:'#5d6040',path:'#8a7556',frog:'#66793f',grey:'#77808a'};
const MAT={wood:'Pine',paint:'PLA',stone:'Concrete',sand:'PLA',fur:'PLA',face:'PLA',glow:'PLA',hill:'PLA'};
// part(piece, name, look, tint, builder). look is the painted texture the game uses.
function part(piece,name,look,tint,fn,solid=true,modelOnly=false){const b=new B();fn(b);PARTS[name]={look,tint:HEX[tint],solid,modelOnly};(PIECES[piece]??=[]).push(name);
  fs.writeFileSync(P+name+'.part.txt',`partdown 3\npart "${name.replace(/_/g,' ').replace(/^./,q=>q.toUpperCase())}" {\n  material "${MAT[look]}"\n  color "${HEX[tint]}"\n  made by print\n${b.t}  frame seat = place(origin: [0, 0, 0], z: [0, 0, 1])\n}\n`)}
const at=(piece,x,z,turn=0,y=0)=>LAYOUT.push({piece,x,y,z,turn});

// ---------- fort: two towers, a bridge, ladder, climbing wall and two slides
const LO=[-450,320],HI=[450,560],HW=170;
part('fort','fort_posts','wood','wood',b=>{b.note('Four posts under each tower');
  for(const [[cx,h],top] of [[LO,640],[HI,880]])for(const sx of [-1,1])for(const sy of [-1,1])b.beam([cx+sx*HW,sy*HW,-20],[cx+sx*HW,sy*HW,top],15,6);});
part('fort','fort_decks','wood','cream',b=>{b.note('Floors the size of a room');for(const [cx,h] of [LO,HI])b.box(cx-195,-195,h-18,cx+195,195,h);
  b.note('Sloping plank bridge between the towers');for(let i=0;i<11;i++){const k=(i+.5)/11,x=-255+510*k,z=LO[1]-6+(HI[1]-LO[1])*k;b.box(x-19,-85,z-5,x+19,85,z+5)}});
part('fort','fort_rails','paint','teal',b=>{b.note('Guard rails, with gaps for the ladder, slides and bridge');
  const R=(p,q)=>b.beam(p,q,5.5,5);
  for(const k of [50,100]){R([LO[0]-HW,-HW,LO[1]+k],[LO[0]-HW,HW,LO[1]+k]);R([LO[0]-HW,HW,LO[1]+k],[LO[0]+HW,HW,LO[1]+k]);R([HI[0]-HW,HW,HI[1]+k],[HI[0]+HW,HW,HI[1]+k])}
  for(const y of [-90,90]){R([-280,y,LO[1]+85],[280,y,HI[1]+85]);for(let i=1;i<5;i++){const k=i/5,x=-280+560*k,z=LO[1]+(HI[1]-LO[1])*k;b.beam([x,y,z-12],[x,y,z+85],4,5)}}});
part('fort','fort_roofs','paint','red',b=>{b.note('Pointed roofs');for(const [cx,z0,z1] of [[LO[0],620,850],[HI[0],860,1110]]){
  const s=(z,w)=>{const k=++b.n;b.t+=`  sketch s${k} on xy(${z} mm) { outline = ${b.poly([[cx-w,-w],[cx+w,-w],[cx+w,w],[cx-w,w]])} }\n`;return 's'+k};const a=s(z0,250),c=s(z1,8);b.t+=`  e${++b.n} = loft([${a}, ${c}])\n`}});
part('fort','fort_ladder','paint','mustard',b=>{b.note('Ladder up the front of the high tower');for(const sx of [-1,1])b.beam([HI[0]+sx*60,-330,-10],[HI[0]+sx*60,-190,640],7,6);
  for(let i=1;i<13;i++){const z=i*45,y=-330+140*(z+10)/650;b.beam([HI[0]-60,y,z],[HI[0]+60,y,z],5.5,5)}});
part('fort','fort_wall','wood','wood',b=>{b.note('Leaning climbing wall on the left');b.plank([LO[0]-330,0,-10],[LO[0]-185,0,316],320,14)});
part('fort','fort_holds','paint','red',b=>{b.note('Chunky hand holds');for(let i=0;i<7;i++)for(let j=0;j<4;j++){const k=(i+.7)/7.6,x=LO[0]-330+145*k,z=-10+326*k,y=-120+80*j+(i%2?20:-20);b.beam([x+2,y,z-1],[x-17,y,z+8],12,5,8)}});
part('fort','slide','paint','red',b=>{b.note('Long straight slide off the low tower');const a=[LO[0],-185,316],c=[LO[0],-760,50],e=[LO[0],-930,38];
  for(const [p,q] of [[a,c],[c,e]]){const d=unit(sub(q,p)),p2=sub(p,mul(d,3));b.plank(p2,q,130,9);for(const sx of [-1,1])b.plank(add(p2,[sx*63,0,20]),add(q,[sx*63,0,20]),9,46)}
  b.beam([LO[0],-470,-10],[LO[0],-470,180],9,6);b.beam([LO[0],-820,-10],[LO[0],-820,42],9,6)});
part('fort','spiral','paint','mustard',b=>{b.note('Spiral slide round a pole off the high tower');const cx=HI[0]+350,N=16,pt=(i,R,dz=0)=>{const a=(180+i*32)*D;return [cx+R*Math.cos(a),R*Math.sin(a)*1,HI[1]-6-i*33+dz]};
  b.beam([cx,0,-10],[cx,0,640],17,8);
  for(let i=0;i<N;i++){const p=pt(i,95),q=pt(i+1,95),d=unit(sub(q,p));b.plank(sub(p,mul(d,16)),add(q,mul(d,16)),142,8+(i%2));const m=pt(i,166,16),n=pt(i+1,166,16),e=unit(sub(n,m));b.plank(sub(m,mul(e,3)),add(n,mul(e,3)),8+(i%2),50)}});
// ---------- swings
part('swing_frame','swing_frame','paint','teal',b=>{b.note('Two A-frames and a long top bar');b.beam([-640,0,500],[640,0,500],10,6);for(const x of [-600,600])for(const y of [-190,190])b.beam([x,y,-15],[x,0,506],9,6);for(const x of [-600,600])b.beam([x,-118,180],[x,118,180],6,5)});
part('swing','swing_chains','paint','rust',b=>{b.note('Chains, hung from the pivot');for(const x of [-38,38])b.beam([x,0,8],[x,0,-385],2.6,4)},false);
part('swing','swing_seat','wood','dark',b=>{b.note('Seat');b.box(-48,-18,-392,48,18,-384)},false);
part('swing_broken','broken_swing','paint','rust',b=>{b.note('One chain has snapped, so the seat hangs down');b.beam([-38,0,8],[-38,0,-330],2.6,4);b.plank([-38,0,-322],[-30,0,-418],36,8);b.beam([38,0,8],[38,0,-120],2.6,4)},false);
// ---------- climbing dome
{const R=450,N=8,p=(k,i)=>{const e=[0,31,60][k]*D,a=(i+(k%2)*.5)/N*2*Math.PI;return [R*Math.cos(e)*Math.cos(a),R*Math.cos(e)*Math.sin(a),R*Math.sin(e)*1.02+(k?0:-5)]},T=[0,0,R*1.02];
const half=(name,tint,h)=>part('dome',name,'paint',tint,b=>{b.note('Half of the bars, the other colour is the other half');for(let i=0;i<N;i++){if((i<N/2)!==h)continue;
  b.beam(p(0,i),p(1,i),5.5,5);b.beam(p(0,i+1),p(1,i),5.5,5);b.beam(p(1,i),p(1,i+1),6,5);b.beam(p(1,i),p(2,i+1),5.5,5);b.beam(p(1,i),p(2,i),5.5,5);b.beam(p(2,i),p(2,i+1),6,5);b.beam(p(2,i),T,5.2,5)}});
half('dome_red','red',true);half('dome_blue','teal',false)}
// ---------- monkey bars
part('bars','bars_rails','paint','mustard',b=>{b.note('High side rails on legs');for(const y of [-75,75]){b.beam([-470,y,290],[470,y,290],8,6);for(const x of [-450,0,450])b.beam([x,y*1.25,-15],[x,y,292],8.5,6)}for(const x of [-450,450])for(const z of [70,140,210])b.beam([x,-90,z],[x,90,z],5,5)});
part('bars','bars_rungs','paint','rust',b=>{b.note('Rungs to swing from');for(let i=0;i<13;i++)b.beam([-420+70*i,-80,293],[-420+70*i,80,293],5.5,5)});
// ---------- merry-go-round
part('spinner_base','spinner_base','stone','stone',b=>{b.note('Fixed foot');b.beam([0,0,-10],[0,0,30],60,10,45)});
part('spinner','spinner_disc','paint','red',b=>{b.note('Round deck');b.beam([0,0,30],[0,0,48],320,12)});
part('spinner','spinner_rails','paint','cream',b=>{b.note('Centre pole and six hoops to hold');b.beam([0,0,40],[0,0,165],12,8);for(let i=0;i<6;i++){const a=i*60*D+.26,c=Math.cos(a),s=Math.sin(a);b.beam([290*c,290*s,44],[290*c,290*s,135],5.5,5);b.beam([291*c,291*s,131],[0,0,152],5.2,5)}},false);
// ---------- seesaw
part('seesaw','seesaw_stand','paint','teal',b=>{b.note('Stand');for(const y of [-50,50])for(const x of [-60,60])b.beam([x,y,-10],[0,y*.8,104],8,6);b.beam([0,-62,98],[0,62,98],8,6)});
part('seesaw','seesaw_plank','wood','mustard',b=>{b.note('Tilted plank');b.plank([-420,0,12],[420,0,202],55,12)});
part('seesaw','seesaw_grips','paint','rust',b=>{b.note('Handles');for(const s of [-1,1]){const x=s*330,z=107+x*.226;b.beam([x,0,z],[x-s*8,0,z+52],5,5);b.beam([x-s*8,-32,z+50],[x-s*8,32,z+50],4.5,5)}});
// ---------- spring riders
const spring=b=>{b.note('Bent spring');const q=[];for(let i=0;i<9;i++)q.push([(i%2?26:-26),(i%4<2?14:-14),i*10-4]);b.path(q,5,5)};
part('rabbit','rabbit_spring','paint','rust',spring);
part('rabbit','rabbit_body','paint','cream',b=>{b.note('Rabbit body, head and one bent ear');b.rings([[0,105,75,22,20],[0,108,45,40,36],[0,112,-10,44,40],[0,122,-55,34,34],[0,130,-70,20,22]],8,true);
  b.rings([[0,-62,140,24,20],[0,-68,160,38,34],[0,-68,196,36,32],[0,-64,216,20,18]],8);b.wall([[8,205],[26,208],[34,300],[22,318],[10,296]],-66,-54);b.wall([[-8,205],[-26,208],[-34,238],[-70,236],[-72,254],[-16,262]],-66,-54)});
part('rabbit','rabbit_face','face','cream',b=>{b.note('Flat pale face');b.wall([[-20,146],[20,146],[37,164],[37,196],[22,216],[-22,216],[-37,196],[-37,164]],-112,-92)});
part('rabbit','rabbit_eyes','paint','black',b=>{b.note('Big dark eyes and the mouth');for(const s of [-1,1]){b.dome(s*18,190,-112,10,12,7);b.bar(s*8,212,s*30,205,4,-116,-110);b.bar(0,164,s*14,158,3,-115,-110)}b.box(-1.5,-115,162,1.5,-110,172)});
part('rabbit','rabbit_nose','paint','red',b=>{b.note('Nose');b.wall([[0,166],[7,175],[-7,175]],-118,-110)});
part('rabbit','rabbit_teeth','paint','cream',b=>{b.note('Long front teeth, and a glint in each eye');for(const s of [-1,1]){b.box(s*4-3.4,-117,146,s*4+3.4,-110,160);b.box(s*18+2,-121,193,s*18+6,-114,197)}});
part('duck','duck_spring','paint','rust',spring);
part('duck','duck_body','paint','mustard',b=>{b.note('Duck body, tail and head');b.rings([[0,140,98,12,10],[0,116,72,30,26],[0,108,30,46,40],[0,108,-25,44,40],[0,112,-62,26,28]],8,true);b.rings([[0,-50,130,22,20],[0,-60,150,32,32],[0,-62,186,34,34],[0,-58,208,18,18]],8)});
part('duck','duck_beak','paint','red',b=>{b.note('Beak');b.rings([[0,168,-88,20,12],[0,164,-122,14,5]],6,true)});
part('duck','duck_face','face','mustard',b=>{b.note('Flat pale face');b.wall([[-18,142],[18,142],[33,158],[33,192],[20,210],[-20,210],[-33,192],[-33,158]],-104,-84)});
part('duck','duck_eyes','paint','black',b=>{b.note('Big dark eyes, angry brows and nostrils');for(const s of [-1,1]){b.dome(s*17,188,-104,9,10,7);b.bar(s*6,200,s*28,208,4.5,-108,-102);b.box(s*5-1.5,-126,166,s*5+1.5,-116,169)}});
part('duck','duck_teeth','paint','cream',b=>{b.note('Small sharp teeth under the beak, and a glint in each eye');for(let i=-2;i<3;i++)b.wall([[i*6-3,158],[i*6,149],[i*6+3,158]],-118,-102);for(const s of [-1,1])b.box(s*17+2,-113,190,s*17+6,-106,194)});
// ---------- frog spring rider
part('frog','frog_spring','paint','rust',spring);
part('frog','frog_body','paint','frog',b=>{b.note('Squat frog with eye bumps');b.rings([[0,112,72,30,22],[0,108,40,52,36],[0,108,-20,54,40],[0,112,-60,44,36],[0,116,-84,36,30]],8,true);for(const s of [-1,1]){b.rings([[s*26,146,-48,15,15],[s*26,148,-66,18,18],[s*26,148,-84,15,15]],8,true);b.path([[s*46,30,104],[s*66,20,78],[s*52,-20,74]],13,6,9)}});
part('frog','frog_face','face','cream',b=>{b.note('Flat pale face');b.wall([[-28,86],[28,86],[44,102],[44,122],[32,136],[-32,136],[-44,122],[-44,102]],-100,-80)});
part('frog','frog_eyes','paint','black',b=>{b.note('Round eyes, nostrils and a wide stitched grin');for(const s of [-1,1]){b.dome(s*26,148,-84,11,11,8);b.box(s*5-1.5,-104,120,s*5+1.5,-98,123);b.bar(0,100,s*24,103,3,-104,-98);b.bar(s*24,103,s*36,114,3,-104,-98)}for(const x of [-26,-13,0,13,26])b.box(x-1.2,-105,96,x+1.2,-98,107)});
part('frog','frog_glints','paint','cream',b=>{b.note('A glint in each eye');for(const s of [-1,1])b.box(s*26+2,-94,150,s*26+6,-86,154)});
// ---------- sandbox with a buried doll
part('sandbox','sandbox_frame','wood','wood',b=>{b.note('Thick timber edge');for(const s of [-1,1]){b.box(-480,s*465-18,-10,480,s*465+18,42);b.box(s*465-17,-470,-10,s*465+17,470,40)}});
part('sandbox','sand','sand','sand',b=>{b.note('Sand, heaped up in the middle');b.rings([[0,0,-8,455,455],[0,0,18,452,452],[30,40,46,250,230],[40,60,66,110,100]],10)});
part('doll','doll_head','paint','skin',b=>{b.note('Huge doll head, sunk to the cheeks');b.rings([[0,10,-60,90,85],[0,0,10,170,150],[0,5,110,190,172],[0,12,210,165,150],[0,22,270,100,92],[0,26,292,40,38]],10);b.rings([[195,20,70,14,26],[204,20,95,18,32],[195,20,130,12,24]],6);b.rings([[-195,20,70,14,26],[-204,20,95,18,32],[-195,20,130,12,24]],6)});
part('doll','doll_face','face','skin',b=>{b.note('Flat painted face');b.wall([[-110,-20],[110,-20],[140,50],[140,150],[95,215],[-95,215],[-140,150],[-140,50]],-186,-120)});
part('doll','doll_eyes','paint','black',b=>{b.note('Empty round eyes and lashes');for(const s of [-1,1]){b.dome(s*62,112,-186,25,25,14);for(let i=-2;i<3;i++)b.bar(s*62+i*9,138-Math.abs(i)*2,s*62+i*12,151-Math.abs(i)*3,3,-190,-184)}});
part('doll','doll_lips','paint','red',b=>{b.note('Small mouth and cheeks');b.wall([[0,18],[27,31],[9,41],[0,36],[-9,41],[-27,31]],-193,-184);for(const s of [-1,1])b.dome(s*102,55,-186,19,17,4)});
part('doll','doll_glints','paint','cream',b=>{b.note('A glint in each eye');for(const s of [-1,1])b.box(s*62+5,-203,118,s*62+13,-192,126)});
part('doll_hand','doll_hand','paint','skin',b=>{b.note('Doll arm reaching out of the sand');b.rings([[0,0,-40,34,30],[0,-4,60,30,26],[2,-8,105,26,22],[4,-10,130,42,24],[4,-14,175,44,22]],8);for(let i=0;i<4;i++){const x=-28+21*i;b.path([[x+3,-14,170],[x*1.25+4,-24,215],[x*1.35+4,-52,245]],11,6,7)}b.path([[-34,-14,140],[-66,-26,168],[-72,-44,190]],11,6,7)});
part('bucket','bucket','paint','teal',b=>{b.note('Tipped-over sand bucket');b.rings([[0,62,70,45,45],[0,66,-60,62,62],[0,66,-72,67,67]],10,true)});
part('bucket','bucket_hole','paint','black',b=>{b.note('Dark inside');b.rings([[0,66,-60,56,56],[0,66,-74,56,56]],10,true)});
// ---------- crawl pipes
part('pipe','pipe','stone','stone',b=>{b.note('Concrete pipe you can crawl through');const N=8,R=140;for(let i=0;i<N;i++){const a=(i+.5)/N*2*Math.PI,t=[Math.sin(a),0,-Math.cos(a)],c=[R*Math.cos(a),0,155+R*Math.sin(a)];const d=[0,1,0],f=b.frame([c[0],-260,c[2]],d,t),k=++b.n;b.t+=`  sketch s${k} on ${f} { outline = ${b.poly([[-63-(i%2),-9],[63+(i%2),-9],[63+(i%2),9],[-63-(i%2),9]])} }\n  e${k} = extrude(s${k}, 520 mm)\n`}});
// ---------- toy blocks that spell HELP
part('block','block','wood','cream',b=>{b.note('Toy block as big as a car');b.box(-100,-100,0,100,100,200)});
const strokes={h:[[-45,45,-45,155],[45,45,45,155],[-45,100,45,100]],e:[[-40,45,-40,155],[-40,150,45,150],[-40,100,30,100],[-40,50,45,50]],l:[[-40,45,-40,155],[-40,50,45,50]],p:[[-40,45,-40,155],[-40,150,40,150],[40,155,40,95],[-40,100,40,100]]};
for(const [k,tint] of [['h','red'],['e','teal'],['l','mustard'],['p','red']])part('letter_'+k,'letter_'+k,'paint',tint,b=>{b.note('Raised border and letter');
  for(const [y0,y1] of [[-107,-96]]){for(const [x0,z0,x1,z1] of strokes[k]){const w=11;b.box(Math.min(x0,x1)-w,y0,Math.min(z0,z1)-w+.1*w,Math.max(x0,x1)+w,y1,Math.max(z0,z1)+w-.1*w)}
  b.box(-100,y0,4,100,y1,16);b.box(-100,y0,184,100,y1,196);b.box(-98,y0,8,-86,y1,192);b.box(86,y0,8,98,y1,192)}});
// ---------- giant teddy, slumped
part('teddy','teddy_body','fur','fur',b=>{b.note('Body, arms, legs, head and ears');b.rings([[0,0,-5,120,100],[0,-5,40,150,125],[0,0,130,140,115],[0,10,210,95,80],[0,8,240,60,55]],10);
  b.rings([[0,-5,215,70,65],[0,-10,250,118,100],[0,-10,320,130,108],[0,-6,380,95,82],[0,-2,405,40,36]],10);
  for(const s of [-1,1]){b.rings([[s*95,55,-60,55,55],[s*115,52,-170,50,50],[s*128,56,-225,58,58],[s*130,56,-245,44,44]],8,true);b.path([[s*92,0,205],[s*165,-30,130],[s*185,-75,45]],44,8,36);b.rings([[s*98,365,20,34,34],[s*102,372,0,42,42],[s*102,372,-22,38,38]],8,true)}});
part('teddy','teddy_pads','fur','cream',b=>{b.note('Worn belly and foot pads');for(const s of [-1,1])b.rings([[s*130,56,-238,34,34],[s*130,56,-250,32,32]],8,true);b.rings([[0,115,-90,70,80],[0,112,-130,48,58]],8,true)});
part('teddy','teddy_face','face','cream',b=>{b.note('Flat painted face');b.wall([[-55,238],[55,238],[92,270],[96,325],[60,372],[-60,372],[-96,325],[-92,270]],-126,-70)});
part('teddy','teddy_eyes','paint','black',b=>{b.note('One button eye, a crossed-out one, nose and stitched grin');b.dome(-44,326,-126,14,14,10);b.bar(32,314,56,338,5,-131,-124);b.bar(32,338,56,314,5,-131,-124);b.dome(0,300,-126,14,10,14,6);b.bar(0,292,0,268,4,-130,-124);b.bar(0,268,-54,276,4,-130,-124);b.bar(0,268,54,276,4,-130,-124);for(const x of [-44,-22,0,22,44])b.bar(x,262+Math.abs(x)*.15,x+1,276+Math.abs(x)*.15,3,-132,-124)});
part('teddy','teddy_glint','paint','cream',b=>{b.note('Glint in the good eye');b.box(-41,-139,329,-36,-130,334)});
// ---------- clown gate
part('gate','gate_head','paint','cream',b=>{b.note('Back of the head: the mouth is the way out');b.wall([[-165,-10],[-165,190],[-110,262],[110,262],[165,190],[165,-10],[330,-10],[375,250],[350,520],[215,700],[-215,700],[-350,520],[-375,250],[-330,-10]],-20,70)});
part('gate','gate_face','face','cream',b=>{b.note('Painted face, cut round the mouth');b.wall([[-165,0],[-165,190],[-110,262],[110,262],[165,190],[165,0],[320,0],[362,250],[338,512],[208,688],[-208,688],[-338,512],[-362,250],[-320,0]],-34,-15)});
part('gate','gate_teeth','paint','cream',b=>{b.note('Crooked teeth');[[-128,205,58],[-78,250,70],[-26,262,52],[26,262,78],[78,250,48],[126,208,66]].forEach(([x,z,l],i)=>b.wall([[x-23,z+14],[x+23,z+14],[x+15,z-l],[x-13,z-l+9]],-40-(i%2),-4))});
part('gate','gate_nose','paint','red',b=>{b.note('Nose');b.rings([[0,372,-30,60,60],[0,372,-75,66,66],[0,372,-112,44,44],[0,372,-124,18,18]],9,true)});
part('gate','gate_diamonds','paint','teal',b=>{b.note('Painted diamonds round the eyes');for(const s of [-1,1])b.wall([[s*165-0,350],[s*165+80,470],[s*165,625],[s*165-80,470]],-42,-30)});
part('gate','gate_eyes','paint','black',b=>{b.note('Bulging dark eyes and angry brows');for(const s of [-1,1]){b.dome(s*165,470,-42,50,58,30,10);b.bar(s*62,555,s*180,612,26,-56,-30);b.bar(s*175,610,s*262,592,20,-55,-30)}});
part('gate','gate_pupils','glow','glow',b=>{b.note('Pinprick pupils that glow in the dark');for(const s of [-1,1])b.dome(s*158,466,-70,10,12,8,6)},false);
part('gate','gate_lips','paint','red',b=>{b.note('Thick red lips in a grin, and round cheeks');for(const s of [-1,1]){b.bar(s*186,4,s*186,200,44,-58,-30);b.bar(s*186,196,s*122,282,44,-57,-30);b.bar(s*126,283,0,283,42,-58.5,-30);b.bar(s*196,190,s*268,330,26,-55,-30);b.dome(s*282,372,-34,38,38,16,9)}});
part('gate','gate_hair','fur','red',b=>{b.note('Tufts of hair');for(const s of [-1,1])for(const [x,z,q] of [[380,360,95],[400,470,100],[345,575,90],[250,665,70]])b.rings([[s*x,z,55,q*.7,q*.7],[s*x,z,20,q,q],[s*x,z,-10,q*.65,q*.65]],7,true)});
part('gate','gate_void','paint','black',b=>{b.note('Darkness behind the mouth');b.box(-190,45,-10,190,150,280)});
// ---------- elephant slide
part('elephant','elephant_body','paint','grey',b=>{b.note('Hollow body with a deck on top, legs and side walls');b.box(-190,-150,282,190,170,300);for(const s of [-1,1]){b.box(s*180-12,-150,60,s*180+12,170,400);for(const y of [-120,130])b.beam([s*150,y,-10],[s*150,y,290],38,7)}b.box(-192,-172,60,-66,-148,300);b.box(66,-172,60,192,-148,300);b.box(-66,-172,60,66,-148,282);
  for(const s of [-1,1])b.wall([[s*200,470],[s*300,520],[s*400,470],[s*420,330],[s*350,190],[s*240,170],[s*196,250]],-150,-128)});
part('elephant','elephant_trunk','paint','grey',b=>{b.note('The trunk is a slide');const a=[0,-150,296],c=[0,-600,52],e=[0,-760,40];for(const [p,q] of [[a,c],[c,e]]){const d=unit(sub(q,p)),p2=sub(p,mul(d,3));b.plank(p2,q,120,10);for(const s of [-1,1])b.plank(add(p2,[s*58,0,20]),add(q,[s*58,0,20]),10,46)}b.beam([0,-420,-10],[0,-420,140],14,7)});
part('elephant','elephant_steps','wood','wood',b=>{b.note('Steps up the back');for(let i=0;i<8;i++)b.box(-70,170+26*(7-i),36*i+18,70,204+26*(7-i),36*i+30);for(const s of [-1,1])b.plank([s*72,400,0],[s*72,176,300],8,30)});
part('elephant','elephant_face','face','grey',b=>{b.note('Flat painted face, open over the trunk');b.wall([[-200,250],[-66,250],[-66,430],[66,430],[66,250],[200,250],[215,400],[150,540],[-150,540],[-215,400]],-190,-168)});
part('elephant','elephant_eyes','paint','black',b=>{b.note('Sad dark eyes and heavy brows');for(const s of [-1,1]){b.dome(s*132,390,-190,30,34,20);b.bar(s*80,470,s*180,440,14,-200,-186)}});
part('elephant','elephant_tusks','paint','cream',b=>{b.note('Tusks, one of them snapped, and eye glints');b.path([[-125,-180,275],[-140,-270,225],[-130,-340,250]],20,6,6);b.path([[125,-180,275],[136,-240,245]],20,6,16);for(const s of [-1,1])b.box(s*132+6,-216,398,s*132+18,-202,410)});
// ---------- caterpillar tunnel
const ARCH=(R,r)=>{const o=(R)=>[[-R,-6],[-R,R*.75],[-R*.55,R*1.18],[R*.55,R*1.18],[R,R*.75],[R,-6]];return [...o(R),...o(r).reverse()]};
for(const [n,tint] of [['a','frog'],['b','mustard']])part('worm_'+n,'worm_'+n,'paint',tint,b=>{b.note('One hoop of the caterpillar tunnel');b.wall(ARCH(190,145).reverse(),-82,82)});
part('worm_head','worm_skull','paint','frog',b=>{b.note('Caterpillar head with feelers');b.wall([[-120,-6],[-120,150],[-70,205],[70,205],[120,150],[120,-6],[235,-6],[262,200],[205,390],[110,440],[-110,440],[-205,390],[-262,200],[-235,-6]],-60,80);for(const s of [-1,1]){b.path([[s*90,10,420],[s*140,0,520],[s*215,-20,560]],11,6,8);b.rings([[s*222,-22,540,14,14],[s*222,-22,562,26,26],[s*222,-22,586,14,14]],7)}});
part('worm_head','worm_face','face','cream',b=>{b.note('Flat painted face, cut round the mouth');b.wall([[-120,0],[-120,150],[-70,205],[70,205],[120,150],[120,0],[220,0],[244,200],[192,376],[104,422],[-104,422],[-192,376],[-244,200],[-220,0]],-76,-56)});
part('worm_head','worm_eyes','paint','black',b=>{b.note('Huge eyes');for(const s of [-1,1]){b.dome(s*98,310,-76,46,50,26,9);b.bar(s*36,372,s*150,392,14,-84,-70)}});
part('worm_head','worm_teeth','paint','cream',b=>{b.note('Teeth and eye glints');[[-92,176,46],[-48,204,40],[0,206,56],[48,204,36],[92,176,50]].forEach(([x,z,l],i)=>b.wall([[x-18,z+12],[x-9,z-l],[x+9,z-l+7],[x+18,z+12]],-84-(i%2),-58));for(const s of [-1,1])b.box(s*98+8,-112,322,s*98+26,-94,340)});
// ---------- playhouse
part('house','house_walls','wood','cream',b=>{b.note('Plank house with a doorway and windows');b.wall([[-180,-6],[-60,-6],[-60,190],[60,190],[60,-6],[180,-6],[180,240],[0,380],[-180,240]],-150,-138);b.wall([[-180,-6],[180,-6],[180,240],[0,380],[-180,240]],138,150);
  for(const s of [-1,1]){const x0=s*174-6,x1=s*174+6;b.box(x0,-139,-6,x1,139,95);b.box(x0,-139,185,x1,139,240);b.box(x0,-139,94,x1,-50,186);b.box(x0,50,94,x1,139,186)}});
part('house','house_roof','paint','teal',b=>{b.note('Sagging roof');for(const s of [-1,1])b.plank([s*222,0,214],[s*-6,0,392],350,12)});
part('house','house_boards','wood','dark',b=>{b.note('Boards nailed over one window, and the door hanging open');b.plank([184,-70,115],[184,70,160],7,22);b.plank([184,-70,168],[184,70,120],7,20);b.wall([[66,4],[150,4],[158,180],[70,186]].map(([x,z])=>[x,z]),-166,-152)});
// ---------- spider net
part('net','net_pole','paint','rust',b=>{b.note('Tall middle pole');b.beam([0,0,-10],[0,0,900],14,8,9)});
part('net','net_ropes','paint','red',b=>{b.note('Climbing net like a spider web');const N=8,P=(i,k)=>{const a=i/N*2*Math.PI;return [560*(1-k)*Math.cos(a),560*(1-k)*Math.sin(a),880*k]};for(let i=0;i<N;i++){b.beam(P(i,-.01),P(i,.985),5,4);for(let j=1;j<8;j++)b.beam(P(i,j*.115),P(i+1,j*.115),4,4)}});
// ---------- stumps, carousel, safety mats, hills
part('stumps','stumps','wood','bark',b=>{b.note('Tree stumps to jump across');[[0,0,50],[150,60,85],[290,-20,125],[430,70,165],[560,-40,210],[690,60,160],[820,-30,105],[950,40,60]].forEach(([x,y,h],i)=>b.beam([x,y,-12],[x+4,y,h],52+(i%3)*5,9,46+(i%3)*5))});
part('carousel','carousel_deck','wood','cream',b=>{b.note('Round deck of a carousel that no longer turns');b.beam([0,0,-8],[0,0,45],480,14)});
part('carousel','carousel_poles','paint','mustard',b=>{b.note('Middle drum and poles');b.beam([0,0,40],[0,0,420],80,8);for(let i=0;i<7;i++){const a=i/7*2*Math.PI;b.beam([430*Math.cos(a),430*Math.sin(a),40],[430*Math.cos(a),430*Math.sin(a),420],7,6)}});
part('carousel','carousel_roof','paint','red',b=>{b.note('Striped roof, faded to one red');b.rings([[0,0,405,530,530],[0,0,440,530,530],[0,0,640,60,60]],14)});
for(const [n,w,d,tint] of [['mat_long',700,380,'teal'],['mat_square',560,560,'red'],['mat_small',420,300,'mustard']])part(n,n,'stone',tint,b=>{b.note('Rubber safety mat');b.box(-w,-d,-6,w,d,3)});
part('hill','hill','hill','grass',b=>{b.note('Grass hill');b.rings([[0,0,-14,880,800],[0,0,0,850,770],[0,0,70,560,500],[0,0,118,280,250],[0,0,130,120,110]],14)});
part('ground','ground_slab','hill','grass',b=>{b.note('The ground of the whole playground');b.box(-6000,-6000,-30,6000,6000,0)},false,true);
part('ground','ground_path','hill','path',b=>{b.note('Worn dirt paths');b.box(-130,-5650,-2,130,1300,1.5);b.box(-4100,-130,-2,-1300,130,1.2);b.box(1300,-130,-2,4100,130,1.2);
  const ring=(cx,cy,R,w,N,z)=>{for(let i=0;i<N;i++){const p=(i,q)=>{const a=i/N*2*Math.PI;return [cx+q*Math.cos(a),cy+q*Math.sin(a)]};b.ext('xy(-2 mm)',[p(i,R-w),p(i,R+w),p(i+1.01,R+w),p(i+1.01,R-w)],z+2+(i%2)*.2)}};ring(0,-600,1300,120,24,1.7);ring(0,0,4100,130,40,1.9)},false,true);
// ---------- dead trees
const tree=(name,s0,h,lean)=>part(name,name,'wood','bark',b=>{seed=s0;b.note('Bare trunk and crooked branches');const T=[[0,0,-30],[lean*.2,8,h*.28],[lean*.7,-14,h*.55],[lean,10,h*.8],[lean*1.5,26,h]];const w=[44,31,23,14,5];
  T.slice(1).forEach((q,i)=>b.beam(i?sub(T[i],mul(unit(sub(q,T[i])),w[i]*.4)):T[0],q,w[i],7,w[i+1]));
  for(let i=0;i<8;i++){const k=.34+.6*i/8,u=k*4,j=Math.min(3,Math.floor(u)),p=add(T[j],mul(sub(T[j+1],T[j]),u-j)),a=i*2.4+rnd(),L=(1.05-k)*h*.62*(.8+.5*rnd()),R=(w[j]+(w[j+1]-w[j])*(u-j))*.55;
    const c=Math.cos(a),s=Math.sin(a),q=add(p,[c*L*.55,s*L*.55,L*(.12+.3*rnd())]),e=add(q,[c*L*.35+s*L*.25,s*L*.35-c*L*.25,L*(.25+.3*rnd())]),g=add(q,[c*L*.4-s*L*.3,s*L*.4+c*L*.3,-L*.08]);b.path([p,q,e],R,5,2.2);b.beam(q,g,R*.45,4,1.8)}});
const thin=(name,s0,h,lean)=>part(name,name,'wood','bark',b=>{seed=s0;b.note('Simple dead tree for further away');b.beam([0,0,-30],[lean*.5,0,h*.5],36,5,20);b.beam([lean*.5,0,h*.49],[lean*1.4,20,h],20,5,4);
  for(let i=0;i<7;i++){const k=.36+.09*i,a=i*2.4+rnd(),L=(1.1-k)*h*.62,c=Math.cos(a),s=Math.sin(a),p=[lean*k,0,h*k],q=add(p,[c*L*.6,s*L*.6,L*.3]);b.beam(p,q,10,3,6);b.beam(q,add(q,[c*L*.3+s*L*.3,s*L*.3-c*L*.3,L*.35]),6,3,1.5);b.beam(q,add(q,[c*L*.4-s*L*.35,s*L*.4+c*L*.35,-L*.05]),5,3,1.5)}});
thin('tree_c',11,1080,90);thin('tree_d',29,860,-120);
tree('tree_a',11,1050,90);tree('tree_b',29,820,-120);
// ---------- lamps, fence, bench, bin, balloons
part('lamp','lamp_pole','paint','dark',b=>{b.note('Bent street lamp');b.beam([0,0,-10],[0,0,40],20,8,14);b.beam([0,0,20],[0,0,560],8,6);b.path([[0,0,550],[0,-40,610],[0,-110,625]],7,6);b.rings([[0,-120,604,38,34],[0,-120,628,26,22],[0,-120,642,8,8]],8)});
part('lamp','lamp_bulb','glow','glow',b=>{b.note('Bulb');b.rings([[0,-120,592,16,14],[0,-120,606,24,21]],8)},false);
part('fence','fence_bars','paint','dark',b=>{b.note('Tall iron spikes, too close to squeeze through');for(let i=0;i<16;i++){const x=-375+50*i;b.beam([x,0,-5],[x,0,505+((i*7)%3)*14],6,3,1.2)}b.box(-400,8,190,400,15,203);b.box(-400,8,430,400,15,443);b.beam([-400,24,-10],[-400,24,520],9,4)},false);
part('fence','fence_boards','wood','wood',b=>{b.note('Rough boards along the bottom');for(let i=0;i<8;i++)b.box(-399+100*i,8+(i%2)*3,-6,-303+100*i,14+(i%2)*3,128+((i*5)%4)*9)},false);
part('bench','bench','wood','wood',b=>{b.note('Rotting bench');for(const y of [-28,0,28])b.box(-130,y-12,52,130,y+12,59);b.plank([-130,48,88],[130,48,88],8,22);b.plank([-126,52,118],[118,52,112],8,20);for(const x of [-100,100]){b.box(x-7,-36,-5,x+7,36,53);b.box(x-6,34,0,x+6,44,132)}});
part('bin','bin','paint','rust',b=>{b.note('Dented bin');b.rings([[0,0,-5,34,34],[0,0,60,38,36],[3,0,112,42,40]],9)});
part('bin','bin_hole','paint','black',b=>{b.note('Dark inside');b.rings([[3,0,100,36,34],[3,0,114,36,34]],9)});
part('balloons','balloons','paint','red',b=>{b.note('Three balloons');for(const [x,y,z] of [[0,0,330],[-42,14,285],[40,20,270]])b.rings([[x,y,z-40,5,5],[x,y,z-18,24,24],[x,y,z+8,32,32],[x,y,z+30,22,22],[x,y,z+38,8,8]],8)},false);
part('balloons','balloon_strings','paint','cream',b=>{b.note('Strings');for(const [x,y,z] of [[0,0,295],[-42,14,250],[40,20,235]])b.beam([x*.1,y*.1,0],[x,y,z],.9,3)},false);

// ---------- where everything stands. Metres, game axes: x right, z towards the start, turn in degrees
at('fort',0,-22);
at('swing_frame',-18,-5,90);for(const [k,z] of [['swing',-9.2],['swing',-6.4],['swing',-3.6],['swing_broken',-.8]])at(k,-18,z,90,5);
at('dome',17,-5);at('bars',-10.5,10,0);
at('spinner_base',10,8);at('spinner',10,8);
at('seesaw',20,16,25);at('seesaw',25,11,5);
at('sandbox',-23,17);at('doll',-23.5,16.2,20,.45);at('doll_hand',-20.6,18.4,35,.2);at('bucket',-25.8,20,140,.12);
at('pipe',22.4,-20,0);at('pipe',25.9,-20,0);at('pipe',24.15,-20,0,2.86);
'help'.split('').forEach((k,i)=>{const x=-24+2.15*i;for(let j=0;j<=i;j++)at('block',x,-20,0,2*j);at('letter_'+k,x,-20,0,2*i)});
at('teddy',-5,21,165);at('gate',0,57.2,180);
at('rabbit',7,20,200);at('duck',10.5,22.5,170);at('frog',4.2,22.6,190);at('rabbit',14,20.5,150);
at('ground',0,0);
at('net',0,-46);at('swing_frame',25,-46,0);for(const [k,x] of [['swing',20.8],['swing_broken',23.6],['swing',26.4],['swing',29.2]])at(k,x,-46,0,5);
at('house',-46,-47,35);at('house',-37,-50,-10);at('house',-50,-37,70);at('elephant',46,-44,-40);
at('worm_head',47,8.3,0);for(let i=0;i<8;i++)at(i%2?'worm_b':'worm_a',47+[0,0,.15,.4,.75,1.15,1.6,2.1][i],6.6-1.68*i,[0,0,-6,-10,-13,-15,-16,-17][i]);
at('carousel',-46,2);[['rabbit',20],['duck',92],['frog',164],['rabbit',236],['duck',308]].forEach(([k,a])=>at(k,r(-46+3.1*Math.cos(a*D)),r(2-3.1*Math.sin(a*D)),a,.45));
at('stumps',28,45,12);at('hill',47,42,20);at('hill',-44,-20,70);at('hill',-20,48,0);at('dome',-46,40);at('bars',-47,24,90);at('pipe',50,26,60);at('seesaw',20,51.5,-10);at('seesaw',46,-24,70);
at('frog',9,-42,30);at('duck',-12,-40,-30);at('rabbit',36,30,220);at('frog',-33,37,150);
at('mat_long',-18,-5,90);at('mat_square',17,-5);at('mat_long',25,-46);at('mat_square',-46,40);at('mat_small',8.8,21.2);at('mat_long',-10.5,10);
const LAMPS=[[-6,2,90],[7,-11,-60],[-13,-14,100],[27,3,-90],[4,28,0],[-28,8,60],[17,26,20],[6,51,-60],[-7,-39,30],[34,-39,60],[-41,-41,-150],[41,14,90],[-39,-5,-60],[-37,32,-60],[33,38,120],[41,-14,60]];LAMPS.forEach(([x,z,t])=>at('lamp',x,z,t));
at('bench',-3.4,13,160);at('bench',6.5,2.5,-100);at('bench',-13,3.5,80);at('bin',-5.6,13.6);at('bin',7.2,.2);at('balloons',-2.3,13.4,0,.6);
for(let i=0;i<15;i++){const k=-56+8*i;at('fence',k,-60,0);at('fence',k,60,180);at('fence',-60,k,90);at('fence',60,k,-90)}
for(const [x,z] of [[-31,-30],[-13,-32],[12,-32],[31,-29],[32,-10],[31,24],[-31,-3],[-32,29],[-14,30],[26,31],[-9,-9],[14,14.5],[-55,-55],[55,-54],[55,55],[-54,54],[54,-32],[-55,-8],[-28,-53],[12,-55],[36,54],[-32,55],[-55,14],[38,-28],[-34,-32]])at((Math.max(Math.abs(x),Math.abs(z))>36?['tree_d','tree_c']:['tree_b','tree_a'])[LAYOUT.length%2],x,z,(x*37+z*11)%360);
for(let i=0;i<32;i++){const a=i/32*2*Math.PI+.1,q=(66+(i*5)%9)/Math.max(Math.abs(Math.cos(a)),Math.abs(Math.sin(a)));at(i%2?'tree_c':'tree_d',r(Math.cos(a)*q),r(Math.sin(a)*q),(i*97)%360)}

fs.writeFileSync(OUT,JSON.stringify({parts:PARTS,pieces:PIECES,layout:LAYOUT,lamps:LAMPS},null,1));
let a='partdown 3\nassembly "Abandoned playground" {\n',j='';const seen={};
LAYOUT.forEach((o,i)=>{a+=`  frame at${i} = place(origin: ${v3([o.x*100,-o.z*100,o.y*100])}, z: [0, 0, 1], x: [${Math.cos(o.turn*D).toFixed(5)}, ${Math.sin(o.turn*D).toFixed(5)}, 0])\n`;
  for(const p of PIECES[o.piece]){seen[p]=(seen[p]||0)+1;const n=seen[p]>1?p+'_'+seen[p]:p;a+=`  use ${n} = part("${p}.part")\n`;j+=`  joint ${n}_on = fixed(at${i}, ${n}.seat, same_way: true)\n`}});
fs.writeFileSync(P+'main.asm.txt',a+j+'}\n');
fs.writeFileSync(P+'design.json',JSON.stringify({v:1,title:'Abandoned playground',units:'metric',couldInjure:false,hideNote:true,risks:[],suggest:[{title:'Try it',about:'Walk past the swings at night'},{title:'Build it',about:'Print it as a tabletop diorama'}]}));
fs.writeFileSync(P+'change.json',JSON.stringify({title:'Build the abandoned playground',reason:''}));
console.log(Object.keys(PARTS).length,'parts',LAYOUT.length,'placed');
