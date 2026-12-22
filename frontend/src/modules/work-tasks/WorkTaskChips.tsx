import { Chip } from '@mui/material'
import type { OccurrenceStatus } from '../../shared/api/types'
import { occurrenceStatusLabels } from '../../shared/i18n/tr'

const colors: Record<OccurrenceStatus, { bg: string; fg: string }> = {
  Pending: { bg: '#EFF4FF', fg: '#1D4ED8' },
  Done: { bg: '#ECFDF5', fg: '#047857' },
  Late: { bg: '#FEF3C7', fg: '#92400E' },
  Skipped: { bg: '#F1F5F9', fg: '#475569' },
  Cancelled: { bg: '#F1F5F9', fg: '#475569' },
  Missed: { bg: '#FEE2E2', fg: '#B91C1C' },
  Overdue: { bg: '#FFEDD5', fg: '#C2410C' },
}

export function OccurrenceChip({ status, daysOverdue }: { status: OccurrenceStatus; daysOverdue?: number }) {
  const label = status === 'Overdue' && daysOverdue ? `${occurrenceStatusLabels.Overdue} · ${daysOverdue} gün` : occurrenceStatusLabels[status]
  return <Chip size="small" label={label} sx={{ fontWeight: 700, bgcolor: colors[status].bg, color: colors[status].fg }} />
}
