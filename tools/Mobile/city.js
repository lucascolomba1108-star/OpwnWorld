// Coordenadas da planta do Unity. O eixo Z cresce em direção ao fundo.
const T=THREE, $=id=>document.getElementById(id)
const renderer=new T.WebGLRenderer({antialias:true})
document.body.append(renderer.domElement)
const scene=new T.Scene(), camera=new T.OrthographicCamera(-1,1,1,-1,.1,150)
scene.background=new T.Color(0xa4c891)
const sky=new T.HemisphereLight(0xe0ebff,0xfacbc3,1.5)
scene.add(sky)
const sun=new T.DirectionalLight(0xffedce,2.55)
sun.position.set(-9,16,8);scene.add(sun)
const cube=new T.BoxGeometry(),ball=new T.SphereGeometry(.5,14,10),tube=new T.CylinderGeometry(.5,.5,1,16)
const foliage=new T.SphereGeometry(.5,10,7)
const paint=new T.MeshStandardMaterial({roughness:.85}),swatches={}
// A sombra dos prédios só precisa ser recalculada na troca de bairro.
renderer.shadowMap.enabled=true
renderer.shadowMap.type=T.PCFSoftShadowMap
renderer.shadowMap.autoUpdate=false
sun.castShadow=true
sun.shadow.mapSize.set(1536,1536)
Object.assign(sun.shadow.camera,{left:-42,right:42,top:42,bottom:-42,near:1,far:160})
sun.shadow.camera.updateProjectionMatrix()
sun.shadow.bias=-.00018;sun.shadow.normalBias=.035
sun.shadow.radius=2
scene.add(sun.target)
const surfaces=new Map()
function surface(type,u,v){
 const shape=cube.clone(),canvas=document.createElement('canvas')
 canvas.width=canvas.height=256
 const ctx=canvas.getContext('2d')
 let seed=2321
 const rand=()=>((seed=Math.imul(1664525,seed)+1013904223>>>0)/4294967296)
 function rect(color,x,y,w,h){ctx.fillStyle=color;ctx.fillRect(x,y,w,h)}
 rect('#f7f7f7',0,0,256,256)
 if(type==='tiles'){
  for(let y=0;y<256;y+=32)for(let x=0;x<256;x+=16){
   const grad=ctx.createLinearGradient(x,0,x+16,0)
   grad.addColorStop(0,'#825f57');grad.addColorStop(.35,'#fff9ec');grad.addColorStop(.85,'#d6bdad');grad.addColorStop(1,'#956f6b')
   rect(grad,x,y,16,32);rect('rgba(70,35,20,'+rand()*.18+')',x,y,16,32)
   rect('#512f2d55',x,y,16,3);rect('#ffe5bd66',x,y+30,16,2)
  }
 }else if(type==='slabs'||type==='bricks'){
  const h=type==='bricks'?16:128,w=h===16?32:128
  rect('#b4b0ac',0,0,256,256)
  for(let y=0;y<256;y+=h)for(let x=-(y/h%2)*w/2;x<256;x+=w){
   rect('#fffdfa',x,y,w-2,h-2)
   rect('rgba(80,50,40,'+rand()*(h===16?.42:.09)+')',x+1,y+1,w-3,h-3)
  }
 }else if(type==='glass'){
  const g=ctx.createLinearGradient(0,0,60,256)
  g.addColorStop(0,'#213952');g.addColorStop(.45,'#6997a2');g.addColorStop(1,'#aeceda')
  rect(g,0,0,256,256)
  // Skyline refletido e bordas sombreadas do caixilho.
  for(let i=0;i<256;i+=28){
   const y=120+Math.floor(rand()*48)
   rect('#17354d52',i,y,29,256-y)
   for(let k=y+6;k<256;k+=11)rect('#fffde520',i+4,k,18,4)
  }
  rect('#081f3688',0,0,256,8);rect('#081f3655',0,0,7,256)
  ctx.save();ctx.transform(1,0,-.55,1,0,0)
  for(const x of [99,167,328])rect('#ffffff44',x,0,x===99?54:17,256)
  ctx.restore()
 }else if(type==='grass'){
  for(let i=0;i<1500;i++){
   const x=rand()*256,y=rand()*256
   rect(i%2?'#60813956':'#f4eaae69',x,y,1.4,4)
   rect('#355e391f',x-1,y+2,4,2)
  }
 }else if(type==='road'){
  for(let i=0;i<160;i++){
   const x=rand()*256,y=rand()*256
   rect('#39475b22',x,y,2+rand()*6,2)
   rect('#ffffff80',x,y,1.6,1.6)
  }
 }else if(type==='wood'){
  for(let x=0;x<256;x+=32){
   rect('#845748',x,0,2,256)
   for(let i=0;i<22;i++)rect('#6e504125',x+rand()*32,rand()*256,1,rand()*128)
  }
 }
 for(let i=0;i<19000;i++)rect(type==='grass'?'#437d413b':type==='road'?'#34445969':'#281c2010',rand()*256,rand()*256,1,1+rand()*2)
 const map=new T.CanvasTexture(canvas)
 map.colorSpace=T.SRGBColorSpace;map.wrapS=map.wrapT=T.RepeatWrapping;map.repeat.set(u,v)
 map.anisotropy=2
 surfaces.set(shape,new T.MeshStandardMaterial({map,roughness:.84}))
 return shape
}
const tiles=surface('tiles',2,1),glassPane=surface('glass',1,1),wood=surface('wood',1,1),brick=surface('bricks',3,2)
const groundSurfaces=new Map(),groundMaterials=new Map()
function ground(c,w){
 const type=({[0xdad6c9]:'slabs',[0x526076]:'road',[0x97c47a]:'grass',[0xc6da8a]:'grass'})[c]
 if(!type)return cube
 const key=type+w
 if(!groundSurfaces.has(key)){
  // O número de repetições pertence à geometria. Uma textura por piso, independentemente da largura da rua.
  if(!groundMaterials.has(type)){
   const base=surface(type,1,1)
   groundMaterials.set(type,surfaces.get(base));surfaces.delete(base);base.dispose()
  }
  const shape=cube.clone(),uv=shape.attributes.uv
  for(let i=0;i<uv.count;i++)uv.setXY(i,uv.getX(i)*w/2,uv.getY(i)*.5)
  surfaces.set(shape,groundMaterials.get(type))
  groundSurfaces.set(key,shape)
 }
 return groundSurfaces.get(key)
}
// Uma malha com cores por vértice para cada parte articulada.
const cloth=new T.MeshStandardMaterial({vertexColors:true,roughness:.9})
function joinPieces(group){
 const pos=[],normal=[],color=[],indices=[]
 for(const child of [...group.children]){
  if(!child.isMesh)continue
  child.updateMatrix()
  const g=child.geometry.clone().applyMatrix4(child.matrix),off=pos.length/3
  pos.push(...g.attributes.position.array);normal.push(...g.attributes.normal.array)
  for(let i=0;i<g.attributes.position.count;i++)child.material.color.toArray(color,color.length)
  for(const i of g.index.array)indices.push(off+i)
  group.remove(child);g.dispose()
 }
 const shape=new T.BufferGeometry()
 for(const [name,arr] of Object.entries({position:pos,normal,color}))shape.setAttribute(name,new T.Float32BufferAttribute(arr,3))
 shape.setIndex(indices)
 group.add(new T.Mesh(shape,cloth))
}
function part(parent,shape,c,x,y,z,w,h,d){
 const o=new T.Mesh(shape,swatches[c]??=new T.MeshStandardMaterial({color:c}))
 o.position.set(x,y,z);o.scale.set(w,h,d);parent.add(o);return o
}
function actor(skin,shirt,hair){
 const group=new T.Group(),arms=[],legs=[]
 const dot=(...a)=>part(group,ball,...a)
 part(group,tube,skin,0,1.28,0,.24,.24,.24)
 part(group,tube,shirt,0,.939,0,.52,.53,.362)
 dot(shirt,0,1.165,0,.585,.212,.385)
 dot(0x283752,0,.697,0,.495,.24,.356)
 dot(0xfff3cb,0,1.231,.057,.31,.067,.275)
 part(group,tube,0xffcf6d,0,.71,0,.524,.038,.369)
 dot(0xfbe9c3,.081,1,.178,.09,.09,.02)
 dot(skin,0,1.46,.277,.072,.072,.059)
 for(let j=0;j<12;j++){
  const a=j*Math.PI/6
  dot(hair,.254*Math.sin(a),1.74+.04*Math.sin(a*3),.225*Math.cos(a)-.017,.188,.179,.185)
 }
 for(let j=-2;j<=2;j++)dot(hair,j*.082,1.853-Math.abs(j)*.023,.05,.201,.166,.233)

 dot(skin,0,1.52,0,.58,.63,.56)
 dot(hair,0,1.69,-.046,.64,.43,.6)
 for(let j=-3;j<=3;j++)dot(hair,j*.081,1.74+.046*Math.cos(j),.17,.18,.2,.18)
 for(let s of [-1,1]){
  dot(skin,s*.286,1.48,0,.102,.15,.09)
  dot(0x2d1d26,s*.114,1.52,.26,.069,.094,.038)
  dot(0xffffff,s*.114-.008,1.54,.28,.015,.019,.01)
  dot(hair,s*.118,1.59,.247,.089,.019,.024)
  const arm=new T.Group(),leg=new T.Group()
  group.add(arm,leg);arm.position.set(s*.27,1.14,0);leg.position.set(s*.132,.73,0)
  arms.push(arm);legs.push(leg)
  part(arm,ball,skin,0,-.265,0,.135,.57,.148)
  dot(0x784533,s*.108,1.638,.226,.093,.028,.026)
  part(arm,ball,skin,0,-.525,0,.143,.17,.151)
  part(arm,ball,shirt,0,-.012,0,.187,.176,.206)
  part(arm,tube,0xffecc9,0,-.212,0,.184,.032,.198)
  part(arm,tube,shirt,0,-.092,0,.174,.25,.192)
  part(leg,tube,0x283752,0,-.304,0,.212,.65,.235)
  part(leg,tube,0x4a6084,0,-.546,0,.224,.063,.241)
  part(leg,ball,0xc95238,0,-.603,.051,.239,.181,.374)
  part(leg,ball,0xfffdf4,0,-.665,.052,.243,.091,.377)
  part(leg,cube,0xfffafa,0,-.566,.2,.121,.029,.045)
 }
 dot(0x863f38,0,1.39,.25,.09,.018,.02)
 dot(0x193c58,0,.97,-.18,.51,.56,.25)
 for(let s of [-1,1])dot(0x244966,s*.162,1.078,.115,.06,.39,.08)
 ;[group,...legs,...arms].forEach(joinPieces)
 group.walk=(t,amount=1)=>legs.forEach((leg,i)=>{leg.rotation.x=Math.sin(t+i*Math.PI)*.61*amount;arms[i].rotation.x=-leg.rotation.x*.8})
 scene.add(group);return group
}
const shadowMat=new T.MeshBasicMaterial({color:0x312039,opacity:.24,transparent:true,depthWrite:false})
function shade(){
 const mesh=new T.Mesh(new T.CircleGeometry(.49,24),shadowMat)
 mesh.rotation.x=-Math.PI/2;scene.add(mesh);return mesh
}
let hero=actor(0xba7048,0xffad24,0x372431)
const ring=new T.Mesh(new T.RingGeometry(.56,.64,48),new T.MeshBasicMaterial({color:0xffffff}))
ring.rotation.x=-Math.PI/2;scene.add(ring)

