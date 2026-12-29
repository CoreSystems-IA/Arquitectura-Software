export const groups = [
  ['nombres','cedula','telefono','correo'],
  ['actividadEconomica','ingresosMensuales'],
  ['linea','monto','plazo','destino']
] as const
export type Key = typeof groups[number][number]
export type Data = Record<Key,string>
export const labels: Data = {
  nombres:'Nombres y apellidos', cedula:'Cédula', telefono:'Celular', correo:'Correo electrónico',
  actividadEconomica:'Actividad económica', ingresosMensuales:'Ingresos mensuales (USD)',
  linea:'Línea de crédito', monto:'Monto (USD)', plazo:'Plazo en meses', destino:'Destino del crédito'
}
export function error(key:Key, raw:string) {
  const s = raw.trim()
  if (!s) return 'Completa este campo.'
  switch(key) {
    case 'linea': return ''
    case 'cedula': return /^\d{10}$/.test(s) ? '' : 'Usa 10 dígitos.'
    case 'telefono': return /^09\d{8}$/.test(s) ? '' : 'Usa 10 dígitos empezando por 09.'
    case 'correo': return /^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(s) ? '' : 'Revisa el correo electrónico.'
    case 'plazo': return /^[1-9]\d{0,2}$/.test(s) ? '' : 'Indica meses enteros positivos.'
    case 'ingresosMensuales': case 'monto':
      return /^\d{1,9}([.,]\d{1,2})?$/.test(s) && Number(s.replace(',','.')) > 0 ? '' : 'Usa un valor positivo con hasta dos decimales.'
    default: return /\p{L}.*\p{L}/u.test(s) ? '' : 'Escribe al menos dos letras.'
  }
}
