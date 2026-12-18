// Browser diorama. Geometry is illustrative, project data comes from the live save.
function renderer(){
 const r=new T.WebGLRenderer({canvas:view,alpha:true,antialias:true});
 r.setPixelRatio(Math.min(2,devicePixelRatio));r.shadowMap.enabled=true;r.shadowMap.autoUpdate=false;r.shadowMap.type=T.PCFSoftShadowMap;
 const scene=new T.Scene(),cam=new T.OrthographicCamera(-10,10,10,-10,.1,130);
 const sun=new T.DirectionalLight(0xffedce,2.35);
 sun.position.set(-12,22,9);sun.castShadow=true;sun.shadow.mapSize.set(2048,2048);
 Object.assign(sun.shadow.camera,{left:-17,right:17,top:18,bottom:-18,near:.5,far:65});sun.shadow.normalBias=.027;
 scene.add(sun,new T.HemisphereLight(0xfff8eb,0xc6d6e6,1.9));
 const group=new T.Group();scene.add(group);
 const box=new T.BoxGeometry(),ball=new T.SphereGeometry(.5,16,12),leaf=new T.DodecahedronGeometry(.5,1),pole=new T.CylinderGeometry(.5,.5,1,12);
 const mats=new Map(),sand='#f1dfbd',wood='#975c3c',iron='#293f44',glass='#527d85',paper='#faf0df',gold='#f6ad36',brick='#c26242';
 function piece(color,x,y,z,w,h,d,geo=box){
  if(!mats.has(color))mats.set(color,new T.MeshStandardMaterial({color,roughness:color===glass?.19:.75,flatShading:geo===leaf}));
  const mesh=new T.Mesh(geo,mats.get(color));mesh.position.set(x,y,z);mesh.scale.set(w,h,d);mesh.castShadow=mesh.receiveShadow=true;group.add(mesh);return mesh;
 }
 const B=piece;
 function build(s,cut){
  group.clear();
  let seed=37;const rnd=()=>((seed=seed*16807%2147483647)/2147483647);
  const ready=!s.stage||s.stage==='Entregue',blueprint=s.stage==='Terreno',works=!ready&&!blueprint&&s.floors>0;
  const height=cut?1:Math.min(8,works?Math.max(0,s.progress):s.floors);
  B('#966d51',0,-.55,0,16,.9,14);B('#d3ab7e',0,-.24,0,16.02,.2,14.02);B('#9abd73',0,-.06,0,16.05,.12,14.05);
  B('#535b60',0,.01,5.5,16.06,.08,3.02);
  for(let i=-7;i<=7;i+=2)B('#f2da92',i,.057,5.5,1.14,.015,.065);
  for(let i=0;i<16;i++){
   B('#d9d0bc',i-7.5,.09,3.38,.984,.18,1.45);
   B('#f4e7d3',i-7.5,.11,4.1,.98,.2,.16);
  }
  for(let n=0;n<6;n++)B(paper,6,.066,4.32+n*.46,1.34,.02,.25);
  function tree(x,z,size){
   B(wood,x,1.1*size,z,.23,2.2*size,.23,pole);
   for(let j=0;j<6;j++){
    const a=j*2.4,h=size*(2.3+j*.2),rad=size*(1-j*.12);
    B(['#477444','#609345','#7aa846','#90b850','#679841','#9bbb54'][j],x+Math.cos(a)*rad,h,z+Math.sin(a)*rad,1.85*size,2*size,1.68*size,leaf);
   }
  }
  for(const [x,z,h] of [[-6,-4.8,1.28],[6.2,-4.8,1.06],[6,-1.3,.95],[-6,1,.88],[-6.7,-1.8,1.08],[3,-5.95,.72]])tree(x,z,h);
  for(let i=0;i<38;i++){
   const x=i<20?-7.5+i*.77:(i%2?1:-1)*(5+rnd()*2.5),z=i<20?-6.4:1+rnd()*1.2;
   B(i%2?'#69934f':'#527e46',x,.35,z,.85,.65+rnd()*.42,.95,leaf);
   for(let j=0;j<3;j++)B(j?paper:'#e47d63',x+rnd()*.6-.3,.7+rnd()*.16,z+.15,.16,.18,.16,ball);
  }
  for(let i=0;i<3;i++)B('#e1d1ae',0,.08,2.4-i*.65,2,.12,.58);
  for(let x of [-4.8,4.8]){
   B(iron,x,1.58,3.44,.085,2.9,.085,pole);B(iron,x,.41,3.44,.2,.6,.2,pole);
   B('#fff3b0',x,3.04,3.44,.36,.51,.36,pole);B(iron,x,3.31,3.44,.48,.09,.48,pole);
  }
  // Compact car and pedestrian on the pavement.
  B('#ab4835',-3,.48,5,3.34,.57,1.36);B('#79352e',-3,.37,5,3.52,.14,1.4);
  B(iron,-3,.88,5,2.2,.57,1.29);B(brick,-3,1.2,5,2.22,.11,1.31);
  for(let j of [-1,1]){
   B(glass,-3+j*.53,.95,5.66,.93,.4,.025);
   B('#343333',-3+j*1.1,.37,5,.7,1.47,.7,pole).rotation.x=Math.PI/2;
   B('#d5ceb9',-3+j*1.1,.37,5.75,.4,.04,.4,pole).rotation.x=Math.PI/2;
   B('#ffecb1',-1.31,.59,5+j*.45,.06,.2,.28)
  }
  for(let x of [2.65,3.7]){
   let coat=x<3?'#397b81':brick,skin=x<3?'#985e41':'#e1ad77';
   for(let j of [-1,1]){
    B(iron,x+j*.1,.52,3.44,.16,.61,.18,pole);B('#352820',x+j*.1,.27,3.48,.17,.13,.3,ball);
    B(coat,x+j*.25,1.1,3.44,.17,.35,.17,ball);B(skin,x+j*.26,.88,3.46,.13,.35,.14,ball);
   }
   B(coat,x,1,3.44,.54,.72,.38,ball);B(skin,x,1.48,3.44,.43,.49,.43,ball);B(iron,x,1.61,3.41,.47,.32,.46,ball);
   if(works)B(gold,x,1.7,3.44,.56,.28,.56,ball)
  }
  if(!height || works){
   B('#b49769',0,.03,-1,8.5,.08,7.2);
   for(let x of [-4,4])for(let z of [-4.4,2.35])B(wood,x,.53,z,.14,1,.14);
   for(let z of [-4.4,2.35])B(sand,0,.67,z,8,.09,.09);
   for(let x of [-4,4])B(sand,x,.67,-1,.09,.09,6.8);
   if(!works)return 0;
   const h=height*2.35+3;
   for(let x of [-4.94,-4.36])for(let z of [-3.7,-3.1])B(gold,x,h/2,z,.12,h,.12);
   for(let j=.3;j<h;j+=.65){B(gold,-4.65,j,-3.4,.76,.11,.8);B(gold,-4.65,j,-3,.09,.9,.09).rotation.z=.72}
   B(gold,-1.75,h,-3.4,10.8,.41,.52);B(iron,-6.54,h-.4,-3.4,1,.6,.9);B(glass,-4.08,h-.74,-3.4,.96,1,.9);
   B(iron,2.88,h-.77,-3.4,.04,1.5,.04);B(gold,2.88,h-1.5,-3.4,.25,.24,.25);
  }
  const wall=works?'#aca9a0':s.color;
  for(let f=0;f<height;f++){
   const y=.18+f*2.35;
   B(cut?'#e5c294':sand,0,y,-1,8.3,.22,6.8);
   if(works&&s.stage!=='Acabamento'){
    for(let x of [-3.8,0,3.8])for(let z of [-4,-1,2])B(wall,x,y+1.2,z,.3,2.3,.3);
    continue
   }
   if(cut){
    for(let j=0;j<16;j++)B(j%2?'#d5ab7c':'#dbb685',j*.5-3.75,.3,-1,.493,.06,6.55);
    B(wall,0,1.29,-4.2,8,2.1,.18);B(wall,3.92,1.29,-1,.16,2.1,6.5);
    for(let x of [-2,1.9])B(glass,x,1.47,-4.08,2,1.32,.12);
    if(s.plan)B(wall,-.4,1.17,-2.86,.16,1.8,2.52);
    B('#ba654c',0,.35,.38,2.4,.03,2.9);B('#ebbe7a',0,.37,.38,2.1,.02,2.6);
    (s.furniture||[]).forEach((t,j)=>{
     let x=j%2?2.48:-2.48,z=-3+Math.floor(j/2)*2.2;
     if(t==='bed'||t==='sofa'||t==='chair'){
      let w=t==='chair'?.79:1.93;
      B(wood,x,.56,z,w,.44,1.03);B(t==='bed'?paper:'#64928a',x,.81,z,w,.25,1.1);
      B('#42736d',x,1,z-.51,w,.81,.2);B(paper,x-.17,1,z-.22,.52,.22,.43,ball)
     }else if(t==='plant'){
      B(brick,x,.63,z,.65,.65,.65,pole);B('#77a64f',x,1.28,z,.9,1.1,.9,leaf)
     }else if(['desk','table','counter','tv'].includes(t)){
      B(wood,x,1.03,z,1.8,.15,.88);
      for(let a of [-.76,.76])B(iron,x+a,.7,z,.08,.73,.68);
      if(t==='tv')B(iron,x,1.58,z,1.4,.9,.1);
     }else{
      B(['shower','fridge'].includes(t)?paper:wood,x,1.23,z,1.2,1.8,.7);
      for(let k=0;k<3;k++)B(sand,x,.82+k*.45,z+.36,1.2,.06,.08)
     }
    });
    return 1
   }
   B(wall,0,y+1.15,-1,8,2.31,6.4);
   for(let side of [-1,1]){
    for(let j=-1;j<=1;j++){
     let x=j*2.54,door=!f&&!j&&side===1,w=door&&s.wide?2.75:s.design===1?2.38:1.83;
     B(iron,x,y+(door?1:1.31),-1+side*3.22,w+.15,door?2.05:1.49,.14);
     B(glass,x,y+(door?1:1.31),-1+side*3.3,w,door?1.91:1.35,.05);
     B(sand,x,y+(door?1:1.31),-1+side*3.35,.06,door?2:1.39,.07);
     B(iron,side*4.04,y+1.29,-1+j*2,.12,1.48,1.6);B(glass,side*4.13,y+1.29,-1+j*2,.08,1.34,1.48);
     if(!s.design&&j&&side===1){
      B(paper,x,y+.37,2.56,2.16,.18,.82);B('#536052',x,y+.65,2.9,2.11,.44,.13);
      for(let k=-2;k<=2;k++)B(k%2?'#709542':'#568148',x+k*.39,y+.83,2.75,.51,.48,.49,leaf);
     }
    }
   }
   if(!f)for(let k=-5;k<=5;k++)B(k%2||s.design!==2?wood:paper,k*.24,2.21,2.8,.246,.12,1.05).rotation.x=.13;
  }
  if(!works){
   const top=height*2.35+.21;
   B(paper,0,top,-1,8.34,.24,6.76);B('#777e76',0,top+.14,-1,7.96,.08,6.36);
   B(wall,2.3,top+.67,-2.6,2.45,1.1,2);B(paper,2.3,top+1.26,-2.6,2.58,.13,2.13);
   for(let j=0;j<3;j++)for(let k=0;k<2;k++)B('#355467',-2.9+j*1.22,top+.38,-2.51+k*1.6,1.15,.09,1.5).rotation.x=.21;
   for(let j=0;j<7;j++)B('#608047',-2.85+j*.97,top+.47,1.66,1.25,.69,.82,leaf);
  }
  return height
 }
 let floors=0;
 return s=>{
  const cut=inside&&s.floors>0&&(s.stage===""||s.stage==="Entregue"||s.stage==="Terreno"),stamp=JSON.stringify([s.scene,s.stage,s.progress,s.color,s.design,s.floors,s.plan,s.furniture,s.wide,cut]);
  if(viewKey!==stamp){floors=build(s,cut);viewKey=stamp;r.shadowMap.needsUpdate=true}
  let w=view.clientWidth,h=view.clientHeight,aspect=w/h;
  if(!w||!h)return;
  r.setSize(w,h,false);
  let size=Math.max(21/aspect,16+floors*1.85)*.59/zoom;
  Object.assign(cam,{left:-size*aspect,right:size*aspect,top:size,bottom:-size});
  let focus=floors*.93+.45;cam.position.set(Math.sin(angle)*34,focus+(cut?49:24),Math.cos(angle)*34);
  cam.lookAt(0,focus,0);cam.updateProjectionMatrix();r.render(scene,cam);
 }
}
