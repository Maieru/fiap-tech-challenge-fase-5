import { useEffect, useRef, useState } from 'react'
import { Link, useLocation, useNavigationType } from 'react-router-dom'
import { Check, CheckCircle2, ChevronDown, CircleAlert, Clock, Download, FileVideo, FileArchive, LoaderCircle, Plus, RefreshCw, Search, Trash2, Video as VideoIcon } from 'lucide-react'
import { ApiError, deleteVideo, downloadVideo, getVideoDetails, listVideos, type Video, type VideoDetails } from './api'
import { fileSize, Notice, type VideoPageProps } from './ui'

const statuses = {
  Pending: { label: 'Na fila', Icon: Clock },
  Processing: { label: 'Processando', Icon: LoaderCircle },
  Completed: { label: 'Concluído', Icon: CheckCircle2 },
  Failed: { label: 'Falhou', Icon: CircleAlert },
}

const dateFormat = new Intl.DateTimeFormat('pt-BR', { dateStyle: 'short', timeStyle: 'short' })
const processingTime = new Intl.DateTimeFormat('pt-BR', { dateStyle: 'short', timeStyle: 'medium' })

const reasons: Record<string, string> = {
  'The source video was not found.': 'O vídeo original não foi encontrado.',
  'Could not extract frames from the video.': 'Não foi possível extrair as imagens do vídeo.',
  'Video processing could not be completed.': 'Não foi possível concluir o processamento.',
}

function ProcessingDetails({ token, handleError, videoId }: VideoPageProps & { videoId: string }) {
  const [details, setDetails] = useState<VideoDetails>()
  const [error, setError] = useState('')

  useEffect(() => {
    const controller = new AbortController()
    getVideoDetails(token, videoId, controller.signal).then(result => {
      if (!controller.signal.aborted) setDetails(result)
    }).catch(reason => {
      if (controller.signal.aborted) return
      const message = reason instanceof ApiError && reason.status === 404
        ? 'Vídeo não encontrado.' : 'Não foi possível carregar os detalhes. Tente novamente.'
      setError(handleError(reason, message))
    })
    return () => controller.abort()
  }, [token, videoId, handleError])

  if (error) return <Notice message={error} />
  if (!details) return <p role="status" className="video-details">Carregando detalhes…</p>
  const seconds = details.processingDurationSeconds
  return <dl className="video-details">
    <div><dt>Início</dt><dd>{details.processingStartedAt ? processingTime.format(new Date(details.processingStartedAt)) : '—'}</dd></div>
    <div><dt>Fim</dt><dd>{details.processingFinishedAt ? processingTime.format(new Date(details.processingFinishedAt)) : '—'}</dd></div>
    <div><dt>Tempo de processamento</dt><dd>{seconds == null ? '—' : seconds.toLocaleString('pt-BR') + ' s'}</dd></div>
    <div><dt>Imagens extraídas</dt><dd>{details.frameCount?.toLocaleString('pt-BR') ?? '—'}</dd></div>
    <div><dt>ZIP</dt><dd>{details.zipAvailable ? 'Disponível' : 'Indisponível'}</dd></div>
    {details.failureReason && <div className="failure-reason">
      <dt>Motivo da falha</dt><dd>{reasons[details.failureReason] ?? details.failureReason}</dd>
    </div>}
  </dl>
}

function VideoRow({ token, handleError, video, onDeleted }: VideoPageProps & { video: Video, onDeleted: (id: string) => void }) {
  const [expanded, setExpanded] = useState(false)
  const [busy, setBusy] = useState<'original' | 'zip' | 'delete'>()
  const [error, setError] = useState('')
  const request = useRef<AbortController | null>(null)
  const confirmation = useRef<HTMLDialogElement>(null)
  const { label, Icon } = statuses[video.status]

  useEffect(() => () => request.current?.abort(), [])

  async function download(kind: 'original' | 'zip') {
    const controller = new AbortController()
    request.current = controller
    setBusy(kind)
    setError('')
    try {
      await downloadVideo(token, video, kind === 'zip', controller.signal)
    } catch (reason) {
      if (controller.signal.aborted) return
      const status = reason instanceof ApiError ? reason.status : 0
      const message = status === 404 ? 'Arquivo não encontrado.' : status === 409 ? 'O ZIP ainda não está disponível.' :
        'Não foi possível baixar o arquivo. Tente novamente.'
      setError(handleError(reason, message))
    } finally {
      setBusy(undefined)
    }
  }

  async function remove() {
    const controller = new AbortController()
    request.current = controller
    setBusy('delete')
    setError('')
    try {
      await deleteVideo(token, video.videoId, controller.signal)
      onDeleted(video.videoId)
    } catch (reason) {
      if (controller.signal.aborted) return
      if (reason instanceof ApiError && reason.status === 404) onDeleted(video.videoId)
      else setError(handleError(reason, 'Não foi possível excluir o vídeo. Tente novamente.'))
    } finally {
      confirmation.current?.close()
      setBusy(undefined)
    }
  }

  return <li>
    <div className="video-row">
      <div className="video-name">
        <span className="file-icon"><FileVideo /></span>
        <div>
          <button className="video-title" aria-label={'Detalhes de ' + video.originalName} aria-expanded={expanded}
            onClick={() => setExpanded(value => !value)}>
            <strong title={video.originalName}>{video.originalName}</strong><ChevronDown />
          </button>
          <small>{fileSize(video.sizeBytes)} · <time dateTime={video.uploadedAt}>{dateFormat.format(new Date(video.uploadedAt))}</time></small>
        </div>
      </div>
      <span className={'status ' + video.status} aria-live="polite"><Icon className={video.status === 'Processing' ? 'spin' : ''} />{label}</span>
      <div className="downloads">
        <button onClick={() => download('original')} disabled={!!busy} aria-label={'Baixar original de ' + video.originalName}>
          {busy === 'original' ? <LoaderCircle className="spin" /> : <Download />}Original
        </button>
        {video.status === 'Completed' && <button className="zip" onClick={() => download('zip')} disabled={!!busy}
          aria-label={'Baixar ZIP de ' + video.originalName}>
          {busy === 'zip' ? <LoaderCircle className="spin" /> : <FileArchive />}Baixar ZIP
        </button>}
        <button className="delete" disabled={!!busy} title="Excluir vídeo" aria-label={'Excluir ' + video.originalName}
          onClick={() => confirmation.current?.showModal()}><Trash2 /></button>
      </div>
    </div>
    {expanded && <ProcessingDetails key={video.status} videoId={video.videoId} token={token} handleError={handleError} />}
    <dialog ref={confirmation} className="confirm-delete" aria-label="Excluir vídeo"
      onCancel={event => { if (busy) event.preventDefault() }}>
      <h2>Excluir vídeo?</h2>
      <p>O arquivo “{video.originalName}” e os ZIPs gerados serão excluídos permanentemente.</p>
      <div>
        <button className="secondary" disabled={!!busy} onClick={() => confirmation.current?.close()}>Cancelar</button>
        <button className="primary" disabled={!!busy} onClick={remove}>
          {busy === 'delete' ? <LoaderCircle className="spin" /> : <Trash2 />}Excluir vídeo
        </button>
      </div>
    </dialog>
    {video.status === 'Failed' && <p className="failure">Falha no processamento. Verifique se o vídeo abre no seu dispositivo e <Link to="/enviar">envie novamente</Link>.</p>}
    <Notice message={error} />
  </li>
}

