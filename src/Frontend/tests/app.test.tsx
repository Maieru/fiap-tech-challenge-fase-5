import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react'
import { MemoryRouter } from 'react-router-dom'
import { afterEach, beforeEach, expect, test, vi } from 'vitest'
import { App } from '../src/App'

const request = vi.fn<typeof fetch>()
const session = { email: 'user@example.com', accessToken: 'token', expiresAt: new Date(Date.now() + 60000).toISOString() }
const file = new File(['video'], 'filme.mp4')
const video = { videoId: '123', originalName: file.name, uploadedAt: new Date().toISOString(), sizeBytes: 1024 }

function open(path: string, authenticated = true) {
  if (authenticated) sessionStorage.setItem('fiap-x.session', JSON.stringify(session))
  render(<MemoryRouter initialEntries={[path]}><App /></MemoryRouter>)
}

function click(name: string) {
  fireEvent.click(screen.getByRole('button', { name }))
}

function credentials() {
  fireEvent.change(screen.getByLabelText('E-mail'), { target: { value: 'USER@example.com' } })
  fireEvent.change(screen.getByLabelText('Senha'), { target: { value: 'senha de teste' } })
}

beforeEach(() => {
  vi.stubGlobal('scrollTo', vi.fn())
  vi.stubGlobal('fetch', request)
})

afterEach(() => {
  cleanup()
  sessionStorage.clear()
  request.mockReset()
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
})

test('cadastro normaliza o e-mail, autentica e permite sair', async () => {
  request.mockResolvedValueOnce(new Response(null, { status: 201 })).mockResolvedValueOnce(Response.json(session))
  open('/cadastro', false)
  credentials()
  click('Mostrar senha')
  expect(screen.getByLabelText('Senha')).toHaveProperty('type', 'text')
  click('Ocultar senha')
  click('Criar conta')
  await screen.findByText('Selecionar vídeo')
  expect(request.mock.calls.map(([url]) => url)).toEqual(['/auth/register', '/auth/login'])
  expect(request.mock.calls[0][1]?.body).toContain(session.email)
  expect(sessionStorage.getItem('fiap-x.session')).toContain(session.email)
  click('Sair da conta')
  expect(sessionStorage.length).toBe(0)
  expect(screen.getByText('Entrar na sua conta')).toBeTruthy()
})

test.each([
  ['/cadastro', 'Criar conta', 409, 'já está cadastrado'],
  ['/historico', 'Entrar', 401, 'senha incorretos'],
  ['/entrar', 'Entrar', 400, 'Confira o e-mail'],
  ['/entrar', 'Entrar', 503, 'conectar ao serviço'],
] as const)('mostra o erro em %s ao %s com HTTP %i', async (path, action, status, message) => {
  request.mockResolvedValueOnce(new Response(null, { status }))
  open(path, false)
  credentials()
  click(action)
  expect((await screen.findByRole('alert')).textContent).toContain(message)
  expect(sessionStorage.length).toBe(0)
})

test('recusa uma senha só com espaços antes de chamar a API', () => {
  open('/cadastro', false)
  credentials()
  fireEvent.change(screen.getByLabelText('Senha'), { target: { value: ' '.repeat(12) } })
  click('Criar conta')
  expect(screen.getByRole('alert').textContent).toContain('apenas espaços')
  expect(request).not.toHaveBeenCalled()
})

test('evita repetir o cadastro se o login automático falhar', async () => {
  request.mockResolvedValueOnce(new Response()).mockRejectedValueOnce(new TypeError())
  open('/cadastro', false)
  credentials()
  click('Criar conta')
  expect((await screen.findByRole('alert')).textContent).toContain('Sua conta foi criada')
  expect(screen.getByRole('button', { name: 'Criar conta' })).toHaveProperty('disabled', true)
})

