const {chromium}=require('playwright');
(async()=>{
 const b=await chromium.launch({executablePath:process.env.CHROMIUM_PATH||'/usr/bin/chromium',args:['--enable-unsafe-swiftshader']})
 try{
  const page=await b.newPage({viewport:{width:360,height:780},hasTouch:true,isMobile:true})
  page.on('pageerror',e=>{throw e})
  await page.goto(process.argv[2])
  await page.waitForFunction(()=>last>0)
  const result=await page.evaluate(async()=>{
   const times=[]
   for(let j=0;j<7;j++){
    const start=performance.now()
    for(let k=0;k<3;k++)for(const p of sites)if(!path(p.x,p.z))throw Error('Rota inválida')
    times.push(performance.now()-start)
   }
   const rendered=renderer.info.render
   map()
   await new Promise(r=>setTimeout(r,1000))
   const before=rendered.frame
   await new Promise(r=>setTimeout(r,2000))
   return {routes:sites.length*3,times,median:times.slice().sort((a,b)=>a-b)[3],framesInMap:rendered.frame-before}
  })
  console.log(result)
  if(result.framesInMap)throw Error("Cena ativa sob o mapa")
 } finally{await b.close()}
})()
