// Aplicativos do celular. Os dados vêm da mesma partida e os atalhos usam as ações do mundo.
const apps=[
 ['Pessoas','#4071d3','M3 21v-2a6 6 0 0112 0v2M9 4a4 4 0 100 8 4 4 0 000-8M17 6a3 3 0 010 6m1 3q4 1 4 6',contacts],
 ['Carteira','#148267','M3 6h16v15H3zM3 6l13-4v4M21 11h-7v5h7z',finances],
 ['Mapa','#c7553b','M3 5l6-2 6 2 6-2v16l-6 2-6-2-6 2zM9 3v16M15 5v16',map],
 ['Agenda','#aa4a6a','M3 5h18v16H3zM7 3v4m10-4v4M3 10h18M8 15l3 3 5-5',agenda],
 ['Mochila','#ab6320','M4 21V10a8 7 0 0116 0v11zM8 21v-7h8v7M10 8h4',inventory],
 ['Atividade','#6d59ad','M3 12h4l3-8 4 16 3-8h4',historyApp],
 ['Meu perfil','#14799a','M5 21a7 7 0 0114 0M12 3a4.5 4.5 0 100 9 4.5 4.5 0 000-9',profile],
 ['Estilo','#bd4963','M8 4l-6 4 3 5 2-1v9h10v-9l2 1 3-5-6-4q-4 7-8 0Z',styleMenu],
 ['Carreira','#42566e','M3 7h18v14H3zM8 7V4h8v3M3 12h18M12 11v3',careerApp]
]
let fromPhone=false
function undock(){
 fromPhone=false
 $('device').hidden=true;$('veil').classList.remove('deviceOn')
 document.body.insertBefore($('panel'),$('device'))
 $('panel').hidden=$('veil').hidden=true
 dirty=true
}
function dismissPhone(){
 if(!fromPhone)return
 const animation=animate($('device'),[{transform:'none',opacity:1},{transform:'translateY(18%) scale(.88)',opacity:0}],170)
 if(!animation){undock();return}
 $('device').inert=true
 animation.onfinish=()=>{$('device').inert=false;undock()}
}
function homeKey(){
 if($('panel').classList.contains('phone'))dismissPhone()
 else phone()
}
$('homeKey').onclick=homeKey
let swipeStart=0
$('glass').addEventListener('touchstart',e=>{swipeStart=e.touches[0].clientY},{passive:true})
$('glass').addEventListener('touchend',e=>{
 const rect=$('glass').getBoundingClientRect()
 if(swipeStart>rect.bottom-42&&swipeStart-e.changedTouches[0].clientY>45){e.preventDefault();homeKey()}
},{passive:false})
function phone(){
 stop()
 const first=!fromPhone
 const panel=$('panel')
 if(leaving){leaving.cancel();leaving=null}
 fromPhone=true
 $('glass').insertBefore(panel,$('homeKey'))
 panel.inert=false;panel.hidden=$('device').hidden=$('veil').hidden=false
 $('veil').style.pointerEvents='';$('veil').classList.add('deviceOn')
 panel.className='phone'
 panel.getAnimations?.().forEach(a=>a.cancel())
 panel.innerHTML='<div id="phoneTime"></div><div id="location"></div><div class="apps"></div><div class="apps dock"></div><button id="close" aria-label="Guardar celular"><svg viewBox="0 0 24 24"><path d="M5 9l7 7 7-7"/></svg></button>'
 $('close').onclick=dismissPhone
 $('deviceClock').textContent=$('phoneTime').textContent=$('clock').textContent
 $('location').textContent='Dia '+s.day+'  ·  '+layout.name
 const grid=panel.querySelector('.apps'),dock=panel.querySelector('.dock')
 apps.forEach(([title,color,path,open],i)=>{
  const tile=document.createElement('button')
  tile.innerHTML='<svg viewBox="0 0 24 24"><path d="'+path+'"/></svg>'+title
  tile.style.setProperty('--tile',color)
  tile.className=['people','wallet','map','calendar'][i]||''
  if(title==='Agenda'&&s.plan)tile.classList.add('badge')
  tile.onclick=()=>{panel.style.transformOrigin=(tile.offsetLeft+tile.offsetWidth/2)+'px '+(tile.parentElement.offsetTop+tile.offsetTop+tile.offsetHeight/2)+'px';open()}
  ;(i<3?dock:grid).append(tile)
 })
 panel.scrollTop=0
 if(first)animate($('device'),[{transform:'translateY(22%) scale(.86)',opacity:0},{transform:'none',opacity:1}],300)
 else animate(panel,[{transform:'scale(1.08)',opacity:0},{transform:'none',opacity:1}],200)
}
function agenda(){
 show('Agenda','Dia '+s.day+' de 3 · '+hour(),[
  ...(s.plan?[[names[s.plan.i]+' na praça',s.days===s.plan.day?'Hoje':'Amanhã',contacts]]:[['Sem encontros','Combine um passeio com alguém',contacts]]),
  ...(s.house?[['Aluguel de R$ 450','Vence em '+(s.due-s.days)+' dia(s)',finances]]:[]),
  ['Montar sequência','Planejar as próximas atividades',()=>planner()],
  ['Descanso','Dormir ou avançar o ano',sleep]
 ])
}
function careerApp(){
 show('Carreira',s.job||'Sem emprego formal',[
  ['Escolaridade',s.study+' pontos de estudo',null,'record'],
  ...Object.entries(s.work).map(([id,xp])=>[data.jobs[id]?.name||id,xp+' turno(s)',null,'record']),
  ['Procurar trabalho','Explore os estabelecimentos no mapa',map],
  ['Consultar saldo',money(s.cash)+' na carteira',finances]
 ])
}
function tasks(){
 return [sketch(),activity('Estudar por conta própria','+1 estudo',2,14,()=>s.study++),
  activity('Treinar corrida','+1 esporte',1,17,()=>s.sport++),
  activity('Descansar um pouco','+25 energia',1,0,()=>s.energy+=25)]
}
function planner(plan=[]){
 stop()
 const options=tasks()
 show('Sequência',plan.length+'/6 atividades · '+s.energy+' de energia',[
  ...(plan.length?[['Começar sequência','Cancelar a qualquer momento',()=>startPlan(plan)]]:[]),
  ...plan.map((id,i)=>[(i+1)+'. '+options[id][0],'Remover da fila',()=>{plan.splice(i,1);planner(plan)}]),
  ...(plan.length<6?options.map(([name,detail],id)=>['+ '+name,detail,()=>planner([...plan,id])]):[])
 ])
}
let pending=[],elapsed=0
function startPlan(plan){
 pending=plan.slice();elapsed=0
 if(!rate)setRate(1)
 showTask()
}
function showTask(){
 $('task').hidden=!pending.length
 if(pending.length)$('task').textContent=tasks()[pending[0]][0]+' · Cancelar ('+pending.length+')'
}
function clearPlan(){
 pending=[];elapsed=0;$('task').hidden=true
}
function tickPlan(dt){
 if(!pending.length)return
 elapsed+=dt
 if(elapsed<2.4)return
 elapsed=0
 const [name,detail,perform]=tasks()[pending.shift()]
 if(!perform){clearPlan();notify(name+' · '+detail);return}
 perform()
 showTask()
}
