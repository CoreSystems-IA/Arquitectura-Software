import {leads,sync} from './leads.mjs'

export function dashboard(action,data){
  if(action==='retry'){
    const l=leads.find(row=>row.id===data.id && row.crm==='Fallido')
    if(!l) throw Error('La oportunidad ya no tiene una sincronización pendiente de reintento.')
    sync(l)
    l.history.push('Sincronización reintentada por el jefe comercial')
  }else if(action!=='read') throw Error('Operación no válida.')
  const stages=['Asignado','Contactado','Seguimiento','Cerrado']
  const funnel=stages.map((stage,i)=>({
    stage,count:leads.filter(l=>l.stage===stage).length,
    reached:leads.filter(l=>stages.indexOf(l.stage)>=i).length
  }))
  const summary=({id,line,due,stage})=>({id,line,due,stage})
  return {funnel,total:leads.length,
    waiting:leads.filter(l=>l.stage==='Asignado').sort((a,b)=>a.due-b.due).map(summary),
    failures:leads.filter(l=>l.crm==='Fallido').map(summary)}
}
