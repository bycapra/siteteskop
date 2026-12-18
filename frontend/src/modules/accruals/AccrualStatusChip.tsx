import { Chip } from '@mui/material'
import type { AccrualStatus } from '../../shared/api/types'
import { accrualStatusLabels } from '../../shared/i18n/tr'

const colors: Record<AccrualStatus, 'success' | 'default' | 'warning'> = { Active: 'success', Reversed: 'default', Reversal: 'warning' }

export function AccrualStatusChip({ status }: { status: AccrualStatus }) {
  return <Chip size="small" color={colors[status]} variant={status === 'Active' ? 'filled' : 'outlined'} label={accrualStatusLabels[status]} />
}
