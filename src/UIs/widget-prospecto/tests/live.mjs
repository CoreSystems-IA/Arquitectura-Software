// Solo contra una plataforma desechable de pruebas. Crea un prospecto y una cita.
import {WebChannel} from '../src/channel.ts'
import {answer} from '../src/answers.ts'
import {setTimeout as delay} from 'node:timers/promises'
import assert from 'node:assert/strict'
const gateway=process.env.JULY_QA_GATEWAY
if(!gateway || new URL(gateway).hostname!=='127.0.0.1') throw Error('Configura JULY_QA_GATEWAY en loopback')
async function run(withdraw){
const messages=[]
let state
const ch=new WebChannel(gateway,v=>state=v,m=>messages.push(m))
async function until(fn,step,limit=450){
  for(let i=0;i<limit;i++){
    const value=fn()
    if(value)return value
    await delay(100)
  }
  throw Error('Sin respuesta en '+step+' ('+state+'), entregas '+messages.length)
}
async function turn(input,expected,step){
  const start=messages.length
  await ch.send({idExterno:crypto.randomUUID(),contenido:input})
  const out=await until(()=>messages.slice(start).find(m=>expected.test(m.contenido)),step)
  console.log(step, out.opciones.length,'opciones')
  return out
}
const seed=String(Math.floor(Math.random()*1e6)).padStart(6,'0')
const base='010'+seed
const sum=Array.from(base,(v,i)=>Number(v)*(i%2?1:2)).reduce((s,n)=>s+(n>9?n-9:n),0)
try{
  await ch.open('https://coop.july.prueba')
  await until(()=>state==='online','sesión')
  const hello=await turn('Hola',/Hola, soy July/,'saludo')
  assert.ok(hello.opciones.includes('Acepto'))
  const menu=await turn('Acepto',/En qué te ayudo/,'consentimiento')
  assert.ok(menu.opciones.length && !menu.opciones.includes('Acepto'))
  if(withdraw){
    const start=messages.length
    await turn('Quiero retirar mi consentimiento',/Registré el retiro/,'retiro')
    await until(()=>messages.slice(start).find(m=>/Información general/i.test(m.contenido)),'menú básico')
    await turn('Quiero retirar mi consentimiento',/Información general/i,'retiro repetido')
    return
  }
  await turn('Quiero un crédito de consumo',/Te interesa la línea/,'línea')
  await turn('Sí',/número de seguimiento/,'lead')
  await turn('Iniciar mi solicitud',/Cuánto necesitas/,'solicitud')
  await turn('5000 a 24 meses para mercadería',/tus nombres/,'condiciones')
  await turn('Ana Prueba Ficticia',/número de cédula/,'nombre')
  await turn(base+(10-sum%10)%10,/correo electrónico/,'identificación')
  await turn('qa'+seed+'@correo.prueba',/teléfono celular/,'correo')
  await turn('0900'+seed,/Cuánto ganas/,'celular')
  await turn('1473',/A qué te dedicas/,'ingresos')
  await turn('Tienda de abarrotes',/Revisa que todo/,'actividad')
  await turn('Todo está correcto',/solicitud quedó confirmada/,'resumen')
  const sim=answer((await turn('Simular mi crédito',/Tu cuota mensual/,'simulación')).contenido)
  assert.equal(sim.kind,'table')
  assert.equal(sim.rows.length,24)
  assert.equal(sim.rows.at(-1).at(-1),'0.00')
  await turn('Ver el costo total',/Costo total del crédito/,'total')
  await turn('Comparar otro monto o plazo',/Qué monto y plazo/,'comparar')
  const comparison=await turn('4000 a 12 meses',/Compáralas/,'escenarios')
  assert.equal(answer(comparison.contenido).kind,'compare')
  await turn('Opción A',/Elegiste 5000/,'selección')
  await turn('Precalificar',/Resultado preliminar y no vinculante: apto/,'precalificación')
  await turn('Ver documentos',/Esto es lo que debes preparar/,'documentos')
  await turn('Agendar una cita',/En qué agencia/,'agencia')
  const slots=await turn('Agencia Oeste',/horarios libres/,'horarios')
  await turn(slots.opciones[0],/Tu cita quedó reservada/,'reserva')
  if(process.env.JULY_QA_RECORDATORIO==='1'){
    await until(()=>messages.some(m=>m.opciones.includes('Cambiar la cita')),'recordatorio',1500)
    await turn('Cambiar la cita',/En qué agencia/,'cambio')
    const next=await turn('Agencia Oeste',/horarios libres/,'nuevos horarios')
    const alternative=slots.opciones.slice(1).find(x=>next.opciones.includes(x) && x.includes(' · '))
    assert.ok(alternative)
    await turn(alternative,/Tu cita quedó reprogramada/,'reprogramación')
    await turn('Confirmo',/Tu asistencia quedó confirmada/,'confirmación')
  }
}finally{ch.close()}
}
await run(true)
await run(false)
