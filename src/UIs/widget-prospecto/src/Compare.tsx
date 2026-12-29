import { useEffect, useState } from 'react'
import type { Service } from './Flow'
type Row = {numero:number; cuota:number; capital:number; interes:number; saldo:number}
export type Plan = {
  idSimulacion:string; linea:string; monto:number; plazo:number; cuotaMensual:number
  tasa:number; intereses:number; totalPagar:number; amortizacion:Row[]
}
const money = new Intl.NumberFormat('es-EC',{style:'currency',currency:'USD'})
const percent = new Intl.NumberFormat('es-EC',{style:'percent',maximumFractionDigits:2})
export function Compare({call,id,edit,select}:{
  call:Service; id:string; edit:()=>void; select:(plan:Plan)=>void
}) {
  const [plans,setPlans] = useState<Plan[]>([])
  const [failed,fail] = useState(false)
  const [attempt,retry] = useState(0)
  const [index,pick] = useState(0)
  useEffect(()=>{
    let active = true
    fail(false)
    call<Plan[]>('simular',{idSolicitud:id}).then(list=>{
      if (!Array.isArray(list) || list.length<2 || list.some(p=>!p.idSimulacion ||
        !p.amortizacion?.length || p.amortizacion.length!==p.plazo ||
        ![p.monto,p.cuotaMensual,p.tasa,p.intereses,p.totalPagar].every(Number.isFinite))) throw Error()
      if (active) setPlans(list)
    }).catch(()=>{if(active) fail(true)})
    return ()=>{active=false}
  },[id,call,attempt])
  const plan = plans[index]
  return <>
    <h2>Compara tus opciones</h2>
    {failed ? <div role="alert">No se pudieron cargar las cuotas. <button onClick={()=>retry(attempt+1)}>Reintentar</button></div> :
      !plan ? <div role="status">Consultando simulaciones…</div> : <>
        <small>{plan.linea} · Valores estimados en USD</small>
        <div className="plans">
          {plans.map((p,i)=><button key={p.idSimulacion} aria-pressed={i===index} onClick={()=>pick(i)}>
            {p.plazo} meses
            <span>Monto {money.format(p.monto)}</span>
            <strong>{money.format(p.cuotaMensual)}</strong> al mes
            <span>Total {money.format(p.totalPagar)}</span>
          </button>)}
        </div>
        <div className="card" aria-live="polite">
          <strong>{plan.plazo} meses · {money.format(plan.monto)}</strong>
          <div>Tasa anual {percent.format(plan.tasa)}<br/>Intereses {money.format(plan.intereses)}</div>
          <details>
            <summary>Ver tabla de amortización</summary>
            <div className="scroll" role="region" aria-label="Amortización en dólares" tabIndex={0}>
              <table>
                <caption>Pagos en USD · {plan.plazo} meses</caption>
                <thead><tr>{['Mes','Cuota','Capital','Interés','Saldo'].map(h=><th key={h} scope="col">{h}</th>)}</tr></thead>
                <tbody>{plan.amortizacion.map(r=><tr key={r.numero}>
                  <th scope="row">{r.numero}</th>
                  {[r.cuota,r.capital,r.interes,r.saldo].map((v,i)=><td key={i}>{money.format(v)}</td>)}
                </tr>)}</tbody>
              </table>
            </div>
          </details>
        </div>
        <button onClick={()=>select(plan)}>Elegir {plan.plazo} meses</button>
      </>}
    <button className="secondary" onClick={edit}>Modificar solicitud</button>
  </>
}
