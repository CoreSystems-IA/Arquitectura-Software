import { randomUUID } from 'node:crypto'
const messages = {
  APTO:'El ejemplo cumple los criterios iniciales. Falta verificar los documentos.',
  A_REVISAR:'El ejemplo requiere que un asesor revise los ingresos declarados.',
  NO_APTO:'El ejemplo no cumple los criterios iniciales. Puedes consultar otras opciones con un asesor.'
}
const documents = {
  Consumo:['Documento de identidad','Comprobante de ingresos'],
  Microcrédito:['Documento de identidad','Registro de ventas del negocio','Comprobante de actividad económica']
}
const agencies = ['Centro (demo)','Norte (demo)']
function slots() {
  const result = []
  for(let day=1;result.length<6;day++){
    const date = new Date(Date.now()+day*86400000)
    if ([0,6].includes(date.getUTCDay())) continue
    for(const h of [14,19]){
      date.setUTCHours(h,0,0,0)
      result.push(date.toISOString())
    }
  }
  return result
}
export function schedule(action,data,request,requests) {
  const plan = request.plans.find(p=>p.idSimulacion===data.idSimulacion)
  if (!plan) throw Error()
  const {agencia,fechaHora,idCita} = data
  if(action==='resultado'){
    const resultado = data.demoResult
    if(!Object.hasOwn(messages,resultado)) throw Error()
    return {resultado,explicacion:messages[resultado],documentos:documents[plan.linea],
      agencias:agencies,cita:request.cita}
  }
  if(!agencies.includes(agencia)) throw Error()
  const taken = new Set([...requests.values()].filter(r=>r.expires>Date.now() && r.cita?.agencia===agencia)
    .map(r=>r.cita.fechaHora))
  const horarios = slots().filter(h=>!taken.has(h))
  if(action==='horarios') return {horarios}
  if(!['reservar','reprogramar'].includes(action)) throw Error()
  if(request.cita?.fechaHora===fechaHora && request.cita.agencia===agencia &&
    (action==='reservar' || idCita===request.cita.idCita)) return request.cita
  if(!horarios.includes(fechaHora)) throw Error()
  if(action==='reprogramar'){
    if(!request.cita || request.cita.idCita!==idCita || request.cita.agencia!==agencia) throw Error()
  } else if(request.cita) throw Error()
  request.cita = {idCita:request.cita?.idCita ?? randomUUID(),agencia,fechaHora,
    estado:request.cita?'REPROGRAMADA':'RESERVADA'}
  return request.cita
}
