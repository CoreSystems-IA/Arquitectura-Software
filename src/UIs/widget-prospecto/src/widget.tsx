import { useEffect, useRef, useState } from 'react'
import { createRoot, type Root } from 'react-dom/client'
import { session, type Message } from './chat'
import css from './widget.css?inline'

function Chat({send, initial}: {send: ReturnType<typeof session>, initial:boolean}) {
  const [open, show] = useState(initial)
  const [log, setLog] = useState<{mine:boolean,text:string}[]>([])
  const [draft, edit] = useState('')
  const [status, set] = useState('')
  const [retry, save] = useState<Message>()
  const box = useRef<HTMLDivElement>(null)
  const field = useRef<HTMLInputElement>(null)
  const launcher = useRef<HTMLButtonElement>(null)
  useEffect(() => {
    if (box.current) box.current.scrollTop = box.current.scrollHeight
    if (open && !status) field.current?.focus()
  }, [open, status, log])
  function close() {
    show(false)
    requestAnimationFrame(() => launcher.current?.focus())
  }
  async function submit(message: Message) {
    if (status || !message.texto) return
    if (!retry) setLog(rows => [...rows,{mine:true,text:message.texto}])
    edit('')
    save(undefined)
    set('Enviando…')
    try {
      const text = await send(message, () => set('Esperando respuesta…'))
      setLog(rows => [...rows,{mine:false,text}])
    } catch {
      save(message)
    } finally { set('') }
  }
  if (!open) return <button ref={launcher} onClick={() => show(true)}>Abrir chat con July</button>
  return <section aria-label="Chat con July" onKeyDown={e => e.key === 'Escape' && close()}>
    <header><b>J</b><div>July<small>Asistente virtual</small></div>
      <button aria-label="Cerrar chat" onClick={close}>×</button></header>
    <div ref={box} role="log" aria-label="Conversación">
      <p>¡Hola! Soy July. ¿En qué puedo ayudarte?</p>
      {log.map(({mine,text},i) => <p key={i} className={mine?'mine':''} aria-label={(mine?'Tú: ':'July: ')+text}>{text}</p>)}
      <small role="status">{status}</small>
      {retry && <div role="alert">No se pudo confirmar el envío. <button onClick={() => submit(retry)}>Reintentar</button></div>}
    </div>
    <form onSubmit={e => {e.preventDefault(); void submit({texto:draft.trim(),idExterno:crypto.randomUUID()})}}>
      <input ref={field} aria-label="Mensaje" placeholder="Escribe un mensaje…" value={draft} maxLength={1000}
        onChange={e => edit(e.target.value)} disabled={!!status || !!retry}/>
      <button aria-label="Enviar mensaje" disabled={!draft.trim() || !!status || !!retry}>↑</button>
    </form>
  </section>
}

class JulyChat extends HTMLElement {
  private root?: Root
  send?: ReturnType<typeof session>
  connectedCallback() {
    this.root = createRoot(this.shadowRoot ?? this.attachShadow({mode:'open'}))
    const send = this.send ?? session(this.getAttribute('gateway') ?? '')
    this.root.render(<><style>{css}</style><Chat initial={this.hasAttribute('open')} send={send}/></>)
  }
  disconnectedCallback() { this.root?.unmount() }
}
if (!customElements.get('july-chat')) customElements.define('july-chat', JulyChat)
