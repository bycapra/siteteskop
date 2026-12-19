import { useQuery } from '@tanstack/react-query'
import { api } from '../../shared/api/client'
import type { CashAccount, CashCategory, CashEntryKind } from '../../shared/api/types'
import { useSite } from '../../shared/site/SiteContext'

/** Sitenin kasa/banka hesapları (bakiyeleriyle). İlk çağrıda sunucu "Kasa" hesabını oluşturur. */
export function useCashAccounts(enabled = true) {
  const { activeSite } = useSite()
  return useQuery({
    queryKey: ['cash', activeSite?.id, 'accounts'],
    queryFn: async () => (await api.get<CashAccount[]>('/api/cash-accounts')).data,
    enabled: enabled && !!activeSite,
  })
}

/** Gelir/gider kategorileri (pasifler dahil; seçim listelerinde filtrelenir). */
export function useCashCategories(kind?: CashEntryKind, enabled = true) {
  const { activeSite } = useSite()
  return useQuery({
    queryKey: ['cash', activeSite?.id, 'categories', kind ?? 'all'],
    queryFn: async () => (await api.get<CashCategory[]>('/api/cash-categories', { params: { kind } })).data,
    enabled: enabled && !!activeSite,
  })
}
