import test from 'node:test'
import assert from 'node:assert/strict'
import {setTimeout as delay} from 'node:timers/promises'
import {WebChannel,gatewayBase,originPage} from '../src/channel.ts'
import {fixture} from './ms01.mjs'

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
