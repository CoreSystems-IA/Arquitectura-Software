import test from 'node:test'
import assert from 'node:assert/strict'
import { session } from './src/chat.ts'
import { handle } from './server.mjs'
test('dos plazos, tabla completa y totales coincidentes en el servidor',()=>{
  for (const plazo of [1,12,48,60]) {
    const id = handle('validar',{...sample,plazo})
    const plans = handle('simular',id)
    assert.equal(new Set(plans.map(p=>p.plazo)).size,2)
    for(const p of plans){
      assert.equal(p.amortizacion.length,p.plazo)
      assert.equal(p.amortizacion.at(-1).saldo,0)
      for (const [field,sum] of [['capital',sample.monto],['cuota',p.totalPagar],['interes',p.intereses]])
        assert.equal(p.amortizacion.reduce((a,r)=>a+Math.round(r[field]*100),0),Math.round(sum*100))
    }
  }
})
import { error } from './src/fields.ts'
const sample = {nombres:'Prueba Local',cedula:'0123456789',telefono:'0900000000',correo:'test@example.invalid',
  ingresosMensuales:800,actividadEconomica:'Comercio',monto:2000,plazo:12,linea:'Consumo',destino:'Estudios'}
test('formato y validación definitiva del servidor local',()=>{
  for(const [key,value] of Object.entries({cedula:'ab',telefono:'001',correo:'@',plazo:'1.5',monto:'-1',ingresosMensuales:'0'}))
    assert.ok(error(key,value))
  assert.ok(handle('validar',{...sample,plazo:61}).errores.plazo)
  assert.ok(handle('validar',sample).idSolicitud)
})
test('solo confirma el consentimiento para la versión enviada', async () => {
  const message = { texto:'Acepto', avisoAceptado:'demo-1', idExterno:'a' }
  for (const avisoRegistrado of [undefined, 'anterior', 'demo-1']) {
    const send = session('https://local.invalid', async url => url.pathname === '/sesiones'
      ? Response.json({token:'local'})
      : Response.json({respuesta:'ok', avisoRegistrado}))
    const result = send(message, () => {})
    if (avisoRegistrado === 'demo-1') assert.equal(await result, 'ok')
    else await assert.rejects(result)
  }
})
test('reutiliza el token y lo renueva tras 401 sin cambiar idExterno', async () => {
  let count = 0
  const calls = []
  const send = session('https://local.invalid', async (url,opts) => {
    if(url.pathname === '/sesiones') return Response.json({token:String(++count)})
    calls.push([opts.headers.Authorization,JSON.parse(opts.body).idExterno])
    if(calls.length === 2) return new Response(null,{status:401})
    return Response.json({respuesta:'ok'})
  })
  const run = idExterno => send({idExterno,texto:'hola'},()=>{})
  assert.equal(await run('a'),'ok')
  await assert.rejects(run('b'))
  await run('b')
  assert.deepEqual(calls,[['Bearer 1','a'],['Bearer 1','b'],['Bearer 2','b']])
})
test('no envía mensajes sin token', async () => {
  let count = 0
  const send = session('https://local.invalid',async () => {count++;return Response.json({})})
  await assert.rejects(send({texto:'hola',idExterno:'1'},()=>{}))
  assert.equal(count,1)
})
