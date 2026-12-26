import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from '../../shared/api/client'
import { invalidateAssemblies } from '../../shared/api/invalidate'
import { useSite } from '../../shared/site/SiteContext'
import type { Assembly, AssemblyListItem, AssemblyOwner, AssemblyStatus, AssemblyTally, PagedResult } from '../../shared/api/types'

export const assembliesUrl = '/api/assemblies'

export interface AssemblyFilters { status: AssemblyStatus | ''; page: number; pageSize: number }

export function useAssemblies({ status, page, pageSize }: AssemblyFilters) {
  const { activeSite } = useSite()
  return useQuery({
    queryKey: ['assemblies', activeSite?.id, 'list', { status, page, pageSize }],
    queryFn: async () => (await api.get<PagedResult<AssemblyListItem>>(assembliesUrl, { params: { status: status || undefined, page: page + 1, pageSize } })).data,
    enabled: !!activeSite,
    placeholderData: (prev, q) => (q?.queryKey[1] === activeSite?.id ? prev : undefined),
  })
}

/** Toplantı açıkken sık yenilenir: kapıda birden çok cihaz katılım işaretleyebilir. */
export function useAssembly(id: string | undefined) {
  const { activeSite } = useSite()
  return useQuery({
    queryKey: ['assemblies', activeSite?.id, 'detail', id],
    queryFn: async () => (await api.get<Assembly>(`${assembliesUrl}/${id}`)).data,
    enabled: !!activeSite && !!id,
    refetchInterval: (q) => (q.state.data?.status === 'Open' ? 15_000 : false),
  })
}

/** Toplantıyı değiştiren istek; yanıt güncel toplantıyı taşır ve ekrana doğrudan yazılır. */
export function useAssemblyChange<T>(id: string, request: (input: T) => Promise<{ data: Assembly }>, onSuccess?: () => void) {
  const qc = useQueryClient()
  const { activeSite } = useSite()
  return useMutation({
    mutationFn: async (input: T) => (await request(input)).data,
    onSuccess: async (updated) => {
      // Yoldaki eski yenileme yanıtı yeni veriyi ezmesin.
      await qc.cancelQueries({ queryKey: ['assemblies', activeSite?.id, 'detail', id] })
      qc.setQueryData(['assemblies', activeSite?.id, 'detail', id], updated)
      onSuccess?.()
    },
    onSettled: () => invalidateAssemblies(qc),
  })
}

export const UNKNOWN_OWNER = 'Maliki kayıtlı değil'
export const ownerName = (o: AssemblyOwner) => o.name ?? UNKNOWN_OWNER
export const ownerUnits = (o: AssemblyOwner) => o.units.map((u) => `${u.blockName} / ${u.unitNumber}`).join(', ')

const normalize = (s: string) => s.toLocaleLowerCase('tr-TR')
export const matchesOwner = (o: AssemblyOwner, search: string) => !search.trim() || normalize(`${ownerName(o)} ${ownerUnits(o)}`).includes(normalize(search.trim()))

const day = (iso: string) => Math.floor((new Date(iso).getTime() + 3 * 3_600_000) / 86_400_000)
/** Çağrı ile ilk toplantı arasında 15 günden az mı kalıyor (Kat Mülkiyeti Kanunu md. 29). */
export const isShortNotice = (firstAt: string, from = new Date().toISOString()) => day(firstAt) - day(from) < 15

export const CALL_NOTICE = 'Uygulamadaki çağrı yasal tebliğ yerine geçmez. Çağrı belgesini maliklere imza karşılığında ya da taahhütlü mektupla ulaştırın.'
export const SHORT_NOTICE = 'İlk toplantıya 15 günden az var. Kanun, çağrının en az 15 gün önce bildirilmesini ister.'

export const tallyText = (t: AssemblyTally) => `Kabul ${t.yes} · Ret ${t.no} · Çekimser ${t.abstain}${t.excluded ? ` · Oya katılamaz ${t.excluded}` : ''}`
