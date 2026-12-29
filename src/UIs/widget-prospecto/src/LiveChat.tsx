import { useEffect, useRef, useState } from 'react'
import { WebChannel, type Delivery, type Outgoing, type State } from './channel'

import { Flow } from './Flow'
import { Answer } from './Answer'
import { mask } from './answers'
import { creditFlow } from './credit'
type Props = { gateway:string; notice:string; initial:boolean; creditPath:string }
const accept = 'Acepto'
const reject = 'No acepto'

export function LiveChat({gateway, notice, initial,creditPath}:Props) {
  const [flow,configure]=useState<Awaited<ReturnType<typeof creditFlow>>>()
  const [visible,display]=useState(false)
  const [loading,load]=useState(false)
  const [failed,fail]=useState(false)
  const [open, show] = useState(initial)
  const [state, setState] = useState<State>('offline')
  const [rows, log] = useState<{mine:boolean;text:string}[]>([])
  const [choices, options] = useState<string[]>([])
  const [draft, edit] = useState('')
  const [started, start] = useState(false)
  const [accepted, consent] = useState(false)
  const [busy, sending] = useState(false)
  const [retry, save] = useState<Outgoing>()
  const [waiting, wait] = useState(false)
  const [slow, delayed] = useState(false)
  const channel = useRef<WebChannel | null>(null)
  const pending = useRef('')
  const box = useRef<HTMLDivElement>(null)
  const launcher = useRef<HTMLButtonElement>(null)
  const generation=useRef(0)
  function clearFlow(){
    generation.current++
    configure(undefined);display(false);load(false);fail(false)
  }
  async function begin(){
    const current=channel.current
    if(!current || !accepted || locked || loading) return
    if(flow){display(true);return}
    const seq=++generation.current
    load(true);fail(false)
    try{
      const result=await creditFlow((op,data)=>current.credit(creditPath,op,data))
      if(seq===generation.current){configure(result);display(true)}
    }catch{if(seq===generation.current)fail(true)}
    finally{if(seq===generation.current)load(false)}
  }
  const locked = busy || !!retry || state !== 'online' || (waiting && !slow)
  const asking = choices.includes(accept)
  useEffect(()=>()=>channel.current?.close(),[])
  useEffect(()=>{
    if (box.current) box.current.scrollTop=box.current.scrollHeight
  },[rows,open,state,retry,slow])
  useEffect(()=>{
    if (!waiting) return
    const timer=setTimeout(()=>delayed(true),20000)
    return ()=>clearTimeout(timer)
  },[waiting])

  function receive(m:Delivery) {
    wait(false)
    delayed(false)
    // El 202 solo confirma la cola. El menú básico vuelve a incluir «Acepto».
    if (m.opciones.includes(accept)) {consent(false);clearFlow()}
    else if (pending.current===accept && m.opciones.length) consent(true)
    if (m.opciones.length) pending.current=''
    options(m.opciones)
    log(old=>[...old,{mine:false,text:mask(m.contenido)}])
  }
  function connect() {
    if (state==='expired' || slow) {
      channel.current?.close()
      channel.current=null
      pending.current=''
      log([]); start(false); consent(false); options([]); edit(''); save(undefined)
      wait(false); delayed(false)
    }
    try {
      channel.current ??= new WebChannel(gateway,value=>{
        if(value==='expired'){
          channel.current=null
          clearFlow();consent(false);edit('');options([]);log([]);save(undefined);wait(false)
        }
        setState(value)
      },receive)
      void channel.current.open(location.href)
    } catch { setState('offline') }
  }
  async function send(text:string, previous?:Outgoing) {
    if (busy || (waiting && !slow) || state!=='online' || !text || !channel.current) return
    const active=channel.current
    const message=previous ?? {idExterno:crypto.randomUUID(),contenido:text}
    sending(true); save(undefined); delayed(false); wait(true)
    if (!previous) {
      start(true)
      log(old=>[...old,{mine:true,text:mask(text)}])
      edit('')
    }
    if (text===accept || text===reject) {
      pending.current=text
      consent(false)
    }
    options([])
    try { await active.send(message) }
    catch { if(channel.current===active) save(message); wait(false) }
    finally { sending(false) }
  }
  function close() {
    show(false)
    requestAnimationFrame(()=>launcher.current?.focus())
  }
  return <><button hidden={open} ref={launcher} onClick={()=>show(true)}>Abrir chat con July</button>
  <section hidden={!open} aria-label="Chat con July" onKeyDown={e=>e.key==='Escape' && close()}>
    <header><b>J</b><div>July<small>Asistente virtual</small></div>
      <button aria-label="Cerrar chat" onClick={close}>×</button></header>
    {flow && accepted && <div className="workspace" hidden={!visible || state!=='online'}>
      <Flow call={flow.call} lines={flow.lines} back={()=>display(false)}/>
    </div>}
    {(!visible || state!=='online') && <>
    <div ref={box} role="log" aria-label="Conversación">
      {!started && <p>Inicia una conversación para consultar el aviso de privacidad de la cooperativa.</p>}
      {rows.map((r,i)=>r.mine?<p className="mine" key={i}>{r.text}</p>:<Answer text={r.text} key={i}/>)}
      {state==='offline' && <>
        {channel.current && <p role="alert">No se pudo conectar con July.</p>}
        <button onClick={connect}>{channel.current?'Reconectar':'Conectar con July'}</button>
      </>}
      {state==='expired' && <div role="alert">Sesión no válida. Los mensajes pendientes no se reenviarán.
        <button onClick={connect}>Iniciar otra sesión</button></div>}
      <small role="status">{state==='connecting'?'Conectando…':state!=='online'?'':busy?'Enviando…':
        waiting?(slow?'Mensaje enviado. La respuesta puede tardar.':'Esperando respuesta…'):''}</small>
      {slow && state==='online' && !accepted && <button onClick={connect}>Reiniciar sin reenviar</button>}
      {retry && state==='online' && <div role="alert">No se pudo confirmar el envío.
        <button onClick={()=>send(retry.contenido,retry)}>Reintentar</button></div>}
      {asking && (notice ? <a href={notice} target="_blank" rel="noopener noreferrer">Leer el aviso completo ↗</a>
        : <small>Falta el enlace al aviso. Puedes continuar sin aceptar.</small>)}
      {failed && <p role="alert">La solicitud aún no está disponible. Verifica el registro con July e inténtalo de nuevo.</p>}
    </div>
    <nav aria-label="Respuestas rápidas" className="choices">
      {accepted && creditPath && <button disabled={locked||loading||waiting} onClick={begin}>
        {loading?'Consultando…':flow?'Retomar solicitud':'Abrir solicitud de crédito'}</button>}
      {!started && state==='online' && <button disabled={locked} onClick={()=>send('Hola')}>Iniciar conversación</button>}
      {choices.map((label,i)=><button key={i} disabled={locked || (label===accept && !notice)}
        onClick={()=>send(label)}>{label}</button>)}
      {accepted && !choices.some(c=>/asesor/i.test(c)) &&
        <button disabled={locked} onClick={()=>send('Hablar con un asesor')}>Hablar con un asesor</button>}
    </nav>
    {accepted && <form onSubmit={e=>{e.preventDefault();void send(draft.trim())}}>
      <input aria-label="Mensaje" placeholder="Escribe un mensaje…" maxLength={4096} autoComplete="off" spellCheck={false}
        disabled={locked} value={draft} onChange={e=>edit(e.target.value)}/>
      <button aria-label="Enviar mensaje" disabled={locked || !draft.trim()}>↑</button>
    </form>}
    </>}
  </section></>
}
