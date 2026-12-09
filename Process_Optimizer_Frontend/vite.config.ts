import react from '@vitejs/plugin-react'
import { defineConfig, loadEnv } from 'vite'

export default defineConfig(({ mode }) => {
  const env = loadEnv(mode, process.cwd(), 'API_')
  return {
    plugins: [react()],
    server: {
      proxy: { '/api': { target: env.API_TARGET || 'http://localhost:5212', changeOrigin: true } },
    },
  }
})
