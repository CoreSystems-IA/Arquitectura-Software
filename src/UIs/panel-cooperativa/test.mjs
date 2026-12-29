import test from 'node:test'
import assert from 'node:assert/strict'
import {sections,allowed} from './src/access.ts'
import {execute} from './demo.mjs'
import {crm} from './leads.mjs'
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
