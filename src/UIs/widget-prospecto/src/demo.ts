import './widget'
import { session } from './chat'

// Transporte local exclusivo de la página de prueba.
const token = crypto.randomUUID()
const mock: typeof fetch = async (url, options) => {
  await new Promise(resolve => setTimeout(resolve, 600))
  if (String(url).endsWith('/sesiones')) return Response.json({ token })
  if (new Headers(options?.headers).get('Authorization') !== 'Bearer ' + token)
    return new Response(null, { status: 401 })
  const failure = document.querySelector<HTMLInputElement>('#fail')!
  if (failure.checked) {
    failure.checked = false
    return new Response(null, { status: 503 })
  }
  return Response.json({ respuesta: 'Recibí tu mensaje. Esta es una prueba local del chat. Todavía no hay un asesor conectado.' })
}
const chat = document.createElement('july-chat')
Object.assign(chat, { send: session('https://demo.invalid', mock) })
chat.setAttribute('open', '')
document.body.append(chat)
