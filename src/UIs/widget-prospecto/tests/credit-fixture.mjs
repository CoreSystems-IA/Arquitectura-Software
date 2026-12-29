// Sustituto local del orquestador todavía no publicado por MS-02.
import {handle} from '../server.mjs'
const lineas=[{codigo:'CON',nombre:'Consumo'},{codigo:'MIC',nombre:'Microcrédito'}]
const names={MONTO:'monto',PLAZO:'plazo',DESTINO:'destino',INGRESOS_MENSUALES:'ingresosMensuales',ACTIVIDAD_ECONOMICA:'actividadEconomica'}
export function creditFixture(session,{operacion,datos}){
  if(operacion==='contexto') return {consentimientoAceptado:session.accepted,lineas}
  if(operacion==='validar'){
    const linea=lineas.find(l=>l.codigo===datos.linea)?.nombre
    const values=Object.fromEntries(datos.datos.map(({campo,valor})=>[names[campo],valor]))
    const result=handle('validar',{...datos.identidad,...values,linea,
      monto:Number(values.monto),plazo:Number(values.plazo),ingresosMensuales:Number(values.ingresosMensuales)})
    session.id=result.idSolicitud
    session.visit=undefined
    return {idSolicitud:session.id,campoPendiente:null,errores:Object.entries(result.errores??{}).map(([key,motivo])=>({
      campo:Object.keys(names).find(k=>names[k]===key)??key.toUpperCase(),motivo
    }))}
  }
  if(!session.id || datos.idSolicitud!==session.id) throw Error()
  if(operacion==='simular')return handle('simular',datos).map(p=>({...p,idSolicitud:session.id}))
  const agencies=['Centro (demo)','Norte (demo)']
  if(operacion==='resultado'){
    const result=handle('resultado',{...datos,demoResult:'A_REVISAR'})
    return {...result,cita:session.visit,agencias:agencies.map((nombre,i)=>({codigo:String(i+1),nombre,activa:true}))}
  }
  const agencia=agencies[Number(datos.agencia)-1]
  if(!agencia) throw Error()
  if(operacion==='horarios')return {...handle('horarios',{...datos,agencia}),agencia:datos.agencia}
  if(!['reservar','reprogramar'].includes(operacion) || !datos.idCita ||
     (session.visit && datos.idCita!==session.visit.idCita))throw Error()
  const v=handle(operacion,{...datos,agencia,idCita:session.internal})
  session.internal=v.idCita
  session.visit={...v,idCita:datos.idCita,agencia:datos.agencia}
  return session.visit
}
