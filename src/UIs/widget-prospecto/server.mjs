import { randomUUID } from 'node:crypto'
import { error, groups } from './src/fields.ts'

export function handle(action, data) {
  if (action === 'validar') {
    const errores = {}
    for (const k of groups.flat()) {
      const reason = error(k, String(data[k] ?? ''))
      if (reason) errores[k] = reason
    }
    if (!['Consumo','Microcrédito'].includes(data.linea)) errores.linea = 'Línea no disponible.'
    if (data.plazo > 60) errores.plazo = 'La demo admite hasta 60 meses.'
    if (/^(\d)\1{9}$/.test(data.cedula)) errores.cedula = 'Cédula no válida en la demo.'
    if (Object.keys(errores).length) return {errores}
    return { idSolicitud: randomUUID() }
  }
  throw Error('Operación no disponible')
}

export function demoServer(server) {
  server.middlewares.use('/demo-api',async (req,res)=>{
    res.setHeader('Content-Type','application/json')
    res.setHeader('Cache-Control','no-store')
    try {
      if (req.method !== 'POST' || req.headers['content-type'] !== 'application/json' ||
          req.headers['sec-fetch-site'] !== 'same-origin') throw Error()
      let body = ''
      for await (const part of req) {
        body += part
        if (body.length > 8192) throw Error()
      }
      const {action,data} = JSON.parse(body)
      res.end(JSON.stringify(handle(action,data)))
    } catch { res.statusCode=400; res.end('{}') }
  })
}