const pedestrians=Array.from({length:6},(_,i)=>actor([0x884a31,0xf5bc91,0x995d44][i%3],[0xb899f4,0xf26b61,0x27ada6][i%3],i%2?0x4b2b1c:0x251e29))
const shadows=[hero,...pedestrians].map(shade)
const districts=data.world
// Regiões compactas exclusivas da versão móvel.
for(const [i,name] of ['Morro do Sol','Vila das Oficinas','Estação Paulista','Alto dos Pinheiros','Jardins do Mirante','Avenida Lima Nova'].entries()){
 const d={name,width:48,depth:42,zones:[],buildings:[],areas:[{placeId:'plaza',x:16,z:12,w:12,d:6},{placeId:'bus_stop',x:22,z:7,w:3,d:2}]}
 for(const z of [3,19,34]){
  d.zones.push({kind:'sidewalk',x:0,z:z-1,w:48,d:6},{kind:'road',x:0,z,w:48,d:4})
 }
 const ids=[['lanchonete','home_2','bazar','home_3'],['oficina','padaria','salao','bazar'],['jornal','agencia','casa_shows','restaurante_centro'],['loja_centro','imobiliaria','clinica_odonto','restaurante_centro'],['loja_centro','hospital','imobiliaria','restaurante_centro'],['banco','tech_company','escritorio_adv','contabilidade']][i]
 ids.forEach((placeId,j)=>d.buildings.push({placeId,x:2+Number(j%2)*30,z:j<2?10:(i===0?26:25),w:i===0?6:12,d:i===0?6:7,door:{side:'S',offset:3}}))
 districts.push(d)
}
let city,layout,sites,blocks,trees,obstacles,zoom=7.5,focus=new T.Vector3(),batches
const elev=z=>layout===districts[2]?Math.max(0,Math.min(6,(z-16)*.6)):0
function solid(shape,c,x,y,z,w,h,d,angle=0){
 const o=new T.Object3D();o.position.set(x,y+elev(z),-z);o.scale.set(w,h,d);o.rotation.x=angle;o.updateMatrix()
 if(!batches.has(shape))batches.set(shape,[])
 batches.get(shape).push([o.matrix,new T.Color(c)])
}
const box=(...a)=>solid(cube,...a)
function paving(x,z,w,d,c,y){
 for(let k=z;k<z+d;k++){
  const diff=elev(k+1)-elev(k)
  solid(ground(c,w),c,x+w/2,y-.06,k+.5,w,.12,Math.hypot(1,diff)+.004,Math.atan(diff))
 }
}
function flush(building,wall){
 for(const [shape,list] of batches){
  const mesh=new T.InstancedMesh(shape,surfaces.get(shape)||paint,list.length)
  list.forEach(([mat,c],i)=>{mesh.setMatrixAt(i,mat);mesh.setColorAt(i,c)})
  mesh.castShadow=true;mesh.receiveShadow=true
  mesh.userData.wall=wall
  mesh.userData.block=building
  city.add(mesh)
 }
 batches.clear()
}
function discardCity(){
 if(!city)return
 city.children.forEach(m=>{if(m.userData.original)m.material.dispose();m.dispose()})
 scene.remove(city)
}
function buildCity(n){
 discardCity()
 city=new T.Group();scene.add(city);batches=new Map()
 sun.target.position.set(26,0,-22)
 sun.position.set(-12,54,-4);renderer.shadowMap.needsUpdate=true
 layout=districts[n];blocks=layout.buildings.slice();trees=[];obstacles=[]
 if(n===2)for(const z of [10,26])for(const x of [9,37,23,16]){
  if(z===10&&(x===16||x===23))continue
  blocks.push({x,z,w:5,d:6})
 }
 sites=[...layout.buildings,...layout.areas].map(b=>{
  const door=b.door,west=door?.side==='W'
  return {id:b.placeId,b,x:door?(west?b.x-.5:b.x+door.offset+.5):b.x+.5+Math.floor(b.w/2),z:door?(west?b.z+door.offset+.5:b.z-.5):b.z+.5+Math.floor(b.d/2)}
 })
 paving(0,0,layout.width,layout.depth,0x97c47a,0)
 const colors={sidewalk:0xdad6c9,dirt:0xdfb480,road:0x526076,plaza:0xc6da8a,parking:0x8e999e}
 for(const a of layout.zones){
  const {x,z,w,d,kind}=a
  if(kind==='crosswalk'){
   for(let k=.25;k<Math.max(w,d);k+=.55)box(0xfaf6d6,x+(w>d?k:1),.047,z+(w>d?1:k),w>d?.28:1.8,.01,w>d?1.8:.28)
  }else if(colors[kind]){
   paving(x,z,w,d,colors[kind],kind==='road'?.03:.014)
   if(kind==='road')for(let k=1;k<Math.max(w,d);k+=3)box(0xffdc85,x+(w>d?k:w/2),.041,z+(w>d?d/2:k),w>d?1.3:.068,.01,w>d?.068:1.3,Math.atan(elev(z+1)-elev(z)))
  }
 }
 flush()
 blocks.forEach((b,j)=>{
  const {x,z,w,d}=b,X=x+w/2,Z=z+d/2
  const levels=[1,2,1+j%3,2,3,3,4,6+j%3][n],h=levels*3
  b.top=h+.6
  const wall=n===2?[0xc96445,0xeab557,0x81bab4,0xba6041][j%4]:b.wall||[0xe8dfce,0x9abdbc,0xc78662,0xf7c272][j%4]
  const glass=n===7?0x427b97:0x385874,white=0xfff7e4
  solid(n===2||n===4?brick:cube,wall,X,h/2,Z,w,h,d);box(0x877766,X,.17,Z,w+.08,.32,d+.08)
  if(n!==0||b.roofType!=='gable')box(b.roof||0x556270,X,h+.11,Z,w+.4,.24,d+.4)
  if(n===2)solid(tube,0x3873a0,X,h+.68,Z,1.45,.98,1.45)
  else if(n===0&&b.roofType==='gable'){
   for(const s of [-1,1])solid(tiles,b.roof,X,h+.52,Z+s*d*.25,w+.64,.17,d*.59,-s*Math.atan(2/d))
   box(0x9e4c35,X,h+1.06,Z,w+.71,.17,.19)
   for(let k=0;k<10;k++)box(wall,X,h+.044+k*.093,Z,w,.096,(10-k)*d*.1)
  }else box(0xb8bfbe,X,h+.53,Z,2,.72,1.5)
  const door=b.door?.offset??2
  for(let l=0;l<levels;l++){
   const y=l*3+1.65
   box(white,X,y+1.23,Z,w+.24,.14,d+.24)
   for(let k=1;k<w;k+=2){
    if(!l&&Math.abs(k-door-.5)<1.4)continue
    box(white,x+k,y,z,1.65,1.68,.16);solid(glassPane,0xffffff,x+k,y,z-.092,1.44,1.45,.07)
    box(white,x+k,y,z-.14,.065,1.5,.05)
    box(white,x+k,y+.34,z-.14,1.47,.055,.053)
    box(white,x+k,y-.82,z-.095,1.84,.11,.32)
    if(l===0&&n!==7){
     box(0xa55639,x+k,.66,z-.24,1.51,.27,.31)
     box(0xd37d51,x+k,.78,z-.24,1.56,.075,.36)
     for(let r=-3;r<=3;r++){
      solid(foliage,r%2?0x629047:0x36714e,x+k+r*.195,.855,z-.25,.33,.26,.36)
      solid(foliage,r%2?0xf96362:0xffdc67,x+k+r*.197,.965+.06*Math.sin(r),z-.31,.154,.146,.162)
     }
    }
   }
   for(let k=1;k<d;k+=2)for(const s of [-1,1]){
    box(white,X+s*w/2,y,z+k,.13,1.65,1.51)
    solid(glassPane,0xffffff,X+s*(w/2+.08),y,z+k,.065,1.43,1.3)
   }
   if(l&&n>=5&&n<7){
    box(white,X,y-1.43,z-.48,w,.17,1.1)
    box(0x42636b,X,y-.58,z-1,w,.07,.07)
    for(let k=0;k<w;k+=.5)box(0x42636b,x+k,y-1,z-1,.045,.91,.045)
   }
  }
  if(b.door?.side==='W')box(0x7b4c35,x-.13,1.2,z+door+.5,.2,2.4,1.55)
  else{
   box(white,x+door+.5,1.26,z,1.59,2.54,.26)
   solid(wood,0x965037,x+door+.5,1.19,z-.15,1.32,2.38,.15)
   for(const m of [-1,1]){
    const u=x+door+.5+m*.278
    box(0x68392e,u,1.7,z-.236,.49,.947,.037)
    solid(glassPane,0xfffae0,u,1.7,z-.259,.414,.86,.032)
    box(white,u,1.7,z-.28,.4,.035,.04)
    box(0x693c2e,u,.59,z-.233,.444,.746,.035)
    box(0xa1583d,u,.59,z-.257,.351,.642,.032)
   }
   box(0xd2bca2,x+door+.5,.049,z-.38,1.94,.075,.74)
   box(0x835848,x+door+.5,.096,z-.54,1.11,.022,.43)
   box(0x273848,x+door-.53,1.91,z-.073,.19,.39,.187)
   box(0xffdf96,x+door-.53,1.92,z-.175,.141,.25,.117)
   box(0xffcd64,x+door+.93,1.1,z-.25,.12,.16,.09)
   for(let k=0;k<9;k++){
    const fabric=k%2?white:[0x247b70,0xe35843,0x427499][j%3]
    box(fabric,x+door-.7+k*.3,2.59,z-.4,.3,.13,1,.23)
    box(fabric,x+door-.7+k*.3,2.397,z-.87,.3,.16,.065)
   }
   if(n===0&&b.placeId.startsWith('home')){
    obstacles.push({x,z:z-2,w:door-.5,d:1.75},{x:x+door+1.5,z:z-2,w:w-door-1.5,d:1.75})
    for(let m=0;m<w*4;m++){
     const u=x+m*.25
     if(Math.abs(u-x-door-.5)<1.04)continue
     box(white,u,.385,z-1.83,.165,.75,.105)
     box(white,u,.425,z-1.8,.26,.135,.095)
     if(m%2)solid(foliage,m%3?0x49894e:0x86b53f,u,.419,z-1.32,.72,.53+.25*Math.cos(m),.81)
    }
   }
  }
  flush(b)
 })
 for(const a of layout.areas){
  if(a.placeId.startsWith('bus')){
   box(0x207982,a.x+1.5,2.41,a.z+1,3.6,.18,1.6)
   for(const m of [.2,2.8])box(0x253950,a.x+m,1.2,a.z+1.48,.09,2.4,.09)
   box(0xd97341,a.x+1.5,.48,a.z+1.58,2.8,.21,.46)
  }else{
   solid(tube,0xe8deca,a.x+a.w/2,.19,a.z+a.d/2,3,.36,3)
   solid(tube,0x56cde1,a.x+a.w/2,.4,a.z+a.d/2,2.65,.1,2.65)
  }
 }
 flush()
 for(let x=1;x<layout.width;x+=5)for(let z=1;z<layout.depth;z+=6){
  if(z===7||z===13||blocks.some(b=>x>b.x-2&&x<b.x+b.w+2&&z>b.z-3&&z<b.z+b.d+1)||layout.zones.some(a=>['road','sidewalk'].includes(a.kind)&&x>=a.x&&x<a.x+a.w&&z>=a.z&&z<a.z+a.d)||sites.some(p=>Math.hypot(x-p.x,z-p.z)<3))continue
  trees.push({x,z})
  obstacles.push({x:x-.17,z:z-.17,w:.34,d:.34})
  solid(tube,0x875538,x,1.21,z,.29,2.42,.29)
  for(let j=0;j<8;j++){
   const a=j*2.399
   solid(foliage,(x+z)%3?[0x427d54,0x549857,0x68ac62][j%3]:[0xea889f,0xffbac4,0xf59e9c][j%3],x+Math.sin(a)*.91,2.6+j*.113,z+Math.cos(a)*.93,1.63,1.64,1.68)
  }
  solid(foliage,(x+z)%3?0x79b960:0xf9aebe,x-.51,3.31,z,1.84,1.91,1.86)
  flush({x:x-1.5,z:z-1.5,w:3,d:3,top:4.2,tree:true})
 }
 flush()
}
