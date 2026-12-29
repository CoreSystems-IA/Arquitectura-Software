// Servidor de contrato local. Sin credenciales ni llamadas a la cooperativa.
import {createServer} from 'node:http'
import {randomBytes,randomUUID} from 'node:crypto'
import {readFile} from 'node:fs/promises'
import {WebSocketServer} from 'ws'
import {creditFixture} from './credit-fixture.mjs'

export async function fixture(port=0) {
  const sessions=new Map()
  const events=[]
  const prefix='/gateway/v1/canales/web'
  const server=createServer(async(req,res)=>{
    const respond=(status,data)=>{
      res.writeHead(status,{'content-type':'application/json'})
      res.end(JSON.stringify(data))
    }
    if(req.method==='GET'){
      if(req.url==='/july.js' || req.url==='/privacidad.html'){
        try{
          const file=await readFile(req.url==='/july.js'?'dist/july.js':'privacidad.html')
          res.setHeader('Content-Type',req.url.endsWith('js')?'text/javascript':'text/html;charset=utf-8')
          return res.end(file)
        }catch{return respond(404,{})}
      }
      res.setHeader('Content-Type','text/html;charset=utf-8')
      return res.end(`<!doctype html><html lang="es"><meta name="viewport" content="width=device-width,initial-scale=1">
        <title>July · Prueba de contrato</title><body style="font:18px system-ui;background:#f3f7f6;color:#064a41;padding:5vw">
        <h1>July · Prueba local</h1><p>Canal HTTP y WebSocket de prueba. Usa solo mensajes ficticios.</p>
        <p>Flujo de crédito propuesto · Prueba con datos ficticios. No se generan citas reales.</p>
        <july-chat open gateway="${origin}/gateway" aviso="/privacidad.html" flujo-credito="/prueba-credito"></july-chat>
        <script src="/july.js"></script></body></html>`)
    }
    let body=''
    for await (const part of req) body+=part
    let data
    try{data=JSON.parse(body)}catch{return respond(400,{})}
    if(req.url===prefix+'/prueba-credito'){
      const session=sessions.get(req.headers['x-token-sesion'])
      if(!session?.accepted) return respond(403,{})
      try{return respond(200,creditFixture(session,data))}
      catch{return respond(409,{})}
    }
    events.push({url:req.url,data})
    if(req.url===prefix+'/sesiones' && data.paginaOrigen){
      const tokenSesion=randomBytes(32).toString('base64url')
      sessions.set(tokenSesion,{rows:[],ids:new Set()})
      return respond(200,{tokenSesion})
    }
    const s=sessions.get(req.headers['x-token-sesion'])
    if(!s || data.contenido==='expirar') return respond(401,{})
    if(req.url!==prefix+'/mensajes'||!data.idExterno||!data.contenido) return respond(400,{})
    if(data.contenido==='fallar' && !s.failed){s.failed=true;return respond(503,{})}
    respond(202)
    if(s.ids.has(data.idExterno))return
    s.ids.add(data.idExterno)
    if(data.contenido==='Acepto') s.accepted=true
    if(data.contenido==='No acepto') s.accepted=false
    const [contenido,opciones]=({
      'Hola':['Prueba local. ¿Aceptas el aviso de privacidad?',['Acepto','No acepto']],
      'No acepto':['Solo información general.',['Acepto']],
      'Acepto':['Selecciona una opción.',['Consultar requisitos','Hablar con un asesor']],
      'Hablar con un asesor':['Solicitud de asesor simulada.',['Volver al menú']]
    })[data.contenido]??['Mensaje de prueba recibido.',[]]
    const id=String(s.rows.length+1)+'-0'
    const row={id,mensaje:{idMensaje:randomUUID(),tipo:'TEXTO',contenido,opciones,adjuntos:[]}}
    s.rows.push(row)
    if(data.contenido==='cortar') return s.socket?.close(1011)
    if(s.socket?.readyState===1){
      s.socket.send(JSON.stringify(row))
      s.socket.send(JSON.stringify(row))
    }
  })
  const sockets=new WebSocketServer({server,path:prefix+'/conexion'})
  sockets.on('connection',(socket,req)=>{
    socket.on('message',raw=>{
      const hello=JSON.parse(raw.toString())
      const s=sessions.get(hello.tokenSesion)
      if(!s || s.socket===socket) return socket.close(1008)
      events.push({url:req.url,desde:hello.desde})
      s.socket=socket
      const offset=s.rows.findIndex(row=>row.id===hello.desde)+1
      for(const row of s.rows.slice(offset)) socket.send(JSON.stringify(row))
    })
  })
  await new Promise((resolve,reject)=>server.once('error',reject).listen(port,'127.0.0.1',resolve))
  const origin='http://127.0.0.1:'+server.address().port
  return {origin,events,sessions,close(){
    for(const client of sockets.clients) client.terminate()
    sockets.close();server.close();server.closeAllConnections()
  }}
}
if(import.meta.main) console.log((await fixture(5186)).origin)