test('valida os arquivos antes de enviar e permite remover a seleção', () => {
  open('/enviar')
  const input = screen.getByLabelText('Arquivo de vídeo')
  const picker = vi.spyOn(input, 'click')
  click('Selecionar vídeo')
  expect(picker).toHaveBeenCalledOnce()
  const dropzone = input.parentElement!
  fireEvent.dragOver(dropzone)
  expect(screen.getByText('Solte o vídeo aqui')).toBeTruthy()
  fireEvent.dragLeave(dropzone)
  fireEvent.drop(dropzone, { dataTransfer: { files: [file, file] } })
  expect(screen.getByRole('alert').textContent).toContain('apenas um vídeo')
  const large = new File(['a'], 'grande.mp4')
  Object.defineProperty(large, 'size', { value: 101 * 1024 * 1024 })
  for (const [invalid, message] of [
    [new File([], 'foto.png'), 'Formato não aceito'], [new File([], file.name), 'vazio'],
    [new File([], 'a'.repeat(256) + '.mov'), '255 caracteres'], [large, '100 MiB'],
  ] as const) {
    fireEvent.change(input, { target: { files: [invalid] } })
    expect(screen.getByRole('alert').textContent).toContain(message)
  }
  fireEvent.drop(dropzone, { dataTransfer: { files: [file] } })
  click('Remover')
  expect(screen.getByText('Selecionar vídeo')).toBeTruthy()
  expect(request).not.toHaveBeenCalled()
})

test('envia com token, atualiza o histórico e filtra por nome e status', async () => {
  request.mockResolvedValueOnce(new Response(null, { status: 202 }))
    .mockResolvedValueOnce(Response.json({ videos: [{ ...video, status: 'Pending' }] }))
    .mockResolvedValueOnce(Response.json({ videos: [{ ...video, status: 'Failed' }] }))
  open('/enviar')
  fireEvent.change(screen.getByLabelText('Arquivo de vídeo'), { target: { files: [file] } })
  click('Enviar vídeo')
  await screen.findByText('Na fila', { selector: 'span' })
  const [url, options] = request.mock.calls[0]
  expect(url).toBe('/videos')
  expect(options?.method).toBe('POST')
  expect((options?.headers as Headers).get('Authorization')).toBe('Bearer token')
  expect((options?.body as FormData).get('video')).toBe(file)
  click('Atualizar histórico')
  await screen.findByText(/Falha no processamento/)
  fireEvent.change(screen.getByRole('searchbox'), { target: { value: 'outro' } })
  click('Limpar filtros')
  expect(screen.getByText(file.name)).toBeTruthy()
  fireEvent.change(screen.getByRole('combobox'), { target: { value: 'Completed' } })
  expect(screen.getByText('Nenhum vídeo encontrado')).toBeTruthy()
})

test.each([[400, 'formato'], [413, 'limite'], [500, 'confirmar'], [401, 'expirou']] as const)(
  'explica a falha de envio HTTP %i', async (status, message) => {
    request.mockResolvedValueOnce(new Response(null, { status }))
    open('/enviar')
    fireEvent.change(screen.getByLabelText('Arquivo de vídeo'), { target: { files: [file] } })
    click('Enviar vídeo')
    expect((await screen.findByRole('alert')).textContent).toContain(message)
    if (status === 401) expect(sessionStorage.length).toBe(0)
  },
)

test('consulta os detalhes com o token somente ao expandir o vídeo', async () => {
  const completed = { ...video, status: 'Completed' }
  request.mockResolvedValueOnce(Response.json({ videos: [completed] }))
    .mockResolvedValueOnce(Response.json({
      ...completed, processingStartedAt: '2026-01-01T10:00:00Z', processingFinishedAt: '2026-01-01T10:00:01.750Z',
      processingDurationSeconds: 1.75, frameCount: 12, zipAvailable: true, failureReason: null,
    }))
  open('/historico')
  await screen.findByText(file.name)
  expect(request).toHaveBeenCalledOnce()
  click('Detalhes de filme.mp4')
  await screen.findByText('1,75 s')
  const [url, options] = request.mock.calls[1]
  expect(url).toBe('/videos/123/details')
  expect((options?.headers as Headers).get('Authorization')).toBe('Bearer token')
  expect(screen.getByText('12')).toBeTruthy()
  expect(screen.getByText('Disponível')).toBeTruthy()
  click('Detalhes de filme.mp4')
  expect(screen.queryByText('1,75 s')).toBeNull()
})

