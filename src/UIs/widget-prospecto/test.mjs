import test from 'node:test'
import assert from 'node:assert/strict'
import { session } from './src/chat.ts'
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
