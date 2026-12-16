const {chromium}=require('playwright')
const assert=require('node:assert/strict')
;(async()=>{
 const browser=await chromium.launch({executablePath:process.env.CHROMIUM_PATH||'/usr/bin/chromium',args:['--enable-unsafe-swiftshader']})
 try{
  const page=await browser.newPage({viewport:{width:390,height:844},hasTouch:true,isMobile:true})
  const errors=[]
  page.on('pageerror',e=>errors.push(e.message))
  await page.goto(process.argv[2])
  const shot=async name=>{await page.evaluate(()=>Promise.all(document.getAnimations().map(a=>a.finished.catch(()=>{}))))
   if(process.env.SHOTS)await page.screenshot({path:process.env.SHOTS+'/'+name+'.png'})}
  await page.waitForFunction(()=>last>0)
  await shot('Vila')
  const point=async (x,y,z)=>page.evaluate(([x,y,z])=>{
   const v=new T.Vector3(x,y,-z).project(camera)
   return [(v.x+1)*innerWidth/2,(1-v.y)*innerHeight/2]
  },[x,y,z])
  await page.touchscreen.tap(...await point(5.5,1.5,11))
  await page.locator('#panel').waitFor({timeout:10000})
  assert.match(await page.locator('#panel h2').textContent(),/Casa/)
  await shot('Acoes')
  await page.locator('#close').tap()
  await page.touchscreen.tap(...await point(5.5,.05,7.1))
  await page.waitForFunction(()=>s.z<7.4&&!steps.length,null,{timeout:7000})
  console.log('Fachada e chão OK')
  const x=72,y=555
  await page.mouse.move(x,y);await page.mouse.down();await page.mouse.move(x+32,y)
  await page.waitForFunction(()=>s.x>5.95)
  await page.mouse.up()
  assert.equal(await page.evaluate(()=>joystick),null)
  const cdp=await page.context().newCDPSession(page)
  const pinch=(type,points)=>cdp.send('Input.dispatchTouchEvent',{type,touchPoints:points.map((x,id)=>({id,x,y:360}))})
  await pinch('touchStart',[150,240]);await pinch('touchMove',[105,285]);await pinch('touchEnd',[])
  assert.ok(await page.evaluate(()=>zoom<5&&!steps.length))
  console.log('Controle virtual e pinça OK')
  await page.locator('#map').tap()
  await page.locator('#panel button').filter({hasText:'Escola Municipal'}).tap()
  await page.locator('#target').filter({hasText:'Chegar agora'}).tap()
  await page.locator('#panel').waitFor()
  assert.match(await page.locator('#panel h2').textContent(),/Escola/)
  await page.locator('#close').tap()
  // Congele a cena para o toque de teste acertar sempre o mesmo pedestre.
  await page.evaluate(async()=>{
   const draw=render;render=()=>{}
   await new Promise(resolve=>requestAnimationFrame(resolve))
   adjust(6);s.x=10;s.z=8;focus.set(10,.68,-8)
   draw(last+16)
   pedestrians[0].position.set(11.5,.065,-8)
   renderer.render(scene,camera)
  })
  await page.touchscreen.tap(...await point(11.5,1,8))
  await page.locator('#panel').waitFor({timeout:6000})
  assert.equal(await page.locator('#panel h2').textContent(),'Ana')
  await page.getByText('Conversar').tap()
  assert.equal(await page.evaluate(()=>s.friends),1)
  console.log('Mapa, viagem rápida, conversa OK')
  assert.deepEqual(errors,[])
 }finally{await browser.close()}
})()
