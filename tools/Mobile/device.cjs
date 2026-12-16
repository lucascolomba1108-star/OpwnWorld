const {chromium}=require('playwright')
const assert=require('node:assert/strict')
;(async()=>{
 const browser=await chromium.launch({executablePath:process.env.CHROMIUM_PATH||'/usr/bin/chromium',args:['--enable-unsafe-swiftshader']})
 try{
  const page=await browser.newPage({viewport:{width:320,height:568},hasTouch:true,isMobile:true})
  const errors=[]
  page.on('pageerror',e=>errors.push(e.message))
  await page.goto(process.argv[2])
  await page.waitForFunction(()=>last>0)
  await page.locator('#life').tap()
  const idle=()=>page.evaluate(()=>Promise.all(document.getAnimations().map(a=>a.finished.catch(()=>{}))))
  await idle()
  for(const [width,height] of [[320,568],[360,740],[430,932]]){
   await page.setViewportSize({width,height})
   assert.ok(await page.evaluate(()=>{
    const glass=$('glass').getBoundingClientRect()
    return glass.left>=0&&glass.bottom<=innerHeight&&[...document.querySelectorAll('.apps button')].every(el=>{
     const box=el.getBoundingClientRect()
     return box.left>=glass.left&&box.right<=glass.right&&box.bottom<=glass.bottom&&box.top>=glass.top
    })
   }))
  }
  await page.locator('.apps button').filter({hasText:'Carteira'}).tap()
  await idle()
  const session=await page.context().newCDPSession(page)
  const swipe=async()=>{
   const rect=await page.locator('#homeKey').boundingBox()
   const x=rect.x+rect.width/2,y=rect.y+rect.height*.6
   for(const [type,touchPoints] of [['touchStart',[{x,y}]],['touchMove',[{x,y:y-95}]],['touchEnd',[]]])
    await session.send('Input.dispatchTouchEvent',{type,touchPoints})
   await idle()
  }
  await swipe()
  await page.locator('.dock').waitFor({timeout:5000})
  await swipe()
  await page.locator('#device').waitFor({state:'hidden',timeout:5000})
  await page.mouse.move(220,453);await page.mouse.down();await page.waitForTimeout(550);await page.mouse.up()
  await page.getByText('Caminhar até aqui').waitFor({timeout:5000})
  assert.deepEqual(errors,[])
  console.log('OK • aparelho em 3 tamanhos, deslizar para voltar e fechar, menu contextual')
 }finally{await browser.close()}
})()
