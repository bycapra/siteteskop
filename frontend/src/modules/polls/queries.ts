import { useQuery } from '@tanstack/react-query'
import { api } from '../../shared/api/client'
import { useSite } from '../../shared/site/SiteContext'
import type { PagedResult, Poll, PollListItem, PollStatus } from '../../shared/api/types'

export const pollsUrl = '/api/polls'

export interface PollFilters { status: PollStatus | ''; page: number; pageSize: number }

/** Kullanıcının görebildiği anketler: açık olanlar önce, sonra yeni önce. */
export function usePolls({ status, page, pageSize }: PollFilters) {
  const { activeSite } = useSite()
  return useQuery({
    queryKey: ['polls', activeSite?.id, 'list', { status, page, pageSize }],
    queryFn: async () => (await api.get<PagedResult<PollListItem>>(pollsUrl, { params: { status: status || undefined, page: page + 1, pageSize } })).data,
    enabled: !!activeSite,
    placeholderData: (prev, q) => (q?.queryKey[1] === activeSite?.id ? prev : undefined),
  })
}

/** Anket ayrıntısı; sayfa açıkken süre dolarsa sonuç kendiliğinden görünsün diye yenilenir. */
export function usePoll(id: string | undefined) {
  const { activeSite } = useSite()
  return useQuery({
    queryKey: ['polls', activeSite?.id, 'detail', id],
    queryFn: async () => (await api.get<Poll>(`${pollsUrl}/${id}`)).data,
    enabled: !!activeSite && !!id,
    refetchInterval: 60_000,
  })
}

/** Menü rozeti: kullanıcının oyunu bekleyen açık anket sayısı. */
export function usePendingPollCount() {
  const { activeSite } = useSite()
  return useQuery({
    queryKey: ['polls', activeSite?.id, 'pending-count'],
    queryFn: async () => (await api.get<{ count: number }>(`${pollsUrl}/pending-count`)).data.count,
    enabled: !!activeSite,
    refetchInterval: 60_000,
  })
}

export const turnoutText = (p: Pick<PollListItem, 'votedUnits' | 'eligibleUnits'>) => `${p.votedUnits} / ${p.eligibleUnits} daire`

export const PUBLISH_WARNING = 'Yayından sonra soru, seçenekler ve kimlerin oy verebileceği değiştirilemez.'
