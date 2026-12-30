import test from 'node:test'
import assert from 'node:assert/strict'
import {sections,allowed} from './src/access.ts'
import {execute} from './demo.mjs'
import {crm} from './leads.mjs'
import {canRemind,chooseRole,client,segment} from './src/bff.ts'
test('77 · solo se programa antes de la cita, en el futuro y sin confirmación previa',()=>{
  const valid=(state,time)=>canRemind(state,'2027-01-01T15:00Z','2027-01-01T'+time,Date.parse('2027-01-01T13:00Z'))
  for(const state of ['CONFIRMADA','ATENDIDA','']) assert.equal(valid(state,'09:00'),false)
  for(const time of ['08:00','10:00','11:00','']) assert.equal(valid('RESERVADA',time),false)
  for(const state of ['RESERVADA','REPROGRAMADA']) assert.equal(valid(state,'09:00'),true)
})

test('74 · roles OIDC, rutas del panel y origen seguro',()=>{
  assert.equal(chooseRole(['otro','AGENCIA'],Object.keys(sections)),'AGENCIA')
  assert.throws(()=>chooseRole('otro',Object.keys(sections)))
  for(const id of ['.','..','a/b',''])assert.throws(()=>segment(id))
  assert.throws(()=>client('http://sitio.test',()=>'',()=>{}))
})
function simulated(t,handle,expired=()=>{}){
  t.mock.method(globalThis,'fetch',async(url,options)=>{
    assert.equal(options.headers.Authorization,'Bearer ficticio')
    assert.equal(options.redirect,'error')
    assert.ok(url.startsWith('https://panel.test/v1/panel/'))
    return handle(new URL(url),options)
  })
  return client('https://panel.test',()=> 'ficticio',expired)
}
test('74 · 403 conserva la sesión y 401 obliga a ingresar de nuevo',async t=>{
  let expired=false,status=403
  const api=simulated(t,()=>new Response(null,{status}),()=>expired=true)
  await assert.rejects(api.call('leads'),/permiso/)
  assert.equal(expired,false)
  status=401
  await assert.rejects(api.call('leads'),/Sesión/)
  assert.equal(expired,true)
})
test('75 y 76 · aceptación y respuesta con identificador único, sin reenvío automático',async t=>{
  const calls=[]
  const api=simulated(t,(u,o)=>{
    calls.push([u.pathname,o])
    return new Response(null,{status:calls.length===1?204:503})
  })
  await api.change('accept','lead')
  await assert.rejects(api.change('reply','chat',' Hola '))
  assert.equal(calls.length,2)
  assert.equal(calls[0][0],'/v1/panel/asignaciones/lead/aceptacion')
  assert.equal(calls[1][0],'/v1/panel/conversaciones/chat/mensajes')
  const m=JSON.parse(calls[1][1].body)
  assert.equal(m.contenido,'Hola')
  assert.ok(m.idMensaje)
})
test('77 · semana y recordatorio en horario continental',async t=>{
  const api=simulated(t,(u,o)=>{
    if(o.method==='PUT')assert.equal(JSON.parse(o.body).fecha,'2027-01-01T14:00:00.000Z')
    else{
      assert.equal(u.searchParams.get('agencia'),'A B')
      assert.equal(u.searchParams.get('desde'),'2027-01-01T05:00:00.000Z')
      assert.equal(u.searchParams.get('hasta'),'2027-01-08T04:59:59.999Z')
    }
    return Response.json([])
  })
  await api.agenda('A B','2027-01-01')
  await api.change('remind','cita','2027-01-01T09:00')
})
test('78 · propuesta y revisión son operaciones separadas',async t=>{
  const api=simulated(t,(u,o)=>{
    if(o.body)return Response.json(JSON.parse(o.body))
    return Response.json(u.pathname)
  })
  const proposed=await api.change('propose','tasaCONSUMO','15')
  assert.equal(proposed.valor,'15')
  assert.equal(await api.change('approve',proposed.idParametro),'/v1/panel/parametros/'+proposed.idParametro+'/aprobacion')
})
test('79 · separa pendientes, fallidos y datos parciales del embudo',async t=>{
  const api=simulated(t,u=>Response.json({
    leads:{leads:[{asignacion:{estado:'ASIGNADO'}},{}],faltan:['asignaciones']},
    entregas:[{estado:'FALLIDO'},{estado:'SINCRONIZADO'}],embudo:{conCita:5}
  }[u.pathname.split('/').pop()]))
  const d=await api.dashboard()
  assert.equal(d.waiting.length,1)
  assert.equal(d.failures.length,1)
  assert.equal(d.counts.conCita,5)
  assert.deepEqual(d.faltan,['asignaciones'])
})
test('embudo, vencimientos y reintento exclusivo de fallas sin duplicar',()=>{
  const report=(action='read')=>execute({role:'JEFE_COMERCIAL'},'Tablero',action,{id:'OP-205'})
  const before=report()
  assert.equal(before.funnel.reduce((sum,r)=>sum+r.count,0),before.total)
  assert.ok(before.waiting.some(r=>r.due<Date.now()))
  assert.ok(before.waiting.every(r=>!r.facts && !r.name))
  assert.throws(()=>execute({role:'ASESOR'},'Tablero','retry',{id:'OP-205'}))
  assert.equal(report('retry').failures.length,before.failures.length-1)
  assert.throws(()=>report('retry'))
})
test('cada dueño publica versiones y se rechazan escrituras desactualizadas',()=>{
  for(const [page,role] of Object.entries({Guiones:'ADMINISTRADOR',Plantillas:'ADMINISTRADOR',
      Catálogo:'PRODUCTOS_CREDITO',Reglas:'COMITE_CREDITO',Enrutamiento:'JEFE_COMERCIAL'})){
    const data={version:1,text:'Prueba de configuración'}
    assert.throws(()=>execute(advisor,page,'publish',data))
    const result=execute({role,id:'editor'},page,'publish',data)
    assert.equal(result.current.version,2)
    assert.equal(result.versions[1].version,1)
    assert.throws(()=>execute({role,id:'editor'},page,'publish',{...data,text:'Otra'}))
  }
})
test('conocimiento exige dos personas, admite rechazo y no publica dos veces',()=>{
  const admin={role:'ADMINISTRADOR',id:'A'}, product={role:'PRODUCTOS_CREDITO',id:'B'}
  const change=(user,action,id)=>execute(user,'Conocimiento',action,{version:1,id,text:'Nuevo horario'})
  assert.throws(()=>change(admin,'publish'))
  change(admin,'propose')
  assert.throws(()=>change({...product,id:'A'},'approve',1))
  assert.equal(change(product,'reject',1).current.version,1)
  change(admin,'propose')
  assert.equal(change(product,'approve',2).current.version,2)
  assert.throws(()=>change(product,'approve',2))
})
const advisor={role:'ASESOR',id:'ASESOR-demo'}
const act=(action,data)=>execute(advisor,'Bandeja',action,data)
test('historial mixto, asignación exclusiva y silencio de July tras la toma',()=>{
  const id='OP-201'
  assert.throws(()=>act('take',{id:'OP-205'}))
  assert.throws(()=>act('reply',{id,text:'Antes'}))
  const row=act('incoming',{id,text:'Hola'}).leads.find(l=>l.id===id)
  assert.equal(row.messages.at(-1).from,'July')
  assert.equal(new Set(row.messages.map(m=>m.channel)).size,2)
  act('take',{id})
  assert.match(row.messages.at(-1).text,/persona/)
  assert.throws(()=>act('take',{id}))
  act('incoming',{id,text:'Hola'})
  assert.equal(row.messages.at(-1).from,'Prospecto')
  act('reply',{id,text:'Buenos días'})
  assert.equal(row.messages.at(-1).from,'Asesor')
})
test('solo oportunidades propias, con prioridad, vencimiento y CRM',()=>{
  const rows=execute(advisor,'Bandeja','read',{}).leads
  assert.equal(rows.length,4)
  assert.ok(rows.every(r=>r.facts.some(f=>f.verified) && r.facts.some(f=>!f.verified)))
  assert.deepEqual(rows.map(r=>r.id),['OP-202','OP-201','OP-203','OP-204'])
  assert.ok(rows.every(r=>r.crm && r.history.length && r.owner===advisor.id))
  assert.deepEqual(execute({...advisor,id:'sin datos'},'Bandeja','read',{}).leads,[])
})
test('ocho roles y restricciones de lectura del BFF de pruebas',()=>{
  assert.equal(Object.keys(sections).length,8)
  for(const role of Object.keys(sections)){
    for(const page of new Set(Object.values(sections).flat())){
      if(allowed(role,page)) assert.doesNotThrow(()=>execute({role},page,'read',{}))
      else assert.throws(()=>execute({role},page,'read',{}))
    }
  }
  assert.throws(()=>execute(null,'Bandeja','read',{}))
  assert.throws(()=>execute({role:'ASESOR'},'Tablero','read',{}))
})
test('seguimiento, cita, recordatorio y cierre con motivo en CRM',()=>{
  const id='OP-204', time=Date.now()+1000000
  assert.throws(()=>act('reschedule',{id,time:1}))
  act('confirm',{id})
  assert.equal(crm.get(id).confirmed,true)
  act('reschedule',{id,time})
  assert.equal(crm.get(id).confirmed,false)
  assert.equal(crm.get(id).appointment,time)
  const item=act('remind',{id,time,text:'Llamar'}).leads.find(l=>l.id===id)
  assert.equal(item.reminders.length,1)
  assert.throws(()=>act('close',{id,text:'  '}))
  act('close',{id,text:'Desistimiento'})
  assert.equal(crm.get(id).stage,'Cerrado')
  assert.equal(crm.get(id).reason,'Desistimiento')
  assert.throws(()=>act('take',{id}))
})
