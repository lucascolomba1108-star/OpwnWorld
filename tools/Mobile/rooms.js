// Os móveis compartilham a mesma grade e a busca de caminhos da rua.
const roomNames={home_player:'Casa da família',kitnet:'Minha kitnet',school_public:'Sala de aula'}
function furnish(id){
 discardCity()
 city=new T.Group();scene.add(city);batches=new Map()
 layout={width:8,depth:7,name:roomNames[id]};sites=[];blocks=[];obstacles=[]
 const school=id==='school_public',studio=id==='kitnet',cream=0xffeed2,oak=0xb77144,dark=0x413732
 sun.target.position.set(4,0,-3);sun.position.set(12,13,2)
 sun.shadow.camera.left=sun.shadow.camera.bottom=-9
 sun.shadow.camera.right=sun.shadow.camera.top=9
 sun.shadow.camera.updateProjectionMatrix();renderer.shadowMap.needsUpdate=true
 box(0x472e24,4,-.21,3.5,8.28,.38,7.28)
 for(let i=0;i<14;i++)for(let k=0;k<4;k++)
  solid(wood,[0xdca874,0xe6b984,0xe9b881,0xd89960][(k*3+i)%4],k*2+1,-.018,i*.5+.25,1.99,.036,.49)
 flush()
 const wall=school?0x86b5a7:s.paint??(studio?0x739aab:0xe8b772)
 const layers=[[1.6,3.2,cream],[.59,1.18,wall],[1.2,.075,oak],[.08,.16,dark],[3.21,.11,wall]]
 for(const [y,h,c] of layers){
  box(c,4,y,7.08,8.25,h,.19)
 }
 for(const x of [1.6,6.4]){
  box(0x805536,x,2.08,6.94,2.12,1.69,.13)
  solid(glassPane,0xd5faff,x,2.08,6.85,1.93,1.52,.07)
  box(cream,x,2.08,6.79,.07,1.54,.06)
  box(cream,x,2.16,6.79,1.93,.07,.06)
  box(cream,x,1.23,6.77,2.26,.09,.42)
  for(const side of [-1,1])for(let i=0;i<3;i++)
   box(i%2?0xe87746:0xb84931,x+side*(.8+i*.115),2.1,6.69+i*.04,.13,1.79,.1)
 }
 flush(null,'back')
 for(const [y,h,c] of layers)box(c,-.08,y,3.5,.19,h,7)
 for(let i=0;i<3;i++){
  box(oak,.05,2.08,1.4+i*1.3,.13,.94,.8)
  box(cream,.13,2.08,1.4+i*1.3,.04,.84,.7)
  solid(ball,[0x587a68,0xe7a041,0xbc4d36][i],.16,2.08,1.4+i*1.3,.05,.56,.54)
 }
 flush(null,'left')
 box(school?0x41776a:0xb34b36,4,.012,3.4,3.65,.021,2.32)
 for(let i=0;i<3;i++)for(const side of [-1,1])
  box(cream,4,.027,3.4+side*(.91+.075*i),3.65,.01,.028)
 flush()
 function item(key,name,x,z,w,d,tx,tz){
  const b={x,z,w,d,prop:true}
  sites.push({id:key,title:name,b,x:tx,z:tz})
  if(key!=='exit')blocks.push(b)
  flush(b)
 }
 function desk(x,z){
  box(oak,x,.81,z,1.89,.13,.93)
  for(const a of [-1,1])for(const b of [-1,1])box(dark,x+a*.83,.4,z+b*.37,.075,.81,.075)
  box(cream,x-.18,.9,z,.64,.04,.46)
  box(0x495772,x+.52,.921,z,.26,.085,.41)
  box(0xf1af21,x-.22,.933,z-.08,.36,.03,.04)
  box(0x477a76,x,.45,z-.77,.67,.13,.55)
  box(0x477a76,x,.79,z-1,.67,.63,.1)
  for(const a of [-1,1])for(const b of [-1,1])box(dark,x+a*.25,.21,z-.77+b*.2,.055,.42,.06)
 }
 if(school){
  box(oak,4,2.07,6.86,2.57,1.59,.18);box(0x28504a,4,2.07,6.74,2.4,1.43,.07)
  for(let i=0;i<4;i++)box(cream,3.74,2.5-i*.21,6.69,1.21-i*.14,.027,.03)
  desk(4,5.71);item('classroom','Quadro e mesa',3,4,2,3,4.5,3.5)
  for(const x of [1.5,6.5])for(const z of [2.4,5.4]){
   desk(x,z)
   item(x<4?'club':'team',x<4?'Clube de robótica':'Grupo de estudos',x-1,z-1.4,2,2,z>4?x:x<4?3.5:4.5,z>4?3.5:2.5)
  }
 }else{
  box(dark,1.46,.29,5.21,2.27,.5,3.18)
  box(oak,1.46,.77,6.73,2.29,1.52,.12)
  box(cream,1.46,.623,5.21,2.21,.32,3.09)
  for(const x of [.98,1.96])solid(ball,0xfff8ed,x,.89,6.21,.99,.32,.67)
  box(s.paint??(studio?0x3d7690:0x307f75),1.46,.78,4.68,2.28,.26,2.15)
  for(let i=0;i<4;i++)box(cream,1.46,.915,4.11+i*.13,2.25,.025,.045)
  item('bed','Cama',.2,3.6,2.42,3.25,3.5,4.5)
  desk(4.13,6.05);item('desk','Escrivaninha',3,4.97,2.15,1.7,4.5,4.5)
  box(cream,7.18,1.14,6.28,1.25,2.28,1.24)
  box(0x92948d,7.18,1.59,5.65,1.25,.045,.05)
  box(dark,6.8,1.12,5.61,.065,.56,.075)
  for(let i=0;i<3;i++)box([0xd55432,0x449573,0xffb134][i],7.23+i*.15,1.99-i*.22,5.63,.13,.14,.05)
  box(oak,7.18,.52,4.47,1.27,1.04,2.12)
  box(cream,7.18,1.06,4.47,1.32,.13,2.16)
  for(const x of [6.92,7.42])for(const z of [4,4.6])solid(tube,dark,x,1.15,z,.37,.05,.37)
  item('kitchen','Cozinha',6.5,3.38,1.5,3.5,5.5,4.5)
  box(0xb15c2b,.78,.45,1.69,1.31,.61,2.81)
  box(0xd17c3c,.32,.95,1.69,.41,1.14,2.8)
  for(let i=0;i<3;i++)box(0xe79845,.93,.78,.86+i*.83,.93,.24,.78)
  for(const z of [.39,2.99])box(0xcf7134,.78,.71,z,1.31,.81,.29)
  item('sofa','Sofá',.1,.22,1.36,2.95,2.5,1.5)
  box(oak,6.79,.66,1.6,1.91,1.32,1.09)
  for(let i=0;i<7;i++)box([cream,0x496571,0xcd5644][i%3],6.1+i*.126,1.53,1.57,.114,.41+i*.036,.34)
  solid(tube,0x954c35,7.36,1.52,1.6,.48,.39,.48)
  for(let i=0;i<5;i++)solid(foliage,0x458758,7.36+.15*Math.cos(i),1.8+.07*i,1.6+.13*Math.sin(i),.34,.48,.31)
  item('shelf','Estante',5.79,1,2.02,1.2,5.5,2.5)
 }
 box(0x684531,4,.041,.43,1.84,.059,.8)
 for(let i=0;i<7;i++)box(cream,3.28+i*.24,.079,.43,.047,.01,.72)
 item('exit','Sair para a rua',3,0,2,1,4.5,1.5)
}
function doorway(){
 animate(canvas,[{opacity:.35,transform:'scale(1.06)'},{opacity:1,transform:'scale(1)'}],330)
}
function enterRoom(id){
 doorway()
 stop();s.room=id;s.x=4.5;s.z=2.5;load(s.n,false)
 notify('Toque em um móvel para usá-lo.')
}
function outside(){
 doorway()
 const room=s.room
 stop();delete s.room;load(s.n,false)
 const door=where(room);s.x=door.x;s.z=door.z
 focus.set(s.x,elev(s.z)+.7,-s.z);hud();save()
}
