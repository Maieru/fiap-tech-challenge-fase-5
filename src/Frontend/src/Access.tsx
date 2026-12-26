import { useState, type FormEvent } from 'react'
import { Link, useNavigate } from 'react-router-dom'
import { ArrowRight, Eye, EyeOff, LoaderCircle, LockKeyhole, Mail } from 'lucide-react'
import { ApiError, login, register, type Session } from './api'
import { Brand, Notice } from './ui'

type Props = { create?: boolean; expired: boolean; onLogin: (session: Session) => void }

export function Access({ create, expired, onLogin }: Props) {
  const [visible, setVisible] = useState(false)
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  const [registered, setRegistered] = useState(false)
  const navigate = useNavigate()

  async function submit(event: FormEvent) {
    event.preventDefault()
    const address = email.trim().toLowerCase()
    if (busy) return
    if (!password.trim() || (create && password.length < 12)) {
      setError(create ? 'Use uma senha de 12 a 128 caracteres que não contenha apenas espaços.' : 'Digite sua senha.')
      return
    }
    setError('')
    setBusy(true)
    let created = false
    try {
      if (create) {
        await register(address, password)
        created = true
      }
      const session = await login(address, password)
      onLogin(session)
      await navigate('/enviar', { replace: true })
    } catch (reason) {
      const status = reason instanceof ApiError ? reason.status : 0
      if (created) {
        setRegistered(true)
        setError('Sua conta foi criada. Entre com o e-mail e a senha que você cadastrou.')
      } else if (status === 409) setError('Este e-mail já está cadastrado. Entre com sua senha.')
      else if (status === 401) setError('E-mail ou senha incorretos. Confira os dados e tente novamente.')
      else if (status === 400) setError('Confira o e-mail e a senha e tente novamente.')
      else setError('Não foi possível conectar ao serviço. Tente novamente em instantes.')
    } finally {
      setBusy(false)
    }
  }

  return <main className="access">
    <aside className="poster">
      <Brand />
      <div className="viewfinder" aria-hidden="true">
        <span>00:00:01:00</span><i /><i /><i /><i />
      </div>
      <div className="caption">
        <p>Seu vídeo,<br />quadro a quadro.</p>
        <span>Extraia uma imagem por segundo e baixe tudo em um ZIP.</span>
      </div>
    </aside>
    <section className="form-panel">
      <form onSubmit={submit} className="auth-form">
        <h1>{create ? 'Criar conta' : 'Entrar na sua conta'}</h1>
        <p>{create ? 'Cadastre-se para começar a processar seus vídeos.' : 'Use seu e-mail e senha para acessar o FIAP X.'}</p>
        <Notice message={error || (expired && !create ? 'Sua sessão expirou. Entre novamente.' : '')} />
        <div className="field">
          <label htmlFor="email">E-mail</label>
          <div className="input-wrap">
            <Mail />
            <input id="email" type="email" autoComplete="email" placeholder="seu@email.com" required maxLength={254}
              value={email} onChange={event => setEmail(event.target.value)} disabled={busy} />
          </div>
        </div>
        <div className="field">
          <label htmlFor="password">Senha</label>
          <div className="input-wrap">
            <LockKeyhole />
            <input id="password" type={visible ? 'text' : 'password'} autoComplete={create ? 'new-password' : 'current-password'}
              placeholder={create ? 'Crie sua senha' : 'Digite sua senha'} required maxLength={128} minLength={create ? 12 : 1}
              aria-describedby={create ? 'password-help' : undefined} disabled={busy}
              value={password} onChange={event => setPassword(event.target.value)} />
            <button type="button" className="icon-button" aria-label={visible ? 'Ocultar senha' : 'Mostrar senha'}
              onClick={() => setVisible(!visible)}>{visible ? <EyeOff /> : <Eye />}</button>
          </div>
          {create && <small id="password-help">Use de 12 a 128 caracteres.</small>}
        </div>
        <button type="submit" className="primary" disabled={busy || registered}>
          {busy ? <LoaderCircle className="spin" /> : null}
          {create ? busy ? 'Criando conta…' : 'Criar conta' : busy ? 'Entrando…' : 'Entrar'}
          {!busy && <ArrowRight />}
        </button>
        <div className="switch">
          {create ? 'Já tem uma conta? ' : 'Não tem uma conta? '}
          <Link to={create ? '/entrar' : '/cadastro'}>{create ? 'Entrar' : 'Criar conta'}</Link>
        </div>
      </form>
    </section>
  </main>
}
