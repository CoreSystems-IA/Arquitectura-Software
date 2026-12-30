import { Component, signal, HostListener } from '@angular/core'
import { bootstrapApplication } from '@angular/platform-browser'
import { FormsModule } from '@angular/forms'
import { NgTemplateOutlet } from '@angular/common'
import { A11yModule } from '@angular/cdk/a11y'
import { UserManager, InMemoryWebStorage, WebStorageStateStore } from 'oidc-client-ts'
import { names, sections, allowed } from './access'
import { chooseRole,client } from './bff'
import { LivePanel,liveSections } from './live'

@Component({selector:'july-panel',imports:[FormsModule,A11yModule,NgTemplateOutlet,LivePanel],templateUrl:'./panel.html'})
class Panel {
  names=names
  roles=Object.keys(names)
  role='ASESOR'
  menu:string[]=[]
  page=signal('')
  error=signal('')
  busy=signal(false)
  demo=signal(false)
  ready=signal(false)
  name=''
  private manager?:UserManager
  private token=''
  backend?:ReturnType<typeof client>
  agency=''
  async request(action:string,data:object={},page=this.page()){
    if(!this.demo()) throw Error('Operación exclusiva de la demo.')
    const response=await fetch('/bff',{method:'POST',redirect:'error',signal:AbortSignal.timeout(12000),
      headers:{'Content-Type':'application/json',Authorization:'Bearer '+this.token},
      body:JSON.stringify({page,action,data})})
    if(response.status===401){this.token='';this.page.set('');throw Error('Sesión vencida. Vuelve a ingresar.')}
    if(response.status===403) throw Error('Tu rol no tiene acceso.')
    const value=await response.json()
    if(!response.ok) throw Error(value.error || 'No se guardó el cambio.')
    return value
  }
  async ngOnInit(){
    try{
      const cfg=await (await fetch('/runtime.json',{cache:'no-store'})).json()
      if(cfg.demo===true && location.hostname==='127.0.0.1') this.demo.set(true)
      else {
        if(!cfg.clientId || !cfg.authority?.startsWith('https://')) throw Error()
        this.manager=new UserManager({authority:cfg.authority,client_id:cfg.clientId,
          redirect_uri:location.origin+'/',post_logout_redirect_uri:location.origin+'/',
          response_type:'code',disablePKCE:false,scope:cfg.scope||'openid profile',
          loadUserInfo:cfg.loadUserInfo===true,automaticSilentRenew:false,userStore:new WebStorageStateStore({store:new InMemoryWebStorage()})})
        this.manager.events.addAccessTokenExpired(()=>location.replace('/'))
        if(location.search){
          const user=await this.manager.signinRedirectCallback()
          history.replaceState(null,'','/')
          if(!user.access_token || user.expired) throw Error()
          this.role=chooseRole(user.profile['roles'],this.roles)
          this.menu=liveSections[this.role]
          this.name=user.profile.name || names[this.role]
          this.agency=String(user.profile['agencia']??'')
          this.token=user.access_token
          this.backend=client(location.origin,()=>this.token,()=>{
            this.token='';this.page.set('');this.error.set('Sesión vencida. Vuelve a ingresar.')
          })
          await this.navigate()
        }
      }
      this.ready.set(true)
    }catch{this.error.set('No se pudo iniciar la sesión. Comprueba la configuración de WSO2 o vuelve a cargar el panel.')}
  }
  async login(){
    this.busy.set(true);this.error.set('')
    try{
      if(this.demo()){
        this.token=(await this.request('demo',{role:this.role})).token
        await this.enter()
      }else await this.manager!.signinRedirect()
    }catch{this.error.set('No se pudo ingresar. Inténtalo de nuevo.')}
    finally{this.busy.set(false)}
  }
  async enter(){
    const session=await this.request('session')
    if(!Object.hasOwn(sections,session.role)) throw Error()
    this.role=session.role;this.menu=sections[this.role];this.name=session.name
    await this.navigate()
  }
  @HostListener('window:hashchange')
  async navigate(){
    if(!this.token || !this.menu.length) return
    let target=''
    try{target=decodeURIComponent(location.hash.slice(1))}catch{}
    if(!(this.demo()?allowed(this.role,target):this.menu.includes(target))){
      target=this.menu[0]
      history.replaceState(null,'','#'+encodeURIComponent(target))
    }
    this.page.set(target)
    if(this.demo()) await this.run()
  }
  view=signal<any>({})
  notice=signal('')
  async retry(id:string){
    if(await this.run('retry',{id})) this.notice.set(id+' · Sincronización completada.')
  }
  get overdue(){return this.view().waiting?.filter((l:any)=>this.late(l.due)).length}
  selected=''
  drafts:Record<string,string>={}
  fields:Record<string,string>={}
  async publish(action:string,id?:number){
    const page=this.page()
    if(await this.run(action,{id,text:this.fields[page],version:this.view().current.version})) this.fields[page]=''
  }
  async follow(id:string,action:string){
    const key=id+action
    const time=Date.parse(this.fields[key+'date']+'-05:00')
    if(await this.run(action,{id,time,text:this.fields[key]})){
      this.fields[key]='';this.fields[key+'date']=''
    }
  }
  async reply(id:string){
    if(await this.run('reply',{id,text:this.drafts[id]})) this.drafts[id]=''
  }
  sort='priority'
  filter=''
  get list(){
    const rows=(this.view().leads??[]).filter((l:any)=>
      (l.name+' '+l.id+' '+l.line).toLowerCase().includes(this.filter.trim().toLowerCase()))
    return rows.sort((a:any,b:any)=>this.sort==='priority'?a.rank-b.rank||a.due-b.due:a.due-b.due||a.rank-b.rank)
  }
  get lead(){return this.list.find((l:any)=>l.id===this.selected)??this.list[0]}
  late(value:number){return value<Date.now()}
  date(value:number){return new Date(value).toLocaleString('es-EC',{dateStyle:'medium',timeStyle:'short',timeZone:'America/Guayaquil'})}
  private serial=0
  async run(action='read',data:object={}){
    const seq=++this.serial
    this.notice.set('')
    this.error.set('');this.busy.set(true)
    if(action==='read') this.view.set({})
    try{
      const result=await this.request(action,data)
      if(seq===this.serial) this.view.set(result)
      return true
    }catch(e){if(seq===this.serial)this.error.set(e instanceof Error?e.message:'Error de conexión');return false}
    finally{if(seq===this.serial)this.busy.set(false)}
  }
  async logout(){
    if(!this.demo()){this.token='';this.page.set('')}
    try{if(this.manager){await this.manager.signoutRedirect();return}
      await this.request('logout')
    }catch{}
    location.replace('/')
  }
}
bootstrapApplication(Panel)
