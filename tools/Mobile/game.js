const saveKey='opwn-mobile-1'
const fresh=()=>({age:6,day:1,hour:8,energy:100,cash:25,study:0,friends:0,skill:0,work:{},n:0,x:5.5,z:9.5})
let s=fresh(),local=true
try{const raw=localStorage.getItem(saveKey);if(raw)s=JSON.parse(raw)}catch{local=false}
let steps=[],destination=null,timer,walking=0,near
const age=()=>s.age+' anos'
const where=id=>sites.find(p=>p.id===id)
const label=p=>p.title||data.names[p.id]
const money=x=>'R$ '+x.toLocaleString('pt-BR')
const hour=()=>String(s.hour).padStart(2,'0')+'h'
function save(){
 try{localStorage.setItem(saveKey,JSON.stringify(s))}catch{local=false}
}
function notify(msg){
 clearTimeout(timer);$('toast').hidden=false;$('toast').textContent=msg
 timer=setTimeout(()=>$('toast').hidden=true,2100)
}
$('profile').onclick=profile
$('life').onclick=phone
$('money').onclick=finances
$('contacts').onclick=contacts
$('actions').onclick=actions
$('place').onclick=map
function closestSite(){
 return sites.reduce((best,p)=>Math.hypot(p.x-s.x,p.z-s.z)<(best?Math.hypot(best.x-s.x,best.z-s.z):s.room?1.1:2.05)?p:best,null)
}
function actionButton(){
 near=steps.length?null:closestSite()
 $('cancel').hidden=!destination
 const button=$('target')
 $('district').textContent=destination?label(destination):layout.name
 $('day').textContent=destination?'A caminho':'Dia '+s.day+' de 3'
 button.hidden=!(steps.length||near)
 if(!button.hidden){
  const text=steps.length?(destination?'Chegar agora':'Parar'):label(near)
  button.textContent=text
  button.insertAdjacentHTML('beforeend','<svg viewBox="0 0 24 24"><path d="M3 12h17m-7-7 7 7-7 7"/></svg>')
 }
}
let rate=1
function setRate(value){
 rate=value;dirty=true
 for(const b of document.querySelectorAll('#rates button'))b.setAttribute('aria-pressed',String(+b.dataset.rate===rate))
}
for(const b of document.querySelectorAll('#rates button'))b.onclick=()=>setRate(+b.dataset.rate)
$('task').onclick=()=>{clearPlan();notify('Sequência cancelada.')}
function updateClock(){
 $('clock').textContent=hour().slice(0,2)+':'+String(s.hour>=22?0:Math.floor(s.minute)).padStart(2,'0')
}
function hud(){
 dirty=true
 $('money').classList.toggle('night',s.hour>=18)
 $('age').textContent=age()
 updateClock()
 $('power').textContent=s.energy
 $('bar').style.width=s.energy+'%'
 $('wallet').textContent=money(s.cash)
 $('name').textContent=s.name
 $('travel').textContent=s.room?'Sair':'Ônibus'
 $('place').title=layout.name
 $('energy').classList.toggle('low',s.energy<=20)
 actionButton()
 $('contacts').classList.toggle('today',s.plan?.day===s.days)
 scene.background.set(s.room?0x35433f:s.hour>=18?0x605e76:0xa4c891)
 sun.color.set(s.hour>=18?0xffac76:0xffedce)
 sky.color.set(s.hour>=18?0x9eb6f1:0xe0ebff)
 sun.intensity=s.hour>=18?.65:2.55
}
const reduceMotion=matchMedia('(prefers-reduced-motion: reduce)')
let leaving=null,switching=false
function animate(el,frames,ms){
 if(reduceMotion.matches||!el.animate)return
 return el.animate(frames,{duration:ms,easing:'cubic-bezier(.2,.78,.26,1)'})
}
function closePanel(){
 if(fromPhone){dismissPhone();return}
 dirty=true;fromPhone=false
 const panel=$('panel')
 if(panel.hidden)return
 panel.hidden=$('veil').hidden=true
 // Navigation that replaces a sheet in this same tick should not flash the world.
 queueMicrotask(()=>{
  if(!panel.hidden||reduceMotion.matches)return
  const slide=animate(panel,[{translate:'0 0',opacity:1},{translate:'0 55px',opacity:0}],145)
  if(!slide)return
  panel.hidden=$('veil').hidden=false
  panel.inert=true;$('veil').style.pointerEvents='none'
  animate($('veil'),[{opacity:1},{opacity:0}],145)
  leaving=slide
  slide.onfinish=()=>{
   if(leaving!==slide)return
   panel.hidden=$('veil').hidden=true;panel.inert=false;leaving=null;dirty=true
  }
 })
}
$('veil').onclick=closePanel
function show(title,desc,items){
 releaseStick()
 const panel=$('panel')
 const replacing=(!panel.hidden||switching)&&!leaving
 if(leaving){leaving.cancel();leaving=null}
 panel.inert=false;$('veil').style.pointerEvents='';panel.className=''
 panel.hidden=$('veil').hidden=false
 for(const el of [panel,$('veil')])el.getAnimations?.().forEach(a=>a.cancel())
 if(fromPhone)animate(panel,[{transform:'scale(.52)',opacity:.1},{transform:'none',opacity:1}],240)
 else animate(panel,[{translate:replacing?'24px 0':'0 76px',opacity:0},{translate:'0 0',opacity:1}],replacing?160:235)
 if(!fromPhone&&!replacing)animate($('veil'),[{opacity:0},{opacity:1}],190)
 panel.innerHTML='<div id="kicker"></div><div class="row"><h2></h2><button id="close" aria-label="Fechar">×</button></div><p></p>'
 $('kicker').textContent=layout.name+' / '+hour()
 panel.querySelector('h2').textContent=title
 panel.querySelector('p').textContent=desc
 $('close').onclick=closePanel
 if(fromPhone){
  const back=document.createElement('button')
  back.id='return';back.textContent='‹ Celular'
  back.onclick=phone
  panel.prepend(back)
 }
 for(const [title,detail,action,kind] of items){
  const row=document.createElement('button')
  row.className='row';row.disabled=!action
  if(kind)row.classList.add(kind)
  const span=document.createElement('span'),sub=document.createElement('small')
  span.textContent=title;sub.textContent=detail;span.append(sub);row.append(span)
  if(action){const arrow=document.createElement('b');arrow.textContent='›';row.append(arrow)}
  row.onclick=()=>{
   switching=true
   panel.hidden=$('veil').hidden=true;dirty=true
   try{action()}finally{switching=false}
   if(panel.hidden&&fromPhone)undock()
  };panel.append(row)
 }
 panel.scrollTop=0
}
function intersects(x,z,b){
 return x>b.x-.2&&x<b.x+b.w+.2&&z>b.z-.2&&z<b.z+b.d+.2
}
function free(x,z){
 return x>0&&z>0&&x<layout.width&&z<layout.depth&&!blocks.some(b=>intersects(x,z,b))&&!obstacles.some(b=>intersects(x,z,b))
}
// Obstacles are static until load(). Reuse the same grid for every destination.
let walkable,queue,previous
function prepareRoutes(){
 const {width:w,depth:h}=layout
 walkable=new Uint8Array(w*h)
 queue=new Int32Array(w*h)
 previous=new Int32Array(w*h)
 for(let i=0;i<w*h;i++)walkable[i]=free(i%w+.5,Math.floor(i/w)+.5)
}
function path(x,z){
 const w=layout.width,idx=(x,z)=>Math.floor(x)+Math.floor(z)*w
 const start=idx(s.x,s.z),end=idx(x,z)
 previous.fill(-1);previous[start]=start;queue[0]=start
 let count=1
 function add(b,from){
  if(walkable[b]&&previous[b]===-1){previous[b]=from;queue[count++]=b}
 }
 for(let i=0;i<count;i++){
  const a=queue[i]
  if(a===end){
   const route=[]
   for(let k=a;k!==start;k=previous[k])route.push([k%w+.5,Math.floor(k/w)+.5])
   return route.reverse()
  }
  if(a%w<w-1)add(a+1,a)
  if(a%w>0)add(a-1,a)
  add(a+w,a);add(a-w,a)
 }
}
function go(p){
 if(!free(p.x,p.z))return notify('Escolha um trecho livre da rua.')
 const route=path(p.x,p.z)
 if(!route)return notify('Caminho bloqueado. Toque na calçada.')
 // Retira os cotovelos da grade quando há passagem direta.
 if(!p.id)route.push([p.x,p.z])
 else if(!route.length&&Math.hypot(p.x-s.x,p.z-s.z)>.45)route.push([p.x,p.z])
 const direct=[]
 let x=s.x,z=s.z
 while(route.length){
  let j=route.length-1
  for(;j>0;j--){
   const [a,b]=route[j],count=Math.ceil(Math.hypot(a-x,b-z)*6)
   let clear=true
   for(let k=1;k<=count;k++)if(!free(x+(a-x)*k/count,z+(b-z)*k/count)){clear=false;break}
   if(clear)break
  }
  ;[x,z]=route[j];direct.push([x,z]);route.splice(0,j+1)
 }
 steps=direct;destination=p.id?p:null
 if(!steps.length)arrive()
 hud()
}
function stop(){steps=[];destination=null;hud();save()}
function arrive(){
 const p=destination
 stop()
 if(p)visit(p)
}
$('cancel').onclick=stop
$('target').onclick=()=>{
 if(destination){s.x=destination.x;s.z=destination.z;focus.set(s.x,elev(s.z)+.8,-s.z);arrive()}
 else if(steps.length)stop()
 else visit(near)
}
function map(){
 stop()
 const rows=sites.map(p=>({p,distance:path(p.x,p.z)?.length})).sort((a,b)=>(a.distance??Infinity)-(b.distance??Infinity))
 show(layout.name,'Escolha um destino. Toque em “Chegar agora” para pular o trajeto.',rows.map(({p,distance})=>[label(p),distance==null?'Sem caminho':distance===0?'Aqui':distance+' m a pé',distance==null?null:()=>go(p)]))
}
$('map').onclick=map
$('bus').onclick=()=>s.room?outside():go(where(layout.busStop||'bus_stop'))
function load(n,travel){
 clearPlan()
 releaseStick()
 steps=[];destination=null;s.n=n
 if(travel)delete s.room
 if(s.room)furnish(s.room)
 else{
  Object.assign(sun.shadow.camera,{left:-42,right:42,top:42,bottom:-42})
  sun.shadow.camera.updateProjectionMatrix()
  buildCity(n)
 }
 prepareRoutes()
 zoom=s.room?Math.min(13,Math.max(5,5.55*innerHeight/innerWidth)):7.5
 resize()
 for(const person of pedestrians)person.visible=!s.room
 shadows.forEach((m,i)=>m.visible=!i||!s.room)
 if(travel){
  const p=where(layout.busStop||'bus_stop')
  s.x=p.x;s.z=p.z;s.hour++;notify('Chegamos a '+layout.name)
 }
 // Se uma partida da versão anterior estiver dentro de uma cerca nova, use uma entrada livre.
 if(!free(s.x,s.z)){
  const nearest=sites.filter(p=>free(p.x,p.z)).sort((a,b)=>Math.hypot(a.x-s.x,a.z-s.z)-Math.hypot(b.x-s.x,b.z-s.z))[0]
  s.x=nearest.x;s.z=nearest.z
 }
 focus.set(s.x,elev(s.z)+.89,-s.z);hud();save()
}
function visit(p){
 if(!p)return
 if(s.room)return inside(p)
 const id=p.id
 if(id.startsWith('bus')){
  show('Linhas municipais','Passe livre · 1 hora de viagem · até 22h',districts.map((d,n)=>[d.name,n===s.n?'Você está aqui':s.hour>=22?'Último ônibus já saiu':'Viajar de ônibus',n===s.n||s.hour>=22?null:()=>load(n,true)]))
  return
 }
 const items=[]
 const add=(...args)=>items.push(activity(...args))
 if(roomNames[id]&&(id!=='kitnet'||s.house))items.push(['Entrar','Andar pelo ambiente e usar os móveis',()=>enterRoom(id)])
 if(id==='home_player'){
  add('Fazer a lição','+1 estudo',2,15,()=>s.study++)
  items.push(sketch(),['Dormir','Descansar até amanhã',sleep])
 }else if(id==='school_public'||id==='faculdade'){
  add(id==='faculdade'?'Cursar graduação':'Assistir à aula','+3 estudo · revisão amanhã',4,32,()=>{s.study+=3;s.effects.push('lesson')},id==='faculdade'&&s.age<17?'A partir de 17 anos':null)
  add('Clube de robótica','+2 criatividade',2,17,()=>s.skill+=2,s.age<12?'A partir de 12 anos':null)
 }else if(id.startsWith('pra')||id==='plaza'){
  items.push(...appointment(),...market())
  add('Soltar pipa','+2 amizade',2,15,()=>s.friends+=2)
  add('Jogar futebol','+3 amizade · +1 esporte',2,25,()=>{s.friends+=3;s.sport++})
  add('Jogar um torneio','Prêmio de R$ 120',3,33,()=>s.cash+=120,s.sport<4?'Treine até atingir esporte 4':null)
 }else if(id==='banco'){
  add('Depositar R$ 50','Guardar na conta',1,0,()=>{s.bank+=50;s.cash-=50},s.cash<50?'Saldo insuficiente':null)
  add('Sacar R$ 50','Receber em dinheiro',1,0,()=>{s.bank-=50;s.cash+=50},s.bank<50?'Saldo insuficiente':null)
 }else if(['lanchonete','restaurante_centro','supermarket','padaria'].includes(id)){
  add('Comer um lanche','−R$ 6 · +35 energia',1,0,()=>{s.cash-=6;s.energy=Math.min(100,s.energy+35)},s.cash<6?'Faltam moedas':null)
 }else if(id==='kitnet'||id==='imobiliaria'){
  add('Alugar a kitnet','R$ 450 a cada três dias',1,5,()=>{s.cash-=450;s.house=true;s.due=s.days+3},s.house?'Você já mora na kitnet':s.age<18?'A partir de 18 anos':s.cash<450?'Junte R$ 450':null)
 }else if(['home_2','home_3'].includes(id))add('Visitar os vizinhos','+2 amizade',1,10,()=>s.friends+=2)
 else add('Oficina criativa','+2 criatividade',2,20,()=>s.skill+=2)
 const job={supermarket:'caixa',bazar:'vendedor',lanchonete:'atendente',hospital:'medico',loja_centro:'vendedor',restaurante_centro:'cozinheiro',school_public:'professor',banco:'analista_financeiro',tech_company:'programador',escritorio_adv:'advogado',clinica_odonto:'dentista',imobiliaria:'corretor',oficina:'mecanico',padaria:'padeiro',salao:'cabeleireiro',casa_shows:'garcom',agencia:'influenciador',contabilidade:'assistente_administrativo'}[id]
 if(job){
  const j=data.jobs[job],xp=s.work[job]||0,l=j.levels[Math.min(Math.floor(xp/3),j.levels.length-1)]
  const min=j.apprenticeAge||j.minAge,need=j.minAge>=18?12:3,pay=Math.round(l.salary/22*(1+Math.min(.3,s.study*.005)))
  add('Trabalhar · '+l.title,'+'+money(pay),5,40,()=>{s.work[job]=xp+1;s.cash+=pay;s.job=l.title},s.age<min?'A partir de '+min+' anos':s.study<need?'Requer '+need+' pontos de estudo':null)
 }
 add('Conversar','+1 amizade',1,5,()=>s.friends++)
 show(label(p),s.energy+' de energia · '+money(s.cash)+' na carteira',items)
}
function resize(){
 dirty=true
 const w=innerWidth,h=innerHeight
 renderer.setPixelRatio(Math.min(devicePixelRatio,1.5));renderer.setSize(w,h)
 projection()
}
function projection(){
 dirty=true
 const w=innerWidth,h=innerHeight
 camera.top=zoom;camera.bottom=-zoom;camera.right=zoom*w/h;camera.left=-camera.right;camera.updateProjectionMatrix()
}
window.onresize=resize
const canvas=renderer.domElement
// O clique sintetizado depois do pointerup poderia atingir o menu recém-aberto.
canvas.addEventListener("touchstart",e=>e.preventDefault(),{passive:false})
const names=['Ana','Ravi','Davi','Júlia','Bia','Leo']
let joystick=null,vx=0,vz=0
const stick=$('stick')
const keys=new Set()
function releaseStick(){
 keys.clear()
 stick.hidden=true;joystick=null;vx=vz=0;$('knob').style.transform=''
}
function steer(e){
 if(e.pointerId!==joystick)return
 const r=stick.getBoundingClientRect(),x=e.clientX-r.left-r.width/2,y=e.clientY-r.top-r.height/2
 const length=Math.hypot(x,y),radius=r.width*.31
 vx=length<5?0:x/Math.max(length,radius)
 vz=length<5?0:y/Math.max(length,radius)
 $('knob').style.transform='translate('+vx*radius+'px,'+vz*radius+'px)'
}
const fingers=new Map()
let pinch=0,drag=false,start,twist=0,pressedAt=0
function angle(){
 const [a,b]=fingers.values()
 return Math.atan2(b.y-a.y,b.x-a.x)
}
function rotate(angle){
 desiredYaw+=angle;dirty=true
}
$('orbit').onclick=()=>rotate(Math.PI/4)
const distance=()=>{
 const [a,b]=[...fingers.values()]
 return Math.hypot(a.x-b.x,a.y-b.y)
}
function adjust(value){
 zoom=T.MathUtils.clamp(value,3.5,17)
 projection()
}
$('zoom').onclick=()=>adjust(zoom<6?7.5:zoom<10?12:4.8)
window.addEventListener('keydown',e=>{
 if(!$('panel').hidden||e.ctrlKey||e.metaKey||e.altKey||e.repeat)return
 if(e.code==='KeyQ'||e.code==='KeyE'){rotate((e.code==='KeyQ'?-1:1)*Math.PI/4);return}
 if(e.code==='KeyR'){desiredYaw=.52;dirty=true;return}
 if(e.code==='Space'){
  e.preventDefault()
  if(steps.length)stop()
  else if(!keys.size&&near)visit(near)
  return
 }
 if(e.code==='Escape'&&steps.length)stop()
 if(!['KeyW','KeyA','KeyS','KeyD','ArrowUp','ArrowLeft','ArrowDown','ArrowRight'].includes(e.code)||fingers.size)return
 e.preventDefault()
 if(!keys.size)stop()
 keys.add(e.code)
})
window.addEventListener('keyup',e=>{
 if(keys.delete(e.code)&&!keys.size){save();actionButton()}
})
function axis(a,b){return keys.has(a)||keys.has(b)?1:0}
canvas.onwheel=e=>adjust(zoom+e.deltaY*.009)
canvas.onpointerdown=e=>{
 keys.clear()
 canvas.setPointerCapture(e.pointerId)
 fingers.set(e.pointerId,{x:e.clientX,y:e.clientY})
 drag=fingers.size>1
 if(drag){releaseStick();pinch=zoom*distance();twist=angle()}
 else {start=[e.clientX,e.clientY];pressedAt=e.timeStamp}
}
canvas.onpointermove=e=>{
 if(!fingers.has(e.pointerId))return
 fingers.set(e.pointerId,{x:e.clientX,y:e.clientY})
 if(fingers.size===2){
  const next=angle(),delta=next-twist
  if(distance()>25)rotate(Math.atan2(Math.sin(delta),Math.cos(delta)))
  twist=next
  adjust(pinch/Math.max(1,distance()))
 }
 else if(!drag&&Math.hypot(e.clientX-start[0],e.clientY-start[1])>10){
  stop();drag=true;joystick=e.pointerId;stick.hidden=false
  stick.style.left=start[0]+'px';stick.style.top=start[1]+'px'
 }
 if(joystick!==null)steer(e)
}
canvas.onpointercancel=e=>{drag=true;fingers.delete(e.pointerId);releaseStick()}
window.onblur=()=>{releaseStick();fingers.clear();save()}
const ray=new T.Raycaster()
canvas.onpointerup=e=>{
 if(!fingers.delete(e.pointerId))return
 if(joystick===e.pointerId){releaseStick();save();actionButton();return}
 if(drag)return
 ray.setFromCamera(new T.Vector2(2*e.clientX/innerWidth-1,1-2*e.clientY/innerHeight),camera)
 const hit=ray.intersectObjects(city.children.filter(m=>m.visible&&!m.userData.ghost),false)[0]
 const person=!s.room&&ray.intersectObjects(pedestrians,true)[0]
 if(person&&(!hit||person.distance<hit.distance)){
  let a=person.object
  while(a.parent!==scene)a=a.parent
  talk(pedestrians.indexOf(a));return
 }
 // Margem em pixels para facilitar a seleção em telas pequenas.
 let closest=20,choice=-1
 pedestrians.forEach((a,i)=>{
  if(!a.visible)return
  const chest=a.position.clone();chest.y+=1
  if(hit&&ray.ray.origin.distanceTo(chest)>hit.distance+.15)return
  chest.project(camera)
  const gap=Math.hypot(e.clientX-(1+chest.x)*innerWidth/2,e.clientY-(1-chest.y)*innerHeight/2)
  if(gap<closest){closest=gap;choice=i}
 })
 if(choice>=0){talk(choice);return}
 if(!hit)return
 const x=hit.point.x,z=-hit.point.z
 const building=hit.object.userData.block
 const site=sites.find(({b})=>building?b===building:x>=b.x-.24&&x<=b.x+b.w+.24&&z>=b.z-.25&&z<=b.z+b.d+.25)
 if(building?.tree)return notify('Toque no chão ao lado da árvore.')
 if(building&&!site)return notify('Residência particular')
 if(e.timeStamp-pressedAt>=450){
  stop()
  const point=site||{x,z}
  const nearby=sites.slice().sort((a,b)=>Math.hypot(a.x-x,a.z-z)-Math.hypot(b.x-x,b.z-z)).slice(0,3)
  show(site?label(site):'Neste ponto',layout.name,[
   ...(site?[['Ir e interagir','Ver as ações ao chegar',()=>go(site)]]:[]),
   ['Caminhar até aqui','Sem abrir o menu',()=>go({x:point.x,z:point.z})],
   ...nearby.filter(p=>p!==site).map(p=>[label(p),'Nos arredores',()=>go(p)])
  ])
  return
 }
 go(site||{x,z})
}
const marker=new T.Mesh(new T.RingGeometry(.32,.42,36),ring.material)
marker.rotation.x=-Math.PI/2;scene.add(marker)
const dotGeometry=new T.CircleGeometry(.064,10)
const breadcrumbs=Array.from({length:14},()=>{
 const dot=new T.Mesh(dotGeometry,ring.material)
 dot.rotation.x=-Math.PI/2;scene.add(dot)
 return dot
})
function showRoute(){
 let count=0,x=s.x,z=s.z,spacing=.78
 for(const [a,b] of steps){
  const length=Math.hypot(a-x,b-z)
  while(spacing<length&&count<breadcrumbs.length){
   const t=spacing/length,h=z+(b-z)*t,dot=breadcrumbs[count++]
   dot.visible=true
   dot.position.set(x+(a-x)*t,elev(h)+.13,-h)
   spacing+=.55
  }
  if(count===breadcrumbs.length)break
  spacing-=length;x=a;z=b
 }
 for(;count<breadcrumbs.length;count++)breadcrumbs[count].visible=false
}
let yaw=.52,desiredYaw=yaw,sin=Math.sin(yaw),cos=Math.cos(yaw),stride=0,worldTime=0
// Intersect the sight line with the footprint even when the camera crosses a cardinal axis.
function obscures(b,y){
 const x=26*sin,z=-26*cos
 let low=0,high=(b.top+elev(b.z)-y-.45)/19
 for(let k=0;k<2;k++){
  const dir=k?z:x,near=k?b.z-s.z:b.x-s.x,far=near+(k?b.d:b.w)
  if(Math.abs(dir)<.00001){if(near>0||far<0)return false;continue}
  low=Math.max(low,(dir>0?near:far)/dir)
  high=Math.min(high,(dir>0?far:near)/dir)
 }
 return high>low
}
function occlusion(m,hidden,dt){
 if(hidden&&!m.userData.original){
  m.userData.original=m.material
  m.material=m.material.clone()
  m.material.transparent=true;m.material.depthWrite=false
 }
 if(!m.userData.original)return
 m.userData.ghost=hidden
 m.material.opacity+=((hidden ? .12 : 1)-m.material.opacity)*(1-Math.exp(-dt*18))
 if(!hidden&&m.material.opacity>.99){
  m.material.dispose();m.material=m.userData.original;delete m.userData.original
 }
}
let last=0,facing=yaw,dirty=true
const lookAt=new T.Vector3(),offset=new T.Vector3(26*sin,19,26*cos)
function render(t){
 const frameTime=Math.min(.15,(t-last)/1000)
 const playing=$('panel').hidden&&!document.hidden&&rate>0
 const dt=playing?frameTime*rate:0
 if(dt){
  worldTime+=dt*1000
  if(pending.length)tickPlan(dt)
  else if(s.hour<22){
   const before=Math.floor(s.minute)
   s.minute+=dt
   if(s.minute>=60){s.hour++;s.minute-=60;hud();save()}
   else if(before!==Math.floor(s.minute))updateClock()
  }
 }
 const turning=Math.abs(desiredYaw-yaw)>.0001
 if(turning){
  yaw+=(desiredYaw-yaw)*(1-Math.exp(-12*frameTime))
  sin=Math.sin(yaw);cos=Math.cos(yaw);offset.set(26*sin,19,26*cos)
 }
 // Menus cover the world. There is no animation in a settled empty room either.
 if(!dirty&&!turning&&(!playing||
    (s.room&&!steps.length&&joystick===null&&!keys.size&&stride<.001&&focus.distanceToSquared(lookAt)<.00001&&Math.abs(Math.sin(hero.rotation.y-facing))<.002))){
  last=t;requestAnimationFrame(render);return
 }
 dirty=false
 const delta=dt;last=t
 const ox=s.x,oz=s.z
 if(joystick!==null||keys.size){
  if(keys.size){
   vx=axis('KeyD','ArrowRight')-axis('KeyA','ArrowLeft')
   vz=axis('KeyS','ArrowDown')-axis('KeyW','ArrowUp')
  }
  const speed=delta*5.1/Math.max(1,Math.hypot(vx,vz))
  const dx=(vx*cos+vz*sin)*speed,dz=(vx*sin-vz*cos)*speed
  const count=Math.max(1,Math.ceil(Math.hypot(dx,dz)/.12))
  for(let i=0;i<count;i++){
   if(free(s.x+dx/count,s.z))s.x+=dx/count
   if(free(s.x,s.z+dz/count))s.z+=dz/count
  }
  const next=closestSite()
  if(next!==near)actionButton()
 }else if(steps.length){
  const [x,z]=steps[0],dx=x-s.x,dz=z-s.z,len=Math.hypot(dx,dz)
  const ratio=Math.min(1,delta*(destination?8:5)/(len||.001))
  s.x+=dx*ratio;s.z+=dz*ratio
  if(ratio===1){steps.shift();if(!steps.length)arrive()}
 }
 showRoute()
 marker.visible=!!steps.length
 if(marker.visible){
  const [x,z]=steps[steps.length-1]
  marker.position.set(x,elev(z)+.12,-z)
 }
 const moved=Math.hypot(s.x-ox,s.z-oz)
 if(moved>.0001){walking+=moved*2.85;facing=Math.atan2(s.x-ox,oz-s.z)}
 stride+=((moved>.0001?Math.min(1,moved/Math.max(.001,dt*4)):0)-stride)*(1-Math.exp(-delta*14))
 if(stride<.001)walking=0
 const turn=facing-hero.rotation.y
 hero.rotation.y+=Math.atan2(Math.sin(turn),Math.cos(turn))*(1-Math.exp(-delta*18))
 const y=elev(s.z)
 hero.scale.setScalar(.92+Math.min(12,s.age-6)*.018)
 hero.position.set(s.x,y+.075+Math.abs(Math.sin(walking))*.05*stride,-s.z);hero.walk(walking,stride)
 ring.position.set(s.x,y+.13,-s.z)
 if(!s.room)pedestrians.forEach((a,i)=>{
  const t=worldTime
  const x=layout.width*(.5+.47*Math.sin(t/12000+i*1.07))
  let z=([7.55,11.5][s.n]||8.15)+i%2*.73
  if(Math.abs(s.z-z)<.8)z+=(s.z>z?-.85:.85)*Math.max(0,1-Math.abs(s.x-x)/1.5)
  a.position.set(x,elev(z)+.065,-z);a.rotation.y=Math.cos(t/12000+i*1.07)>0?1.57:-1.57;a.walk(t/138+i)
 })
 if(s.room&&camera.right>=5)lookAt.set(4,.74,-3.5)
 else {
  lookAt.set(s.x,y+.68,-s.z)
  if(!s.room&&moved>.001){
   const lead=Math.min(.85,zoom*.1,moved/Math.max(delta,.001)*.14)
   lookAt.x+=(s.x-ox)*lead/moved;lookAt.z-=(s.z-oz)*lead/moved
  }
 }
 focus.lerp(lookAt,1-Math.exp(-frameTime*9))
 camera.position.copy(focus).add(offset);camera.lookAt(focus)
 for(const m of city.children){
  const b=m.userData.block
  if(m.userData.wall)m.visible=m.userData.wall==='back'?cos>0:sin>0
  else if(b&&!b.prop)occlusion(m,obscures(b,y),frameTime)
 }
 shadows.forEach((m,i)=>{
  const a=i?pedestrians[i-1]:hero
  m.position.copy(a.position);m.position.y=elev(-a.position.z)+.085
  m.rotation.x=-Math.PI/2+Math.atan(elev(-a.position.z+.5)-elev(-a.position.z-.5))
 })
 renderer.render(scene,camera);requestAnimationFrame(render)
}
initLife()
load(s.n,false);resize();requestAnimationFrame(render)
document.addEventListener('visibilitychange',()=>{if(document.hidden){releaseStick();save()}})
canvas.addEventListener('webglcontextrestored',()=>{renderer.shadowMap.needsUpdate=true;resize()})
