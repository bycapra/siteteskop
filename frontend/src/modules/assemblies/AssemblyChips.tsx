import { Chip } from '@mui/material'
import type { AssemblyAgendaItem, AssemblyStatus, QuorumState } from '../../shared/api/types'
import { assemblyResultLabels, assemblyStatusLabels, quorumLabels } from '../../shared/i18n/tr'

const statusColors: Record<AssemblyStatus, 'default' | 'info' | 'success' | 'primary' | 'error'> = {
  Draft: 'default', Called: 'info', Open: 'success', Completed: 'primary', Cancelled: 'error',
}
export function AssemblyStatusChip({ status }: { status: AssemblyStatus }) {
  return <Chip size="small" color={statusColors[status]} label={assemblyStatusLabels[status]} />
}

const quorumColors: Record<QuorumState, 'default' | 'success' | 'warning' | 'error'> = { Met: 'success', NotMet: 'error', Unknown: 'warning', NotRequired: 'default' }
export function QuorumChip({ quorum }: { quorum: QuorumState }) {
  return <Chip size="small" color={quorumColors[quorum]} label={quorumLabels[quorum]} />
}

/** Karar maddesinin durumu. Bilgi maddesinde ve toplantı öncesinde çizilmez. */
export function ResultChip({ item }: { item: AssemblyAgendaItem }) {
  if (item.decisionType === 'Info') return null
  if (!item.saved) return <Chip size="small" color={item.result ? 'warning' : 'default'} label={item.result ? 'Yeniden kaydedilmeli' : 'Oylanmadı'} />
  return item.result && <Chip size="small" color={item.result === 'Accepted' ? 'success' : 'error'} label={assemblyResultLabels[item.result]} />
}
