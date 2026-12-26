import { defineConfig } from 'vite'
import react from '@vitejs/plugin-react'

export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    strictPort: true,
    proxy: {
      '/auth': process.env.AUTH_API_URL || 'http://127.0.0.1:15126',
      '/videos': process.env.VIDEO_API_URL || 'http://127.0.0.1:15127',
      '^/otel/v1/(logs|metrics|traces)$': {
        target: process.env.OTEL_EXPORTER_OTLP_ENDPOINT || 'http://127.0.0.1:4318',
        rewrite: path => path.slice('/otel'.length),
      },
    },
  },
})