test('atualiza os detalhes abertos quando o processamento falha', async () => {
  const pending = { ...video, status: 'Pending' }
  const failed = { ...video, status: 'Failed' }
  request.mockResolvedValueOnce(Response.json({ videos: [pending] }))
    .mockResolvedValueOnce(Response.json({ ...pending, zipAvailable: false }))
    .mockResolvedValueOnce(Response.json({ videos: [failed] }))
    .mockResolvedValueOnce(Response.json({ ...failed, zipAvailable: false, failureReason: 'The source video was not found.' }))
  open('/historico')
  await screen.findByText(file.name)
  click('Detalhes de filme.mp4')
  await screen.findByText('Indisponível')
  expect(screen.getAllByText('—')).toHaveLength(4)
  click('Atualizar histórico')
  await screen.findByText('O vídeo original não foi encontrado.')
})

test('mantém o histórico visível se o vídeo não existir ao abrir os detalhes', async () => {
  request.mockResolvedValueOnce(Response.json({ videos: [{ ...video, status: 'Completed' }] }))
    .mockResolvedValueOnce(new Response(null, { status: 404 }))
  open('/historico')
  await screen.findByText(file.name)
  click('Detalhes de filme.mp4')
  expect((await screen.findByRole('alert')).textContent).toContain('Vídeo não encontrado.')
  expect(screen.getByText(file.name)).toBeTruthy()
})

test('permite tentar novamente quando o histórico não carrega', async () => {
  request.mockRejectedValueOnce(new TypeError()).mockResolvedValueOnce(Response.json({ videos: [] }))
  open('/historico')
  expect((await screen.findByRole('alert')).textContent).toContain('atualizar o histórico')
  click('Atualizar histórico')
  await screen.findByText('Seu histórico está vazio')
})

test('mantém o vídeo após falha na exclusão e permite confirmar uma nova tentativa', async () => {
  request.mockResolvedValueOnce(Response.json({ videos: [{ ...video, status: 'Completed' }] }))
    .mockResolvedValueOnce(new Response(null, { status: 500 }))
    .mockResolvedValueOnce(new Response(null, { status: 204 }))
    .mockResolvedValueOnce(Response.json({ videos: [] }))
  open('/historico')
  await screen.findByText(file.name)
  const dialog = screen.getByRole('dialog', { hidden: true }) as HTMLDialogElement
  dialog.showModal = () => { dialog.open = true }
  dialog.close = () => { dialog.open = false }

  click('Excluir filme.mp4')
  click('Cancelar')
  expect(request).toHaveBeenCalledOnce()
  click('Excluir filme.mp4')
  click('Excluir vídeo')
  expect((await screen.findByRole('alert')).textContent).toContain('Não foi possível excluir')
  expect(screen.getByText(file.name)).toBeTruthy()
  click('Excluir filme.mp4')
  click('Excluir vídeo')
  await screen.findByText('Seu histórico está vazio')
  const [url, options] = request.mock.calls[2]
  expect(url).toBe('/videos/123')
  expect(options?.method).toBe('DELETE')
  expect((options?.headers as Headers).get('Authorization')).toBe('Bearer token')
})

test('baixa o ZIP e informa quando o original não existe', async () => {
  request.mockResolvedValueOnce(Response.json({ videos: [{ ...video, status: 'Completed', sizeBytes: 2 ** 20 }] }))
    .mockResolvedValueOnce(new Response('zip')).mockResolvedValueOnce(new Response(null, { status: 404 }))
  const download = vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(() => {})
  vi.spyOn(URL, 'createObjectURL').mockReturnValue('blob:archive')
  open('/historico')
  await screen.findByText(file.name)
  click('Baixar ZIP de filme.mp4')
  await waitFor(() => expect(download).toHaveBeenCalledOnce())
  expect(download.mock.contexts[0]).toHaveProperty('download', 'filme.zip')
  click('Baixar original de filme.mp4')
  expect((await screen.findByRole('alert')).textContent).toContain('Arquivo não encontrado')
  expect(request.mock.calls.map(([url]) => url)).toEqual(['/videos', '/videos/123/download', '/videos/123'])
})
