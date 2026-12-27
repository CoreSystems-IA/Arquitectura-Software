export const basic = {
  '¿Qué es la precalificación?': 'Es una evaluación inicial para orientar tu solicitud. No garantiza la aprobación de un crédito.',
  '¿Cómo funciona el simulador?': 'El simulador estima las cuotas según el monto, el plazo y la línea de crédito. Para continuar, revisa el aviso de privacidad.'
}
export const advisor = 'Hablar con un asesor'
export const options = ['Consultar requisitos', 'Simular un crédito', 'Precalificarme']
export const answers: Record<string, string> = {
  [advisor]: 'En esta demo no hay asesores conectados. No se ha transferido tu conversación.',
  [options[0]]: 'Los requisitos dependen de la línea de crédito. Esta demo aún no tiene acceso al catálogo de la cooperativa.',
  [options[1]]: 'La simulación de cuotas estará disponible cuando se conecte el simulador.',
  [options[2]]: 'La precalificación aún no está disponible en esta demo. No compartas datos personales.'
}
