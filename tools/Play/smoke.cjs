// node smoke.cjs <bundle.html> <chromium> [screenshots directory]
const { chromium } = require('playwright');
const assert = require('node:assert/strict');
const path = require('node:path');

(async () => {
    const browser = await chromium.launch({
        executablePath: process.argv[3], args: ['--enable-unsafe-swiftshader']
    });
    try {
        const p = await browser.newPage({viewport:{width:1080,height:750}});
        const errors = [];
        p.on('pageerror', e=>errors.push(e.message));
        p.on('console', m=>{ if(m.type()==='error') errors.push(m.text().slice(0,200)); });
        await p.context().setOffline(true);
        const url='https://offline.test/game.html';
        await p.route(url, route=>route.fulfill({path:process.argv[2],contentType:'text/html'}));
        await p.goto(url);
        const click = async selector=>{
            await p.locator(selector).first().click();
            await p.waitForSelector('#busy',{state:'hidden'});
            assert.deepEqual(errors,[]);
        };
        const pick = t=>click('#list button:has-text("'+t+'")');
        const shot = async name=>{
            if(process.argv[4]) await p.screenshot({path:path.join(process.argv[4],name+'.png')});
        };
        const list = ()=>p.locator('#list').innerText();
        await click('#builder');
        for(const key of ['Abrir construtora','Riverside','Comprar terreno','Pisos','Fachada']) await pick(key);
        await shot('Projeto');
        await pick('Iniciar obra');
        for(let i=0;i<7;i++){
            await click('[data-act=day]');
            for(let j=0;j<4 && !(await list()).includes('Vida no bairro');j++) await click('#list button:enabled');
            if(i===1){
                await click('[data-act=city]');
                await pick('Riverside');
                await shot('Obra');
            }
        }
        await click('[data-act=city]');
        await pick('Riverside');
        await pick('Instalar Sofá');
        await pick('Instalar Mesa');
        await click('#cut');
        await shot('Interior');
        await click('#save');
        await click('[data-act=map]');
        await shot('Mapa');
        await click('[data-act=family]');
        await pick('Histórias da família');
        await click('#share');
        assert.match(await p.locator('#memories').innerText(),/Riverside/);
        await click('#closecard');
        await click('[data-act=apps]');
        await p.reload();
        await click('#resume');
        await click('[data-act=city]');
        assert.match(await list(),/Seu · Entregue · Residencial · 2/);
        assert.match(await list(),/Municipal · Fundação/);
        await pick('Riverside');
        assert.match(await list(),/1 · Sofá/);
        await pick('Visitar Riverside');
        assert.equal(await p.locator('#where').textContent(),'Riverside');
        await click('[data-act=here]');
        await p.reload();
        await click('#child');
        assert.match(await p.locator('#who').innerText(),/6 anos/);
        await click('[data-act=city]');
        assert.ok(await p.locator('#list button').first().isDisabled());
        console.log('OK · Offline play, project, events, furniture, story, save, visit, childhood');
    } finally {
        await browser.close();
    }
})().catch(error=>{console.error(error);process.exitCode=1});
