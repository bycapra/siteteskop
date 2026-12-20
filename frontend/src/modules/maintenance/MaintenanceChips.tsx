import { Chip } from '@mui/material'
import type { MaintenancePriority, MaintenanceStatus } from '../../shared/api/types'
import { maintenancePriorityLabels, maintenanceStatusLabels } from '../../shared/i18n/tr'

const statusColor: Record<MaintenanceStatus, 'info' | 'warning' | 'success' | 'default' | 'error'> = {
  Open: 'info', InProgress: 'warning', Resolved: 'success', Closed: 'default', Cancelled: 'default',
}

export function MaintenanceStatusChip({ status }: { status: MaintenanceStatus }) {
  return <Chip size="small" label={maintenanceStatusLabels[status]} color={statusColor[status]}
    variant={status === 'Closed' || status === 'Cancelled' ? 'outlined' : 'filled'} />
}

export function PriorityChip({ priority }: { priority: MaintenancePriority }) {
  if (priority === 'Normal') return null
  return <Chip size="small" variant="outlined" label={maintenancePriorityLabels[priority]}
    color={priority === 'Urgent' ? 'error' : priority === 'High' ? 'warning' : 'default'} />
}
