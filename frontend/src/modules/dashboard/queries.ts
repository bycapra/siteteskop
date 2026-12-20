import { useQuery } from '@tanstack/react-query'
import { api } from '../../shared/api/client'
import type {
  CashEntryPage, CashMonth, LedgerMonth, LedgerSummary, MyUnitLedger, PagedResult, Payment, UnitBalance,
} from '../../shared/api/types'
import { useSite } from '../../shared/site/SiteContext'

/** Grafikte seçilebilen dönemler (ay). */
export const PERIODS = [3, 6, 9, 12] as const
export type Period = (typeof PERIODS)[number]

const PERIOD_KEY = 'siteteskop.dashboard.months'

export function loadPeriod(): Period {
  const saved = Number(localStorage.getItem(PERIOD_KEY))
  return (PERIODS as readonly number[]).includes(saved) ? (saved as Period) : 12
}
export const savePeriod = (p: Period) => localStorage.setItem(PERIOD_KEY, String(p))

/** Finans rolleri için site geneli özetler. Anahtarlar 'ledger' / 'cash' / 'payments' altında: invalidateLedger yeniler. */
export function useFinanceOverview(months: Period) {
  const { activeSite, isFinance } = useSite()
  const siteId = activeSite?.id
  const enabled = !!siteId && isFinance

  const summary = useQuery({
    queryKey: ['ledger', siteId, 'summary'],
    queryFn: async () => (await api.get<LedgerSummary>('/api/ledger/summary')).data,
    enabled,
  })
  const ledgerMonths = useQuery({
    queryKey: ['ledger', siteId, 'monthly', months],
    queryFn: async () => (await api.get<LedgerMonth[]>('/api/ledger/monthly', { params: { months } })).data,
    enabled,
  })
  const cashMonths = useQuery({
    queryKey: ['cash', siteId, 'monthly', months],
    queryFn: async () => (await api.get<CashMonth[]>('/api/cash-entries/monthly', { params: { months } })).data,
    enabled,
  })
  const debtors = useQuery({
    queryKey: ['ledger', siteId, 'units', 'top-debtors'],
    queryFn: async () => (await api.get<PagedResult<UnitBalance>>('/api/ledger/units',
      { params: { onlyDebtors: true, sort: 'debt', page: 1, pageSize: 5 } })).data.items,
    enabled,
  })
  const payments = useQuery({
    queryKey: ['payments', siteId, 'recent'],
    queryFn: async () => (await api.get<PagedResult<Payment>>('/api/payments', { params: { page: 1, pageSize: 5 } })).data.items,
    enabled,
  })
  const entries = useQuery({
    queryKey: ['cash', siteId, 'entries', 'recent'],
    queryFn: async () => (await api.get<CashEntryPage>('/api/cash-entries', { params: { page: 1, pageSize: 5 } })).data.items,
    enabled,
  })
  return { summary, ledgerMonths, cashMonths, debtors, payments, entries }
}

/** Sakinin (giriş yapan kullanıcının) halen oturduğu bölümlerin carisi. */
export function useMyLedger() {
  const { activeSite } = useSite()
  return useQuery({
    queryKey: ['ledger', activeSite?.id, 'mine'],
    queryFn: async () => (await api.get<MyUnitLedger[]>('/api/ledger/mine')).data,
    enabled: !!activeSite,
  })
}
