import { Chip } from '@mui/material'
import type { PollStatus } from '../../shared/api/types'
import { pollStatusLabels } from '../../shared/i18n/tr'

const colors: Record<PollStatus, 'default' | 'success' | 'primary' | 'error'> = { Draft: 'default', Open: 'success', Ended: 'primary', Cancelled: 'error' }

export function PollStatusChip({ status }: { status: PollStatus }) {
  return <Chip size="small" color={colors[status]} label={pollStatusLabels[status]} />
}
