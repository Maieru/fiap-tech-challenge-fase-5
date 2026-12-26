import { AlertCircle } from 'lucide-react'

export function fileSize(bytes: number) {
  const mib = bytes / (1024 * 1024)
  if (bytes < 1024) return bytes + ' B'
  const size = mib < 1 ? bytes / 1024 : mib
  return size.toLocaleString('pt-BR', { maximumFractionDigits: 1 }) + (mib < 1 ? ' KiB' : ' MiB')
}

export function Brand() {
  return <span className="brand"><img src="/marca.svg" alt="" width="38" height="36" />FIAP X</span>
}

export function Notice({ message }: { message: string }) {
  return message && <div role="alert" className="notice"><AlertCircle size={18} />{message}</div>
}

export type VideoPageProps = {
  token: string
  handleError: (error: unknown, fallback: string) => string
}

