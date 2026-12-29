const settings={
  Guiones:['ADMINISTRADOR','Saludo de bienvenida','Hola, soy July. ¿Cómo puedo ayudarte?'],
  Plantillas:['ADMINISTRADOR','Confirmación de cita','Tu cita quedó confirmada.'],
  Catálogo:['PRODUCTOS_CREDITO','Requisitos de consumo','Documento de identidad y comprobante de ingresos.'],
  Reglas:['COMITE_CREDITO','Regla de precalificación','Derivar los casos pendientes al comité.'],
  Enrutamiento:['JEFE_COMERCIAL','Distribución comercial','Asignación por agencia.'],
  Campañas:['MARKETING','Campaña activa','Crédito para estudios'],
  Privacidad:['PROTECCION_DATOS','Aviso de privacidad','Aviso de prueba para la demo local.'],
  Conocimiento:['PRODUCTOS_CREDITO','Horario de atención','Lunes a viernes, de 09:00 a 16:00.']
}
const history=new Map(Object.entries(settings).map(([page,[,,text]])=>[page,[{version:1,text,author:'Inicial'}]]))
const proposals=[]
export function configure(user,page,action,data){
  const versions=history.get(page)
  if(!versions) throw Error('Configuración desconocida.')
  const [owner,label]=settings[page]
  const current=versions.at(-1)
  const text=String(data.text??'').trim()
  const knowledge=page==='Conocimiento'
  const canPublish=user.role===owner && !knowledge
  const canPropose=knowledge && user.role==='ADMINISTRADOR'
  const canReview=knowledge && user.role===owner
  function publish(value){
    versions.push({version:current.version+1,text:value,author:user.id,date:Date.now()})
  }
  if(action!=='read'){
    if(data.version!==current.version) throw Error('La versión vigente cambió. Actualiza antes de continuar.')
    if(action==='publish' || action==='propose'){
      if(!text || text===current.text || text.length>2000) throw Error('Escribe un valor nuevo de hasta 2000 caracteres.')
      if(action==='publish' && canPublish) publish(text)
      else if(action==='propose' && canPropose){
        if(proposals.some(p=>p.state==='Pendiente')) throw Error('Ya existe una propuesta en revisión.')
        proposals.push({id:proposals.length+1,text,author:user.id,state:'Pendiente',base:current.version})
      }else throw Error('Solo el rol responsable puede realizar el cambio.')
    }else{
      const proposal=proposals.find(p=>p.id===data.id)
      if(!canReview || !proposal || proposal.state!=='Pendiente' || proposal.author===user.id ||
        proposal.base!==current.version || !['approve','reject'].includes(action)) throw Error('Revisión no permitida.')
      if(action==='approve') publish(proposal.text)
      proposal.state=action==='approve'?'Aprobada':'Rechazada'
      proposal.reviewer=user.id
    }
  }
  return {label,versions:[...versions].reverse(),current:versions.at(-1),canPublish,canPropose,
    proposals:knowledge?[...proposals].reverse().map(p=>({...p,canReview:canReview && p.author!==user.id && p.state==='Pendiente'})):[]}
}
