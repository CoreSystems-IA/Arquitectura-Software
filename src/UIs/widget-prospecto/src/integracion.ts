import './widget'
import {gatewayBase} from './channel'

const gateway = import.meta.env.VITE_JULY_GATEWAY
const notice = import.meta.env.VITE_JULY_AVISO
const state = document.querySelector('#state')!
if (gateway && notice) {
  try {
    const base = gatewayBase(gateway)
    const url = new URL(notice)
    if (url.protocol !== 'https:' || url.username || url.password) throw Error()
    const chat = document.createElement('july-chat')
    chat.setAttribute('gateway',gateway)
    chat.setAttribute('aviso',notice)
    if(import.meta.env.VITE_JULY_FLUJO) chat.setAttribute('flujo-credito',import.meta.env.VITE_JULY_FLUJO)
    chat.setAttribute('open','')
    document.body.append(chat)
    state.textContent = 'Destino configurado · ' + base
  } catch {
    state.textContent = 'Revisa las URL públicas del gateway y del aviso de privacidad.'
  }
}
