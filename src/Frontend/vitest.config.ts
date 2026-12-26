import { resolve } from 'node:path'
import { defineConfig } from 'vitest/config'

export default defineConfig({
  test: {
    environment: 'jsdom',
    include: ['tests/**/*.test.tsx'],
    coverage: {
      include: ['src/**/*.{ts,tsx}'],
      reporter: ['text', ['lcovonly', { projectRoot: resolve(import.meta.dirname, '../..') }]],
    },
  },
})
