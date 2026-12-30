import {HubConnectionBuilder, HttpTransportType, LogLevel} from '@microsoft/signalr'

export function segment(value:string){
  if(!value || !value.trim() || ['.','..'].includes(value) || /[\\/]/.test(value)) throw Error('Identificador inválido.')
  return encodeURIComponent(value)
}

export function chooseRole(claim:unknown,known:string[]){
  const roles=Array.isArray(claim)?claim:[claim]
  const role=roles.find(r=>typeof r==='string' && known.includes(r))
  if(!role) throw Error('La cuenta no tiene un rol del panel.')
  return role as string
}

export function canRemind(status:string,appointment:string,local:string,now=Date.now()){
  const time=Date.parse(local+'-05:00')
  return ['RESERVADA','REPROGRAMADA'].includes(status) && time>now && time<Date.parse(appointment)
}

export function client(base:string,token:()=>string,expired:()=>void){
  const url=new URL(base)
  if((url.protocol!=='https:' && !(url.protocol==='http:' && url.hostname==='127.0.0.1')) ||
    url.username || url.password || url.search || url.hash) throw Error('Gateway no válido.')
  const prefix=url.href.replace(/\/+$/,'')+'/v1/panel/'
  async function call(path:string,method='GET',body?:object){
    if(!token() || !path || path.startsWith('/') || !new URL(path,prefix).href.startsWith(prefix)) throw Error('Solicitud inválida.')
    const res=await fetch(prefix+path,{method,redirect:'error',credentials:'omit',cache:'no-store',
      signal:AbortSignal.timeout(20000),headers:{Authorization:'Bearer '+token(),...(body?{'Content-Type':'application/json'}:{})},
      body:body?JSON.stringify(body):undefined}).catch(()=>{
        throw Error(method==='GET'?'No se pudo consultar el panel.':'No se confirmó la operación. Actualiza antes de reintentar.')
      })
    if(res.status===401){expired();throw Error('Sesión vencida. Vuelve a ingresar.')}
    if(res.status===403) throw Error('Sin permiso para esta operación.')
    const text=await res.text()
    const data=text && res.headers.get('content-type')?.includes('json')?JSON.parse(text):null
    if(!res.ok) throw Error(data?.detail || data?.title || 'Error del servicio ('+res.status+').')
    if(method==='GET' && data===null) throw Error('Respuesta del panel inválida.')
    return data
  }
  function connect(change:()=>void,status:(s:string)=>void){
    const hub=new HubConnectionBuilder().withUrl(prefix+'tiempo-real',{
      accessTokenFactory:token,transport:HttpTransportType.WebSockets,skipNegotiation:true,withCredentials:false
    }).configureLogging(LogLevel.None).withAutomaticReconnect().build()
    hub.on('cambio',change)
    hub.onreconnecting(()=>status('Reconectando…'))
    hub.onreconnected(()=>{status('En vivo');change()})
    hub.onclose(()=>status('Sin conexión en vivo. Usa Actualizar.'))
    return hub
  }
  async function dashboard(){
    const [counts,box,deliveries]=await Promise.all([call('embudo'),call('leads'),call('entregas')])
    const waiting=box.leads.filter((l:any)=>l.asignacion?.estado==='ASIGNADO')
    const failures=deliveries.filter((d:any)=>d.estado==='FALLIDO')
    return {counts,waiting,failures,faltan:box.faltan}
  }
  function agenda(code:string,day:string){
    const start=new Date(day+'T00:00:00-05:00')
    const end=new Date(start.getTime()+7*86400000-1)
    return call('citas?'+new URLSearchParams({agencia:code,desde:start.toISOString(),hasta:end.toISOString()}))
  }
  function change(action:string,id:string,text=''){
    const key=segment(id)
    switch(action){
      case 'accept':return call('asignaciones/'+key+'/aceptacion','POST')
      case 'take':return call('conversaciones/'+key+'/aceptacion','POST')
      case 'reply':return call('conversaciones/'+key+'/mensajes','POST',{idMensaje:crypto.randomUUID(),contenido:text.trim()})
      case 'remind':return call('citas/'+key+'/recordatorio','PUT',{fecha:new Date(text+'-05:00').toISOString()})
      case 'attend':return call('citas/'+key+'/atencion','POST')
      case 'readNotice':return call('avisos/'+key+'/lectura','POST')
      case 'document':return call('solicitudes/'+key+'/documentos','POST',{documento:text.trim()})
      case 'submit':return call('solicitudes/'+key+'/resolucion/envio','POST')
      case 'lost':return call('leads/'+key+'/cierre','POST',{estado:'PERDIDO',motivo:text.trim()})
      case 'funded':return call('leads/'+key+'/cierre','POST',{estado:'DESEMBOLSADO'})
      case 'retry':return call('entregas/'+key+'/reintento','POST')
      case 'propose':return call('parametros','POST',{idParametro:crypto.randomUUID(),clave:id,valor:text.trim()})
      case 'approve':return call('parametros/'+key+'/aprobacion','POST')
      case 'reject':return call('parametros/'+key+'/rechazo','POST')
      default:throw Error('Operación desconocida.')
    }
  }
  return {call,connect,change,dashboard,agenda}
}
