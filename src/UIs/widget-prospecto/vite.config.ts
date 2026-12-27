import { defineConfig } from 'vite'
import { demoServer } from './server.mjs'
export default defineConfig({
  plugins:[{name:'july-local',apply:'serve',configureServer:demoServer}],
  build: { lib: { entry: 'src/widget.tsx', name: 'July', formats: ['iife'], fileName: () => 'july.js' } },
  define: { 'process.env.NODE_ENV': JSON.stringify('production') }
})
