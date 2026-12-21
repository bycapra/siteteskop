import { useQuery } from '@tanstack/react-query'
import { api } from '../../shared/api/client'
import type { PagedResult } from '../../shared/api/types'

export interface Area { id: string; name: string; opens: number; closes: number; isActive: boolean }
export interface Booking { id: string; areaName: string; date: string; hour: number }
interface Calendar { areas: Area[]; today: string; lastDate: string }
interface Slot { hour: number; taken: boolean; mine: boolean; reservationId: string | null; memberName: string | null }

export const areasUrl = '/api/common-areas'
export const bookingsUrl = '/api/reservations'
export const time = (hour: number) => String(hour).padStart(2, '0') + ':00'
export const interval = (hour: number) => time(hour) + ' – ' + time(hour + 1)

export function useCalendar(siteId: string) {
  return useQuery({
    queryKey: ['reservations', siteId, 'areas'],
    queryFn: async () => (await api.get<Calendar>(areasUrl)).data,
    refetchInterval: 60_000,
  })
}

export function useDay(siteId: string, areaId: string | undefined, date: string) {
  return useQuery({
    queryKey: ['reservations', siteId, areaId, date],
    enabled: !!areaId && !!date,
    queryFn: async () => (await api.get<Slot[]>(bookingsUrl + '/day', { params: { areaId, date } })).data,
    refetchInterval: 30_000,
  })
}

export function useMine(siteId: string, page: number) {
  return useQuery({
    queryKey: ['reservations', siteId, 'mine', page],
    queryFn: async () => (await api.get<PagedResult<Booking>>(bookingsUrl + '/mine', { params: { page, pageSize: 5 } })).data,
    refetchInterval: 60_000,
  })
}
