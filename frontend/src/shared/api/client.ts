import axios, { type AxiosError, type InternalAxiosRequestConfig } from 'axios'
import type { AuthResponse } from './types'

const ACCESS = 'st.access'
const REFRESH = 'st.refresh'
export const SITE_KEY = 'st.site'

export const tokens = {
  get access() { return localStorage.getItem(ACCESS) },
  get refresh() { return localStorage.getItem(REFRESH) },
  set(a: AuthResponse) {
    localStorage.setItem(ACCESS, a.accessToken)
    localStorage.setItem(REFRESH, a.refreshToken)
  },
  clear() {
    localStorage.removeItem(ACCESS)
    localStorage.removeItem(REFRESH)
  },
}

export const api = axios.create({ baseURL: import.meta.env.VITE_API_URL ?? '' })

// Bu yollar site bağlamı gerektirmez; eski/geçersiz bir X-Site-Id yüzünden 403 almasınlar.
const NO_SITE_HEADER = ['/api/auth', '/api/sites', '/api/users']

api.interceptors.request.use((config) => {
  const t = tokens.access
  if (t) config.headers.Authorization = `Bearer ${t}`
  const site = localStorage.getItem(SITE_KEY)
  const url = config.url ?? ''
  if (site && !NO_SITE_HEADER.some((p) => url.startsWith(p))) config.headers['X-Site-Id'] = site
  return config
})

let onSessionExpired: () => void = () => {}
export const setSessionExpiredHandler = (fn: () => void) => { onSessionExpired = fn }

let refreshing: Promise<string> | null = null

async function refreshAccess(): Promise<string> {
  const refreshToken = tokens.refresh
  if (!refreshToken) throw new Error('no refresh token')
  const { data } = await axios.post<AuthResponse>(
    `${import.meta.env.VITE_API_URL ?? ''}/api/auth/refresh`, { refreshToken })
  tokens.set(data)
  return data.accessToken
}

api.interceptors.response.use(
  (r) => r,
  async (error: AxiosError) => {
    const original = error.config as (InternalAxiosRequestConfig & { _retry?: boolean }) | undefined
    const isAuthCall = original?.url?.startsWith('/api/auth/')
    if (error.response?.status === 401 && original && !original._retry && !isAuthCall) {
      original._retry = true
      try {
        refreshing ??= refreshAccess().finally(() => { refreshing = null })
        const access = await refreshing
        original.headers.Authorization = `Bearer ${access}`
        return api(original)
      } catch {
        tokens.clear()
        onSessionExpired()
      }
    }
    return Promise.reject(error)
  },
)
