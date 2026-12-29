export const names:Record<string,string> = {
  ASESOR:'Asesor comercial', JEFE_COMERCIAL:'Jefe comercial', AGENCIA:'Agencia',
  ADMINISTRADOR:'Administrador del asistente', PRODUCTOS_CREDITO:'Productos y crédito',
  COMITE_CREDITO:'Comité de crédito', MARKETING:'Marketing', PROTECCION_DATOS:'Protección de datos'
}
export const sections:Record<string,string[]> = {
  ASESOR:['Bandeja'], JEFE_COMERCIAL:['Tablero','Enrutamiento'], AGENCIA:['Agenda'],
  ADMINISTRADOR:['Guiones','Plantillas','Conocimiento'], PRODUCTOS_CREDITO:['Catálogo','Conocimiento'],
  COMITE_CREDITO:['Reglas'], MARKETING:['Campañas'], PROTECCION_DATOS:['Privacidad']
}
export function allowed(role:string,page:string){
  return Object.hasOwn(sections,role) && sections[role].includes(page)
}
