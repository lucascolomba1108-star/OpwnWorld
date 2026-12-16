const {chromium}=require('playwright')
const assert=require('node:assert/strict')
;(async()=>{
 const browser=await chromium.launch({executablePath:process.env.CHROMIUM_PATH||'/usr/bin/chromium',args:['--enable-unsafe-swiftshader']})
 try{
  const page=await browser.newPage({viewport:{width:360,height:780},hasTouch:true,isMobile:true})
  const errors=[]
  page.on('pageerror',e=>errors.push(e.message))
  await page.addInitScript(()=>{
   if(!localStorage.getItem('opwn-mobile-1')){
    localStorage.setItem('opwn-mobile-1',JSON.stringify({age:16,day:2,hour:9,energy:82,cash:135,study:4,friends:2,skill:3,work:{},n:0,x:5.5,z:9.5}))
   }
  })
  await page.goto(process.argv[2])
  const shot=async file=>{await page.evaluate(()=>Promise.all(document.getAnimations().map(a=>a.finished.catch(()=>{}))))
   if(process.env.SHOTS)await page.screenshot({path:process.env.SHOTS+'/'+file+'.png'})}
  const tap=async text=>page.locator('#panel button.row').filter({hasText:text}).first().tap()
  await page.locator('#target').tap();await tap('Entrar')
  await page.waitForFunction(()=>s.room&&$('toast').hidden)
  await shot('Casa')
  const point=await page.evaluate(()=>{
   const p=new T.Vector3(4.2,.81,-6).project(camera)
   return [(p.x+1)*innerWidth/2,(1-p.y)*innerHeight/2]
  })
  await page.touchscreen.tap(...point)
  await tap('Desenhar quadrinhos')
  await page.locator('#bus').tap()
  await page.locator('#life').tap()
  await page.waitForFunction(()=>$('toast').hidden)
  await shot('Celular')
  assert.deepEqual(await page.evaluate(()=>[s.books,s.age,s.cash,s.skill,s.room||null]),[1,16,135,4,null])
  await page.locator('#close').tap()
  await page.locator('#profile').tap()
  await tap('Aparência');await tap('Camiseta');await tap('Azul-marinho')
  await page.reload()
  assert.equal(await page.evaluate(()=>s.shirt),0x264782)
  assert.deepEqual(errors,[])
  console.log('OK • partida 0.2, toque na escrivaninha, celular e roupa persistente')
 }finally{await browser.close()}
})()
