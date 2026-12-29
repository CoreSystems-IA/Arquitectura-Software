// Contrato MS-01 (SCRUM-9). El gateway gestiona el JWT interno.
export type Delivery = {
  idMensaje: string
  contenido: string
  opciones: string[]
  tipo: string | number
  adjuntos: string[]
}
export type State = 'connecting' | 'online' | 'offline' | 'expired'
export type Outgoing = { idExterno: string; contenido: string }

export function gatewayBase(raw: string) {
  const url = new URL(raw)
  const local = ['localhost','127.0.0.1','[::1]'].includes(url.hostname)
  if ((url.protocol !== 'https:' && !(local && url.protocol === 'http:')) ||
      url.username || url.password || url.search || url.hash) throw Error('Gateway no válido')
  return url.origin + url.pathname.replace(/\/+$/, '') + '/v1/canales/web'
}

export function originPage(raw: string) {
  const url = new URL(raw)
  // No transmitir fragmentos ni parámetros arbitrarios de la página anfitriona.
  url.hash = ''
  url.username = url.password = ''
  url.search = ''
  return url.href.length <= 2048 ? url.href : url.origin + '/'
}

function strings(value: unknown): value is string[] {
  return Array.isArray(value) && value.every(item => typeof item === 'string')
}

export class WebChannel {
  private readonly base: string
  private token = ''
  private socket?: WebSocket
  private cursor?: string
  private seen = new Set<string>()
  private stopped = false
  private attempts = 0
  private timer?: ReturnType<typeof setTimeout>
  private controller = new AbortController()
  private state: (state: State) => void
  private receive: (message: Delivery) => void

  constructor(gateway: string, state: (value: State) => void, receive: (message: Delivery) => void) {
    this.base = gatewayBase(gateway)
    this.state = state
    this.receive = receive
  }

  private post(path: string, body: object) {
    return fetch(this.base + path, {
      method: 'POST', redirect: 'error', credentials: 'omit', referrerPolicy: 'no-referrer',
      signal: AbortSignal.any([this.controller.signal, AbortSignal.timeout(15000)]),
      headers: {'Content-Type':'application/json', ...(this.token ? {'X-Token-Sesion':this.token} : {})},
      body: JSON.stringify(body)
    })
  }

  async open(page: string) {
    if (this.stopped || this.socket) return
    this.state('connecting')
    try {
      if (!this.token) {
        const res = await this.post('/sesiones', {paginaOrigen:originPage(page)})
        if (res.status !== 200) throw Error()
        const { tokenSesion } = await res.json()
        if (this.stopped) return
        if (typeof tokenSesion !== 'string' || !/^[\w-]{43}$/.test(tokenSesion)) throw Error()
        this.token = tokenSesion
      }
      this.connect()
    } catch {
      if (!this.stopped) this.state('offline')
    }
  }

  private connect() {
    if (this.stopped) return
    this.state('connecting')
    const socket = new WebSocket(this.base.replace(/^http/, 'ws') + '/conexion')
    this.socket = socket
    const deadline = setTimeout(() => socket.close(), 12000)
    socket.onopen = () => {
      clearTimeout(deadline)
      if (this.stopped) return
      socket.send(JSON.stringify({tokenSesion:this.token, desde:this.cursor}))
      this.state('online')
    }
    socket.onmessage = event => {
      if (this.stopped || typeof event.data !== 'string') return
      try {
        const {id, mensaje:m} = JSON.parse(event.data)
        if (typeof id !== 'string' || !/^\d{1,19}(-\d{1,19})?$/.test(id) ||
            typeof m?.idMensaje !== 'string' || !m.idMensaje ||
            typeof m.contenido !== 'string' || !strings(m.opciones) || !strings(m.adjuntos)) return
        if (this.cursor) {
          const [a,b=0n] = this.cursor.split('-').map(BigInt)
          const [x,y=0n] = id.split('-').map(BigInt)
          if (x<a || (x===a && y<=b)) return
        }
        this.cursor = id
        this.attempts = 0
        if (this.seen.has(m.idMensaje)) return
        this.seen.add(m.idMensaje)
        if (this.seen.size > 400) this.seen.delete(this.seen.values().next().value!)
        this.receive(m)
      } catch { /* Una trama inválida no debe interrumpir las entregas posteriores. */ }
    }
    socket.onclose = event => {
      clearTimeout(deadline)
      this.socket = undefined
      if (this.stopped) return
      if (event.code === 1008) return this.expire()
      if (this.attempts >= 4) {
        this.attempts = 0
        this.state('offline')
        return
      }
      this.state('connecting')
      this.timer = setTimeout(() => {
        try { this.connect() } catch { this.state('offline') }
      }, 500 * 2 ** this.attempts++)
    }
  }

  async send(message: Outgoing) {
    if (this.socket?.readyState !== WebSocket.OPEN || !this.token ||
        !message.contenido.trim() || message.contenido.length > 4096 ||
        !message.idExterno || message.idExterno.length > 63) throw Error('Envío no disponible')
    const res = await this.post('/mensajes', {idExterno:message.idExterno,contenido:message.contenido})
    if (res.status === 401 || res.status === 403) this.expire()
    if (res.status !== 202) throw Error('Envío no confirmado')
  }

  async credit<T>(path:string, operacion:string, datos:object):Promise<T> {
    if (!/^\/[a-zA-Z0-9_-]+(?:\/[a-zA-Z0-9_-]+)*$/.test(path) ||
        !this.token || this.stopped || this.socket?.readyState!==WebSocket.OPEN) throw Error('Sin conexión')
    const response=await this.post(path,{operacion,datos})
    if(response.status===401 || response.status===403) this.expire()
    if(!response.ok) throw Error('No se confirmó la operación.')
    return response.json()
  }

  private expire() {
    this.close()
    this.state('expired')
  }

  close() {
    this.stopped = true
    this.controller.abort()
    clearTimeout(this.timer)
    this.socket?.close()
    this.token = ''
    this.seen.clear()
  }
}
