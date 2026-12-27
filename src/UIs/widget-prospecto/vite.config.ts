import { defineConfig } from 'vite'
export default defineConfig({
  build: { lib: { entry: 'src/widget.tsx', name: 'July', formats: ['iife'], fileName: () => 'july.js' } },
  define: { 'process.env.NODE_ENV': JSON.stringify('production') }
})
