import { fileURLToPath } from 'node:url'
import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// Kullanım kılavuzu (Markdown) depo kökündedir; Yardım sayfası derleme sırasında oradan okur.
const manualDir = fileURLToPath(new URL('../kullanim_kilavuzu', import.meta.url))

// Geliştirmede /api isteklerini backend'e yönlendirir (VITE_API_URL tanımlıysa proxy gerekmez).
export default defineConfig({
  plugins: [react()],
  resolve: { alias: { '@kilavuz': manualDir } },
  server: {
    port: 5173,
    fs: { allow: ['.', manualDir] },
    proxy: { '/api': { target: process.env.VITE_PROXY_TARGET ?? 'http://localhost:5080', changeOrigin: true } },
  },
})
