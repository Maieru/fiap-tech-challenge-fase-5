import { SeverityNumber, type LogRecord } from '@opentelemetry/api-logs'
import { LoggerProvider } from '@opentelemetry/sdk-logs'
import { afterAll, beforeAll, expect, test, vi } from 'vitest'

const emit = vi.fn<(record: LogRecord) => void>()
const request = vi.fn<typeof fetch>()
let fetchWithTelemetry: typeof import('../src/observability').fetchWithTelemetry

beforeAll(async () => {
  vi.useFakeTimers()
  vi.stubEnv('VITE_OTEL_ENABLED', 'true')
  vi.stubGlobal('fetch', request)
  vi.spyOn(LoggerProvider.prototype, 'getLogger').mockReturnValue({ emit, enabled: () => true })
  fetchWithTelemetry = (await import('../src/observability')).fetchWithTelemetry
})

afterAll(() => {
  vi.useRealTimers()
  vi.unstubAllEnvs()
  vi.unstubAllGlobals()
  vi.restoreAllMocks()
})

test('propaga o trace e registra a rota sem identificar o vídeo nem copiar credenciais', async () => {
  const headers = new Headers({ Authorization: 'Bearer private-token' })
  request.mockResolvedValueOnce(new Response(null, { status: 200 }))
  await fetchWithTelemetry('/videos/private-id/download', { headers })

  expect(headers.get('traceparent')).toMatch(/^00-[a-f0-9]{32}-[a-f0-9]{16}-01$/)
  const record = emit.mock.lastCall![0]
  expect(record.body).toBe('GET /videos/{id}/download 200')
  expect(JSON.stringify(record.attributes)).not.toContain('private')
  expect(record.severityNumber).toBe(SeverityNumber.INFO)
})

test('mantém a resposta de erro e não inclui a senha no log', async () => {
  const response = new Response(null, { status: 401 })
  request.mockResolvedValueOnce(response)
  const options = { method: 'POST', headers: new Headers(), body: '{"password":"private"}' }
  await expect(fetchWithTelemetry('/auth/login', options)).resolves.toBe(response)
  const record = emit.mock.lastCall![0]
  expect(record.severityNumber).toBe(SeverityNumber.ERROR)
  expect(record.body).toBe('POST /auth/login 401')
  expect(JSON.stringify(record.attributes)).not.toContain('private')
})

test('propaga a falha de rede sem registrar detalhes da exceção', async () => {
  const error = new TypeError('private')
  request.mockRejectedValueOnce(error)
  await expect(fetchWithTelemetry('/videos', { headers: new Headers() })).rejects.toBe(error)
  expect(emit.mock.lastCall![0].body).toBe('GET /videos network_error')
})
