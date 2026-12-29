const now=Date.now()
export const leads=[
  ['Ana Torres','Consumo',3600,0,50,'Sincronizado'],
  ['Diego Ríos','Microcrédito',6500,0,-35,'Fallido'],
  ['María Vega','Vivienda',45000,1,-15,'Pendiente'],
  ['Carlos Díaz','Consumo',2700,2,150,'Sincronizado'],
  ['Julia Mora','Microcrédito',5000,1,20,'Fallido'],
  ['José Solís','Consumo',1500,2,60,'Sincronizado']
].map(([name,line,amount,rank,minutes,crm],i)=>({
  id:'OP-'+(201+i),owner:i<4?'ASESOR-demo':'otro',name,line,amount,rank,
  priority:['Caliente','Tibio','Frío'][rank],due:now+minutes*60000,crm,
  facts:[
    {label:'Identidad',value:name,verified:true},
    {label:'Celular',value:'09 •••• '+(1200+i),verified:i%2===0},
    {label:line,value:'USD '+amount,verified:false},
    {label:'Ingresos',value:'USD '+(1200+i*250)+' / mes',verified:false}
  ],
  stage:['Asignado','Asignado','Asignado','Contactado','Seguimiento','Cerrado'][i],
  history:['Solicitud recibida desde July','Asignación comercial realizada'],
  appointment:now+(24+i)*3600000,confirmed:false,reminders:[],
  human:false,messages:[
    {channel:'Widget',from:'Prospecto',text:'Quiero conocer los requisitos de '+line+'.'},
    {channel:'Widget',from:'July',text:'Puedo ayudarte con la simulación.'},
    {channel:'WhatsApp',from:'Prospecto',text:'Ya revisé las cuotas. ¿Puedo hablar con un asesor?'}
  ]
}))
export function inbox(user){
  return {leads:leads.filter(l=>l.owner===user.id).sort((a,b)=>a.rank-b.rank||a.due-b.due)}
}
export const crm=new Map()
export function sync(l){
  crm.set(l.id,{stage:l.stage,reason:l.reason,appointment:l.appointment,confirmed:l.confirmed})
  l.crm='Sincronizado'
  l.crmStage=l.stage
}
export function agenda(){
  return {rows:leads.filter(l=>l.stage!=='Cerrado').map(({id,appointment,confirmed})=>({id,appointment,confirmed}))}
}
export function update(lead,action,data){
  const time=Number(data.time)
  const text=String(data.text??'').trim()
  if(action==='confirm' && !lead.confirmed && lead.appointment>Date.now()){
    lead.confirmed=true
    lead.history.push('Cita confirmada')
  }else if(action==='reschedule' && Number.isFinite(time) && time>Date.now() && time<8640000000000000){
    if(leads.some(l=>l.stage!=='Cerrado' && l.appointment===time)) throw Error('Horario ocupado.')
    lead.appointment=time
    lead.confirmed=false
    lead.history.push('Cita reprogramada')
  }else if(action==='remind' && Number.isFinite(time) && time>Date.now() && time<8640000000000000 && text && text.length<=200){
    lead.reminders.push({time,text})
    lead.history.push('Recordatorio añadido')
  }else if(action==='close' && text && text.length<=200){
    lead.reason=text
    lead.stage='Cerrado'
    lead.history.push('Cierre · '+text)
  }else throw Error('Revisa el motivo, el estado y la fecha futura.')
  if(action!=='close') lead.stage='Seguimiento'
  sync(lead)
}
export function manage(user,action,data){
  const lead=leads.find(l=>l.id===data.id && l.owner===user.id)
  if(!lead || lead.stage==='Cerrado') throw Error('Oportunidad no disponible.')
  const post=(from,text)=>lead.messages.push({from,text,channel:'WhatsApp'})
  const text=String(data.text??'').trim()
  if(action==='take' && !lead.human){
    lead.human=true
    lead.stage='Contactado'
    sync(lead)
    lead.history.push('Conversación tomada por el asesor comercial')
    post('Sistema','Ahora te atiende una persona del equipo comercial. July está en pausa.')
  }else if(action==='reply' && lead.human && text && text.length<=1000){
    post('Asesor',text)
  }else if(action==='incoming' && text && text.length<=1000){
    post('Prospecto',text)
    if(!lead.human) post('July','Recibí tu consulta. Te ayudaré a contactar al equipo.')
  }else update(lead,action,data)
  return inbox(user)
}
