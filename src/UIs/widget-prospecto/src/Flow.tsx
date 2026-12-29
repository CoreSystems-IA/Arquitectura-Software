import { useState, useRef, useEffect } from 'react'
import { Compare, type Plan } from './Compare'
import { Result } from './Result'
import { labels, error, groups, type Data, type Key } from './fields'

export type Service = <T>(action:string, payload:object) => Promise<T>
type Validation = { idSolicitud?:string; errores?:Partial<Data> }
const titles = ['¿Cómo te contactamos?', '¿A qué te dedicas?', '¿Qué crédito buscas?', 'Revisa tu solicitud']
export function Flow({call, back, example,lines}: {call:Service; back:()=>void; example?:Data;lines?:{codigo:string;nombre:string}[]}) {
  const [step, go] = useState(0)
  const [editing, edit] = useState(false)
  const [data, update] = useState<Data>(() => Object.fromEntries(groups.flat().map(k=>[k,''])) as Data)
  const [errors, report] = useState<Partial<Data>>({})
  const [busy, wait] = useState(false)
  const [failed, fail] = useState(false)
  const [id, confirm] = useState('')
  const [chosen, choose] = useState<Plan>()
  const title = useRef<HTMLHeadingElement>(null)
  const view = useRef<HTMLElement>(null)
  useEffect(()=>{
    if(view.current) view.current.scrollTop=0
    title.current?.focus()
  }, [step,id,chosen])
  async function next() {
    if (busy) return
    const fields: readonly Key[] = groups[step] ?? groups.flat()
    const bad = fields.filter(k=>error(k,data[k]))
    if (bad.length) {
      report(Object.fromEntries(bad.map(k=>[k,error(k,data[k])])))
      return
    }
    if (step < 3) { go(editing ? 3 : step+1); edit(false); return }
    wait(true); fail(false)
    try {
      const clean = Object.fromEntries(groups.flat().map(k=>[k,data[k].trim()])) as Data
      const response = await call<Validation>('validar', {...clean,
        monto:Number(clean.monto.replace(',','.')), plazo:Number(clean.plazo),
        ingresosMensuales:Number(clean.ingresosMensuales.replace(',','.'))})
      const problems = response.errores
      const group = groups.findIndex(keys=>keys.some(k=>problems?.[k]))
      if (group >= 0) { report(problems!); edit(true); go(group) }
      else if (response.idSolicitud && !Object.keys(problems ?? {}).length) confirm(response.idSolicitud)
      else fail(true)
    } catch { fail(true) } finally { wait(false) }
  }
  return <article className="flow" ref={view}>
    {example && <small className="demo">Demo · Datos, resultados y citas ficticios</small>}
    <button className="secondary" disabled={busy} onClick={back}>← Volver al chat</button>
    {chosen ? <Result id={id} plan={chosen} call={call} back={()=>choose(undefined)}/>
      : id ? <Compare call={call} id={id} edit={()=>confirm('')} select={choose}/> : <>
      <small>Paso {step+1} de 4</small>
      <h2 ref={title} tabIndex={-1}>{titles[step]}</h2>
      {example && step===0 && <button className="secondary" onClick={()=>{update(example);report({})}}>Usar datos ficticios</button>}
      <form autoComplete="off" onSubmit={e=>{e.preventDefault();void next()}}>
        {step < 3 ? groups[step].map(k=>{
          const props = {value:data[k], 'aria-invalid':!!errors[k], 'aria-describedby':k+'-error',
            onChange:(e:React.ChangeEvent<HTMLInputElement|HTMLSelectElement>)=>{
              const value = e.target.value
              update({...data,[k]:value});report({...errors,[k]:error(k,value)})
            }}
          return <label key={k}>{labels[k]}
            {k==='linea' ? <select {...props}><option value="">Elige una línea</option>
              {lines ? lines.map(l=><option key={l.codigo} value={l.codigo}>{l.nombre}</option>) :
                <><option>Consumo</option><option>Microcrédito</option></>}</select> :
              <input {...props} maxLength={120} inputMode={['cedula','telefono','plazo'].includes(k)?'numeric':
                ['monto','ingresosMensuales'].includes(k)?'decimal':k==='correo'?'email':'text'}/>}
            <small id={k+'-error'} aria-live="polite">{errors[k]}</small>
          </label>
        }) : groups.map((keys,i)=><div className="card" key={i}>
          {keys.map(k=><div key={k}><small>{labels[k]}</small>
            {k==='linea' ? lines?.find(l=>l.codigo===data[k])?.nombre ?? data[k] : data[k]}
          </div>)}
          <button type="button" disabled={busy} className="secondary" onClick={()=>{edit(true); go(i); fail(false)}}>Editar {['contacto','actividad e ingresos','crédito'][i]}</button>
        </div>)}
        {failed && <div role="alert">No se pudo validar. Vuelve a intentarlo.</div>}
        <button disabled={busy}>{busy?'Validando…':step===3?'Confirmar datos':editing?'Guardar cambios':'Continuar'}</button>
        {step>0 && !editing && <button type="button" disabled={busy} className="secondary" onClick={()=>go(step-1)}>Anterior</button>}
      </form>
    </>}
  </article>
}