export function Library({ token, handleError }: VideoPageProps) {
  const location = useLocation()
  const navigation = useNavigationType()
  const [sent, setSent] = useState(navigation === 'PUSH' && Boolean(location.state?.uploaded))
  const [videos, setVideos] = useState<Video[]>()
  const [error, setError] = useState('')
  const [search, setSearch] = useState('')
  const [status, setStatus] = useState('')
  const [refresh, setRefresh] = useState(0)
  const [loading, setLoading] = useState(true)

  useEffect(() => {
    if (!sent) return
    const timer = setTimeout(() => setSent(false), 4500)
    return () => clearTimeout(timer)
  }, [sent])

  useEffect(() => {
    const controller = new AbortController()
    let timer: number
    async function load() {
      try {
        const result = await listVideos(token, controller.signal)
        if (controller.signal.aborted) return
        setVideos(result)
        setError('')
        if (result.some(v => v.status === 'Pending' || v.status === 'Processing')) {
          timer = window.setTimeout(load, 3000)
        }
      } catch (reason) {
        if (controller.signal.aborted) return
        setError(handleError(reason, 'Não foi possível atualizar o histórico. Nova tentativa em 10 segundos.'))
        timer = window.setTimeout(load, 10000)
      } finally {
        if (!controller.signal.aborted) setLoading(false)
      }
    }
    setLoading(true)
    void load()
    return () => { controller.abort(); clearTimeout(timer) }
  }, [token, refresh, handleError])

  function onDeleted(id: string) {
    setSent(false)
    setVideos(current => current?.filter(video => video.videoId !== id))
    setRefresh(value => value + 1)
  }

  const filtered = videos?.filter(video => (!status || video.status === status)
    && video.originalName.toLowerCase().includes(search.trim().toLowerCase()))

  return <main className="page library">
    <div className="title-line">
      <h1>Histórico</h1>
      <Link className="primary" to="/enviar"><Plus />Enviar vídeo</Link>
    </div>
    {sent && <div className="success" role="status"><Check />Vídeo enviado para processamento.</div>}
    <div className="toolbar">
      <div className="input-wrap">
        <Search /><input type="search" placeholder="Buscar vídeos" aria-label="Buscar vídeos" value={search} onChange={e => setSearch(e.target.value)} />
      </div>
      <select value={status} onChange={e => setStatus(e.target.value)} aria-label="Filtrar por status">
        <option value="">Todos os status</option>
        {Object.entries(statuses).map(([value, { label }]) => <option key={value} value={value}>{label}</option>)}
      </select>
      <button className="secondary" disabled={loading} onClick={() => setRefresh(refresh + 1)} aria-label="Atualizar histórico" title="Atualizar histórico">
        <RefreshCw className={loading ? 'spin' : ''} />
      </button>
    </div>
    <Notice message={error} />
    {!videos && loading && <div className="skeleton" role="status" aria-label="Carregando histórico" />}
    {filtered && (filtered.length ?
      <ul className="video-list">
        {filtered.map(video => <VideoRow key={video.videoId} video={video} token={token} handleError={handleError} onDeleted={onDeleted} />)}
      </ul> :
      <div className="empty">
        <VideoIcon />
        <h2>{videos?.length ? 'Nenhum vídeo encontrado' : 'Seu histórico está vazio'}</h2>
        {videos?.length ? <button className="text-link" onClick={() => { setStatus(''); setSearch('') }}>Limpar filtros</button>
          : <p>Envie seu primeiro vídeo para acompanhar o processamento aqui.</p>}
      </div>
    )}
  </main>
}
