// The rig clips paint to the silhouette. Attach markings to the same 3-D
// landmarks that move the paws, tail and head, before eyes and whiskers.
(()=>{
 const coat=(label,fur,rim,eye,pupil,extra={})=>({
    label,fur,rim,eye,pupil,lid:pupil,mouth:'#943535',
    spin:[[255,255,255],[112,92,86]],...extra
 });
 const milk='#fff4df', coffee='#433439', slate='#667c99';
 const coats={
   calico:coat('三花猫',milk,'#b58161','#ffbd47','#30232b',{spot:'#ed9038',dark:'#363138'}),
   ragdoll:coat('布偶猫','#fff7eb','#b99888','#78d4ff','#192945',{dark:'#88706c',sock:'#ffffff'}),
   tabby:coat('狸花猫','#a38569','#523832','#c9e97d','#252718',{stripe:'#523b32',sock:'#f2ddbb'}),
   siamese:coat('暹罗猫','#efcf9f','#906146','#7bdafa','#162641',{dark:coffee,sock:coffee}),
   abyssinian:coat('阿比西尼亚猫','#c4622d','#77301c','#bdf292','#332011',{dark:'#783221',sock:'#ffbc70'}),
   blue:coat('小蓝咪',slate,'#384b69','#ffca54','#15243a',{dark:'#495c79',sock:'#9eb6ce'})
 };
 function paint(ctx,r,pose,u,{coat:c}){
   const project=u.project, pi=Math.PI;
   const visible=(p,radius)=>u.depthAt(p.x,p.y,0)<=p.depth+radius;
   // Test a projected point against the surface with just its own part removed.
   const onPart=(p,id)=>u.depthAt(p.x,p.y,0)>u.depthAt(p.x,p.y,1<<id)+.025;
   function oval(p,rx,ry,col,a=0){
     ctx.fillStyle=col;ctx.beginPath();ctx.ellipse(p.x,p.y,rx,ry,a,0,pi*2);ctx.fill();
   }
   function stroke(A,B,w,col){
     ctx.beginPath();ctx.lineCap='round';ctx.strokeStyle=col;ctx.lineWidth=w;
     ctx.moveTo(A.x,A.y);ctx.lineTo(B.x,B.y);ctx.stroke();
   }
   const a=project(r.pelvis),b=project(r.chest);
   const angle=Math.atan2(b.y-a.y,b.x-a.x);
   if(c.spot){
     if(onPart(a,u.BODY))oval(a,14,15,c.dark,angle);
     const mid=project(u.spine(r,.59));
     if(onPart(mid,u.BODY))oval(mid,11,13,c.spot,angle);
   }
   if(c===CatRig.COATS.abyssinian){
     const back=t=>project(u.add(u.spine(r,t),r._.back,12));
     for(let j=0;j<8;j++){let p=back(j/8);if(onPart(p,u.BODY))stroke(p,back((j+1)/8),3.6+2*Math.sin(j*pi/8),c.dark)}
   }
   if(c.dark){
     for(let k=1;k<r.tail.length;k++){
       const q=project(r.tail[k]),p=project(r.tail[k-1]);
       if(!onPart(q,u.TAIL))continue;
       const color=c.spot&&k<7?c.spot:c.dark;
       if(c.fur!==slate||k>7)stroke(p,q,r._.tr(k)*2+.6,color);
     }
   }
   for(const [i,leg] of [r.legFL,r.legFR,r.legBL,r.legBR].entries()){
     const p=project(leg.paw),q=project(leg.toe);
     if(c.sock&&onPart(p,1+i)){
       const end=project(u.lerpV(leg.paw,leg.toe,.56));
       stroke(p,end,9.4,c.sock);
     }
   }
   const h=project(r.head);
   if(!onPart(h,u.SKULL))return;
   for(const ear of [r.earL,r.earR]){
     const p=project(ear.base),q=project(ear.tip);
     if(!visible(q,7))continue;
     const col=c.spot&&ear===r.earR?c.spot:c.dark||c.stripe;
     const v=project(u.lerpV(ear.base,ear.tip,.2));
     stroke(v,q,9,col);
     stroke(project(u.lerpV(ear.base,ear.tip,.4)),q,10,col);
     const inner=project(u.lerpV(ear.base,ear.tip,.71));
     if(r.headAxes.z.z>.05)stroke(inner,project(u.lerpV(ear.base,ear.tip,.41)),3.6,c.fur===slate?'#dda5b1':'#efab8d');
   }
   ctx.save();
   ctx.beginPath();u.lump(ctx,r,0,0,0,26,20,21.5);ctx.clip();
   // Project markings in head-local coordinates so they follow yaw and roll.

   function badge(x,y,z,rx,ry,rz,col){
     ctx.beginPath();u.lump(ctx,r,x,y,z,rx,ry,rz);ctx.fillStyle=col;ctx.fill();
   }
   if(c.spot){
     badge(-15,12,0,16,17,23,c.spot);
     badge(16,11,0,15,16,23,c.dark);
   }else if(c.label==='布偶猫'){
     badge(0,9,0,28,18,22,c.dark);
   }else if(c.label==='暹罗猫'){
     badge(0,0,0,27,21,22,'#b78b6c');
   }
   // Draw the mask only over the visible side of the face.
   const front=r.headAxes.z.z*u.CE+r.headAxes.z.y*u.SE;
   function patch(x,y,rx,ry,col,curve=0){
     const surf=u.decal(r,0,0);
     const P=[];
     for(let i=0;i<32;i++){
       const t=pi*i/16,Y=Math.sin(t);
       const p=surf(x+rx*Math.cos(t)*(1-Y*curve),y+ry*Y);
       if(p.ok)P.push(p);
     }
     if(P.length<5)return;
     ctx.fillStyle=col;ctx.beginPath();for(const p of P)ctx.lineTo(p.u,p.v);
     ctx.closePath();ctx.fill();
   }
   if(front>-.1){
     if(c.label==='布偶猫')patch(0,-14,16,29,'#fff7eb',.78);
     if(c.label==='暹罗猫')patch(0,-2,41,35,coffee);
     if(c.label==='狸花猫'||c.label==='阿比西尼亚猫'){
       patch(0,-15,15,10,c.sock);
       if(!c.stripe)for(let k=-1;k<=1;k++)patch(k*6,22,2.4,12,c.dark,.2);
     }
     if(c.fur===slate){
       patch(-7,21,2.4,9,c.dark);patch(0,21,2.5,12,c.dark);patch(7,21,2.4,9,c.dark);
       patch(0,-15,12,8,'#92a8c4');
     }
     patch(0,-4,2.45,1.65,c.dark===coffee?'#e59a91':'#bc6c62',-.38);
   }
   ctx.restore();
 }
 CatRig.addAnimal('housecats',{coats,paint});
})();
