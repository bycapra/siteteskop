import { createContext, useCallback, useContext, useEffect, useMemo, useState, type ReactNode } from 'react'
import { useQuery, useQueryClient } from '@tanstack/react-query'
import { api, SITE_KEY } from '../api/client'
import type { Site, SiteRole } from '../api/types'
import { useAuth } from '../auth/AuthContext'

export interface SiteOption { id: string; name: string; role: SiteRole | null }

export interface SiteState {
  sites: SiteOption[]
  activeSite: SiteOption | null
  /** Aktif sitedeki rol; SuperAdmin için null (her şeye yetkili). */
  role: SiteRole | null
  isSuperAdmin: boolean
  canManage: boolean
  isStaff: boolean
  /** Mali işler (tahakkuk, tahsilat): yönetici veya muhasebeci. */
  isFinance: boolean
  setActiveSiteId: (id: string) => void
  loading: boolean
}

const Ctx = createContext<SiteState | null>(null)
const STAFF: SiteRole[] = ['SiteManager', 'Accountant', 'Staff']

export function SiteProvider({ children }: { children: ReactNode }) {
  const { user } = useAuth()
  const qc = useQueryClient()
  const [activeId, setActiveId] = useState<string | null>(() => localStorage.getItem(SITE_KEY))

  const adminSites = useQuery({
    queryKey: ['sites', 'options'],
    queryFn: async () => (await api.get<Site[]>('/api/sites')).data,
    enabled: !!user?.isSuperAdmin,
  })

  const sites = useMemo<SiteOption[]>(() => {
    if (!user) return []
    if (user.isSuperAdmin)
      return (adminSites.data ?? []).filter((s) => s.isActive).map((s) => ({ id: s.id, name: s.name, role: null }))
    return user.memberships.map((m) => ({ id: m.siteId, name: m.siteName, role: m.role }))
  }, [user, adminSites.data])

  const loading = !!user?.isSuperAdmin && adminSites.isLoading

  // Geçerli bir site seçili değilse ilkini seç.
  useEffect(() => {
    if (loading || !user) return
    if (sites.length === 0) return
    if (!activeId || !sites.some((s) => s.id === activeId)) {
      localStorage.setItem(SITE_KEY, sites[0].id)
      setActiveId(sites[0].id)
    }
  }, [sites, activeId, loading, user])

  const setActiveSiteId = useCallback((id: string) => {
    localStorage.setItem(SITE_KEY, id)
    setActiveId(id)
    // Siteye bağlı tüm sunucu verisini yeniden çek.
    void qc.invalidateQueries({ predicate: (q) => q.queryKey[0] !== 'sites' })
  }, [qc])

  const value = useMemo<SiteState>(() => {
    const activeSite = sites.find((s) => s.id === activeId) ?? null
    const isSuperAdmin = !!user?.isSuperAdmin
    const role = activeSite?.role ?? null
    // İlk girişte site bir sonraki çizimde seçilir; o ana dek rol bilinmediğinden sayfa korumaları beklemelidir.
    const selecting = sites.length > 0 && !activeSite
    return {
      sites, activeSite, role, isSuperAdmin, loading: loading || selecting, setActiveSiteId,
      canManage: isSuperAdmin || role === 'SiteManager',
      isStaff: isSuperAdmin || (role !== null && STAFF.includes(role)),
      isFinance: isSuperAdmin || role === 'SiteManager' || role === 'Accountant',
    }
  }, [sites, activeId, user, loading, setActiveSiteId])

  return <Ctx.Provider value={value}>{children}</Ctx.Provider>
}

export function useSite() {
  const c = useContext(Ctx)
  if (!c) throw new Error('useSite, SiteProvider içinde kullanılmalı')
  return c
}
