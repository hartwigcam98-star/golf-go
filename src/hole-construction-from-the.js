/* ---------- hole construction from the mapped course (OpenStreetMap, yards) ---------- */
const LIE_CODES=['fescue','rough','fairway','tee','green','sand','water','cut'];   // v102: 7 = first cut, a 2-3 yd band outside each fairway
function mkPoly(pts,kind){let x0=1e9,y0=1e9,x1=-1e9,y1=-1e9,a=0,cx=0,cy=0;
  for(let i=0;i<pts.length;i++){const p=pts[i],q=pts[(i+1)%pts.length];x0=Math.min(x0,p[0]);y0=Math.min(y0,p[1]);x1=Math.max(x1,p[0]);y1=Math.max(y1,p[1]);const cr=p[0]*q[1]-q[0]*p[1];a+=cr;cx+=(p[0]+q[0])*cr;cy+=(p[1]+q[1])*cr;}
  a/=2;return{pts,kind,bb:[x0,y0,x1,y1],area:Math.abs(a),x:a?cx/(6*a):(x0+x1)/2,y:a?cy/(6*a):(y0+y1)/2};}
/* map fix (course QA): a bunker drawn over a green (Cambrian Ridge's map has several) is slid straight off it, away from the
   green's centre, until it only touches the edge; bunkers that just kiss the collar are left alone */
// share of A's whole-yard points that are also in B. Row by row: each row's edge crossings are worked out once (the same sum
// inPoly does, so every point gets exactly the answer inPoly would give) instead of testing every edge at every point; a big
// waste area over a green (The Lido) took ~25 s to open its first hole the old way
function polyRow(P,y){const p=P.pts,r=[];for(let i=0,j=p.length-1;i<p.length;j=i++){const yi=p[i][1],yj=p[j][1];if((yi>y)!==(yj>y))r.push((p[j][0]-p[i][0])*(y-yi)/(yj-yi)+p[i][0]);}return r.sort((u,v)=>u-v);}
function polyOverlap(A,B){let n=0,o=0;const a=A.bb,b=B.bb;
  for(let y=Math.ceil(a[1]);y<=a[3];y++){const XA=polyRow(A,y);if(!XA.length)continue;const XB=y>=b[1]&&y<=b[3]?polyRow(B,y):null;let ka=0,kb=0;
    for(let x=Math.ceil(a[0]);x<=a[2];x++){while(ka<XA.length&&XA[ka]<=x)ka++;if(!((XA.length-ka)&1))continue;n++;   // inside A: an odd number of crossings to its right
      if(XB&&x>=b[0]&&x<=b[2]){while(kb<XB.length&&XB[kb]<=x)kb++;if((XB.length-kb)&1)o++;}}}
  return n?o/n:0;}
function bunkerOffGreen(P,greens){let G0=null,ov=0;for(const Gp of greens){if(Gp.bb[0]>P.bb[2]||Gp.bb[2]<P.bb[0]||Gp.bb[1]>P.bb[3]||Gp.bb[3]<P.bb[1])continue;const o=polyOverlap(P,Gp);if(o>ov){ov=o;G0=Gp;}}
  if(ov<.1)return P;let dx=P.x-G0.x,dy=P.y-G0.y;const l=Math.hypot(dx,dy)||1;dx/=l;dy/=l;
  for(let s=1;s<=30;s++){const Q=mkPoly(P.pts.map(p=>[p[0]+dx*s,p[1]+dy*s]),P.kind);if(polyOverlap(Q,G0)<.03&&!greens.some(g2=>g2!==G0&&polyOverlap(Q,g2)>.03))return Q;}
  return P;}
function inPoly(P,x,y){const b=P.bb;if(x<b[0]||x>b[2]||y<b[1]||y>b[3])return false;let c=false;const p=P.pts;
  for(let i=0,j=p.length-1;i<p.length;j=i++){const yi=p[i][1],yj=p[j][1];if((yi>y)!==(yj>y)&&x<(p[j][0]-p[i][0])*(y-yi)/(yj-yi)+p[i][0])c=!c;}return c;}
// signed distance: negative inside
function polyDist(P,x,y,cap=30){const b=P.bb;if(x<b[0]-cap||x>b[2]+cap||y<b[1]-cap||y>b[3]+cap)return cap;const p=P.pts;let m=1e9;
  for(let i=0,j=p.length-1;i<p.length;j=i++)m=Math.min(m,distSeg(x,y,p[j][0],p[j][1],p[i][0],p[i][1]));return inPoly(P,x,y)?-m:m;}
function fillPolyGrid(g,P,code,nx,ny,x0,y0){const p=P.pts;
  for(let j=Math.max(0,Math.floor(P.bb[1]-y0));j<=Math.min(ny-1,Math.ceil(P.bb[3]-y0));j++){const y=y0+j+.5,xs=[];
    for(let i=0,k=p.length-1;i<p.length;k=i++){const yi=p[i][1],yk=p[k][1];if((yi>y)!==(yk>y))xs.push((p[k][0]-p[i][0])*(y-yi)/(yk-yi)+p[i][0]);}
    xs.sort((a,b)=>a-b);for(let q=0;q+1<xs.length;q+=2){const a=Math.max(0,Math.ceil(xs[q]-x0-.5)),b=Math.min(nx-1,Math.floor(xs[q+1]-x0-.5));for(let i=a;i<=b;i++)g[j*nx+i]=code;}}}
