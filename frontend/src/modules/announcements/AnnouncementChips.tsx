import { Chip } from '@mui/material'
import PushPinIcon from '@mui/icons-material/PushPin'
import type { AnnouncementImportance, AnnouncementStatus } from '../../shared/api/types'
import { announcementStatusLabels, importanceLabels } from '../../shared/i18n/tr'

export function ImportanceChip({ importance }: { importance: AnnouncementImportance }) {
  if (importance === 'Normal') return null
  return <Chip size="small" color={importance === 'Urgent' ? 'error' : 'warning'} label={importanceLabels[importance]} />
}

export function StatusChip({ status }: { status: AnnouncementStatus }) {
  const color = status === 'Published' ? 'success' : status === 'Scheduled' ? 'info' : 'default'
  return <Chip size="small" variant="outlined" color={color} label={announcementStatusLabels[status]} />
}

export function PinnedChip() {
  return <Chip size="small" color="primary" variant="outlined" icon={<PushPinIcon sx={{ fontSize: 16 }} />} label="Sabit" />
}
