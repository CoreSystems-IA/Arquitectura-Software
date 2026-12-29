import test from 'node:test'
import assert from 'node:assert/strict'
import {sections,allowed} from './src/access.ts'
import {execute} from './demo.mjs'
import {crm} from './leads.mjs'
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
