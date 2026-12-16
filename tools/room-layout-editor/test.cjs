// Run: node test.cjs <path to playwright module>. Uses an isolated headless Edge context.
const { chromium } = require(process.argv[2] || 'playwright');
const { pathToFileURL } = require('node:url');
const path = require('node:path');
const assert = require('node:assert/strict');
(async () => {
 const browser = await chromium.launch({channel:'msedge',headless:true});
 const context = await browser.newContext({viewport:{width:1500,height:1050}});
 const page = await context.newPage();
 const errors=[]; page.on('pageerror',e=>errors.push(e.message));
 page.on('dialog',d=>d.accept());
 const target=path.resolve(__dirname,'../../tmp/room-layout-editor.html');
 await page.goto(pathToFileURL(target).href);
 await page.waitForSelector('.cell');
 const initial=await page.locator('.room').count();assert(initial>=30);
 const cell=(r,c)=>page.locator(`.cell[data-r="${r-1}"][data-c="${c-1}"]`);
 const sym=(r,c)=>page.evaluate(([r,c])=>room().grid[r-1][c-1],[r,c]); // Spawn cells also show role labels.
 const grid=()=>page.evaluate(()=>room().grid.join('\n'));
 for(const [profile,count] of [['small',50],['basic',91],['wide',147],['tall',143],['large',231]]){
   await page.click('#new');await page.selectOption('#newProfile',profile);await page.fill('#newSlug','test-'+profile);await page.uncheck('#newSpawns');await page.click('#create');
   assert.equal(await page.locator('.cell').count(),count);
 }
 // Drop-1: the fixed pumpkin keeps the 'u' layout symbol and uses its intact art.
 const pumpkin=page.locator('[data-symbol="u"]');
 assert.match(await pumpkin.innerText(),/호박/);
 await pumpkin.click();await cell(4,5).click();assert.equal(await sym(4,5),'u');
 await page.check('#gameView');
 assert(await page.evaluate(()=>[...document.querySelectorAll('#gameLayer img')].some(img=>img.src===ART.symbols.u.src)));
 await page.uncheck('#gameView');await page.click('#undo');assert.equal(await sym(4,5),'.');
 await page.locator('[data-symbol="#"]').click();
 await cell(1,11).click();assert.equal(await cell(1,11).textContent(),''); // Door protection.
 await cell(4,5).click();assert.equal(await cell(4,5).textContent(),'#');
 await page.click('#undo');assert.equal(await cell(4,5).textContent(),'');
 await page.click('#redo');assert.equal(await cell(4,5).textContent(),'#');
 await page.click('[data-tool="move"]');
 let a=await cell(4,5).boundingBox(),b=await cell(4,7).boundingBox();
 await page.mouse.move(a.x+a.width/2,a.y+a.height/2);await page.mouse.down();await page.mouse.move(b.x+b.width/2,b.y+b.height/2,{steps:8});await page.mouse.up();
 assert.equal(await cell(4,5).textContent(),'');assert.equal(await cell(4,7).textContent(),'#');
 await page.keyboard.press('ArrowRight');assert.equal(await cell(4,8).textContent(),'#');
 await page.fill('#selRow','5');await page.fill('#selCol','8');await page.click('#moveNumeric');assert.equal(await cell(5,8).textContent(),'#');
 await page.locator('[data-symbol="1"]').click();await cell(4,10).click();await cell(4,12).click();
 assert.equal(await cell(4,10).textContent(),'');assert.equal(await sym(4,12),'1');
 // Drag-Move: with the brush a spawn drags to a new cell (no erase + re-pick), and Alt+drag moves anything from any tool.
 const drag=async(from,to,alt)=>{const p=await cell(...from).boundingBox(),q=await cell(...to).boundingBox();if(alt)await page.keyboard.down('Alt');await page.mouse.move(p.x+p.width/2,p.y+p.height/2);await page.mouse.down();await page.mouse.move(q.x+q.width/2,q.y+q.height/2,{steps:6});await page.mouse.up();if(alt)await page.keyboard.up('Alt')};
 await drag([4,12],[6,12]);assert.equal(await cell(4,12).textContent(),'');assert.equal(await sym(6,12),'1');assert.equal(await page.locator('.cell.dropOk,.cell.dropBad').count(),0);
 await drag([6,12],[4,12]);assert.equal(await sym(4,12),'1');
 await drag([5,8],[6,8],true);assert.equal(await cell(5,8).textContent(),'');assert.equal(await cell(6,8).textContent(),'#');
 await drag([6,8],[5,8],true);assert.equal(await cell(5,8).textContent(),'#');assert.equal(await sym(4,12),'1');
 await cell(4,12).click();assert.equal(await sym(4,12),'1'); // A click on a spawn with the brush still paints.
 await page.locator('[data-symbol="#"]').click();await cell(4,13).click();assert.equal(await cell(4,13).textContent(),'#');await page.click('#undo');assert.equal(await cell(4,13).textContent(),''); // A rock beside a spawn is allowed (2026-11-26: Unity checks all sides alike).
 await page.locator('[data-symbol="a"]').click();await cell(1,11).click();assert.equal(await cell(1,11).textContent(),''); // Room-0: the door passage is the first row only.
 await page.click('[data-tool="rect"]');
 a=await cell(7,4).boundingBox();b=await cell(8,6).boundingBox();
 await page.mouse.move(a.x+a.width/2,a.y+a.height/2);await page.mouse.down();await page.mouse.move(b.x+b.width/2,b.y+b.height/2,{steps:5});await page.mouse.up();
 assert.equal(await cell(8,6).textContent(),'a');assert.equal(await cell(7,4).textContent(),'a');
 await page.selectOption('#zoom','24');await page.click('[data-tool="move"]');
 a=await cell(5,8).boundingBox();b=await cell(5,9).boundingBox();await page.mouse.move(a.x+a.width/2,a.y+a.height/2);await page.mouse.down();await page.mouse.move(b.x+b.width/2,b.y+b.height/2,{steps:4});await page.mouse.up();assert.equal(await cell(5,9).textContent(),'#');
 const before=await grid();await page.reload();assert.equal(await grid(),before);
 await page.click('#export');const text=await page.inputValue('#textValue');assert(text.includes('id: large-test-large'));await page.locator('#textDialog [data-close]').click();
 await page.click('#backup');const json=await page.inputValue('#textValue');assert.equal(JSON.parse(json).version,1);await page.locator('#textDialog [data-close]').click();
 await page.click('#reset');assert.notEqual(await grid(),before);await page.click('#undo');assert.equal(await grid(),before);
 await page.click('#import');await page.fill('#textValue',json);await page.click('#applyText');assert.equal(await grid(),before);
 await page.click('#import');await page.fill('#textValue',text.replace('large-test-large','large-import-roundtrip'));await page.click('#applyText');assert.equal(await grid(),before);
 await page.click('#export');const [download]=await Promise.all([page.waitForEvent('download'),page.click('#download')]);assert.equal(download.suggestedFilename(),'large-import-roundtrip.room.txt');await page.locator('#textDialog [data-close]').click();
 await page.click('#import');await page.fill('#textValue','{"version":1,"rooms":[]}');await page.click('#applyText');assert(await page.locator('#textDialog').isVisible());await page.locator('#textDialog [data-close]').click();
 await page.click('#duplicate');assert((await page.inputValue('#idField')).includes('-copy'));await page.click('#delete');await page.click('#undo');assert((await page.inputValue('#idField')).includes('-copy'));
 // Full-height barriers: destructible/timed routes pass; permanent hazards remain blocking.
 await page.click('#new');await page.selectOption('#newProfile','large');await page.fill('#newSlug','barrier-rules');await page.uncheck('#newSpawns');await page.click('#create');
 for(const symbol of ['#','*','P','Z','a','b','~','w','m','^','T','o']){
   await page.locator(`[data-symbol="${symbol}"]`).click();await page.click('[data-tool="rect"]');
   a=await cell(1,7).boundingBox();b=await cell(11,7).boundingBox();
   await page.mouse.move(a.x+a.width/2,a.y+a.height/2);await page.mouse.down();await page.mouse.move(b.x+b.width/2,b.y+b.height/2,{steps:12});await page.mouse.up();
   await page.waitForTimeout(80);
   const disconnected=await page.locator('#issues').innerText();
   assert.equal(disconnected.includes('문 사이가 연결되지'),['^','o'].includes(symbol),symbol); // Trees break like rocks (2026-11-26).
 }
 // Layout-Wave: no waves keeps the old rule; waves can be auto or fixed, export/import round-trips, checks run.
 await page.click('#new');await page.selectOption('#newProfile','large');await page.fill('#newSlug','wave-plan');await page.click('#create');
 assert((await page.inputValue('#textValue').catch(()=>''))!==null);
 assert(!(await page.evaluate(()=>serialize(room()))).includes('wave1'));
 await page.click('#addWave');assert.equal(await page.locator('.wave').count(),2);
 await page.selectOption('.wave select[data-wave="1"]','fixed');
 assert.equal(await page.evaluate(()=>waveText(room().waves[1])),'chaser*2');
 await page.locator('.wave').nth(1).locator('input[type=number]').fill('3');await page.locator('.wave').nth(1).locator('input[type=number]').dispatchEvent('change');
 await page.locator('.wave').nth(1).getByRole('button',{name:'＋ 몬스터'}).click();
 await page.locator('.wave').nth(1).getByRole('button',{name:'또는'}).nth(1).click();
 const planned=await page.evaluate(()=>serialize(room()));
 assert(planned.includes('wave1: auto'+String.fromCharCode(10)+'wave2: chaser*3, sniper|chaser'+String.fromCharCode(10)),planned);
 await page.click('#import');await page.fill('#textValue',planned.replace('large-wave-plan','large-wave-copy'));await page.click('#applyText');
 assert.equal(await page.evaluate(()=>room().waves.map(waveText).join(' / ')),'auto / chaser*3, sniper|chaser');
 await page.locator('.wave').nth(1).locator('input[type=number]').first().fill('12');await page.locator('.wave').nth(1).locator('input[type=number]').first().dispatchEvent('change');
 await page.waitForTimeout(80);{const cap=await page.evaluate(()=>spawnCap(room()));assert(cap<12&&(await page.locator('#issues').innerText()).includes(`스폰 자리 ${cap}개보다 많습니다`),String(cap))}
 await page.selectOption('.wave select[data-wave="1"]','auto');await page.click('#clearWaves');
 assert.equal(await page.evaluate(()=>room().waves.length),0);await page.click('#undo');assert.equal(await page.evaluate(()=>room().waves.length),2);
 await page.click('#import');await page.fill('#textValue',planned.replace('wave1: auto','wave1: dragon*2'));await page.click('#applyText');assert(await page.locator('#textDialog').isVisible());await page.locator('#textDialog [data-close]').click();
 // Layout-Wave-2: an entry's variant and spawn numbers, the board highlight, guards and the text round-trip.
 await page.selectOption('.wave select[data-wave="1"]','fixed');
 const second=page.locator('.wave').nth(1);
 await second.locator('.entry .variant').selectOption('elite');
 await second.locator('.entry .points').fill('1/2/4');await second.locator('.entry .points').dispatchEvent('change');
 assert.equal(await page.evaluate(()=>waveText(room().waves[1])),'chaser*2!elite@1/2/4');
 assert.equal(await page.locator('.wave').nth(1).locator('.entry .variant option[value="elite"]').count(),1);
 await page.locator('.wave').nth(1).locator('.entry').first().hover();
 const expectedPins=await page.evaluate(()=>{const g=room().grid.join('');return [1,2,4].reduce((n,p)=>n+[...g].filter(ch=>ch===String(p)).length,0)});
 assert.equal(await page.locator('.cell.pinned').count(),expectedPins);
 await page.locator('.wave').nth(1).locator('.entry .points').fill('1');await page.locator('.wave').nth(1).locator('.entry .points').dispatchEvent('change');
 assert.equal(await page.evaluate(()=>waveText(room().waves[1])),'chaser*2!elite@1/2/4');
 await page.locator('.wave').nth(1).getByRole('button',{name:'또는'}).click();
 await page.locator('.wave').nth(1).locator('.entry select').nth(1).selectOption('jyubi');
 assert.equal(await page.evaluate(()=>waveText(room().waves[1])),'chaser|fast-chaser*2!elite@1/2/4');
 const pinned=(await page.evaluate(()=>serialize(room()))).replace(/wave2: .*/,'wave2: sniper*2!champion-shots@5/6, chaser!normal').replace('large-wave-copy','large-wave-pins');
 await page.click('#import');await page.fill('#textValue',pinned);await page.click('#applyText');
 assert.equal(await page.evaluate(()=>room().waves.map(waveText).join(' / ')),'auto / sniper*2!champion-shots@5/6, chaser!normal');
 for(const broken of ['jyubi!elite','chaser*3@1/2','self-destruct!champion-blast','chaser!king','chaser@17']){await page.click('#import');await page.fill('#textValue',pinned.replace(/wave2: .*/,'wave2: '+broken));await page.click('#applyText');assert(await page.locator('#textDialog').isVisible(),broken);await page.locator('#textDialog [data-close]').click()}
 // Layout-Preview: the game art draws under a transparent grid; a fixed wave stands its enemies with variant marks.
 assert(await page.evaluate(()=>!!ART&&Object.keys(ART.enemies).length===ENEMIES.length&&ENEMIES.every(([id])=>ART.enemies[id])));
 assert(await page.evaluate(()=>[...new Set(DATA.rooms.flatMap(r=>r.grid.join('').split('')))].every(ch=>ch==='.'||spawn(ch)||ART.symbols[ch])));
 const carpet=(await page.evaluate(()=>{const r=rooms.find(r=>r.profile==='large'&&!r.noEnemies&&[1,2,3,4,5,6].every(n=>spawnList(r).some(p=>p.n===n)));return serialize({...r, roles:{}, exclude:[]}).replace(r.id,'large-preview-check')})).replace('grid:','wave1: auto'+String.fromCharCode(10)+'wave2: sniper*2!champion-shots@5/6, chaser!normal'+String.fromCharCode(10)+'grid:');
 await page.click('#import');await page.fill('#textValue',carpet);await page.click('#applyText');
 await page.check('#gameView');assert(await page.locator('#board.game').count()===1);
 const art=await page.locator('#gameLayer img').count();assert(art>1,'room background and symbols');
 await page.selectOption('#previewWave','1');
 const withWave=await page.locator('#gameLayer img').count();assert.equal(withWave-art,3,'sniper*2@5/6 and chaser on the grid');
 assert.equal(await page.locator('#gameLayer .tag').count(),2);
 assert((await page.locator('#gameCaption').innerText()).includes('웨이브 2'));
 await page.selectOption('#previewWave','0');assert((await page.locator('#gameCaption').innerText()).includes('자동'));
 await page.uncheck('#gameView');assert.equal(await page.locator('#gameLayer img').count(),0);
 // Layout-Roles: spawn roles per number and enemies kept out of auto waves round-trip through the room text.
 await page.click('#roles [data-point="1"][data-role="lane"]');await page.click('#roles [data-point="5"][data-role="melee"]');
 assert.equal(await page.evaluate(()=>rolesText(room())),'1=melee+rear+lane, 5=rear');
 assert.equal(await page.evaluate(()=>laneCount(room())),2);
 await page.click('#roles [data-point="5"][data-role="rear"]');assert.equal(await page.evaluate(()=>rolesText(room())),'1=melee+rear+lane, 5=rear');
 await page.click('#roles [data-point="1"][data-role="lane"]');await page.click('#roles [data-point="1"][data-role="lane"]');
 await page.click('#exclude [data-enemy="leaper"]');await page.click('#exclude [data-enemy="charging"]');
 const restricted=await page.evaluate(()=>serialize(room()));
 assert(restricted.includes('roles: 1=melee+rear+lane, 5=rear'+String.fromCharCode(10)+'exclude: charging, leaper'+String.fromCharCode(10)),restricted);
 await page.click('#import');await page.fill('#textValue',restricted.replace('large-preview-check','large-roles-copy'));await page.click('#applyText');
 assert.equal(await page.evaluate(()=>rolesText(room())+' / '+room().exclude.join(',')),'1=melee+rear+lane, 5=rear / charging,leaper');
 await page.evaluate(()=>{const x=room();x.waves=[{entries:[{roles:['charging'],count:2}]}];render()});await page.waitForTimeout(80);
 assert(!(await page.locator('#issues').innerText()).includes('돌진 자리는'));
 await page.evaluate(()=>{room().waves=[{entries:[{roles:['charging'],count:3}]}];render()});await page.waitForTimeout(80);
 assert((await page.locator('#issues').innerText()).includes('돌진 자리는 2개'));
 await page.click('#resetRoles');assert.equal(await page.evaluate(()=>rolesText(room())),'');
 for(const broken of ['roles: 17=melee','roles: 1=fly+melee','roles: 1=dragon','exclude: dragon']){await page.click('#import');await page.fill('#textValue',restricted.replace('large-preview-check','large-roles-bad').replace(/roles: .*/,broken.startsWith('roles')?broken:'roles: 1=melee').replace(/exclude: .*/,broken.startsWith('exclude')?broken:'exclude: leaper'));await page.click('#applyText');assert(await page.locator('#textDialog').isVisible(),broken);await page.locator('#textDialog [data-close]').click()}
 // Spike-Timing: the timing tool delays 주기 가시 cells (click, drag wave, right click reset), the spikes: block
 // round-trips, and the game view plays the 3 s cycle with its warning.
 const spikeText=await page.evaluate(()=>{
   const r=rooms.find(r=>r.id==='basic-four-beat-floor');
   // Keep the two-cell timing fixture independent of changes to the authored spike groups.
   const grid=r.grid.slice();grid[2]='...aa...bb...';grid[4]='...bb...aa...';
   return serialize({...r,id:'basic-spike-check',grid,spikes:{}});
 });
 await page.click('#import');await page.fill('#textValue',spikeText);await page.click('#applyText');
 await page.click('[data-tool="timing"]');await page.selectOption('#timingGap','2');
 await cell(3,4).click();assert.equal(await page.evaluate(()=>spikeStep(room(),2,3)),2);assert.equal(await cell(3,4).getAttribute('data-timing'),'+0.5');
 a=await cell(3,9).boundingBox();b=await cell(3,10).boundingBox();
 await page.mouse.move(a.x+a.width/2,a.y+a.height/2);await page.mouse.down();await page.mouse.move(b.x+b.width/2,b.y+b.height/2,{steps:6});await page.mouse.up();
 assert.deepEqual(await page.evaluate(()=>[spikeStep(room(),2,8),spikeStep(room(),2,9)]),[0,2]);
 const timed=await page.evaluate(()=>serialize(room()));const NL=String.fromCharCode(10);
 assert(timed.includes('spikes:'+NL+'.............'+NL+'.............'+NL+'...20...02...'+NL+'.............'+NL+'...00...00...'),timed);
 await page.click('#import');await page.fill('#textValue',timed.replace('basic-spike-check','basic-spike-copy'));await page.click('#applyText');
 assert.deepEqual(await page.evaluate(()=>room().spikes),{'2,3':2,'2,9':2});
 await cell(3,4).click({button:'right'});assert.equal(await page.evaluate(()=>spikeStep(room(),2,3)),0);
 await cell(2,2).click();assert.equal(await page.evaluate(()=>Object.keys(room().spikes).length),1,'Only 주기 가시 cells take a delay.');
 await page.check('#gameView');assert(await page.locator('#spikeControls.on').count()===1);
 await page.locator('#spikeTime').fill('1.5');
 assert(await page.evaluate(()=>{const warn=(ART.spikes?.warning||ART.symbols.a).src;return [...document.querySelectorAll('#gameLayer img')].some(img=>img.src===warn)}));
 assert.equal(await page.evaluate(()=>[spikeState(false,0,1.3),spikeState(true,0,0),spikeState(false,4,1.6),spikeState(false,4,3.0),spikeState(false,0,3.3),spikeState(false,0,1.1),spikeState(false,0,2.0)].join()),'warn,up,low,up,low,low,up');
 await page.uncheck('#gameView');await page.click('[data-tool="paint"]');
 for(const broken of ['.....5.......','...z0...00...']){await page.click('#import');await page.fill('#textValue',timed.replace('basic-spike-check','basic-spike-bad').replace('...00...00...',broken));await page.click('#applyText');assert(await page.locator('#textDialog').isVisible(),broken);await page.locator('#textDialog [data-close]').click()}
 // Obstacles, pits and traps avoid only the door passage X; chests and SpawnPoints also its side O (docs/31 §4.5).
 assert.deepEqual(await page.evaluate(()=>{const keep=current;current=rooms.find(r=>r.profile==='basic').id;const grid=room().grid;const out=['#','o','*','^','c'].map(ch=>[MASK.basic[0][4],localError(0,4,ch,grid.map(()=>'.'.repeat(13))),localError(0,5,ch,grid.map(()=>'.'.repeat(13)))]);current=keep;return out.map(([m,o,x])=>m+(o?'1':'0')+(x?'1':'0'))}),['O01','O01','O01','O01','O11']);
 // Room-0: the passage X is one cell deep, so the second cell in front of a door takes terrain but not a chest.
 assert.deepEqual(await page.evaluate(()=>{const keep=current;current=rooms.find(r=>r.profile==='basic').id;const g=room().grid.map(()=>'.'.repeat(13));const out=[MASK.basic[3][0]+MASK.basic[3][1]+MASK.basic[1][6]+MASK.basic[0][6],...['#','o','^','c'].map(ch=>[[3,0],[3,1],[1,6]].map(([r,c])=>localError(r,c,ch,g)?'1':'0').join(''))];current=keep;return out}),['XOOX','100','100','100','111']);
 // Authored-Spawns: numbered 1~9 then extra 's' in reading order; roles follow an 's' when another is added before
 // it; the auto fill flag round-trips; a manual room with fewer spawns than the size's largest wave is warned.
 const extraCheck=await page.evaluate(()=>{const keep=current;const x=clone(rooms.find(r=>r.profile==='wide'));x.id='wide-extra-check';x.autoSpawns=false;
   x.grid=Array.from({length:7},()=>'.'.repeat(21));x.grid[2]='....1..2..3..4..5....';x.waves=[];x.roles={};x.exclude=[];x.spikes={};rooms.push(x);current=x.id;
   const free=[];x.grid.forEach((row,r)=>[...row].forEach((ch,c)=>{if(ch==='.'&&!localError(r,c,'s'))free.push([r,c])}));const [p1,p2]=[free.at(-1),free[0]];
   let before=snapshot();set(...p1,'s');record(before);const first=spawnNumberAt(room(),...p1);
   before=snapshot();room().roles={[first]:['rear']};record(before);
   before=snapshot();paint(...p2,'s');record(before);const moved=spawnNumberAt(room(),...p1),early=spawnNumberAt(room(),...p2);
   const text=serialize(room());const res={kept:room().grid[p1[0]][p1[1]],first,moved,early,roleAt:Object.keys(room().roles).join(),auto:text.includes('spawns: auto'),warn:checkRoom().some(i=>i.text.includes('큰 Encounter'))};current=keep;return res});
 assert.equal(extraCheck.kept,'s');assert.equal(extraCheck.first,6);assert.equal(extraCheck.early,6);assert.equal(extraCheck.moved,7);assert.equal(extraCheck.roleAt,'7');
 assert.equal(extraCheck.auto,false);
 assert.equal(await page.evaluate(()=>serialize(rooms.find(r=>r.autoSpawns)).includes('spawns: auto')),true);
 // Layout-Empty: the empty-room toggle clears spawns/waves (undoable), exports "waves: none" and round-trips.
 await page.fill('#search','basic-broken-domino');await page.locator('.room').click();await page.fill('#search','');
 await page.check('#noEnemiesField');
 const empty=await page.evaluate(()=>({spawns:spawnList(room()).length,waves:room().waves.length,text:serialize(room()),issues:checkRoom().filter(i=>i.text.includes('빈 방')).length}));
 assert.equal(empty.spawns,0);assert.equal(empty.waves,0);assert.equal(empty.issues,0);
 assert(empty.text.includes('waves: none'+String.fromCharCode(10))&&!empty.text.includes('spawns: auto')&&!/wave1:|roles:|exclude:/.test(empty.text),empty.text);
 await page.click('#import');await page.fill('#textValue',empty.text.replace('basic-broken-domino','basic-empty-roundtrip'));await page.click('#applyText');
 assert.equal(await page.evaluate(()=>room().id+':'+room().noEnemies),'basic-empty-roundtrip:true');
 for(const bad of ['waves: auto','waves: none'+String.fromCharCode(10)+'roles: 1=melee']){await page.click('#import');await page.fill('#textValue',empty.text.replace('basic-broken-domino','basic-empty-bad').replace('waves: none',bad));await page.click('#applyText');assert(await page.locator('#textDialog').isVisible(),bad);await page.locator('#textDialog [data-close]').click()}
 await page.click('#undo');await page.click('#undo'); // The import, then the toggle.
 assert.equal(await page.evaluate(()=>{const r=rooms.find(r=>r.id==='basic-broken-domino');return !r.noEnemies&&spawnList(r).length>0}),true);
 // Clear-Chest (2026-11-30): the no-clear-chest toggle exports "clearChest: none", round-trips, is undoable, and an
 // empty room (or another value) refuses it.
 await page.check('#noClearChestField');
 const noChest=await page.evaluate(()=>({flag:room().noClearChest,text:serialize(room())}));
 assert(noChest.flag&&noChest.text.includes('clearChest: none'+String.fromCharCode(10)),noChest.text);
 await page.click('#import');await page.fill('#textValue',noChest.text.replace('basic-broken-domino','basic-no-chest-roundtrip'));await page.click('#applyText');
 assert.equal(await page.evaluate(()=>room().id+':'+room().noClearChest),'basic-no-chest-roundtrip:true');
 for(const bad of ['clearChest: yes','waves: none'+String.fromCharCode(10)+'clearChest: none']){const text=bad.startsWith('waves')?empty.text.replace('basic-broken-domino','basic-no-chest-bad').replace('waves: none',bad):noChest.text.replace('basic-broken-domino','basic-no-chest-bad').replace('clearChest: none',bad);await page.click('#import');await page.fill('#textValue',text);await page.click('#applyText');assert(await page.locator('#textDialog').isVisible(),bad);await page.locator('#textDialog [data-close]').click()}
 await page.click('#undo');await page.click('#undo'); // The import, then the toggle.
 assert.equal(await page.evaluate(()=>rooms.find(r=>r.id==='basic-broken-domino').noClearChest),false);
 // Layout-Fixed / Layout-Fly (2026-11-28): one spawn is enough, the auto-wave warning only follows auto waves, the
 // spawn count shows the size's recommendation, and a 'fly' point (쥬비 only) may sit on a pit island.
 const fly=await page.evaluate(()=>{const keep=current;const x=clone(rooms.find(r=>r.profile==='tall'));x.id='tall-fly-check';x.autoSpawns=false;x.waves=[];x.roles={};x.exclude=[];x.spikes={};x.noEnemies=false;
   x.grid=Array.from({length:11},()=>'.'.repeat(13));x.grid[2]='ooo..........';x.grid[1]='o1o..........';x.grid[0]='ooo..........';rooms.push(x);current=x.id;
   const text=()=>checkRoom().map(i=>i.text).join('|');const res={};
   res.one=!/스폰 \d: |스폰 1이 없/.test(text());res.unreachable=text().includes('스폰 1까지');res.autoWarn=text().includes('큰 Encounter');
   x.waves=[{entries:[{roles:['jyubi'],count:1}]}];res.fixedWarn=text().includes('큰 Encounter');
   x.roles={1:['fly']};res.flyOk=!text().includes('스폰 1');res.walker=checkWaves(x).filter(i=>!i.warning).length;
   x.waves=[{entries:[{roles:['chaser'],count:1,points:[1]}]}];res.walkerPinned=checkWaves(x).some(i=>i.text.includes('자리가 0곳'));
   x.waves=[{entries:[{roles:['jyubi'],count:1}]}];render();res.serial=serialize(x).includes('roles: 1=fly');current=keep;return res});
 assert.deepEqual(fly,{one:true,unreachable:true,autoWarn:true,fixedWarn:false,flyOk:true,walker:0,walkerPinned:true,serial:true});
 await page.fill('#search','tall-fly-check');await page.locator('.room').click();await page.fill('#search','');
 await page.waitForFunction(()=>document.querySelector('#spawnCount')?.textContent.startsWith('스폰 1개'));
 assert.equal(await page.locator('#spawnCount').innerText(),'스폰 1개 · 권장 9 · 최대 16');
 await page.click('#roles [data-point="1"][data-role="melee"]');assert.equal(await page.evaluate(()=>room().roles[1].join()),'melee');
 await page.click('#roles [data-point="1"][data-role="fly"]');assert.equal(await page.evaluate(()=>room().roles[1].join()),'fly');
 await page.click('#import');await page.fill('#textValue',await page.evaluate(()=>serialize(room()).replace('tall-fly-check','tall-fly-copy')));await page.click('#applyText');
 assert.equal(await page.evaluate(()=>room().id+':'+room().roles[1].join()),'tall-fly-copy:fly');
 // Clean visual review of a built-in layout in the isolated test browser.
 await page.fill('#search','large-clockwork-carpet');await page.locator('.room').click();await page.fill('#search','');await page.selectOption('#zoom','32');await page.screenshot({path:path.resolve(__dirname,'../../tmp/room-layout-editor-preview.png'),fullPage:true});
 assert.deepEqual(errors,[]);console.log(`PASS: ${initial} rooms; 5 sizes, placement guards, drag/move/zoom, undo/redo, rectangle, reload, reset, JSON/text round-trip, download, malformed import, duplicate/delete, layout waves, wave variants and spawn pins, game art preview, spawn roles and exclusions, spike timing, authored spawns, empty rooms, one-spawn rooms and fly points.`);
 await browser.close();
})().catch(e=>{console.error(e);process.exit(1)});