function chamfer(dist,nx,ny){const a=1,d=1.414;
  for(let j=0;j<ny;j++)for(let i=0;i<nx;i++){let v=dist[j*nx+i];if(i>0)v=Math.min(v,dist[j*nx+i-1]+a);if(j>0){v=Math.min(v,dist[(j-1)*nx+i]+a);if(i>0)v=Math.min(v,dist[(j-1)*nx+i-1]+d);if(i<nx-1)v=Math.min(v,dist[(j-1)*nx+i+1]+d);}dist[j*nx+i]=v;}
  for(let j=ny-1;j>=0;j--)for(let i=nx-1;i>=0;i--){let v=dist[j*nx+i];if(i<nx-1)v=Math.min(v,dist[j*nx+i+1]+a);if(j<ny-1){v=Math.min(v,dist[(j+1)*nx+i]+a);if(i<nx-1)v=Math.min(v,dist[(j+1)*nx+i+1]+d);if(i>0)v=Math.min(v,dist[(j+1)*nx+i-1]+d);}dist[j*nx+i]=v;}}
/* ---------- sets of tees (Oct 2026): 0 = the course's own tees (the furthest back), 1 and 2 = the next two mapped tee boxes
   forward on each hole. Where the map has no such tee box, a tee is laid on the hole line (clear of water and sand) at about 6%
   shorter than the set behind it. The daily round, challenges and course records always play set 0. ---------- */
let TEE=0;
const TEE_HUE={black:'#1b1b1b',navy:'#1d2b57',blue:'#2f63c8',white:'#f2f1ec',gold:'#d9ae2f',yellow:'#e8c832',green:'#2f8a45',red:'#c8312a',silver:'#b9bec4',gray:'#8d9298',grey:'#8d9298',purple:'#6a3b9c',orange:'#e57c22',copper:'#b46a3c',tan:'#c9ad80',teal:'#2b8f8a',maroon:'#7a2232',burgundy:'#7a2232',bronze:'#9c6b32',platinum:'#d8d8d4',royal:'#2346a8',jade:'#3d9a72'};
const teeHue=n=>{const m=/[a-z]+/g,w=String(n||'').toLowerCase().match(m)||[];for(const x of w)if(TEE_HUE[x])return TEE_HUE[x];return null;};
const TEE_MK=(t,K=CUR)=>teeHue(teeNameOf(K,t))||(t===1?'#f2f1ec':t===2?'#d9ae2f':'#1b1b1b');   // marker colours: the colour in the set's name, else black / white / gold
const TEE_NAME=['','Middle tees','Forward tees'];
const teeNameOf=(K,t)=>t?(TEECARD[K.id]&&TEECARD[K.id].s[t-1]?TEECARD[K.id].s[t-1][0]:TEE_NAME[t]):(TEECARD[K.id]&&TEECARD[K.id].n)||K.tees,teeName=(t=TEE)=>teeNameOf(CUR,t);
/* the second and third sets on each course's scorecard (Oct 2026): names, and per-hole yards in the game's hole order next to the back set's (b) */
/*@data TEECARD*/
const TEESPOT={};
const teeSpots=i=>i===TB.length?[{p:rangeOf(CUR).line[0],k:0,pl:0}]:teeSpotsOf(CUR,i);
function teeSpotsOf(K,i){const cc=TEESPOT[K.id]||(TEESPOT[K.id]=[]);if(cc[i])return cc[i];hfixApply(K.course,K.id);
  const CO=K.course,H=CO.holes,L=H[i].line,dd=(a,b)=>hyp(a[0]-b[0],a[1]-b[1]);let len=0;for(let k=1;k<L.length;k++)len+=dd(L[k-1],L[k]);
  const sd=(p,a,b)=>{const vx=b[0]-a[0],vy=b[1]-a[1],t=((p[0]-a[0])*vx+(p[1]-a[1])*vy)/(vx*vx+vy*vy||1),u=Math.max(-1,Math.min(1,t));return[hyp(a[0]+vx*u-p[0],a[1]+vy*u-p[1]),t];};
  const inRaw=(P,x,y)=>{let r=false;for(let a=0,b=P.length-1;a<P.length;b=a++){const[xa,ya]=P[a],[xb,yb]=P[b];if((ya>y)!==(yb>y)&&x<(xb-xa)*(y-ya)/(yb-ya)+xa)r=!r;}return r;};
  const wet=p=>['water','bunker'].some(k=>(CO.polys[k]||[]).some(P=>inRaw(P,p[0],p[1])));
  const cand=[];
  for(const P of CO.polys.tee||[]){let x=0,y=0;for(const q of P){x+=q[0];y+=q[1];}const p=[x/P.length,y/P.length],[d,t]=sd(p,L[0],L[1]);if(d>22||t>.6)continue;
    let own=true;for(let j=0;j<H.length&&own;j++)if(j!==i&&sd(p,H[j].line[0],H[j].line[1])[0]<d)own=false;   // a tee box nearer another hole's opening line is that hole's
    if(own)cand.push({p,k:0,pl:dd(p,L[1])+len-dd(L[0],L[1])});}
  cand.sort((a,b)=>b.pl-a.pl);
  const along=s=>{for(let k=0;k<L.length-1;k++){const g=dd(L[k],L[k+1]);if(s<=g||k===L.length-2){const t=Math.min(1,s/g);return{p:[L[k][0]+(L[k+1][0]-L[k][0])*t,L[k][1]+(L[k+1][1]-L[k][1])*t],k};}s-=g;}};
  const out=[{p:L[0],k:0,pl:len}];
  const card=TEECARD[K.id];
  for(const n of[1,2]){const prev=out[n-1];let c=null;
    if(card&&card.s[n-1]){   // the scorecard's set: its yardage on this hole, scaled to the mapped hole, on the nearest tee box or on the line
      const cy=card.s[n-1][1][i],by=card.b[i],tg=len*cy/by,tol=Math.max(8,tg*.05);
      if(cy>=(n===1?by:card.s[n-2][1][i])-2)c=prev;   // the card shares the tee behind on this hole
      else{let bd=1e9;for(const q of cand)if(q.pl<=prev.pl-3&&Math.abs(q.pl-tg)<=tol&&Math.abs(q.pl-tg)<bd){bd=Math.abs(q.pl-tg);c=q;}
        if(!c){let s=len-Math.min(tg,prev.pl-3);while(s<len*.45&&wet(along(s).p))s+=5;const a=along(s);c=s<len*.45&&!wet(a.p)?{p:a.p,k:a.k,pl:len-s,syn:1}:prev;}}
      out.push(c);continue;}
    c=cand.find(c=>c.pl<=prev.pl-8&&c.pl>=len*(n===1?.78:.6));
    if(!c){let s=len-(prev.pl-Math.max(10,len*.06));while(s<len*.45&&wet(along(s).p))s+=5;const a=along(s);c=s<len*.45&&!wet(a.p)?{p:a.p,k:a.k,pl:len-s,syn:1}:prev;}   // a tee laid on the line
    out.push(c);}
  return cc[i]=out;}
