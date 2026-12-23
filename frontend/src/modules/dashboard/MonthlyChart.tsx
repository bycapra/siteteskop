import { Box, Card, LinearProgress, Stack, ToggleButton, ToggleButtonGroup, Typography } from '@mui/material'
import { BarChart } from '@mui/x-charts/BarChart'
import type { CashMonth, LedgerMonth } from '../../shared/api/types'
import { fmtMoney, monthNames } from '../../shared/i18n/tr'
import { PERIODS, type Period } from './queries'

const label = (iso: string) => {
  const [y, m] = iso.split('-').map(Number)
  return `${monthNames[m - 1].slice(0, 3)} ${String(y).slice(2)}`
}

const money = (v: number | null) => (v == null ? '' : fmtMoney(v))

/** Ay ay tahakkuk, tahsilat ve gider. Dönem 3/6/9/12 ay arasında seçilir. */
export function MonthlyChart({ ledger, cash, loading, period, onPeriod }: {
  ledger: LedgerMonth[] | undefined
  cash: CashMonth[] | undefined
  loading: boolean
  period: Period
  onPeriod: (p: Period) => void
}) {
  const months = ledger ?? []
  const expenseByMonth = new Map((cash ?? []).map((c) => [c.month, c.expense]))
  const empty = months.length > 0 && months.every((m) => !m.accrued && !m.collected && !expenseByMonth.get(m.month))

  return (
    <Card sx={{ p: 3 }}>
      <Stack direction={{ xs: 'column', sm: 'row' }} spacing={1.5} sx={{ justifyContent: 'space-between', alignItems: { sm: 'center' }, mb: 1 }}>
        <Box>
          <Typography variant="h6">Aylık tahakkuk, tahsilat ve gider</Typography>
          <Typography variant="body2" color="textSecondary">İptal edilen kayıtlar düşülmüş tutarlar</Typography>
        </Box>
        <ToggleButtonGroup size="small" exclusive value={period} onChange={(_, v: Period | null) => v && onPeriod(v)} aria-label="Dönem">
          {PERIODS.map((p) => <ToggleButton key={p} value={p} sx={{ px: { xs: 1, sm: 1.5 }, fontSize: { xs: 12.5, sm: 13 }, whiteSpace: 'nowrap' }}>Son {p} ay</ToggleButton>)}
        </ToggleButtonGroup>
      </Stack>
      {loading ? <LinearProgress sx={{ my: 6 }} /> : empty ? (
        <Typography color="textSecondary" sx={{ py: 6, textAlign: 'center' }}>Seçilen dönemde tahakkuk, tahsilat ya da gider yok.</Typography>
      ) : (
        <BarChart
          height={320}
          grid={{ horizontal: true }}
          xAxis={[{ scaleType: 'band', data: months.map((m) => label(m.month)) }]}
          yAxis={[{ valueFormatter: (v: number) => v.toLocaleString('tr-TR', { notation: 'compact' }), width: 56 }]}
          series={[
            { label: 'Tahakkuk', data: months.map((m) => m.accrued), color: '#93C5FD', valueFormatter: money },
            { label: 'Tahsilat', data: months.map((m) => m.collected), color: '#2563EB', valueFormatter: money },
            { label: 'Gider', data: months.map((m) => expenseByMonth.get(m.month) ?? 0), color: '#F97316', valueFormatter: money },
          ]}
          margin={{ left: 8, right: 8 }}
        />
      )}
    </Card>
  )
}
