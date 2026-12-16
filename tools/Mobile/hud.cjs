const {chromium}=require('playwright')
const assert=require('node:assert/strict')
;(async()=>{
 const browser=await chromium.launch({executablePath:process.env.CHROMIUM_PATH||'/usr/bin/chromium',args:['--enable-unsafe-swiftshader']})
 try{
  const page=await browser.newPage({viewport:{width:390,height:844},hasTouch:true,isMobile:true})
  const errors=[]
  page.on('pageerror',e=>errors.push(e.message))
  await page.goto(process.argv[2])
  await page.waitForFunction(()=>last>0)
  if(process.env.SHOTS)await page.screenshot({path:process.env.SHOTS+'/Vila.png'})
  await page.locator('#zoom').tap()
  assert.equal(await page.evaluate(()=>zoom),12)
  await page.keyboard.down('d')
  await page.waitForFunction(()=>s.x>5.65)
  await page.keyboard.up('d')
  assert.equal(await page.evaluate(()=>keys.size),0)
  await page.evaluate(()=>go(where('school_public')))
  await page.locator('#cancel').tap()
  assert.equal(await page.evaluate(()=>steps.length),0)
  await page.evaluate(()=>{s.name='Alexandrina Luz';s.cash=9999999;hud()})
  for(const width of [320,360,390,430]){
   await page.setViewportSize({width,height:740})
   assert.ok(await page.evaluate(()=>{
    const bounds=id=>$(id).getBoundingClientRect()
    return bounds('profile').right<=bounds('money').left&&bounds('money').right<=innerWidth&&
     bounds('life').right<=innerWidth&&bounds('life').bottom<innerHeight&&
     getComputedStyle(document.querySelector('footer')).zIndex>getComputedStyle(document.body,'::after').zIndex
   }),String(width))
  }
  assert.deepEqual(errors,[])
  console.log('OK • enquadramento, teclado, cancelamento e HUD em quatro larguras')
 }finally{await browser.close()}
})()
