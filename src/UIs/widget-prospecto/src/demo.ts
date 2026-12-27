import './widget'
import { answers } from './menu'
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
  const { texto, avisoAceptado } = JSON.parse(String(options?.body))
  if (avisoAceptado) return Response.json({ avisoRegistrado: avisoAceptado, respuesta: '¿Qué quieres hacer hoy?' })
  return Response.json({ respuesta: Object.hasOwn(answers, texto) ? answers[texto] : 'Recibí tu mensaje. Esta es una respuesta simulada.' })
}
const chat = document.createElement('july-chat')
Object.assign(chat, { send: session('https://demo.invalid', mock) })
chat.setAttribute('open', '')
chat.setAttribute('aviso', '/privacidad.html')
chat.setAttribute('version-aviso', 'demo-1')
document.body.append(chat)
