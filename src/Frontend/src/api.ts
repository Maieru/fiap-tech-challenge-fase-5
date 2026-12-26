import { fetchWithTelemetry } from './observability'

export type Session = { accessToken: string; expiresAt: string; email: string }
export type Video = {
  videoId: string
  originalName: string
  sizeBytes: number
  uploadedAt: string
  status: 'Pending' | 'Processing' | 'Completed' | 'Failed'
}

export type VideoDetails = Video & {
  processingStartedAt: string | null
  processingFinishedAt: string | null
  processingDurationSeconds: number | null
  frameCount: number | null
  failureReason: string | null
  zipAvailable: boolean
}

export class ApiError extends Error {
  constructor(readonly status: number) {
    super(`HTTP ${status}`)
  }
}

async function request(path: string, options: RequestInit, token?: string) {
  const headers = new Headers(options.headers)
  if (token) headers.set('Authorization', 'Bearer ' + token)
  const response = await fetchWithTelemetry(path, { ...options, headers })
  if (!response.ok) throw new ApiError(response.status)
  return response
}

function auth(action: 'register' | 'login', email: string, password: string) {
  return request('/auth/' + action, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ email, password }),
  })
}

export function register(email: string, password: string) {
  return auth('register', email, password)
}

export async function login(email: string, password: string): Promise<Session> {
  const response = await auth('login', email, password)
  const { accessToken, expiresAt } = await response.json()
  return { accessToken, expiresAt, email }
}

export async function listVideos(token: string, signal: AbortSignal): Promise<Video[]> {
  const response = await request('/videos', { signal }, token)
  return (await response.json()).videos
}

export async function getVideoDetails(token: string, videoId: string, signal: AbortSignal): Promise<VideoDetails> {
  const response = await request('/videos/' + videoId + '/details', { signal }, token)
  return response.json()
}

export async function uploadVideo(token: string, file: File, signal: AbortSignal) {
  const body = new FormData()
  body.append('video', file)
  await request('/videos', { method: 'POST', body, signal }, token)
}

export async function deleteVideo(token: string, videoId: string, signal: AbortSignal) {
  await request('/videos/' + videoId, { method: 'DELETE', signal }, token)
}

export async function downloadVideo(token: string, video: Video, zip: boolean, signal: AbortSignal) {
  const path = '/videos/' + video.videoId + (zip ? '/download' : '')
  const response = await request(path, { signal }, token)
  const url = URL.createObjectURL(await response.blob())
  const link = document.createElement('a')
  link.href = url
  link.download = zip ? video.originalName.replace(/\.[^.]+$/, '.zip') : video.originalName
  link.click()
  setTimeout(() => URL.revokeObjectURL(url), 30000)
}