function teeUse(t){t=t>0&&t<3?t|0:0;if(t!==TEE){TEE=t;setCourseRun(CUR,false);}}   // a saved round's tees
/* ---------- the driving range (Oct 2026): each course's mapped range, played as one more "hole" (index TB.length). The tee is at the
   end nearest the clubhouse and the first tee; a target green sits about 150 yd out; every ball comes back to the mat. ---------- */
const RANGES={},RANGE_D={par:4,tip:'',green:{elev:.35}};
/* ranges traced from aerial photos where the map has none (Oct 2026): per course, the outline in the course's yards and the hitting end */
const RANGEX={"trueblue":[{"P":[[-57,-378],[55,-378],[82,-450],[131,-605],[126,-660],[104,-680],[33,-706],[-21,-752],[-70,-778],[-157,-736],[-163,-710],[-97,-670],[-70,-585],[-65,-495],[-62,-398]],"t":[0,-392]}],"rossbridge":[{"P":[[41,-117],[186,-165],[177,-208],[132,-278],[123,-353],[86,-439],[32,-471],[-18,-474],[-68,-445],[-68,-364],[-55,-278],[-32,-203],[-5,-149]],"t":[114,-165]}],"caledonia":[{"P":[[349.3,1073.0],[461.3,1073.0],[488.3,1001.0],[537.2,846.0],[532.2,791.0],[510.2,771.0],[439.3,745.0],[385.3,699.0],[336.3,673.0],[249.3,715.0],[243.3,741.0],[309.3,781.0],[336.3,866.0],[341.3,956.0],[344.3,1053.0]],"t":[406.3,1059.0]}],"crsc":[{"P":[[-264,20],[-223,99],[-236,174],[-273,227],[-332,291],[-364,344],[-445,371],[-486,344],[-523,280],[-559,190],[-600,68],[-523,30],[-486,20],[-450,44],[-427,14],[-305,9]],"t":[-273,68]}],"farmlinks":[{"P":[[-154,818],[-95,815],[-14,940],[-41,953],[-105,1027],[-165,1091],[-214,1142],[-240,1149],[-262,1117],[-311,1014],[-316,982],[-257,959],[-214,892],[-165,821]],"t":[-51,879]}],"dove":[{"P":[[-745,41],[-604,22],[-599,118],[-609,360],[-636,430],[-737,430],[-745,245]],"t":[-689,67]}],"crls":[{"P":[[-264.0,20.0],[-223.0,99.0],[-236.0,174.0],[-273.0,227.0],[-332.0,291.0],[-364.0,344.0],[-445.0,371.0],[-486.0,344.0],[-523.0,280.0],[-559.0,190.0],[-600.0,68.0],[-523.0,30.0],[-486.0,20.0],[-450.0,44.0],[-427.0,14.0],[-305.0,9.0]],"t":[-273.0,68.0]}],"legends":[{"P":[[485,488],[542,497],[599,533],[752,568],[816,595],[822,710],[752,763],[657,745],[542,665],[485,586]],"t":[510,533]}],"lehman":[{"P":[[-1526,113],[-1453,143],[-1363,177],[-1374,226],[-1405,249],[-1426,317],[-1489,400],[-1516,437],[-1584,445],[-1595,392],[-1553,287],[-1532,189]],"t":[-1416,181]}],"lookout":[{"P":[[-886,652],[-718,647],[-655,707],[-650,837],[-691,853],[-791,837],[-873,804],[-886,745]],"t":[-873,728]}],"northfork":[{"P":[[-363,119],[-245,115],[-253,-4],[-275,-158],[-302,-219],[-390,-227],[-429,-212],[-401,-119],[-368,-27],[-365,81]],"t":[-305,96]}],"orangeburg":[{"P":[[-409,-139],[-336,-169],[-205,-186],[-185,-139],[-185,70],[-230,90],[-279,90],[-323,41],[-368,-47],[-401,-105]],"t":[-246,80]}],"royal":[{"P":[[-176,-631],[3,-623],[108,-581],[150,-512],[145,-450],[76,-435],[-50,-462],[-155,-473],[-187,-542]],"t":[124,-496]}],"legend":[{"P":[[-720,-1100],[-600,-1110],[-600,-1200],[-640,-1300],[-660,-1400],[-720,-1440],[-800,-1440],[-830,-1380],[-790,-1250],[-760,-1150]],"t":[-680,-1125]}],"heritage":[{"P":[[1679.6,-148.4],[1791.6,-148.4],[1818.6,-220.4],[1867.6,-375.4],[1862.6,-430.4],[1840.6,-450.4],[1769.6,-476.4],[1715.6,-522.4],[1666.6,-548.4],[1579.6,-506.4],[1573.6,-480.4],[1639.6,-440.4],[1666.6,-355.4],[1671.6,-265.4],[1674.6,-168.4]],"t":[1736.6,-162.4]}],"preserve":[{"P":[[-255,-610],[-120,-632],[30,-628],[82,-592],[96,-520],[62,-472],[-60,-492],[-160,-522],[-255,-530]],"t":[-238,-570]}],"interlachen":[{"P":[[-505,-30],[-420,-25],[-330,-15],[-250,10],[-200,40],[-195,110],[-260,110],[-360,72],[-460,70],[-505,50]],"t":[-212,75]}],"wyboo":[{"P":[[-341.9,309.1],[-121.9,299.1],[-121.9,369.1],[-151.9,549.1],[-251.9,564.1],[-341.9,529.1]],"t":[-236.9,321.1]}],"wilderness":[{"P":[[-215,-390],[-120,-412],[-70,-360],[-40,-250],[-10,-170],[-20,-112],[-110,-122],[-190,-160],[-226,-262]],"t":[-60,-135]}],"chaska":[{"P":[[105,-28],[250,-8],[262,-90],[320,-200],[330,-280],[270,-332],[205,-330],[178,-262],[165,-200],[128,-120]],"t":[180,-52]}],"jewel":[{"P":[[160,10],[300,10],[306,-120],[300,-240],[270,-300],[190,-300],[150,-220],[150,-80]],"t":[240,-12]}],"willingers":[{"P":[[-374.1,330.3],[-424.0,267.7],[-652.2,430.6],[-583.6,516.6]],"t":[-406.9,305.2]}],"santee":[{"P":[[152.0,-516.1],[236.0,-516.1],[242.0,-806.1],[146.0,-806.1]],"t":[194.0,-526.1]}],"desertcanyon":[{"P":[[-28.1,25.9],[-100.8,-16.1],[-251.0,232.1],[-167.9,280.1]],"t":[-69.5,13.6]}],"jacks":[{"P":[[-318.3,351.3],[-273.7,351.3],[-259.3,81.8],[-318.3,72.3]],"t":[-297.3,341.9]}],"dacotah":[{"P":[[108,-410],[230,-430],[285,-452],[330,-445],[440,-435],[440,-300],[400,-290],[240,-318],[108,-325]],"t":[128,-368]}],"kingsnorth":[{"P":[[117.9,566.5],[45.1,608.5],[184.9,862.6],[268.0,814.6]],"t":[86.5,596.1]}],"lawsonia":[{"P":[[137.9,111.5],[179.9,38.8],[-68.2,-111.4],[-116.2,-28.3]],"t":[150.3,70.1]}],"rushcreek":[{"P":[[540,292],[700,284],[792,276],[806,300],[808,345],[800,420],[690,428],[540,424]],"t":[790,330]}],"tiburon":[{"P":[[-655,502],[-541,502],[-536,927],[-700,927],[-700,858],[-665,833],[-660,559]],"t":[-625,893]}],"lesueur":[{"P":[[-176.7,-212.9],[-154.9,-294.0],[-433.5,-374.9],[-458.3,-282.2]],"t":[-175.4,-256.1]}],"whispering":[{"P":[[-300,-418],[-88,-418],[-88,-350],[-300,-350]],"t":[-98,-385]}],"foxhollow":[{"P":[[-500,20],[-500,95],[-560,140],[-780,150],[-790,110],[-740,70],[-600,38],[-560,15]],"t":[-515,55]}],"greenhaven":[{"P":[[265,-645],[570,-645],[570,-475],[265,-475]],"t":[278,-560]}],"newrichmond":[{"P":[[-300,172],[-182,172],[-182,300],[-190,470],[-296,470],[-302,300]],"t":[-240,182]}],"clifton":[{"P":[[172.1,220.8],[99.3,262.8],[239.1,517.0],[322.3,469.0]],"t":[140.7,250.5]}],"majesticoaks":[{"P":[[-112.0,-334.0],[-94.0,-352.0],[-58.0,-406.0],[-16.0,-460.0],[38.0,-496.0],[98.0,-502.0],[122.0,-472.0],[134.0,-430.0],[110.0,-400.0],[68.0,-352.0],[20.0,-310.0],[-16.0,-286.0],[-40.0,-262.0],[-76.0,-268.0]],"t":[-91.0,-301.0]}],"sandhollow":[{"P":[[-266,556],[-234,572],[-114,692],[-170,724],[-202,772],[-234,820],[-298,852],[-410,876],[-490,860],[-514,804],[-498,756],[-442,708],[-378,676],[-330,636],[-282,588]],"t":[-185,630]}],"pioneercreek":[{"P":[[355.4,47.5],[333.7,128.7],[612.2,209.5],[637.1,116.8]],"t":[354.2,90.7]}],"rumriver":[{"P":[[-132.89999389648438,-179.0],[-134.39999389648438,-164.0],[-143.60000610351562,-148.0],[-162.5,-118.5],[-253.0,10.5],[-259.0,17.100000381469727],[-303.70001220703125,23.0],[-310.79998779296875,22.600000381469727],[-316.1000061035156,19.0],[-321.1000061035156,12.0],[-325.70001220703125,-0.6000000238418579],[-327.0,-11.600000381469727],[-326.29998779296875,-15.800000190734863],[-254.3000030517578,-129.8000030517578],[-191.5,-207.5],[-168.8000030517578,-212.5],[-148.3000030517578,-202.1999969482422],[-137.89999389648438,-191.1999969482422]],"t":[-309.1,4.5]}],"monarchbeach":[{"P":[[-226.4,59.0],[-153.6,101.0],[-3.4,-147.1],[-86.6,-195.1]],"t":[-185.0,71.3]}],"ranchlaguna":[{"P":[[-238.2,39.1],[-290.7,68.2],[-184.1,268.6],[-124.6,235.7]],"t":[-259.6,62.4]}],"tustinranch":[{"P":[[88,-112],[398,-112],[398,-12],[88,-8]],"t":[385,-60]}],"tpctampa":[{"P":[[535,-535],[615,-535],[640,-480],[640,-260],[615,-210],[505,-210],[470,-300],[478,-420],[505,-480]],"t":[575,-526]}],"lakejovita":[{"P":[[400,600],[720,585],[725,725],[400,712]],"t":[410,668]}],"lakejovitasouth":[{"P":[[-128,-425],[-60,-436],[60,-418],[150,-428],[205,-400],[212,-285],[195,-272],[-128,-272]],"t":[-112,-345]}],"lely":[{"P":[[-430,-540],[-335,-540],[-315,-470],[-300,-420],[-290,-330],[-290,-260],[-380,-260],[-392,-330],[-400,-430],[-430,-470]],"t":[-380,-505]}],"portludlow":[{"P":[[-255,-350],[-252,-385],[-262,-410],[-290,-410],[-295,-440],[-300,-460],[-312,-470],[-328,-497],[-350,-505],[-370,-492],[-395,-492],[-425,-505],[-450,-505],[-462,-520],[-480,-512],[-510,-485],[-515,-460],[-505,-445],[-480,-430],[-455,-408],[-430,-388],[-400,-378],[-370,-373],[-330,-352],[-300,-362],[-275,-325],[-262,-335]],"t":[-264,-350]}]};
/* courses that use another course's range (theirs isn't on the photos or the map): the range session plays on that course and comes back for the first tee */
const RANGE_AT={"valley":"rossbridge","ridge":"rossbridge","gnlake":"gnlinks","sandbox":"sandvalley","gnshort":"gnlinks"};
function rangeOf(K){if(RANGE_AT[K.id])return true;if(RANGES[K.id]!==undefined)return RANGES[K.id];hfixApply(K.course,K.id);const CO=K.course,R=CO.polys.range||[],H=CO.holes;
  const cen=P=>{let x=0,y=0;for(const q of P){x+=q[0];y+=q[1];}return[x/P.length,y/P.length];};
  const refs0=[H[0].line[0],H[H.length-1].pin,...(CO.polys.clubhouse||[]).map(cen)];let best=null;
  for(const E of [...R,...(RANGEX[K.id]||[])]){const P=E.P||E,refs=E.t?[E.t]:refs0;const c=cen(P);let sxx=0,syy=0,sxy=0;for(const q of P){const dx=q[0]-c[0],dy=q[1]-c[1];sxx+=dx*dx;syy+=dy*dy;sxy+=dx*dy;}
    const th=.5*Math.atan2(2*sxy,sxx-syy),ux=Math.cos(th),uy=Math.sin(th);let lo=1e9,hi=-1e9;for(const q of P){const t=(q[0]-c[0])*ux+(q[1]-c[1])*uy;lo=Math.min(lo,t);hi=Math.max(hi,t);}
    if(hi-lo<180)continue;   // a short-game area, not a range
    const inR=(x,y)=>{let r=false;for(let a=0,b=P.length-1;a<P.length;b=a++){const[xa,ya]=P[a],[xb,yb]=P[b];if((ya>y)!==(yb>y)&&x<(xb-xa)*(y-ya)/(yb-ya)+xa)r=!r;}return r;};
    const pt=t=>{const x=c[0]+ux*t,y=c[1]+uy*t;let run=0,bs=0,be=0,st=0;for(let o=-250;o<=252;o+=2){const q=o<=250&&inR(x-uy*o,y+ux*o);if(q){if(!run)st=o;run++;if(run>bs){bs=run;be=st;}}else run=0;}   // centred across the range here
      return bs?[x-uy*(be+bs-1),y+ux*(be+bs-1)]:null;};
    const dn=p=>Math.min(...refs.map(q=>hyp(q[0]-p[0],q[1]-p[1]))),A=[c[0]+ux*lo,c[1]+uy*lo],B=[c[0]+ux*hi,c[1]+uy*hi],fw=dn(A)<=dn(B),d=Math.min(dn(A),dn(B));
    if(d>900&&!E.t)continue;   // another course's range (resorts share their map)
    let e0=8;while(e0<60&&!pt(fw?lo+e0:hi-e0))e0+=3;
    const L=hi-lo-e0-4,tg=Math.min(150,L*.55),tee=pt(fw?lo+e0:hi-e0),far=pt(fw?hi-4:lo+4)||(fw?B:A),pin=pt(fw?lo+e0+tg:hi-e0-tg);
    if(!tee||!pin)continue;
    if(!best||d<best.d)best={d:E.t?0:d,P,par:4,hcp:0,line:[tee,far],pin,len:Math.round(L)};}
  return RANGES[K.id]=best;}
