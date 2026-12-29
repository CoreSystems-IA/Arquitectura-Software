import type {Data, Key} from './fields'
import type {Service} from './Flow'
import type {Plan} from './Compare'

// Forma propuesta para el borde público. No consumir los servicios internos desde el navegador.
const fields: Record<string,Key> = {
  CEDULA:'cedula', NOMBRES:'nombres', TELEFONO:'telefono', CORREO:'correo',
  MONTO:'monto', PLAZO:'plazo', DESTINO:'destino', LINEA:'linea',
  INGRESOS_MENSUALES:'ingresosMensuales', ACTIVIDAD_ECONOMICA:'actividadEconomica'
}
const text=(v:unknown):v is string=>typeof v==='string' && !!v.trim()
const instant=(v:unknown):v is string=>text(v) && /(Z|[+-]\d\d:\d\d)$/.test(v) && Number.isFinite(Date.parse(v))
const money=(v:number)=>Number.isFinite(v) && v>=0
function requireValue(ok:unknown): asserts ok {
  if(!ok) throw Error('Respuesta de crédito incompleta o incompatible.')
}
export function receipt(data:Data){
  const {nombres,cedula,telefono,correo,linea}=data
  return {identidad:{nombres,cedula,telefono,correo},linea,
    datos:['INGRESOS_MENSUALES','ACTIVIDAD_ECONOMICA','MONTO','PLAZO','DESTINO']
      .map(campo=>({campo,valor:String(data[fields[campo]])}))}
}
type Validation={idSolicitud?:string;errores:{campo:string;motivo:string}[];campoPendiente:string|null}
function validation(value:Validation){
  requireValue(Array.isArray(value.errores))
  const errores:Partial<Data>={}
  for(const {campo,motivo} of value.errores){
    requireValue(Object.hasOwn(fields,campo) && text(motivo))
    errores[fields[campo]]=motivo
  }
  if(value.campoPendiente!=null){
    requireValue(Object.hasOwn(fields,value.campoPendiente))
    errores[fields[value.campoPendiente]] ??= 'Completa este dato para continuar.'
  }
  if(Object.keys(errores).length) return {errores}
  requireValue(text(value.idSolicitud))
  return {idSolicitud:value.idSolicitud}
}

type Offer=Plan & {idSolicitud:string}
export function checkPlans(list:Offer[],id:string){
  requireValue(Array.isArray(list) && list.length>=2)
  const ids=new Set<string>()
  const terms=new Set<string>()
  for(const p of list){
    requireValue(text(p.idSimulacion) && p.idSolicitud===id && !ids.has(p.idSimulacion) && text(p.linea))
    requireValue(Number.isInteger(p.plazo) && p.plazo>0 && Array.isArray(p.amortizacion) &&
      p.amortizacion.length===p.plazo && p.monto>0 && [p.monto,p.tasa,p.cuotaMensual,p.intereses,p.totalPagar].every(money))
    requireValue(p.amortizacion.every((r,i)=>r.numero===i+1 && [r.cuota,r.capital,r.interes,r.saldo].every(money)))
    ids.add(p.idSimulacion)
    terms.add(JSON.stringify([p.monto,p.plazo,p.tasa]))
  }
  requireValue(terms.size>=2)
  return list
}

type Visit={idCita:string;agencia:string;fechaHora:string;estado:string}
function checkVisit(v:Visit){
  requireValue(text(v.idCita) && text(v.agencia) && instant(v.fechaHora) &&
    ['RESERVADA','CONFIRMADA','REPROGRAMADA'].includes(v.estado))
  return v
}
type Agency={codigo:string;nombre:string;activa:boolean}
type Result={resultado:string;explicacion:string;documentos:string[];agencias:Agency[];cita?:Visit}
type Request=<T>(operation:string,data:object)=>Promise<T>
type Input={idSolicitud:string;idSimulacion:string;agencia:string;idCita?:string;fechaHora:string}

export async function creditFlow(request:Request){
  const context=await request<{consentimientoAceptado:boolean;lineas:{codigo:string;nombre:string}[]}>('contexto',{})
  requireValue(context.consentimientoAceptado===true && Array.isArray(context.lineas) && context.lineas.length &&
    context.lineas.every(l=>text(l.codigo)&&text(l.nombre)))
  let id=''
  let plans:Offer[]=[]
  let agencies:Agency[]=[]
  let bookingId:string=crypto.randomUUID()
  async function run(action:string,input:object){
    if(action==='validar'){
      const data=input as Data
      requireValue(context.lineas.some(l=>l.codigo===data.linea))
      const response=validation(await request<Validation>('validar',receipt(data)))
      if(response.idSolicitud && response.idSolicitud!==id) bookingId=crypto.randomUUID()
      id=response.idSolicitud??''
      plans=[]; agencies=[]
      return response
    }
    const q=input as Input
    requireValue(id && id===q.idSolicitud)
    if(action==='simular'){
      plans=checkPlans(await request<Offer[]>('simular',{idSolicitud:id}),id)
      return plans
    }
    requireValue(plans.some(p=>p.idSimulacion===q.idSimulacion))
    const keys={idSolicitud:id,idSimulacion:q.idSimulacion}
    if(action==='resultado'){
      const r=await request<Result>('resultado',keys)
      requireValue(['APTO','A_REVISAR','NO_APTO'].includes(r.resultado) && text(r.explicacion) &&
        Array.isArray(r.documentos) && r.documentos.every(text) && Array.isArray(r.agencias))
      agencies=r.agencias.filter(a=>a.activa===true && text(a.codigo)&&text(a.nombre))
      if(r.cita){checkVisit(r.cita);bookingId=r.cita.idCita}
      return {...r,agencias:agencies.map(a=>a.codigo),nombres:Object.fromEntries(agencies.map(a=>[a.codigo,a.nombre]))}
    }
    requireValue(agencies.some(a=>a.codigo===q.agencia))
    if(action==='horarios'){
      const r=await request<{agencia:string;horarios:string[]}>('horarios',{...keys,agencia:q.agencia,desde:new Date().toISOString()})
      requireValue(r.agencia===q.agencia && Array.isArray(r.horarios) && r.horarios.every(instant))
      return {horarios:[...new Set(r.horarios)].filter(t=>Date.parse(t)>Date.now()).sort((a,b)=>Date.parse(a)-Date.parse(b))}
    }
    requireValue((action==='reservar' || (action==='reprogramar' && q.idCita===bookingId)) &&
      instant(q.fechaHora) && Date.parse(q.fechaHora)>Date.now())
    const visit=checkVisit(await request<Visit>(action,{...keys,idCita:bookingId,agencia:q.agencia,fechaHora:q.fechaHora}))
    requireValue(visit.idCita===bookingId && visit.agencia===q.agencia && Date.parse(visit.fechaHora)===Date.parse(q.fechaHora))
    return visit
  }
  return {call:run as Service,lines:context.lineas}
}
