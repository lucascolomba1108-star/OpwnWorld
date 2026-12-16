// Os dados anteriores continuam válidos mesmo quando a partida já tem uma casa ou um emprego.
function initLife(){
 const defaults={minute:0,name:'Lucas',skin:0xba7048,shirt:0xffad24,hair:0x372431,journal:[],bonds:{},memory:{},books:0,food:0,cooking:0,sport:0,bank:0,days:0,plan:null,effects:[],income:0}
 for(const k in defaults)s[k]??=defaults[k]
 dress()
 if(s.house)s.due??=s.days+3
}
function note(text){
 s.journal.unshift({text,when:age()+' · dia '+s.day+' · '+hour()})
 s.journal.length=Math.min(s.journal.length,80)
}
function activity(name,info,duration,cost,fn,reason){
 const locked=reason||(s.hour+duration>22?'Falta tempo hoje':s.energy<cost?'Descanse antes de continuar':null)
 const details=[info,duration?duration+'h':'',cost?'−'+cost+' energia':'',locked].filter(Boolean).join('  ·  ')
 return [name,details,locked?null:()=>{
  s.hour+=duration;s.energy-=cost
  const result=fn()
  s.energy=Math.max(0,Math.min(100,s.energy))
  const message=typeof result==='string'?result:name+' · '+info
  note(message);hud();save();notify(message)
 }]
}
function historyApp(){
 stop()
 show('Atividade recente',s.name+' · '+age()+' · '+(s.job||'Sem emprego formal'),[
 ['Minha ficha','Estudo '+s.study+' · criatividade '+s.skill+' · esporte '+s.sport,profile],
 ['Dinheiro e moradia',money(s.cash)+' em mãos · '+money(s.bank)+' no banco',finances],
 ...s.journal.map(e=>[e.text,e.when,null,'record']),
 ...(!s.journal.length?[['O primeiro dia','Suas escolhas ficam registradas aqui.',null,'record']]:[])
 ])
}
function profile(){
 stop()
 show(s.name,age()+' · '+(s.house?'Minha kitnet':'Casa da família'),[
 ['Habilidades','Estudo '+s.study+' · criatividade '+s.skill+' · esporte '+s.sport+' · culinária '+s.cooking,null,'record'],
 ['Mochila',s.books+' quadrinhos · '+s.food+' marmitas',inventory],
 ['Aparência','Camiseta, cabelo e tom de pele',styleMenu],
 ['Escolher meu nome','Usar outro nome nesta partida',rename],
 ['Como jogar','Gestos, lugares e passagem do tempo',help],
 ['Nova partida','Começar de novo',()=>show('Recomeçar?', 'Isso apaga a partida atual neste aparelho.',[['Sim, recomeçar','Voltar aos 6 anos',()=>{s=fresh();initLife();load(0,false);rename()}]])]
 ])
}
function rename(){
 show('Como você se chama?','Escolha um nome para esta história.',[['Salvar nome','Até 15 caracteres',()=>{
  const value=$('rename').value.trim()
  if(value)s.name=value.slice(0,15)
  save();hud()
 }]])
 const input=document.createElement('input')
 input.maxLength=15;input.id='rename';input.value=s.name;input.setAttribute('aria-label','Nome')
 $('panel').querySelector('p').after(input);input.focus();input.select()
}
function help(){
 show('Como jogar','Controle o tempo no topo da tela. Os menus pausam o relógio. Cada três dias formam um ano.',[
 ['Andar','Toque no chão ou arraste o dedo na cena. Gire dois dedos para mudar a vista. Use a pinça para o zoom. No teclado, use WASD e espaço.',null,'record'],
 ['Explorar','Toque em pessoas, fachadas e móveis. Pressione e solte para ver opções próximas. O mapa também mostra destinos do ambiente atual.',null,'record'],
 ['Escolher','Use Ações para criar, descansar ou avançar o tempo. Faça planos em Pessoas e consulte os resultados no Celular.',null,'record'],
 ['Partida',local?'Salva neste aparelho.':'O navegador bloqueou o salvamento.',null,'record']
 ])
}
function finances(){
 stop()
 const rent=s.house?'Aluguel de R$ 450 em '+(s.due-s.days)+' dia(s). Cobrança em dinheiro e depois no banco. Se faltar, você volta à casa da família.':'Sem aluguel. A kitnet da Vila custa R$ 450 a cada três dias.'
 show('Minha carteira',money(s.cash)+' na carteira · '+money(s.bank)+' no banco. '+rent,[
 ['Vendas acumuladas',money(s.income),null,'record'],
 ['Ocupação',s.job||'Livre',null,'record'],
 ...Object.entries(s.work).map(([k,x])=>[data.jobs[k]?.name||k,x+' turno(s)',null,'record']),
 ...(s.job?[['Pedir demissão','Você mantém a experiência.',()=>{note('Deixei o trabalho de '+s.job+'.');s.job=null;save();historyApp()}]]:[]),
 ...(s.house?[['Entregar a kitnet','Encerrar o contrato e voltar para a família',()=>show('Encerrar o aluguel?','O período pago não será reembolsado.',[['Confirmar mudança','Voltar à Vila Esperança',()=>{s.house=false;delete s.due;note('Voltei à casa da família.');wakeHome()}]])]]:[])
 ])
}
function inventory(){
 stop()
 show('Mochila','Venda suas criações nas praças da cidade.',[
 ['Quadrinhos',s.books+' exemplar(es) · produza na escrivaninha',null,'record'],
 activity('Comer uma marmita','+35 energia',1,0,()=>{s.food--;s.energy+=35},!s.food?'Prepare na cozinha':null),
 ['Marmitas',s.food+' porções',null,'record']
 ])
}
function sketch(){
 return activity('Desenhar quadrinhos','+1 exemplar · +1 criatividade',2,12,()=>{s.skill++;s.books++})
}
function market(){
 const price=12+Math.min(60,s.skill*3+s.friends)
 const lunch=14+Math.min(30,s.cooking*2)
 function sale(item,count,value){
  s[item]-=count;s.cash+=value;s.income+=value
  return 'Vendi '+count+(item==='food'?' marmita(s)':' quadrinho(s)')+' por '+money(value)+'.'
 }
 return [
 activity('Vender quadrinhos',s.books+' em estoque · '+money(price)+' cada',2,10,()=>sale('books',s.books,price*s.books),!s.books?'Desenhe em casa ou em Ações':null),
 activity('Montar uma banca de comida',s.food+' em estoque · '+money(lunch)+' cada',2,15,()=>sale('food',s.food,lunch*s.food),!s.food?'Prepare marmitas em casa':null),
 activity('Fazer um show de rua','Cachê conforme criatividade e amizades',2,18,()=>{
  const cash=5+Math.min(125,s.skill*4+s.friends*2)
  s.cash+=cash;s.income+=cash;s.skill++
  return 'O show rendeu '+money(cash)+' e ganhei prática no palco.'
 })]
}
function actions(){
 stop()
 const social=near?[['Explorar '+label(near),'Aqui perto',()=>visit(near)]]:[]
 show('O que fazer?',s.energy+' de energia · '+money(s.cash)+' na carteira',[
 ...social,
 ['Mochila',s.books+' quadrinhos · '+s.food+' marmitas',inventory],
 ['Montar sequência','Organizar até seis atividades',()=>planner()],
 ...tasks(),
 ['Dormir ou avançar o ano','Escolha quando acordar',sleep],
 ['Como jogar','Controles e dicas',help]
 ])
}
function inside(p){
 if(p.id==='exit')return outside()
 const items=[]
 const add=(...args)=>items.push(activity(...args))
 switch(p.id){
  case 'bed':
   items.push(['Dormir','Acordar em casa',sleep])
   add('Tirar um cochilo','+45 energia',2,0,()=>s.energy+=45);break
  case 'desk':
   items.push(sketch())
   add('Fazer a lição','+2 estudo · revisão amanhã',2,12,()=>{s.study+=2;s.effects.push('lesson')})
   add('Aceitar uma encomenda','R$ 90 por uma ilustração',3,20,()=>s.cash+=90,s.skill<5?'Precisa de criatividade 5':null);break
  case 'kitchen':
   add('Preparar marmitas','−R$ 8 · +3 marmitas · +1 culinária',2,14,()=>{s.cash-=8;s.cooking++;s.food+=3},s.cash<8?'Falta dinheiro':null)
   add('Fazer café da manhã','+20 energia',1,0,()=>s.energy+=20)
   items.push(['Abrir mochila','Comer uma marmita',inventory]);break
  case 'sofa':
   add('Assistir a um filme','+1 criatividade · +15 energia',2,0,()=>{s.skill++;s.energy+=15})
   items.push(['Decorar a casa','Pintar as paredes',decorate])
   items.push(['Ligar para alguém','Ver contatos',contacts]);break
  case 'shelf':
   add('Ler um livro','+1 estudo · +1 criatividade',2,8,()=>{s.study++;s.skill++})
   items.push(['Ver atividade recente','Histórico da partida',historyApp]);break
  case 'classroom':
   add('Assistir à aula','+3 estudo · revisão amanhã',4,32,()=>{s.study+=3;s.effects.push('lesson')})
   add('Apresentar um trabalho','+2 amizades · +2 estudo',2,15,()=>{s.study+=2;s.friends+=2},s.study<3?'Requer 3 pontos de estudo':null);break
  case 'club':
   add('Montar um robô','+3 criatividade · +2 estudo',3,21,()=>{s.skill+=3;s.study+=2},s.age<12?'A partir dos 12 anos':null)
   add('Desenhar um protótipo','+2 criatividade',1,9,()=>s.skill+=2);break
  case 'team':
   add('Estudar em dupla','+2 estudo · +1 amizade',2,12,()=>{s.study+=2;s.friends++})
   add('Organizar uma feira','+3 amizades · +1 criatividade',3,21,()=>{s.friends+=3;s.skill++});break
 }
 show(label(p),layout.name+' · '+hour(),items)
}
function contacts(){
 stop()
 const today=s.plan?.day===s.days
 const list=names.map((name,i)=>[name+(s.partner===i?(s.married?' · casamento':' · namoro'):''),'Amizade '+(s.bonds['p'+i]||0)+' · '+(s.memory[i]||'Ainda não conversamos'),()=>talk(i)])
 if(today)list.unshift(['Ir ao encontro com '+names[s.plan.i],'Na praça deste bairro',()=>{
  if(s.room)outside()
  go(where('plaza')||where('praca_centro'))
 }])
 show('Pessoas',s.plan?(today?'Hoje':'Amanhã')+' você tem um encontro com '+names[s.plan.i]+'.':'Escolha alguém para conversar ou combinar um passeio.',list)
}
function talk(i){
 stop()
 const name=names[i],key='p'+i,score=s.bonds[key]||0
 const likes=['futebol','cinema','robótica','desenho','música','culinária'][i]
 function bond(n,message){
  s.friends=Math.max(0,s.friends+n);s.bonds[key]=Math.max(0,score+n);s.memory[i]=message
  return name+' · '+message
 }
 show(name,'Amizade '+score+' · Gosta de '+likes+'. '+(s.memory[i]||''),[
 activity('Conversar sobre '+likes,'+1 amizade',1,0,()=>bond(1,'Falamos sobre '+likes+'.')),
 activity('Dar um quadrinho','−1 exemplar · +3 amizade',1,0,()=>{s.books--;return bond(3,'Dei um quadrinho de presente.')},!s.books?'Sem exemplares':null),
 activity('Marcar um passeio amanhã','Encontro na praça · +4 se comparecer',1,0,()=>{s.plan={i,day:s.days+1};return bond(0,'Combinamos de ir à praça.')},score<1?'Converse primeiro':s.plan?'Você já tem um compromisso':null),
 ...relationship(i,score),
 activity('Discutir','−2 amizade',1,2,()=>bond(-Math.min(score,2),'Tivemos uma discussão.'),!score?'Converse primeiro':null)
 ])
}
function appointment(){
 if(!s.plan||s.plan.day!==s.days)return []
 const i=s.plan.i
 return [activity('Encontrar '+names[i],'+4 amizade',2,12,()=>{
  s.bonds['p'+i]+=4;s.friends+=4;s.memory[i]='Passamos a tarde na praça.';s.plan=null
  return 'Passei a tarde com '+names[i]+'.'
 })]
}
function wakeHome(){
 delete s.room;s.n=0
 const home=districts[0].buildings.find(b=>b.placeId===(s.house?'kitnet':'home_player'))
 s.x=home.x+home.door.offset+.5;s.z=home.z-1.5;load(0,false)
}
function advance(count,skip){
 const news=[]
 for(let k=0;k<count;k++){
  if(s.plan?.day===s.days){
   const i=s.plan.i
   s.memory[i]='Não apareceu no encontro.'
   const loss=Math.min(2,s.bonds['p'+i])
   s.bonds['p'+i]-=loss;s.friends=Math.max(0,s.friends-loss)
   news.push('Perdi o encontro com '+names[i]+'. Amizade −'+loss+'.');s.plan=null
  }
  if(!skip&&s.age<18)s.cash+=5
  s.days++;s.day++
  if(s.day>3){s.age++;s.day=1;news.push('Fiz '+age()+'.')}
  if(s.effects.includes('lesson')){s.study++;news.push('Lembrei da matéria de ontem. Estudo +1.')}
  s.effects=[]
  if(s.house&&s.days>=s.due){
   if(s.cash+s.bank>=450){
    const cash=Math.min(s.cash,450);s.cash-=cash;s.bank-=450-cash;s.due+=3
    news.push('Paguei R$ 450 de aluguel.')
   }else{s.house=false;delete s.due;news.push('Sem dinheiro para o aluguel, voltei para a casa da família.')}
  }
 }
 s.energy=100;s.hour=8;s.minute=0
 if(s.plan)news.push('Hoje combinei de encontrar '+names[s.plan.i]+' em uma praça.')
 if(s.house&&s.due-s.days===1)news.push('Amanhã vence o aluguel de R$ 450.')
 news.forEach(note);wakeHome()
 if(news.length)show('Bom dia, '+s.name,news.join(' '),[['Começar o dia',age()+' · '+money(s.cash),closePanel]])
 else notify('Bom dia, '+s.name+'!')
}
function sleep(){
 stop()
 const skip=4-s.day
 const warning=(s.house&&s.due-s.days<=skip?' O aluguel de R$ 450 vence em '+(s.due-s.days)+' dia(s). Se faltar dinheiro, você voltará à casa da família.':'')+(s.plan?' Pular o dia do encontro reduz a amizade.':'')
 show('Passar o tempo','Você acorda às 8h com a energia cheia.'+warning,[
 ['Dormir até as 08h','Avançar um dia'+(s.age<18?' · +R$ 5 de mesada':''),()=>advance(1,false)],
 ['Avançar até o aniversário',skip+' dia(s) sem mesada · completar '+(s.age+1)+' anos',()=>advance(skip,true)]
 ])
}

