import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// Geliştirmede /api isteklerini backend'e yönlendirir (VITE_API_URL tanımlıysa proxy gerekmez).
export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    proxy: { '/api': { target: process.env.VITE_PROXY_TARGET ?? 'http://localhost:5080', changeOrigin: true } },
  },
})
