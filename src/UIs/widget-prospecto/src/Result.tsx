import { useEffect, useState } from 'react'
import type { Service } from './Flow'
import type { Plan } from './Compare'

const headings = {APTO:'Cumple los criterios iniciales',A_REVISAR:'Revisión necesaria',NO_APTO:'No cumple los criterios iniciales'}
type Visit = {idCita:string; agencia:string; fechaHora:string; estado:string}
type ResultData = {resultado:keyof typeof headings; explicacion:string; documentos:string[]; agencias:string[]; cita?:Visit;nombres?:Record<string,string>}
const date = new Intl.DateTimeFormat('es-EC',{timeZone:'America/Guayaquil',dateStyle:'medium',timeStyle:'short'})
const format = (iso:string)=>date.format(new Date(iso))

export function Result({id,plan,call,back}:{id:string;plan:Plan;call:Service;back:()=>void}) {
  const [result,show] = useState<ResultData>()
  const [attempt,reload] = useState(0)
  const [error,warn] = useState('')
  const [visit,save] = useState<Visit>()
  const [editing,edit] = useState(false)
  const [agency,setAgency] = useState('')
  const [times,list] = useState<string[]>()
  const [time,pick] = useState('')
  const [busy,wait] = useState(false)
  const idSimulacion = plan.idSimulacion
  useEffect(()=>{
    let active = true
    warn('')
    call<ResultData>('resultado',{idSolicitud:id,idSimulacion}).then(r=>{
      if (!Object.hasOwn(headings,r.resultado) || !Array.isArray(r.documentos) || !Array.isArray(r.agencias) || !r.explicacion) throw Error()
      if(active){show(r);save(r.cita);setAgency(r.cita?.agencia ?? r.agencias[0])}
    }).catch(()=>{if(active) warn('No se pudo consultar el resultado.')})
    return ()=>{active=false}
  },[id,idSimulacion,attempt,call])
  useEffect(()=>{
    if(!editing) return
    let active = true
    list(undefined);pick('');warn('')
    call<{horarios:string[]}>('horarios',{agencia:agency,idSolicitud:id,idSimulacion}).then(r=>{
      if(!Array.isArray(r.horarios)) throw Error()
      if(active) list(r.horarios.filter(t=>Date.parse(t)>Date.now()))
    }).catch(()=>{if(active) warn('No se cargaron los horarios.')})
    return ()=>{active=false}
  },[agency,editing,id,idSimulacion,call])
  async function book(){
    if(busy || !time) return
    wait(true);warn('')
    try{
      const response = await call<Visit>(visit?'reprogramar':'reservar',{
        idSolicitud:id,idSimulacion,idCita:visit?.idCita,agencia:agency,fechaHora:time
      })
      if(!response.idCita || (visit && visit.idCita!==response.idCita) ||
          response.agencia!==agency || Date.parse(response.fechaHora)!==Date.parse(time)) throw Error()
      save(response);edit(false)
    }catch{warn('No se confirmó el cambio. Vuelve a consultar los horarios.');edit(false)}
    finally{wait(false)}
  }
  if(!result) return error ? <div role="alert">{error} <button onClick={()=>reload(attempt+1)}>Reintentar</button></div>
    : <div role="status">Consultando precalificación…</div>
  return <>
    <div className={'card '+result.resultado}>
      <small>Precalificación · {result.resultado.replace('_',' ')}</small>
      <h2>{headings[result.resultado]}</h2>
      <div>{result.explicacion}</div>
      <strong>Este resultado no aprueba un crédito.</strong>
    </div>
    <details open className="card">
      <summary>Documentos · {plan.linea}</summary>
      {result.documentos.length?<ul>{result.documentos.map(doc=><li key={doc}>{doc}</li>)}</ul>:<small>Sin documentos indicados.</small>}
    </details>
    {visit && <div className="card" role="status">
      <strong>{visit.estado==='REPROGRAMADA'?'Cita reprogramada':visit.estado==='CONFIRMADA'?'Cita confirmada':'Cita reservada'}</strong>
      {result.nombres?.[visit.agencia]??visit.agencia} · {format(visit.fechaHora)} (Ecuador continental)
    </div>}
    {error && <div role="alert">{error}</div>}
    {!result.agencias.includes(agency)?<small>Sin agencias disponibles.</small>:editing ? <form onSubmit={e=>{e.preventDefault();void book()}}>
      <label>Agencia<select value={agency} disabled={busy || !!visit} onChange={e=>setAgency(e.target.value)}>
        {result.agencias.map(a=><option key={a} value={a}>{result.nombres?.[a]??a}</option>)}
      </select></label>
      {times?.length ? <label>Horario de Ecuador continental
        <select value={time} disabled={busy} onChange={e=>pick(e.target.value)}>
          <option value="">Selecciona un horario</option>
          {times.map(t=><option key={t} value={t}>{format(t)}</option>)}
        </select></label> : !error && <small>{times?'Sin horarios disponibles.':'Buscando horarios…'}</small>}
      <button disabled={busy || !time}>{busy?'Guardando…':visit?'Confirmar cambio':'Confirmar reserva'}</button>
      <button type="button" className="secondary" disabled={busy} onClick={()=>{edit(false);warn('')}}>Cancelar</button>
    </form> : <button onClick={()=>edit(true)}>{visit?'Reprogramar cita':'Reservar cita'}</button>}
    {!visit && !editing && <button className="secondary" onClick={back}>Volver a comparar</button>}
  </>
}
