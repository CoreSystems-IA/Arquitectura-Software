// SCRUM-77. Solo datos sintéticos de July.Flujos.Tests en una plataforma desechable.
import {readFileSync} from 'node:fs'
import assert from 'node:assert/strict'
import {setTimeout as sleep} from 'node:timers/promises'
import {client,segment} from './src/bff.ts'

const session=JSON.parse(readFileSync(0,'utf8'))
const {id,otroId}=session
assert.ok(id && otroId && id!==otroId)
const api=role=>client('http://127.0.0.1:5199',()=>session[role],()=>{})
const asesor=api('Asesor'), otro=api('Otro'), agencia=api('Agencia')
const jefe=api('JefeComercial'), comite=api('ComiteCredito')
const ficha=(user,key)=>user.call('leads/'+segment(key))

async function wait(label,read){
  const end=Date.now()+120000
  do {
    const result=await read()
    if(result){console.log('OK',label);return result}
    await sleep(800)
  }while(Date.now()<end)
  throw Error('Tiempo agotado en '+label)
}
function aviso(user,...parts){
  return wait('Aviso · '+parts.at(-1),async()=>
    (await user.call('avisos')).find(a=>parts.every(s=>a.contenido.includes(s))))
}
async function atender(user,key){
  let v=await ficha(user,key)
  if(v.lead.estado==='ASIGNADO') await user.change('accept',key)
  return wait('Asignación y cita',async()=>{
    v=await ficha(user,key)
    return v.lead.estado==='EN_GESTION' && v.conversacion?.estado==='DERIVADA' && v.citas?.length===1 && v
  })
}
function recuerdo(user,cita){
  const local=new Date(Date.now()+3600000-5*3600000).toISOString().slice(0,16)
  return user.change('remind',cita,local)
}
async function verificarCierre(user,key,estado){
  await aviso(user,key,'el CRM está actualizado')
  await wait(estado,async()=>(await ficha(jefe,key)).lead.estado===estado)
  await wait('Conversación cerrada',async()=>(await ficha(user,key)).conversacion?.estado==='CERRADA')
  await wait('Entrega al CRM de prueba',async()=>(await jefe.call('entregas')).some(d=>d.idLead===key && d.estado==='SINCRONIZADO'))
}

const v=await atender(asesor,id)
const cita=v.citas[0].idCita
assert.equal(v.citas[0].agencia,'QA77')
await assert.rejects(asesor.change('attend',cita),/permiso/)
await assert.rejects(agencia.change('attend',cita),/hora de la cita/)
console.log('OK Rechazo por rol y por atención anticipada')
await recuerdo(asesor,cita)
console.log('RECORDATORIO',cita)
const confirmacion=await aviso(agencia,'Cita confirmada','Agencia QA77')
await agencia.change('readNotice',confirmacion.idAviso)
await wait('Aviso leído',async()=>(await agencia.call('avisos')).some(a=>a.idAviso===confirmacion.idAviso && a.leidoEn))
await wait('Hora de atención',async()=>{
  const c=(await ficha(asesor,id)).citas.find(c=>c.idCita===cita)
  return c.estado==='CONFIRMADA' && Date.parse(c.fechaHora)<=Date.now()
})
await agencia.change('attend',cita)
await aviso(asesor,id,'atendido en la agencia')
const visit=await agencia.agenda('QA77',new Date(Date.now()-5*3600000).toISOString().slice(0,10))
assert.equal(visit.find(c=>c.idCita===cita)?.estado,'ATENDIDA')
console.log('OK Atención registrada en agenda')
const solicitud=v.solicitud.idSolicitud
await asesor.change('document',solicitud,'Cédula')
await asesor.change('submit',solicitud)
const before=await fetch('http://127.0.0.1:5199/v1/panel/leads/'+segment(id)+'/cierre',{
  method:'POST',redirect:'error',
  headers:{Authorization:'Bearer '+session.Asesor,'Content-Type':'application/json'},
  body:JSON.stringify({estado:'DESEMBOLSADO'})
})
assert.equal(before.status,409)
assert.match(await before.text(),/MS05\.SOLICITUD_NO_APROBADA/)
assert.equal((await ficha(asesor,id)).lead.estado,'EN_GESTION')
console.log('OK Desembolso rechazado sin aprobación')
await aviso(comite,solicitud,'espera resolución')
const revision=await comite.call('solicitudes/'+segment(solicitud))
assert.equal(revision.estado,'EN_RESOLUCION')
assert.ok(revision.documentos.includes('Cédula'))
// Simulación del rol de comité sobre una solicitud ficticia de la prueba.
await comite.call('solicitudes/'+segment(solicitud)+'/resolucion','POST',{estado:'APROBADA'})
await aviso(asesor,id,'APROBADA')
await asesor.change('funded',id)
await verificarCierre(asesor,id,'DESEMBOLSADO')

const segunda=await atender(otro,otroId)
await recuerdo(otro,segunda.citas[0].idCita)
const motivo='Prueba QA77 sin continuidad'
await otro.change('lost',otroId,motivo)
await verificarCierre(otro,otroId,'PERDIDO')
assert.equal((await ficha(jefe,otroId)).lead.motivoCierre,motivo)
for(const user of [otro,jefe,agencia,comite]){
  assert.ok(!(await user.call('avisos')).some(a=>a.contenido.includes(motivo)))
}
console.log('OK Motivo de pérdida fuera de los avisos')