const holeData=i=>i===TB.length?rangeOf(CUR):COURSE.holes[i];
function holeLineOf(K,i,t){if(i===K.tb.length)return rangeOf(K).line;const L=K.course.holes[i].line;if(!t)return L;const q=teeSpotsOf(K,i)[t];return q.p===L[0]?L:[q.p,...L.slice(q.k+1)];}
const holeLine=i=>holeLineOf(CUR,i,TEE);
function teeYards(K,t){let s=0;K.course.holes.forEach((_,i)=>{const L=holeLineOf(K,i,t);for(let k=1;k<L.length;k++)s+=hyp(L[k][0]-L[k-1][0],L[k][1]-L[k-1][1]);});return Math.round(s);}
function buildHole(d,idx){
  const R=rng(500+idx*31),C=holeData(idx),HL=holeLine(idx),T0=HL[0];
  const loc=p=>[p[0]-T0[0],p[1]-T0[1]];
  const line=HL.map(loc);
  const h={par:C.par,hcp:C.hcp,tip:d.tip,drop:d.drop||0,teeRise:d.teeRise||0,rise:d.rise||null,
    rollAmp:C.par===3?.4:.7,ph:[R()*6,R()*6,R()*6],tee:[0,0],line,T0:[T0[0],T0[1]]};h.dem0=demC(T0[0],T0[1]);
  // centre line from the mapped hole line (tee -> dogleg points -> green)
  let cum=0;const segs=[];
  for(let i=0;i<line.length-1;i++){const[x,y]=line[i],[x2,y2]=line[i+1],L=hyp(x2-x,y2-y);segs.push({x,y,a:angTo(x,y,x2,y2),L,s0:cum});cum+=L;}
  h.segs=segs;h.len=Math.round(cum);
  const at=(s,off=0)=>{let g=segs[segs.length-1];for(const q of segs)if(s<=q.s0+q.L){g=q;break;}if(s<0)g=segs[0];const t=s-g.s0;const px=g.x+Math.sin(g.a)*t,py=g.y-Math.cos(g.a)*t;return[px+Math.cos(g.a)*off,py+Math.sin(g.a)*off,g.a];};
  h.at=at;h.pin=loc(C.pin);
  h.axis=angTo(0,0,h.pin[0],h.pin[1]);
  // bounds: the hole line plus a margin on every side
  let bx0=1e9,by0=1e9,bx1=-1e9,by1=-1e9;
  for(let s=-40;s<=h.len+50;s+=5){for(const o of[-80,80]){const q=at(s,o);bx0=Math.min(bx0,q[0]);bx1=Math.max(bx1,q[0]);by0=Math.min(by0,q[1]);by1=Math.max(by1,q[1]);}}
  h.bounds=[Math.floor(bx0),Math.floor(by0),Math.ceil(bx1),Math.ceil(by1)];
  const B=h.bounds,inB=P=>!(P.bb[2]<B[0]||P.bb[0]>B[2]||P.bb[3]<B[1]||P.bb[1]>B[3]);
  const grab=k=>(COURSE.polys[k]||[]).map(p=>mkPoly(p.map(loc),k)).filter(inB);
  h.fairways=grab('fairway');h.greens=grab('green');h.tees=grab('tee');h.bunkers=grab('bunker').map(P=>bunkerOffGreen(P,h.greens));bkAttach(h);h.water=grab('water');h.rough=grab('rough');
  // some courses' maps have no tee box at the hole's tee spot (the Sand Valley resort): lay a 10 x 8 yd tee there, on top of any sand
  // every set of tees on this hole (Oct 2026): where it stands, which way it faces, and a tee box under it when the map has none
  const HL0=C.line;h.teeSets=teeSpots(idx).map((q,t,A)=>{if(t&&q===A[t-1])return null;const p=loc(q.p),n=loc(HL0[q.k+1]||HL0[HL0.length-1]);return{t,x:p[0],y:p[1],a:angTo(p[0],p[1],n[0],n[1])};}).filter(Boolean);
  for(const S of h.teeSets){if(h.tees.some(P=>polyDist(P,S.x,S.y,12)<2))continue;const ux=Math.sin(S.a),uy=-Math.cos(S.a),px=Math.cos(S.a),py=Math.sin(S.a),pt=(s,o)=>[S.x+ux*s+px*o,S.y+uy*s+py*o];
    const T=mkPoly([pt(-6,-4),pt(4,-4),pt(4,4),pt(-6,4)],'tee');T.syn=true;h.tees.push(T);}
  if(C.P){h.range=true;h.teeSets=[];const RP=mkPoly(C.P.map(loc),'fairway');h.fairways.push(RP);   // the range: mown ground and target greens every 50 yd
    const cols=['#ffd23c','#ff6a48','#4db6ff','#ffffff','#6fdc6f','#c27dff','#ff9f1c','#ff5fa2'],fr=[-.15,.45,-.5,.2,-.35,.55,-.1,.3];h.targets=[];
    for(let d=50,k=0;d<=h.len-12;d+=50,k++){const r=Math.min(15,5+d*.04);let lo=0,hi=0;   // the range's width here (either side of the line), then spread the targets across it
      for(let o=0;o>=-150&&inPoly(RP,...at(d,o));o-=2)lo=o;for(let o=0;o<=150&&inPoly(RP,...at(d,o));o+=2)hi=o;
      const f=fr[k%fr.length],side=Math.max(0,(f<0?-lo:hi)-r-4);let ph=clamp(f*1.6*side/d,-.32,.32),q=at(d*Math.cos(ph),d*Math.sin(ph));   // exactly d yards out, swung left or right
      for(let n=0;n<4&&!inPoly(RP,q[0],q[1]);n++){ph*=.5;q=at(d*Math.cos(ph),d*Math.sin(ph));}
      h.targets.push({d,x:q[0],y:q[1],r,col:cols[k%cols.length]});}
    if(h.targets.length){const pt=h.targets.reduce((a,b)=>Math.abs(b.d-150)<Math.abs(a.d-150)?b:a);pt.pin=true;h.pin=[pt.x,pt.y];h.axis=angTo(0,0,pt.x,pt.y);}
    for(const t of h.targets){const g=[];for(let k=0;k<20;k++){const a=k/20*TAU;g.push([t.x+Math.cos(a)*t.r,t.y+Math.sin(a)*t.r*.8]);}h.greens.push(mkPoly(g,'green'));}}
  h.buildings=(COURSE.polys.clubhouse||[]).map((p,i)=>{const P=mkPoly(p.map(loc),'clubhouse');P.ci=i;return P;}).filter(inB);h.buildings.forEach(P=>P.club=true);h.woods=(COURSE.polys.wood||[]).map(p=>mkPoly(p.map(loc),'wood')).filter(P=>!(P.bb[2]<B[0]-60||P.bb[0]>B[2]+60||P.bb[3]<B[1]-60||P.bb[1]>B[3]+60));
  h.paths=COURSE.paths.map(pl=>pl.map(loc)).filter(pl=>pl.some(p=>p[0]>B[0]&&p[0]<B[2]&&p[1]>B[1]&&p[1]<B[3]));
  // this hole's green: the one holding the pin
  const gp=h.greens.find(P=>inPoly(P,h.pin[0],h.pin[1]))||h.greens.reduce((a,b)=>hyp(b.x-h.pin[0],b.y-h.pin[1])<hyp(a.x-h.pin[0],a.y-h.pin[1])?b:a);
  const ga=segs[segs.length-1].a;
  h.green=Object.assign(gp,{rot:ga,elev:d.green.elev||1,spine:d.green.spine||0,tier:d.green.tier||0});
  const sl=d.slope||[0,0];h.slopeW=[sl[0]*Math.cos(ga)+sl[1]*Math.sin(ga),sl[0]*Math.sin(ga)-sl[1]*Math.cos(ga)];
  h.bumps=(d.bumps||[]).map(b=>{const[px,py]=at(b[0],b[1]);return{x:px,y:py,r:b[2],h:b[3]};});
  // 1-yard surface map: fescue < rough < fairway < tee < green < sand, water
  const nx=B[2]-B[0]+1,ny=B[3]-B[1]+1,lg=new Uint8Array(nx*ny);
  for(const P of h.fairways)fillPolyGrid(lg,P,2,nx,ny,B[0],B[1]);
  for(const P of h.tees)fillPolyGrid(lg,P,3,nx,ny,B[0],B[1]);
  for(const P of h.greens)fillPolyGrid(lg,P,4,nx,ny,B[0],B[1]);
  for(const P of h.water)fillPolyGrid(lg,P,6,nx,ny,B[0],B[1]);
  for(const P of h.bunkers)fillPolyGrid(lg,P,5,nx,ny,B[0],B[1]);
  for(const P of h.tees)if(P.syn)fillPolyGrid(lg,P,3,nx,ny,B[0],B[1]);
  // distance from mown ground (fairway, tee, green) and from the playing line
  const dm=new Float32Array(nx*ny);for(let k=0;k<dm.length;k++)dm[k]=(lg[k]>=2&&lg[k]<=4)?0:1e4;chamfer(dm,nx,ny);
  const dg=new Float32Array(nx*ny);for(let k=0;k<dg.length;k++)dg[k]=lg[k]===4?0:1e4;chamfer(dg,nx,ny);
  const dfw=new Float32Array(nx*ny);for(let k=0;k<dfw.length;k++)dfw[k]=lg[k]===2?0:1e4;chamfer(dfw,nx,ny);   // fairway polygons only (before the collar)
  for(let j=0;j<ny;j++)for(let i=0;i<nx;i++){const k=j*nx+i;if(lg[k]!==0)continue;const x=B[0]+i,y=B[1]+j;
    if(dg[k]<=3.2)lg[k]=2;                                             // fringe/collar
    else if(dm[k]<=10||distPl(line,x,y)<=14)lg[k]=1;}                   // rough band and the line of play
  if(h.rough.length){const rm=new Uint8Array(nx*ny);for(const P of h.rough)fillPolyGrid(rm,P,1,nx,ny,B[0],B[1]);for(let k=0;k<lg.length;k++)if(rm[k]&&lg[k]===0)lg[k]=1;}   coastLies(h,lg,nx,ny,B);   // mapped rough (mown grass beyond the band, e.g. desert courses)
  for(let k=0;k<lg.length;k++)if((lg[k]===0||lg[k]===1)&&dfw[k]<=2.5)lg[k]=7;   // first cut: the darker band drawn round every fairway
  const dp=new Float32Array(nx*ny);for(let k=0;k<dp.length;k++)dp[k]=lg[k]===0?1e4:0;chamfer(dp,nx,ny);
  h.lg={x0:B[0],y0:B[1],nx,ny,code:lg,dplay:dp,dmown:dm};
  // trees: front nine is open prairie with lone trees; back nine sits in a wooded hollow
  const links=CUR.scen==='links',low=CUR.scen==='lowcountry',back=!links&&!low&&idx>=9;h.back=back;h.links=links;h.low=low;
  const pickSp=()=>{const q=R();if(low)return q<.5?'lpine':q<.85?'liveoak':'oak';return back?(q<.3?'oak':q<.55?'maple':q<.75?'birch':'pine'):(q<.55?'oak':q<.8?'pine':'birch');};
  const inWood=(x,y)=>h.woods.some(P=>inPoly(P,x,y));
  const trees=[],tries=4200;
  for(let n=0;n<tries;n++){const x=B[0]+R()*(B[2]-B[0]),y=B[1]+R()*(B[3]-B[1]),r=7+R()*6;
    const dpl=dplayAt(h,x,y);if(lieCodeAt(h,x,y)!==0||dpl<r*.6+3)continue;
    const wood=inWood(x,y)||(low&&CUR.surr&&(()=>{surrPrep();const k=surrAt(x+T0[0],y+T0[1]);return k==='open'||k==='wood';})());if(!wood&&R()<(links?.988:back?.93:.97))continue;
    if(trees.some(t=>hyp(t.x-x,t.y-y)<(t.r+r)*.75))continue;trees.push({x,y,r,sp:pickSp()});}
  h.trees=trees;
  const border=[];
  const edge=(x1,y1,x2,y2,nx2,ny2)=>{const L=hyp(x2-x1,y2-y1),n=Math.ceil(L/11);for(let i=0;i<=n;i++){const t=i/n;for(let row=0;row<3;row++){const off=7+row*15+R()*8,px=x1+(x2-x1)*t+nx2*off+(R()-.5)*6,py=y1+(y2-y1)*t+ny2*off+(R()-.5)*6;if(!inWood(px,py)&&R()<(links?.88:back?.45:.7))continue;border.push({x:px,y:py,r:10+R()*6,deco:true,sp:pickSp()});}}};
  edge(B[0],B[1],B[2],B[1],0,-1);edge(B[0],B[3],B[2],B[3],0,1);edge(B[0],B[1],B[0],B[3],-1,0);edge(B[2],B[1],B[2],B[3],1,0);
  h.houses=[];
  if(!back&&!links&&!CUR.surr){const homeSide=idx%2?1:-1,sx=homeSide>0?B[2]:B[0];for(let y=B[3]-30;y>B[1]+20;y-=34+R()*16){h.houses.push({x:sx+homeSide*(26+R()*10),y,w:14+R()*6,d:11+R()*4,rot:(R()-.5)*.25,col:['#e8e2d4','#c9d3d8','#d8c6a8','#a9b8a2','#ece8e0'][Math.floor(R()*5)],roof:['#4b4f55','#5a3e33','#3f4a57'][Math.floor(R()*3)]});}
    for(let i=border.length-1;i>=0;i--){const t=border[i];if(homeSide>0?t.x>B[2]+14:t.x<B[0]-14){if(R()<.8)border.splice(i,1);}}}
  h.allTrees=[...trees,...border];h.allTrees.forEach(t=>t.shade=R());
  if(CUR.surr)surrForHole(h);
  bldxForHole(h);bldSanity(h);
  try{clubModelFp(h);}catch(e){console.warn('cmfp',e);}
  try{clubLawn(h);}catch(e){console.warn('lawn',e);}
  // keep trees out of buildings and their parking/entry area
  bldTreeClear(h);
  return h;
}
function lieCodeAt(h,x,y){const g=h.lg,i=Math.floor(x-g.x0+.5),j=Math.floor(y-g.y0+.5);if(i<0||j<0||i>=g.nx||j>=g.ny)return -1;return g.code[j*g.nx+i];}
function dplayAt(h,x,y){const g=h.lg,i=Math.floor(x-g.x0+.5),j=Math.floor(y-g.y0+.5);if(i<0||j<0||i>=g.nx||j>=g.ny)return 0;return g.dplay[j*g.nx+i];}
function eLocal(e,x,y){const c=Math.cos(e.rot||0),s=Math.sin(e.rot||0),dx=x-e.x,dy=y-e.y;return[dx*c+dy*s,-dx*s+dy*c];}
function distSeg(px,py,ax,ay,bx,by){const dx=bx-ax,dy=by-ay;const l=dx*dx+dy*dy;let t=l?((px-ax)*dx+(py-ay)*dy)/l:0;t=clamp(t,0,1);return hyp(px-ax-dx*t,py-ay-dy*t);}
function distPl(pl,x,y){let m=1e9;for(let i=0;i<pl.length-1;i++)m=Math.min(m,distSeg(x,y,pl[i][0],pl[i][1],pl[i+1][0],pl[i+1][1]));return m;}
function alongCl(h,x,y){ // distance along the centreline of the nearest point
  let best=1e9,bs=0;for(const g of h.segs){const dx=Math.sin(g.a),dy=-Math.cos(g.a);let t=(x-g.x)*dx+(y-g.y)*dy;const tc=clamp(t,g===h.segs[0]?-1e4:0,g===h.segs[h.segs.length-1]?1e4:g.L);const d=hyp(x-g.x-dx*tc,y-g.y-dy*tc);if(d<best){best=d;bs=g.s0+tc;}}return bs;}

