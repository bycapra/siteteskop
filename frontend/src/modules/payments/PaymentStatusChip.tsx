import { Chip } from '@mui/material'
import type { PaymentStatus } from '../../shared/api/types'
import { paymentStatusLabels } from '../../shared/i18n/tr'

const colors: Record<PaymentStatus, 'success' | 'default' | 'warning'> = { Active: 'success', Reversed: 'default', Reversal: 'warning' }

export function PaymentStatusChip({ status }: { status: PaymentStatus }) {
  return <Chip size="small" color={colors[status]} variant={status === 'Active' ? 'filled' : 'outlined'} label={paymentStatusLabels[status]} />
}
