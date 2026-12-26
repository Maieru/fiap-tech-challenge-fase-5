import { StrictMode, useEffect, useState } from 'react'
import { createRoot } from 'react-dom/client'
import { BrowserRouter, Link, Navigate, NavLink, Route, Routes, useLocation } from 'react-router-dom'
import { CloudUpload, History, LogOut } from 'lucide-react'
import '@fontsource-variable/manrope'
import './styles.css'
import { Brand } from './ui'
import { ApiError, type Session } from './api'
import { Access } from './Access'
import { Upload } from './Upload'
import { Library } from './Library'

const sessionKey = 'fiap-x.session'

function readSession(): Session | null {
  try {
    const saved = JSON.parse(sessionStorage.getItem(sessionKey) || 'null')
    if (saved?.accessToken && saved.email && Date.parse(saved.expiresAt) > Date.now()) return saved
  } catch {
    // Browsers with storage disabled can still keep the session in memory.
  }
  return null
}

function App() {
  const [session, setSession] = useState(readSession)
  const [expired, setExpired] = useState(false)
  const { pathname } = useLocation()

  function signOut(timeout = false) {
    setSession(null)
    setExpired(timeout)
  }

  useEffect(() => {
    try {
      if (session) sessionStorage.setItem(sessionKey, JSON.stringify(session))
      else sessionStorage.removeItem(sessionKey)
    } catch {
      // Continue without persistence.
    }
    if (!session) return
    const timer = setTimeout(() => signOut(true), Date.parse(session.expiresAt) - Date.now())
    return () => clearTimeout(timer)
  }, [session])

  useEffect(() => {
    const title = document.querySelector('h1')?.textContent
    document.title = title ? title + ' · FIAP X' : 'FIAP X'
    window.scrollTo(0, 0)
  }, [pathname])

  if (!session) {
    const props = { onLogin: setSession, expired }
    return <Routes>
      <Route path="/entrar" element={<Access key="login" {...props} />} />
      <Route path="/cadastro" element={<Access key="register" {...props} create />} />
      <Route path="*" element={<Navigate to="/entrar" replace />} />
    </Routes>
  }

  function handleError(error: unknown, fallback: string) {
    if (error instanceof ApiError && error.status === 401) {
      signOut(true)
      return ''
    }
    return fallback
  }

  const props = { token: session.accessToken, handleError }
  return <div className="workspace">
    <header className="topbar">
      <div className="bar-inner">
        <Link to="/enviar"><Brand /></Link>
        <nav aria-label="Principal">
          <NavLink to="/enviar"><CloudUpload />Enviar vídeo</NavLink>
          <NavLink to="/historico"><History />Histórico</NavLink>
        </nav>
        <div className="account">
          <span className="avatar" aria-hidden="true">{session.email[0].toUpperCase()}</span>
          <span title={session.email}>{session.email}</span>
          <button className="icon-button" onClick={() => signOut()} aria-label="Sair da conta" title="Sair da conta"><LogOut /></button>
        </div>
      </div>
    </header>
    <Routes>
      <Route path="/enviar" element={<Upload {...props} />} />
      <Route path="/historico" element={<Library {...props} />} />
      <Route path="*" element={<Navigate to="/enviar" replace />} />
    </Routes>
  </div>
}

createRoot(document.getElementById('root')!).render(
  <StrictMode><BrowserRouter><App /></BrowserRouter></StrictMode>,
)
