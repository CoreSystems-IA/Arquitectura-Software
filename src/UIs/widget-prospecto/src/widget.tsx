import { useEffect, useRef, useState } from 'react'
import { createRoot, type Root } from 'react-dom/client'
import { LiveChat } from './LiveChat'
import { session, type Message } from './chat'
import css from './widget.css?inline'
import { basic, options, advisor } from './menu'
import { Flow, type Service } from './Flow'
import type { Data } from './fields'

function Chat({send, initial, notice, version, service, example}: {
  service?:Service; example?:Data
  send: ReturnType<typeof session>; initial:boolean; notice:string; version:string
}) {
  const [mode, change] = useState<'notice'|'basic'|'accepted'>('notice')
  const [info, explain] = useState('')
  const accepted = mode === 'accepted'
  const [flow, start] = useState(false)
  const [started,remember] = useState(false)
  const [open, show] = useState(initial)
  const [log, setLog] = useState<{mine:boolean,text:string}[]>([])
  const [draft, edit] = useState('')
  const [status, set] = useState('')
  const [retry, save] = useState<Message>()
  const locked = !!status || !!retry
  const box = useRef<HTMLDivElement>(null)
  const field = useRef<HTMLInputElement>(null)
  const launcher = useRef<HTMLButtonElement>(null)
  useEffect(() => {
    if (box.current) box.current.scrollTop = box.current.scrollHeight
    if (open && !status) field.current?.focus()
  }, [open, status, log, mode, info, retry, flow])
  function close() {
    show(false)
    requestAnimationFrame(() => launcher.current?.focus())
  }
  async function submit(message: Message) {
    if (status || !message.texto || (!accepted && !message.avisoAceptado)) return
    if (!retry && !message.avisoAceptado) setLog(rows => [...rows,{mine:true,text:message.texto}])
    explain('')
    save(undefined)
    set('Enviando…')
    try {
      const text = await send(message, () => set('Esperando respuesta…'))
      if (message.avisoAceptado) change('accepted')
      setLog(rows => [...rows,{mine:false,text}])
    } catch {
      save(message)
    } finally { set('') }
  }
  function choose(texto:string) {
    if (!accepted) {
      explain('Para transferir la conversación a un asesor, primero debes aceptar el aviso de privacidad.')
      return
    }
    void submit({texto,idExterno:crypto.randomUUID()})
  }
  return <><button hidden={open} ref={launcher} onClick={() => show(true)}>Abrir chat con July</button>
  <section hidden={!open} aria-label="Chat con July" onKeyDown={e => e.key === 'Escape' && close()}>
    <header><b>J</b><div>July<small>Asistente virtual</small></div>
      <button aria-label="Cerrar chat" onClick={close}>×</button></header>
    {started && service && <div hidden={!flow} className="workspace">
      <Flow call={service} example={example} back={()=>start(false)}/>
    </div>}
    {!flow && <>
    <div ref={box} role="log" aria-label="Conversación">
      <p>¡Hola! Soy July, tu asistente virtual de la Cooperativa Padre Julián Lorente.</p>
      {mode === 'notice' && <div className="notice">
        <strong>Tu privacidad</strong>
        <div>Para atender tu consulta personalizada necesitamos tu permiso para tratar los datos que compartas en el chat.</div>
        {notice && version ? <>
          <a target="_blank" rel="noopener noreferrer" href={notice}>Leer el aviso completo ↗</a>
          <button disabled={locked} onClick={() => submit({texto:'Acepto el aviso de privacidad', avisoAceptado:version, idExterno:crypto.randomUUID()})}>Acepto el aviso de privacidad</button>
        </> : <small>Aviso no disponible. Puedes consultar información general.</small>}
        <button className="secondary" disabled={!!status} onClick={() => {
          save(undefined); explain(''); change('basic')
        }}>Continuar sin aceptar</button>
      </div>}
      {mode === 'basic' && <>
        <p>Sin consentimiento solo puedo darte información general.</p>
        <div className="choices">
          {Object.entries(basic).map(([label,answer]) =>
            <button key={label} onClick={() => explain(answer)}>{label}</button>)}
          <button onClick={() => { explain(''); change('notice') }}>Revisar aviso de privacidad</button>
        </div>
      </>}
      {info && <p>{info}</p>}
      {log.map(({mine,text},i) => <p key={i} className={mine?'mine':''} aria-label={(mine?'Tú: ':'July: ')+text}>{text}</p>)}
      <small role="status">{status}</small>
      {retry && <div role="alert">No se pudo confirmar el envío. <button onClick={() => submit(retry)}>Reintentar</button></div>}
    </div>
    <nav aria-label="Respuestas rápidas" className="choices">
      {accepted && options.map(label => <button key={label} disabled={locked} onClick={() => {
        if(service && label!==options[0]) {remember(true);start(true)}
        else choose(label)
      }}>{label}</button>)}
      <button disabled={locked} onClick={() => choose(advisor)}>{advisor}</button>
    </nav>
    {accepted && <form onSubmit={e => {e.preventDefault(); choose(draft.trim()); edit('')}}>
      <input ref={field} aria-label="Mensaje" placeholder="Escribe un mensaje…" value={draft} maxLength={1000}
        onChange={e => edit(e.target.value)} disabled={!!status || !!retry}/>
      <button aria-label="Enviar mensaje" disabled={!draft.trim() || !!status || !!retry}>↑</button>
    </form>}
    </>}
  </section></>
}

class JulyChat extends HTMLElement {
  private root?: Root
  send?: ReturnType<typeof session>
  service?: Service
  example?: Data
  connectedCallback() {
    this.root = createRoot(this.shadowRoot ?? this.attachShadow({mode:'open'}))
    const send = this.send
    const url = URL.parse(this.getAttribute('aviso') || 'about:blank', document.baseURI)
    const notice = url && (url.protocol === 'https:' || (url.protocol === 'http:' && url.origin === location.origin)) ? url.href : ''
    const initial = this.hasAttribute('open')
    this.root.render(<><style>{css}</style>{send ?
      <Chat service={this.service} example={this.example} initial={initial} send={send}
        notice={notice} version={this.getAttribute('version-aviso')?.trim() ?? ''}/> :
      <LiveChat gateway={this.getAttribute('gateway') ?? ''} notice={notice} initial={initial}
        creditPath={location.hostname==='127.0.0.1' && this.getAttribute('flujo-credito')==='/prueba-credito'
          && this.getAttribute('gateway')===location.origin+'/gateway' ? '/prueba-credito' : ''}/>}</>)
  }
  disconnectedCallback() { this.root?.unmount() }
}
if (!customElements.get('july-chat')) customElements.define('july-chat', JulyChat)
