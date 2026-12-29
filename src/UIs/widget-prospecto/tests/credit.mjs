import test from 'node:test'
import assert from 'node:assert/strict'
import {setTimeout as wait} from 'node:timers/promises'
import {fixture} from './ms01.mjs'
import {WebChannel} from '../src/channel.ts'
import {creditFlow,checkPlans,receipt} from '../src/credit.ts'

const sample={nombres:'Prueba Local',cedula:'0123456789',telefono:'0900000000',correo:'prueba@example.invalid',
  actividadEconomica:'Comercio',ingresosMensuales:900,monto:2000,plazo:12,linea:'CON',destino:'Estudios'}
async function setup(t){
  const app=await fixture()
  const rows=[]
  const channel=new WebChannel(app.origin+'/gateway',()=>{},m=>rows.push(m))
  t.after(()=>{channel.close();app.close()})
  await channel.open('https://example.org')
  for(let i=0;i<100 && app.events.length<2;i++) await wait(20)
  const call=(op,data)=>channel.credit('/prueba-credito',op,data)
  const send=async contenido=>{
    const before=rows.length
    await channel.send({idExterno:crypto.randomUUID(),contenido})
    for(let i=0;i<100 && rows.length===before;i++)await wait(20)
    assert.equal(rows.length,before+1)
  }
  await send('Hola')
  return {call,send,app,channel}
}
test('71: no se inicia sin consentimiento del servidor ni se exponen datos por el chat',async t=>{
  const {call,send,channel}=await setup(t)
  await send('No acepto')
  await assert.rejects(channel.credit('//otro.example','contexto',{}))
  await assert.rejects(creditFlow(call))
  await assert.rejects(creditFlow(async()=>({consentimientoAceptado:false,lineas:[]})))
  const body=receipt(sample)
  assert.equal(body.identidad.cedula,sample.cedula)
  assert.deepEqual(body.datos[0],{campo:'INGRESOS_MENSUALES',valor:'900'})
})
test('71–73: sesión, corrección, escenarios, requisitos, reserva y cambio en el servidor local',async t=>{
  const {call,send,app}=await setup(t)
  await send('Acepto')
  const flow=await creditFlow(call)
  const run=flow.call
  assert.ok((await run('validar',{...sample,plazo:61})).errores.plazo)
  const {idSolicitud}=await run('validar',sample)
  assert.ok(idSolicitud)
  assert.equal(JSON.stringify(app.events).includes(sample.cedula),false)
  await assert.rejects(run('simular',{idSolicitud:'otro'}))
  const plans=await run('simular',{idSolicitud})
  assert.equal(plans.length,2)
  assert.throws(()=>checkPlans([plans[0],plans[0]],idSolicitud))
  assert.throws(()=>checkPlans([{...plans[0],amortizacion:[]},plans[1]],idSolicitud))
  const selection={idSolicitud,idSimulacion:plans[1].idSimulacion}
  await assert.rejects(run('resultado',{...selection,idSimulacion:'ajena'}))
  const result=await run('resultado',selection)
  assert.equal(result.resultado,'A_REVISAR')
  assert.ok(result.documentos.length)
  const data={...selection,agencia:result.agencias[0]}
  const {horarios}=await run('horarios',data)
  const first=await run('reservar',{...data,fechaHora:horarios[0]})
  assert.equal(first.estado,'RESERVADA')
  const again=await run('reservar',{...data,fechaHora:horarios[0]})
  assert.equal(first.idCita,again.idCita)
  await assert.rejects(run('reprogramar',{...data,idCita:'ajena',fechaHora:horarios[1]}))
  const changed=await run('reprogramar',{...data,idCita:first.idCita,fechaHora:horarios[1]})
  assert.equal(changed.estado,'REPROGRAMADA')
  assert.equal(changed.idCita,first.idCita)
  await send('No acepto')
  await assert.rejects(run('horarios',data))
})
