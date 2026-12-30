// Exclusivo de la plataforma aislada. Las credenciales de prueba llegan por stdin.
import assert from 'node:assert/strict'
import fs from 'node:fs'
import {client} from './src/bff.ts'
const auth=JSON.parse(fs.readFileSync(0,'utf8'))
const api=r=>client('http://127.0.0.1:5199',()=>auth[r],()=>{})
const a=api('Asesor'), j=api('JefeComercial'), admin=api('Administrador'), product=api('ProductosCredito')
const leads=await a.call('leads')
const cases=leads.leads.filter(l=>l.asignacion?.agencia==='TEST')
assert.equal(cases.length,1)
const id=cases[0].idLead
assert.ok(leads.leads.every(l=>l.idAsesor===cases[0].idAsesor))
const events=[]
const hub=api('ComiteCredito').connect(()=>events.push(Date.now()),()=>{})
try{
  await hub.start()
  console.log('SignalR conectado')
  if(cases[0].estado==='ASIGNADO') await a.change('accept',id)
  let v
  for(let i=0;i<20;i++){
    v=await a.call('leads/'+id)
    if(v.conversacion?.historial?.length)break
    await new Promise(r=>setTimeout(r,500))
  }
  assert.ok(v.ficha && v.conversacion.historial.length)
  console.log('Ficha e historial')
  await a.change('reply',v.lead.idConversacion,'Prueba local de seguimiento')
  const cita=v.citas[0]
  const fecha=new Date(Date.now()-4*3600000).toISOString().slice(0,16)
  await a.change('remind',cita.idCita,fecha)
  const rows=await api('Agencia').agenda(cita.agencia,new Date().toISOString().slice(0,10))
  assert.ok(rows.some(r=>r.idCita===cita.idCita))
  assert.ok((await a.call('leads/'+id)).conversacion.historial.some(m=>m.contenido==='Prueba local de seguimiento'))
  console.log('Mensaje, recordatorio y agenda')
  await a.change('document',v.solicitud.idSolicitud,'Cédula')
  await a.change('submit',v.solicitud.idSolicitud)
  for(let i=0;i<30 && !events.length;i++) await new Promise(r=>setTimeout(r,500))
  assert.ok(events.length,'Falta evento al comité')
  console.log('Documento y evento de resolución')
  const key='panelPruebaDos'
  await admin.change('propose',key,'Texto ficticio')
  const pending=(await product.call('parametros/'+key)).pendientes[0]
  await product.change('approve',pending.idParametro)
  assert.equal((await admin.call('parametros/'+key)).vigente.valor,'Texto ficticio')
  assert.ok((await product.call('configuracion/CATALOGO')).length)
  assert.ok((await api('ComiteCredito').call('configuracion/PRECALIFICACION')).version)
  console.log('Propuesta y aprobación, catálogo y reglas')
  assert.ok((await j.dashboard()).counts.leadsRegistrados)
  await api('Marketing').call('embudo')
  await api('ProteccionDatos').call('bitacora/verificacion')
  await assert.rejects(a.call('embudo'),/permiso/)
  console.log('Embudo, auditoría y denegación por rol. Eventos recibidos',events.length)
} finally {await hub.stop()}
