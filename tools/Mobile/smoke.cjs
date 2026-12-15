const { chromium }=require('playwright')
const assert=require('node:assert/strict')
;(async()=>{
 const browser=await chromium.launch({executablePath:process.env.CHROMIUM_PATH||'/usr/bin/chromium',args:['--enable-unsafe-swiftshader']})
 try{
  const page=await browser.newPage({viewport:{width:390,height:844},hasTouch:true,isMobile:true})
  const errors=[]
  page.on('pageerror',e=>errors.push(e.message))
  await page.goto(process.argv[2])
  const tap=text=>page.getByText(text,{exact:false}).first().tap({timeout:25000})
  await page.locator('#target').tap()
  await tap('Fazer a lição')
  await page.locator('#map').tap()
  await page.locator('#panel button').filter({hasText:'Escola Municipal'}).tap()
  await tap('Assistir à aula')
  await page.reload()
  assert.equal(await page.evaluate(()=>s.study),4)
  await page.locator('#actions').tap()
  await tap('Dormir ou avançar')
  await tap('Dormir até')
  await tap('Começar o dia')
  await page.locator('#bus').tap()
  await page.locator('#panel button').filter({hasText:'Avenida Lima Nova'}).tap({timeout:35000})
  assert.equal(await page.evaluate(()=>s.n),7)
  console.log('Escola, salvamento, sono e ônibus OK')
  const result=await page.evaluate(()=>{
   const failed=[]
   districts.forEach((d,n)=>{
    load(n,true)
    for(const p of sites){
     if(!label(p)||!path(p.x,p.z))failed.push([n,p.id])
     visit(p);closePanel()
    }
   })
   for(let i=0;i<23;i++){sleep();document.querySelector('#panel button.row').click()}
   visit(where('supermarket'))
   const work=[...document.querySelectorAll('#panel button.row')].find(b=>b.innerText.includes('Trabalhar'))
   const before=s.cash;work.click()
   return [failed,s.age,s.cash>before,s.work.caixa]
  })
  assert.deepEqual(result,[[],14,true,1])
  assert.deepEqual(errors,[])
  console.log('Rotas, aniversário e salário OK')
 }finally{await browser.close()}
})()
