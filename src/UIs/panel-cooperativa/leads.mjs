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
  phone:'09 •••• '+(1200+i),income:1200+i*250,stage:['Asignado','Asignado','Asignado','Contactado','Seguimiento','Cerrado'][i],
  history:['Solicitud recibida desde July','Asignación comercial realizada']
  ,human:false,messages:[
    {channel:'Widget',from:'Prospecto',text:'Quiero conocer los requisitos de '+line+'.'},
    {channel:'Widget',from:'July',text:'Puedo ayudarte con la simulación.'},
    {channel:'WhatsApp',from:'Prospecto',text:'Ya revisé las cuotas. ¿Puedo hablar con un asesor?'}
  ]
}))
export function inbox(user){
  return {leads:leads.filter(l=>l.owner===user.id).sort((a,b)=>a.rank-b.rank||a.due-b.due)}
}
export function manage(user,action,data){
  const lead=leads.find(l=>l.id===data.id && l.owner===user.id)
  if(!lead || lead.stage==='Cerrado') throw Error('Oportunidad no disponible.')
  const post=(from,text)=>lead.messages.push({from,text,channel:'WhatsApp'})
  const text=String(data.text??'').trim()
  if(action==='take' && !lead.human){
    lead.human=true
    lead.stage='Contactado'
    lead.history.push('Conversación tomada por el asesor comercial')
    post('Sistema','Ahora te atiende una persona del equipo comercial. July está en pausa.')
  }else if(action==='reply' && lead.human && text && text.length<=1000){
    post('Asesor',text)
  }else if(action==='incoming' && text && text.length<=1000){
    post('Prospecto',text)
    if(!lead.human) post('July','Recibí tu consulta. Te ayudaré a contactar al equipo.')
  }else throw Error('Acción no disponible para esta conversación.')
  return inbox(user)
}
