// Solo para pruebas locales. La aplicación desplegable no incluye este servidor.
import { createServer } from 'node:http'
import { readFile } from 'node:fs/promises'
import { randomUUID } from 'node:crypto'
import { names, allowed } from './src/access.ts'
import { configure } from './config.mjs'
import { dashboard } from './dashboard.mjs'
import { inbox, manage, agenda, leads, update } from './leads.mjs'
const sessions = new Map()
const origin = 'http://127.0.0.1:4218'
export function execute(user,page,action,data){
  if(!user || !allowed(user.role,page)) throw Error('Acceso denegado')
  if(page==='Bandeja' && action==='read') return inbox(user)
  if(page==='Bandeja') return manage(user,action,data)
  if(page==='Agenda'){
    if(action==='read') return agenda()
    const lead=leads.find(l=>l.id===data.id && l.stage!=='Cerrado')
    if(!lead || !['confirm','reschedule'].includes(action)) throw Error('Cita no disponible.')
    update(lead,action,data)
    return agenda()
  }
  if(page==='Tablero') return dashboard(action,data)
  return configure(user,page,action,data)
}
export const server = createServer(async(req,res)=>{
  const path=req.url
  const send=(status,value)=>{
    res.writeHead(status,{'Content-Type':'application/json','Cache-Control':'no-store'})
    res.end(JSON.stringify(value))
  }
  try {
    if(req.headers.host!==new URL(origin).host) return send(403,{})
    if(path==='/runtime.json') return send(200,{demo:true})
    if(path==='/bff'){
      if(req.method!=='POST' || req.headers.origin!==origin || req.headers['content-type']!=='application/json') return send(403,{})
      let body=''
      for await(const chunk of req){ body+=chunk; if(body.length>16000) throw Error('Petición demasiado grande') }
      const {page,action,data}=JSON.parse(body)
      const key=req.headers.authorization?.replace(/^Bearer /,'')
      if(action==='demo' && Object.hasOwn(names,data.role)){
        const token=randomUUID()
        sessions.set(token,{role:data.role,id:data.role+'-demo',expires:Date.now()+1800000})
        return send(200,{token})
      }
      const user=sessions.get(key)
      if(!user || user.expires<Date.now()) return send(401,{})
      if(action==='logout'){sessions.delete(key);return send(200,{})}
      if(action==='session') return send(200,{role:user.role,name:names[user.role]})
      if(!allowed(user.role,page)) return send(403,{})
      return send(200,execute(user,page,action,data))
    }
    const asset=path==='/'?'index.html':path.slice(1)
    if(!/^(index\.html|[\w-]+\.(js|css))$/.test(asset)) return send(404,{})
    const file=await readFile('dist/panel/browser/'+asset)
    res.setHeader('Content-Type',asset.endsWith('js')?'text/javascript':asset.endsWith('css')?'text/css':'text/html')
    res.end(file)
  }catch(e){send(400,{error:e.message})}
})
if(import.meta.main) server.listen(4218,'127.0.0.1',()=>console.log(origin))
