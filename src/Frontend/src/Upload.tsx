import { useEffect, useRef, useState, type DragEvent } from 'react'
import { useNavigate } from 'react-router-dom'
import { ArrowRight, CloudUpload, FileVideo, LoaderCircle, X } from 'lucide-react'
import { ApiError, uploadVideo } from './api'
import { fileSize, Notice, type VideoPageProps } from './ui'

const extensions = ['mp4', 'avi', 'mov', 'mkv', 'wmv', 'flv', 'webm']
const accept = extensions.map(ext => '.' + ext).join(',')

function validationError(file: File) {
  if (!extensions.some(ext => file.name.toLowerCase().endsWith('.' + ext))) return 'Formato não aceito. Escolha um dos formatos indicados.'
  if (file.name.length > 255) return 'O nome do arquivo deve ter até 255 caracteres.'
  if (!file.size) return 'Esse arquivo está vazio. Escolha outro vídeo.'
  if (file.size > 100 * 1024 * 1024) return 'O vídeo ultrapassa 100 MiB. Escolha um arquivo menor.'
  return ''
}

export function Upload({ token, handleError }: VideoPageProps) {
  const [file, setFile] = useState<File>()
  const [dragging, setDragging] = useState(false)
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  const input = useRef<HTMLInputElement>(null)
  const request = useRef<AbortController | null>(null)
  const navigate = useNavigate()

  useEffect(() => () => request.current?.abort(), [])

  function select(files: FileList | null) {
    if (!files?.length || busy) return
    const message = files.length > 1 ? 'Selecione apenas um vídeo por vez.' : validationError(files[0])
    setError(message)
    setFile(message ? undefined : files[0])
  }

  function drop(event: DragEvent) {
    event.preventDefault()
    setDragging(false)
    select(event.dataTransfer.files)
  }

  async function upload() {
    if (!file || busy) return
    const controller = new AbortController()
    request.current = controller
    setError('')
    setBusy(true)
    try {
      await uploadVideo(token, file, controller.signal)
      await navigate('/historico', { state: { uploaded: true } })
    } catch (reason) {
      if (controller.signal.aborted) return
      const status = reason instanceof ApiError ? reason.status : 0
      const message = status === 413 ? 'O vídeo ultrapassa o limite de envio.' :
        status === 400 ? 'Confira o formato e o tamanho do arquivo.' :
          'Não foi possível confirmar o envio. Confira o histórico antes de tentar novamente.'
      setError(handleError(reason, message))
      setBusy(false)
    }
  }

  return <main className="page upload">
    <h1>Enviar vídeo</h1>
    <p>Extraia um quadro por segundo e baixe as imagens em um arquivo ZIP.</p>
    <div className={'dropzone' + (dragging ? ' dragging' : '')}
      onDragOver={event => { event.preventDefault(); if (!busy) setDragging(true) }}
      onDragLeave={event => { if (!(event.relatedTarget instanceof Node) || !event.currentTarget.contains(event.relatedTarget)) setDragging(false) }}
      onDrop={drop}>
      <input type="file" ref={input} accept={accept} hidden aria-label="Arquivo de vídeo"
        onChange={event => { select(event.target.files); event.target.value = '' }} />
      {file ? <>
        <FileVideo className="chosen-icon" />
        <h2 className="filename">{file.name}</h2>
        <p>{fileSize(file.size)}</p>
        <div className="actions">
          {!busy && <button className="secondary" onClick={() => { setFile(undefined); setError('') }}><X />Remover</button>}
          <button className="primary" onClick={upload} disabled={busy}>
            {busy ? <><LoaderCircle className="spin" />Enviando…</> : <>Enviar vídeo<ArrowRight /></>}
          </button>
        </div>
        {busy && <small role="status">Mantenha esta tela aberta até o envio terminar.</small>}
      </> : <>
        <div className="frames" aria-hidden="true"><span /><span /><span /></div>
        <h2>{dragging ? 'Solte o vídeo aqui' : 'Arraste seu vídeo para cá'}</h2>
        <p>ou escolha um arquivo do seu dispositivo</p>
        <button className="primary" onClick={() => input.current?.click()}><CloudUpload />Selecionar vídeo</button>
      </>}
    </div>
    <Notice message={error} />
    <div className="limits"><span>{extensions.join(', ').toUpperCase()}</span><span>Até 100 MiB por vídeo</span></div>
  </main>
}
