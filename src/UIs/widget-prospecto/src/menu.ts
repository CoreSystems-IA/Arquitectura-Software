export const basic = {
  '¿Qué es la precalificación?': 'Es una evaluación inicial para orientar tu solicitud. No garantiza la aprobación de un crédito.',
  '¿Cómo funciona el simulador?': 'El simulador estima las cuotas según el monto, el plazo y la línea de crédito. Para continuar, revisa el aviso de privacidad.'
}
export const advisor = 'Hablar con un asesor'
export const options = ['Consultar requisitos', 'Simular un crédito', 'Precalificarme']
export const answers: Record<string, string> = {
  [advisor]: 'En esta demo no hay asesores conectados. No se ha transferido tu conversación.',
  [options[0]]: 'En la demo de consumo se muestran identidad e ingresos. En microcrédito, identidad, ventas y actividad económica. Son ejemplos, no requisitos oficiales.',
  [options[1]]: 'Pulsa «Simular un crédito» en el menú para comparar plazos con datos ficticios.',
  [options[2]]: 'Pulsa «Precalificarme» en el menú y elige un plazo para ver el resultado de prueba.'
}
