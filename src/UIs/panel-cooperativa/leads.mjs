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
}))
export function inbox(user){
  return {leads:leads.filter(l=>l.owner===user.id).sort((a,b)=>a.rank-b.rank||a.due-b.due)}
}
