import test from 'node:test'
import assert from 'node:assert/strict'
import {setTimeout as delay} from 'node:timers/promises'
import {WebChannel,gatewayBase,originPage} from '../src/channel.ts'
import {fixture} from './ms01.mjs'
import {answer,mask} from '../src/answers.ts'

test('MS-02: presenta las cuotas recibidas y distingue tablas parciales y dañadas',()=>{
  const table='Tu cuota mensual sería de 52.00 USD (100.00 USD a 2 meses, 12 % anual).\nCuota | valor | capital | interés | saldo\n1 | 52.00 | 50.00 | 2.00 | 50.00'
  const full=table+'\n2 | 51.00 | 50.00 | 1.00 | 0.00'
  assert.equal(answer(full).rows[1][1],'51.00')
  assert.equal(answer(table+'\n… y faltan 1 cuotas.').more,'… y faltan 1 cuotas.')
  for(const original of [table,full.replace('2 |','3 |'),full.replace('51.00','error')])
    assert.deepEqual(answer(original),{kind:'text',text:original})
})

test('MS-02: conserva opciones, total y orden de la comparación',()=>{
  const pair='Compáralas:\nOpción A: 5000.00 USD a 24 meses, cuota 244.82 USD, total 5875.68 USD\nOpción B: 4000.00 USD a 12 meses, cuota 360.00 USD, total 4320.00 USD'
  assert.equal(answer(pair).options[1][4],'4320.00 USD')
  assert.equal(answer(pair.replace('Opción B','Opción A')).kind,'text')
  assert.equal(answer('Resultado preliminar y no vinculante: a revisar.').kind,'card')
})

test('MS-01: oculta cédulas, teléfonos y correos en el historial local',()=>{
  assert.equal(mask('0100000000, 09 0000 0000 y prueba@example.invalid'),'••••, •••• y ••••')
  assert.equal(mask('30/12/2026 10:00 · Oeste'),'30/12/2026 10:00 · Oeste')
})

test('MS-01: restringe gateway y limpia la URL de origen',()=>{
  assert.throws(()=>gatewayBase('http://example.org'))
  assert.throws(()=>gatewayBase('https://example.org?clave=abc'))
  assert.equal(gatewayBase('https://example.org/gw/'),'https://example.org/gw/v1/canales/web')
  assert.equal(originPage('https://example.org/a?correo=x#privado'),'https://example.org/a')
})
async function until(check){
  for(let i=0;i<200;i++){if(check())return;await delay(20)}
  assert.fail('No llegó el evento esperado')
}
test('MS-01: sesión, 202, deduplicación, reintento y reanudación real por WebSocket',async t=>{
  const app=await fixture()
  const rows=[],states=[]
  const ch=new WebChannel(app.origin+'/gateway',s=>states.push(s),m=>rows.push(m))
  t.after(()=>{ch.close();app.close()})
  await ch.open('https://example.org/credito?dato=x')
  await until(()=>states.at(-1)==='online')
  assert.deepEqual(app.events[0].data,{paginaOrigen:'https://example.org/credito'})
  const send=(idExterno,contenido)=>ch.send({idExterno,contenido})
  await send('a','Hola')
  await until(()=>rows.length===1)
  assert.deepEqual(rows[0].opciones,['Acepto','No acepto'])
  await send('b','Acepto')
  await until(()=>rows.length===2)
  await assert.rejects(send('c','fallar'))
  await send('c','fallar')
  await until(()=>rows.length===3)
  await send('d','cortar')
  await until(()=>rows.length===4)
  assert.equal(app.events.at(-1).desde,'3-0')
  assert.equal(app.events.filter(e=>e.data?.idExterno==='c').length,2)
  assert.ok(app.events.every(e=>!e.url.includes('?')))
  assert.equal(app.sessions.size,1)
  const s=[...app.sessions.values()][0]
  s.socket.send('invalido')
  s.socket.send(JSON.stringify(s.rows[0]))
  await delay(50)
  assert.equal(rows.length,4)
  s.socket.close(1011)
  await until(()=>app.events.at(-1).desde==='4-0')
  assert.equal(rows.length,4)
  await assert.rejects(send('e','expirar'))
  assert.equal(states.at(-1),'expired')
  await assert.rejects(send('f','Hola'))
  assert.equal(app.sessions.size,1)
})
test('MS-01: cierre 1008 exige sesión nueva sin reenvío automático',async t=>{
  const app=await fixture()
  let state
  const ch=new WebChannel(app.origin+'/gateway',v=>state=v,()=>{})
  t.after(()=>{ch.close();app.close()})
  await ch.open('https://example.org')
  await until(()=>app.events.length===2)
  ;[...app.sessions.values()][0].socket.close(1008)
  await until(()=>state==='expired')
  assert.equal(app.events.length,2)
})
