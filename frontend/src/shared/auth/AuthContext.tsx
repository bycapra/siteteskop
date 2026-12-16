import { createContext, useCallback, useContext, useEffect, useMemo, useState, type ReactNode } from 'react'
import { useQueryClient } from '@tanstack/react-query'
import { api, setSessionExpiredHandler, tokens, SITE_KEY } from '../api/client'
import type { AuthResponse, Me } from '../api/types'

interface AuthState {
  user: Me | null
  loading: boolean
  login: (email: string, password: string) => Promise<void>
  logout: () => Promise<void>
}

const Ctx = createContext<AuthState | null>(null)

export function AuthProvider({ children }: { children: ReactNode }) {
  const qc = useQueryClient()
  const [user, setUser] = useState<Me | null>(null)
  const [loading, setLoading] = useState(() => !!tokens.access)

  const reset = useCallback(() => {
    tokens.clear()
    localStorage.removeItem(SITE_KEY)
    setUser(null)
    qc.clear()
  }, [qc])

  useEffect(() => {
    setSessionExpiredHandler(reset)
    if (!tokens.access) return
    api.get<Me>('/api/auth/me')
      .then((r) => setUser(r.data))
      .catch(() => reset())
      .finally(() => setLoading(false))
  }, [reset])

  const login = useCallback(async (email: string, password: string) => {
    const { data } = await api.post<AuthResponse>('/api/auth/login', { email, password })
    tokens.set(data)
    const me = await api.get<Me>('/api/auth/me')
    setUser(me.data)
  }, [])

  const logout = useCallback(async () => {
    const refreshToken = tokens.refresh
    if (refreshToken) await api.post('/api/auth/logout', { refreshToken }).catch(() => {})
    reset()
  }, [reset])

  const value = useMemo(() => ({ user, loading, login, logout }), [user, loading, login, logout])
  return <Ctx.Provider value={value}>{children}</Ctx.Provider>
}

export function useAuth() {
  const c = useContext(Ctx)
  if (!c) throw new Error('useAuth, AuthProvider içinde kullanılmalı')
  return c
}
