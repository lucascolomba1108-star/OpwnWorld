const {chromium}=require('playwright')
const assert=require('node:assert/strict')
;(async()=>{
 const browser=await chromium.launch({executablePath:process.env.CHROMIUM_PATH||'/usr/bin/chromium',args:['--enable-unsafe-swiftshader']})
 try{
  const page=await browser.newPage({viewport:{width:360,height:780},hasTouch:true,isMobile:true})
  const errors=[]
  page.on('pageerror',e=>errors.push(e.message))
  await page.goto(process.argv[2])
  await page.waitForFunction(()=>last>0)
  const result=await page.evaluate(()=>{
   const select=name=>{
    const node=[...$('panel').querySelectorAll('button.row')].find(b=>b.textContent.startsWith(name))
    if(!node||node.disabled)throw Error(name+' indisponível em '+$('panel').textContent)
    node.click()
   }
   for(const id of Object.keys(roomNames)){
    enterRoom(id)
    for(const site of sites){
     if(!free(site.x,site.z)||!path(site.x,site.z))throw Error('Sem rota para '+id+' '+site.id)
    }
    outside()
   }
   enterRoom('home_player')
   visit(where('desk'));select('Desenhar')
   visit(where('kitchen'));select('Preparar')
   outside();visit(where('plaza'));select('Vender quadrinhos')
   visit(where('plaza'));select('Montar uma banca')
   if(s.cash<=25||s.food||s.books)throw Error('Falha de estoque ou de caixa')
   talk(0);select('Conversar')
   talk(0);select('Marcar um passeio')
   advance(1,false);closePanel()
   contacts()
   if(!$('panel').textContent.includes('Hoje você tem um encontro'))throw Error('Data do encontro')
   select('Ir ao encontro');stop()
   visit(where('plaza'));select('Encontrar')
   if(s.bonds.p0!==5)throw Error('Encontro')
   talk(0);select('Marcar um passeio');advance(2,true);closePanel()
   if(s.bonds.p0!==3||s.plan)throw Error('Falta ao encontro')
   Object.assign(s,{age:18,cash:650,bank:300})
   visit(where('kitnet'));select('Alugar')
   advance(3,true);closePanel()
   if(!s.house||s.bank!==50||s.cash!==0)throw Error('Aluguel')
   advance(3,true);closePanel()
   if(s.house)throw Error('Retorno à casa')
   enterRoom('school_public');visit(where('classroom'));select('Assistir')
   return [s.study,s.days,s.journal.length]
  })
  await page.reload()
  assert.deepEqual(await page.evaluate(()=>[s.study,s.days,s.journal.length]),result)
  assert.equal(await page.evaluate(()=>s.room),'school_public')
  assert.deepEqual(errors,[])
  console.log('OK • interiores, estoques, vendas, encontro, falta, aluguel, escola e retomada')
 }finally{await browser.close()}
})()
