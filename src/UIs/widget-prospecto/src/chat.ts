export type Message = { idExterno: string; texto: string; avisoAceptado?: string }
export function session(base: string, request = fetch) {
  let token = ''
  async function post(path: string, body: object, auth = '') {
    const url = new URL(base.replace(/\/$/, '') + path)
    if (url.protocol !== 'https:' && !['localhost','127.0.0.1'].includes(url.hostname)) throw Error()
    const res = await request(url, {
      method: 'POST', signal: AbortSignal.timeout(20000), redirect: 'error',
      headers: { 'Content-Type': 'application/json', ...(auth ? { Authorization: 'Bearer ' + auth } : {}) },
      body: JSON.stringify(body)
    })
    if (res.status === 401) token = ''
    if (!res.ok) throw Error()
    return res.json()
  }
  return async (message: Message, waiting: () => void) => {
    if (!token) {
      const data = await post('/sesiones', { canal: 'WEB' })
      if (typeof data.token !== 'string' || !data.token.trim()) throw Error()
      token = data.token
    }
    const result = post('/mensajes', message, token)
    waiting()
    const { respuesta, avisoRegistrado } = await result
    if (message.avisoAceptado && avisoRegistrado !== message.avisoAceptado) throw Error()
    if (typeof respuesta !== 'string' || !respuesta.trim()) throw Error()
    return respuesta
  }
}
