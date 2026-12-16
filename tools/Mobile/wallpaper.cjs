// Regera o papel de parede original compartilhado pelo Unity e pelo teste móvel.
const {chromium}=require('playwright')
const fs=require('node:fs')
;(async()=>{
 const b=await chromium.launch({executablePath:process.env.CHROMIUM_PATH||'/usr/bin/chromium'})
 try{
 const page=await b.newPage()
 const jpg=await page.evaluate(()=>{
  const canvas=document.createElement('canvas')
  canvas.width=768;canvas.height=1536
  const c=canvas.getContext('2d')
  c.scale(2,2)
  let seed=48
  const rnd=()=>((seed=seed*16807%2147483647)/2147483647)
  function box(x,y,w,h,color){c.fillStyle=color;c.fillRect(x,y,w,h)}
  function circle(x,y,r,color){c.fillStyle=color;c.beginPath();c.arc(x,y,r,0,Math.PI*2);c.fill()}
  function line(d,color,w){c.strokeStyle=color;c.lineWidth=w;c.stroke(new Path2D(d))}
  const sky=c.createLinearGradient(0,0,0,720)
  for(const [v,t] of [[0,'#112346'],[.25,'#425599'],[.5,'#ac72a2'],[.65,'#ff9386'],[.76,'#ffcf89'],[1,'#421f4c']])sky.addColorStop(v,t)
  box(0,0,384,768,sky)
  for(let i=0;i<120;i++)circle(rnd()*384,rnd()*317,rnd()*.7,'#ffffff70')
  const sun=c.createRadialGradient(258,484,26,258,484,160)
  sun.addColorStop(0,'#ffd67bcd');sun.addColorStop(1,'#ff924600')
  box(0,305,384,340,sun);circle(258,484,32,'#fff2c0')
  for(let i=0;i<38;i++){
   const x=rnd()*470-43,y=349+rnd()*155,w=24+rnd()*85
   c.fillStyle='#ffceba39';c.fill(new Path2D('M'+x+' '+y+'q'+w*.4+' -9 '+w+' -5l-8 2z'))
  }
  for(let i=0;i<3;i++){
   const x=156+i*14,y=439-9*i+rnd()*9
   line('M'+x+' '+y+'q4 0 6 3q1 -4 6 -6','#623d68',1)
  }
  for(let layer=0;layer<4;layer++){
   const base=553+layer*45
   for(let x=-10;x<385;){
    const w=5+rnd()*10+layer*6,y=base-rnd()*(35+layer*32)+Math.sin(x*.03)*14
    const col=['#cd7280','#94547a','#553863','#252044'][layer]
    box(x,y,w,768-y,col);box(x+w*.7,y,w*.3,768-y,'#151d4838')
    if(rnd()>.32)box(x+3,y-4,w*.43,5,col)
    if(rnd()>.76)box(x+5,y-14,1,15,col)
    for(let i=x+2;i<x+w*.69-2;i+=4)for(let j=y+4;j<base+20;j+=7){
     if(rnd()<.28)box(i,j,2,3,rnd()>.5?'#ffd086bd':'#ffac7885')
    }
    x+=w+rnd()*3
   }
  }
  const ink='#171836'
  box(61,426,3,148,ink);box(62,390,1,40,ink)
  for(let i=0;i<6;i++){
   const y=431+i*18
   line('M'+(59-i)+' '+(y+18)+'L'+(66+i)+' '+y+'M'+(59-i)+' '+y+'L'+(66+i)+' '+(y+18),ink,1.2)
  }
  circle(62,390,1.6,'#ff9077')
  box(43,537,42,94,ink)
  for(let i=0;i<8;i++)box(47,541+i*7,26,1,'#ffa67f81')
  for(let i=0;i<4;i++)line('M-8 '+(462+i*10)+'Q150 '+(638+i*5)+' 401 '+(535+i*9),ink,1+i*.24)
  box(346,525,6,164,ink);box(326,536,48,5,ink)
  for(let i=0;i<70;i++)circle(rnd()*384,658+rnd()*100,10+rnd()*21,ink)
  return canvas.toDataURL('image/jpeg',.94).split(',')[1]
 })
 fs.writeFileSync(__dirname+'/../../Assets/OpwnWorld/Resources/Phone/Entardecer.jpg',Buffer.from(jpg,'base64'))
 }finally{await b.close()}
})()
