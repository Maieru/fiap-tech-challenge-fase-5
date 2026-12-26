import { context, propagation, SpanKind, SpanStatusCode, trace } from '@opentelemetry/api'
import { SeverityNumber } from '@opentelemetry/api-logs'
import { OTLPLogExporter } from '@opentelemetry/exporter-logs-otlp-http'
import { OTLPMetricExporter } from '@opentelemetry/exporter-metrics-otlp-http'
import { OTLPTraceExporter } from '@opentelemetry/exporter-trace-otlp-http'
import { resourceFromAttributes } from '@opentelemetry/resources'
import { BatchLogRecordProcessor, LoggerProvider } from '@opentelemetry/sdk-logs'
import { MeterProvider, PeriodicExportingMetricReader } from '@opentelemetry/sdk-metrics'
import { BatchSpanProcessor, WebTracerProvider } from '@opentelemetry/sdk-trace-web'

function startTelemetry() {
  const resource = resourceFromAttributes({
    'service.name': 'frontend',
    'service.instance.id': crypto.randomUUID(),
  })
  const endpoint = location.origin + '/otel/v1/'
  const traces = new WebTracerProvider({
    resource,
    spanProcessors: [new BatchSpanProcessor(new OTLPTraceExporter({ url: endpoint + 'traces' }))],
  })
  traces.register()
  const logs = new LoggerProvider({
    resource,
    processors: [new BatchLogRecordProcessor({ exporter: new OTLPLogExporter({ url: endpoint + 'logs' }) })],
  })
  const metrics = new MeterProvider({
    resource,
    readers: [new PeriodicExportingMetricReader({
      exporter: new OTLPMetricExporter({ url: endpoint + 'metrics' }),
      exportIntervalMillis: 10000,
    })],
  })
  const logger = logs.getLogger('frontend')
  const meter = metrics.getMeter('frontend')
  meter.createCounter('frontend.page.loads').add(1)
  logger.emit({ severityNumber: SeverityNumber.INFO, body: 'Application loaded' })
  window.addEventListener('error', () => logger.emit({ severityNumber: SeverityNumber.ERROR, body: 'Unhandled error' }))
  window.addEventListener('unhandledrejection', () => logger.emit({ severityNumber: SeverityNumber.ERROR, body: 'Unhandled rejection' }))
  window.addEventListener('pagehide', () => void metrics.forceFlush().catch(() => {}))

  return {
    tracer: traces.getTracer('frontend'),
    logger,
    duration: meter.createHistogram('frontend.request.duration', { unit: 'ms' }),
  }
}

const telemetry = import.meta.env.VITE_OTEL_ENABLED === 'true' ? startTelemetry() : undefined

export async function fetchWithTelemetry(path: string, options: RequestInit & { headers: Headers }) {
  if (!telemetry) return fetch(path, options)

  const method = options.method ?? 'GET'
  const route = path.replace(/^\/videos\/[^/]+/, '/videos/{id}')
  const attributes = { 'http.request.method': method, 'http.route': route }
  const span = telemetry.tracer.startSpan(method + ' ' + route, { kind: SpanKind.CLIENT, attributes })
  const requestContext = trace.setSpan(context.active(), span)
  propagation.inject(requestContext, options.headers, { set: (headers, key, value) => headers.set(key, value) })
  const start = performance.now()
  let outcome = 'network_error'
  try {
    const response = await fetch(path, options)
    outcome = String(response.status)
    span.setAttribute('http.response.status_code', response.status)
    return response
  } finally {
    if (options.signal?.aborted) outcome = 'cancelled'
    const failed = outcome !== 'cancelled' && !outcome.startsWith('2')
    if (failed) span.setStatus({ code: SpanStatusCode.ERROR })
    telemetry.duration.record(performance.now() - start, { ...attributes, outcome })
    telemetry.logger.emit({
      context: requestContext,
      severityNumber: failed ? SeverityNumber.ERROR : SeverityNumber.INFO,
      body: method + ' ' + route + ' ' + outcome,
      attributes: { ...attributes, outcome },
    })
    span.end()
  }
}
