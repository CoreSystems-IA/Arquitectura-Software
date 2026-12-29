import test from 'node:test'
import assert from 'node:assert/strict'
import {sections,allowed} from './src/access.ts'
import {execute} from './demo.mjs'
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