const looks=[
 ['Camiseta','shirt',[['Açafrão',0xffad24],['Azul-marinho',0x264782],['Vermelho',0xd03433],['Verde',0x1f8b77],['Lavanda',0xa192ec]]],
 ['Cabelo','hair',[['Castanho',0x372431],['Preto',0x1c1922],['Mel',0xce9245],['Ruivo',0x943c1d]]],
 ['Pele','skin',[['Canela',0xba7048],['Marrom',0x76452f],['Cacau',0x512e26],['Dourada',0xd8945c],['Clara',0xf0be9d]]]
]
function dress(){
 for(const k of ['skin','shirt','hair'])$('portrait').style.setProperty('--'+k,'#'+s[k].toString(16).padStart(6,'0'))
 const old=hero
 hero=actor(s.skin,s.shirt,s.hair)
 hero.position.copy(old.position);hero.rotation.copy(old.rotation)
 scene.remove(old)
 old.traverse(m=>{if(m.isMesh)m.geometry.dispose()})
}
function styleMenu(){
 show('Aparência','Escolha o que deseja mudar.',looks.map(([title,key,palette])=>[
  title,palette.find(pair=>pair[1]===s[key])?.[0],()=>show(title,'A mudança é gratuita.',palette.map(([name,value])=>[
   name,s[key]===value?'Em uso':'Usar esta cor',()=>{s[key]=value;dress();save()}
  ]))
 ]))
}
function decorate(){
 show('Decorar a casa','A pintura muda as paredes e a roupa de cama.',[['Terracota',0xc26946],['Azul petróleo',0x38758e],['Sálvia',0x819a76],['Mostarda',0xca9621]].map(([title,value])=>[
  title,s.paint===value?'Cor atual':s.cash<15?'Faltam R$ '+(15-s.cash):'R$ 15 em tinta',s.paint===value||s.cash<15?null:()=>{
   s.cash-=15;s.paint=value;note('Pintei a casa de '+title.toLowerCase()+'.');load(s.n,false)
  }
 ]))
}
function relationship(i,score){
 if(s.age<18)return []
 const name=names[i]
 if(s.partner===i)return [
  activity('Sair para jantar','−R$ 20 · +3 amizade',2,5,()=>{
   s.cash-=20;s.bonds['p'+i]+=3;s.friends+=3;s.memory[i]='Jantamos juntos.'
   return 'Jantei com '+name+'.'
  },s.cash<20?'Falta dinheiro':null),
  ...(s.married?[]:[activity('Pedir em casamento','Formalizar a união',2,5,()=>{
   s.married=true;s.memory[i]='Nos casamos.';return 'Casei com '+name+'.'
  },score<12?'Amizade 12 para propor casamento':null)]),
  [s.married?'Divórcio':'Terminar namoro','Encerrar o relacionamento',()=>show('Terminar com '+name+'?','Vocês ainda podem manter a amizade.',[
   ['Confirmar término','Fim do relacionamento',()=>{s.partner=null;s.married=false;s.memory[i]='Terminamos.';note('Terminei com '+name+'.');save()}]
  ])]
 ]
 if(s.partner!=null)return []
 return [activity('Propor namoro','Começar um relacionamento',1,0,()=>{
  s.partner=i;s.memory[i]='Estamos namorando.';return 'Comecei a namorar '+name+'.'
 },score<6?'Amizade 6 para propor namoro':null)]
}
