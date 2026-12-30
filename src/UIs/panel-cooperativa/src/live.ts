import {Component,Input,signal} from '@angular/core'
import {FormsModule} from '@angular/forms'
import {DatePipe,KeyValuePipe} from '@angular/common'
import {canRemind,client,segment} from './bff'

export const liveSections:Record<string,string[]>={
  ASESOR:['Bandeja','Conversaciones','Avisos'],JEFE_COMERCIAL:['Tablero','Enrutamiento','Prioridad'],AGENCIA:['Agenda','Avisos'],
  ADMINISTRADOR:['Guiones','Plantillas','Conocimiento'],PRODUCTOS_CREDITO:['Catálogo','Conocimiento'],
  COMITE_CREDITO:['Reglas','Avisos'],MARKETING:['Embudo'],PROTECCION_DATOS:['Auditoría','Embudo']
}
const configs:Record<string,string>={
  Guiones:'BIENVENIDA',Plantillas:'MENU',Catálogo:'CATALOGO',Reglas:'PRECALIFICACION',
  Prioridad:'PRIORIDAD',Enrutamiento:'ENRUTAMIENTO'
}
const routes:Record<string,string>={
  Catálogo:'lineas-credito',Reglas:'reglas-precalificacion',Prioridad:'reglas-prioridad',Enrutamiento:'reglas-enrutamiento'
}
type Api=ReturnType<typeof client>
@Component({selector:'live-panel',imports:[FormsModule,DatePipe,KeyValuePipe],templateUrl:'./live.html'})
export class LivePanel {
  @Input({required:true}) api!:Api
  @Input({required:true}) page=''
  @Input() role=''
  @Input() agency=''
  status=signal('Conectando…')
  error=signal('')
  info=signal('')
  busy=signal(false)
  data=signal<any>(null)
  detail=signal<any>(null)
  changed=signal(false)
  private serial=0
  private hub?:ReturnType<Api['connect']>
  private refresh?:ReturnType<typeof setTimeout>
  private poll?:ReturnType<typeof setInterval>
  private closed=false
  selected=''
  search=''
  order='priority'
  day=new Date(Date.now()-5*3600000).toISOString().slice(0,10)
  key='tasaCONSUMO'
  lookup=this.key
  type=''
  draft:Record<string,string>={}
  editing:any
  labels:Record<string,string>={conversaciones:'Conversaciones',leadsRegistrados:'Oportunidades',solicitudesConfirmadas:'Solicitudes confirmadas',precalificados:'Precalificados',conCita:'Con cita',asignados:'Asignados',enGestion:'En gestión',desembolsados:'Desembolsados',perdidos:'Perdidos'}
  stages=Object.keys(this.labels)
  get overdue(){return this.data()?.waiting?.filter((l:any)=>this.late(l.asignacion.venceEn)).length}
  fieldName(key:string){
    const label=key.replace(/([A-Z])/g,' $1').toLowerCase()
    return label.charAt(0).toUpperCase()+label.slice(1)
  }
  ngOnChanges(){
    this.type=configs[this.page]??''
    this.selected=''
    this.data.set(null);this.detail.set(null);this.editing=null;this.info.set('')
    void this.load()
  }
  ngOnInit(){
    // El BFF notifica derivaciones pero no emite un evento por cada mensaje.
    this.poll=setInterval(()=>{
      if(!this.busy() && !document.hidden && this.selected &&
        (this.page==='Conversaciones'||this.detail()?.lead?.estado==='EN_GESTION')) void this.load(true)
    },15000)
    this.hub=this.api.connect(()=>{
      this.changed.set(true)
      clearTimeout(this.refresh)
      this.refresh=setTimeout(()=>{
        if(!this.closed && !this.busy() && ['Bandeja','Conversaciones','Tablero','Embudo','Avisos','Agenda'].includes(this.page)) void this.load(true)
      },550)
    },s=>this.status.set(s))
    this.hub.start().then(()=>this.status.set('En vivo')).catch(()=>this.status.set('Sin conexión en vivo. Usa Actualizar.'))
  }
  ngOnDestroy(){this.closed=true;this.serial++;clearInterval(this.poll);clearTimeout(this.refresh);void this.hub?.stop()}
  get list():any[]{
    const rank=(l:any)=>({CALIENTE:0,TIBIO:1,FRIO:2}[String(l.prioridad)]??3)
    const due=(l:any)=>Date.parse(l.asignacion?.venceEn)||Infinity
    return (this.data()?.leads??[]).filter((l:any)=>[l.numeroSeguimiento,l.linea,l.necesidad,l.estado].join(' ').toLowerCase().includes(this.search.toLowerCase().trim()))
      .sort((a:any,b:any)=>(this.order==='priority'?rank(a)-rank(b):0)||due(a)-due(b))
  }
  late(s:string){return Date.parse(s)<Date.now()}
  canRemind=canRemind
  async read(){
    switch(this.page){
      case 'Bandeja':return this.api.call('leads')
      case 'Conversaciones':return this.api.call('conversaciones')
      case 'Avisos':return this.api.call('avisos')
      case 'Agenda':
        if(!this.agency)throw Error('Falta la agencia en el perfil institucional.')
        return this.api.agenda(this.agency,this.day)
      case 'Tablero':return this.api.dashboard()
      case 'Embudo':return {counts:await this.api.call('embudo')}
      case 'Auditoría':return this.api.call('bitacora/verificacion')
      case 'Conocimiento':return this.api.call('parametros/'+segment(this.key))
      default:return this.api.call('configuracion/'+segment(this.type))
    }
  }
  async load(background=false){
    const seq=++this.serial
    if(!background && !['Bandeja','Conversaciones'].includes(this.page)){
      this.data.set(null)
      this.editing=null
    }
    this.busy.set(true);if(!background)this.error.set('');this.changed.set(false)
    try{
      const data=await this.read()
      if(seq!==this.serial)return
      this.data.set(data)
      if(this.page==='Conversaciones' && this.selected){
        if(!data.some((c:any)=>c.idConversacion===this.selected)){this.selected='';this.detail.set(null)}
        else{
          const chat=await this.api.call('conversaciones/'+segment(this.selected))
          if(seq===this.serial)this.detail.set(chat)
        }
      }
      if(this.page==='Bandeja'){
        const id=this.selected
        if(!data.leads.some((l:any)=>l.idLead===id)){this.selected='';this.detail.set(null)}
        else{
          const detail=await this.api.call('leads/'+segment(id))
          if(seq===this.serial)this.detail.set(detail)
        }
      }
    }catch(e){
      if(seq===this.serial){
        this.detail.set(null)
        if(!background)this.data.set(null)
        this.error.set(e instanceof Error?e.message:'Error de conexión')
      }
    }finally{if(seq===this.serial)this.busy.set(false)}
  }
  select(id:string){this.selected=id;this.detail.set(null);this.info.set('');void this.load()}
  async write(op:()=>Promise<unknown>,clear=''){
    if(this.busy())return
    const seq=++this.serial
    this.busy.set(true);this.error.set('');this.info.set('')
    try{
      await op()
      if(seq!==this.serial)return
      if(clear)this.draft[clear]=''
      this.editing=null
      this.info.set('El servidor aceptó la operación.')
      await this.load()
    }catch(e){
      if(seq===this.serial)this.error.set(e instanceof Error?e.message:'Comprueba el estado antes de reintentar.')
    }finally{if(seq===this.serial)this.busy.set(false)}
  }
  act(action:string,id:string){
    const key=action+id
    if(['lost','funded','attend','submit','approve','reject'].includes(action) && !confirm('¿Confirmas esta operación en el registro seleccionado?'))return
    void this.write(()=>this.api.change(action,id,this.draft[key]),key)
  }
  get versions():any[]{return Array.isArray(this.data())?this.data():[this.data()]}
  edit(v:any){
    const {version,vigente,publicadoEn,idPlantilla,idRegla,idLineaVersion,tasa,...copy}=structuredClone(v)
    if(!routes[this.page])copy.version=''
    this.editing=copy
  }
  fields(obj:any):string[]{return Object.keys(obj.parametros??obj).filter(k=>!['tipo','clave','plantillaProveedor'].includes(k))}
  isList=Array.isArray
  setLines(target:any,key:string,text:string){target[key]=text.split('\n')}
  publish(){
    if(!confirm('¿Publicar una nueva versión?'))return
    const body=structuredClone(this.editing)
    for(const k of Object.keys(body)){
      if(Array.isArray(body[k]))body[k]=body[k].map((v:unknown)=>String(v).trim()).filter(Boolean)
    }
    if(this.page==='Catálogo'){
      body.idLineaVersion=crypto.randomUUID()
      body.plazos=body.plazos.map(Number)
    }
    else if(routes[this.page])body.idRegla=crypto.randomUUID()
    void this.write(()=>this.api.call(routes[this.page]??'plantillas','POST',body))
  }
}
