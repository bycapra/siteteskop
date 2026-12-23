import { Link as RouterLink, useParams } from 'react-router-dom'
import { Alert, Box, Button, Card, Chip, Skeleton, Stack, Tooltip, Typography } from '@mui/material'
import ArrowBackIcon from '@mui/icons-material/ArrowBack'
import AttachFileIcon from '@mui/icons-material/AttachFileOutlined'
import { getErrorMessage } from '../../shared/api/errors'
import { PageHeader } from '../../shared/ui/PageHeader'
import { fmtDay, occurrenceStatusLabels, workTaskKindLabels } from '../../shared/i18n/tr'
import { OccurrenceChip } from './WorkTaskChips'
import { downloadRecordAttachment, useWorkTask } from './queries'
import { scheduleText } from './scheduleText'

const dot: Record<string, string> = {
  Done: '#10B981', Late: '#F59E0B', Skipped: '#94A3B8', Cancelled: '#94A3B8', Missed: '#EF4444', Overdue: '#F97316', Pending: '#BFDBFE',
}

/** Görev ayrıntısı: kural özeti, sürüm geçmişi, son 30 günün işleri. */
export function WorkTaskDetailPage() {
  const { id } = useParams()
  const q = useWorkTask(id)
  if (q.isLoading) return <Skeleton variant="rounded" height={240} />
  if (q.isError || !q.data) return <Alert severity="error">{getErrorMessage(q.error)}</Alert>
  const { task: t, versions, recent } = q.data
  const chronological = [...recent].reverse()

  return (
    <>
      <Button component={RouterLink} to="/gorevler" startIcon={<ArrowBackIcon />} sx={{ mb: 1 }}>Görevler</Button>
      <PageHeader help="13-gorevler" title={t.title}
        subtitle={`${workTaskKindLabels[t.kind]} · ${scheduleText(t.schedule, t.kind)} · ${t.assigneeName ?? 'atanmamış'}`} />
      <Stack spacing={3}>
        <Card sx={{ p: 3 }}>
          <Stack direction="row" spacing={1} sx={{ mb: 1, flexWrap: 'wrap', gap: 1 }}>
            {!t.isActive && <Chip label="Pasif" />}
            {t.location && <Chip label={t.location} variant="outlined" />}
            {t.endDate && <Chip label={`Bitiş ${fmtDay(t.endDate)}`} variant="outlined" />}
            {t.nextDate && <Chip label={`Sıradaki ${fmtDay(t.nextDate)}`} color="primary" variant="outlined" />}
          </Stack>
          {t.description && <Typography sx={{ whiteSpace: 'pre-wrap' }}>{t.description}</Typography>}
          {t.kind === 'Calendar' && chronological.length > 0 && (
            <Box sx={{ mt: 2 }}>
              <Typography variant="subtitle2" sx={{ mb: 1 }}>Son 30 gün</Typography>
              <Stack direction="row" sx={{ gap: 0.5, flexWrap: 'wrap' }}>
                {chronological.map((o) => (
                  <Tooltip key={o.date} title={`${fmtDay(o.date)} · ${occurrenceStatusLabels[o.status]}`}>
                    <Box sx={{ width: 18, height: 18, borderRadius: '6px', bgcolor: dot[o.status] }} />
                  </Tooltip>
                ))}
              </Stack>
            </Box>
          )}
        </Card>

        <Card>
          <Typography variant="h6" sx={{ px: 2, pt: 2, pb: 1 }}>İşler</Typography>
          {recent.length === 0 ? <Typography color="textSecondary" sx={{ px: 2, pb: 2 }}>Son 30 günde iş yok.</Typography> : recent.map((o) => (
            <Stack key={o.date} direction={{ xs: 'column', sm: 'row' }} spacing={1.5}
              sx={{ px: 2, py: 1.25, borderTop: 1, borderColor: 'divider', alignItems: { sm: 'center' } }}>
              <Typography sx={{ width: 110 }}>{fmtDay(o.date)}</Typography>
              <Box sx={{ flex: 1 }}>
                <Typography variant="body2" color="textSecondary">
                  {o.record ? `${o.record.byName}${o.record.doneOn !== o.date ? ` · ${fmtDay(o.record.doneOn)}` : ''}` : o.assigneeName ?? 'atanmamış'}
                  {o.record?.note && ` · “${o.record.note}”`}
                </Typography>
                {o.record?.attachments.map((a) => (
                  <Button key={a.id} size="small" startIcon={<AttachFileIcon />}
                    onClick={() => void downloadRecordAttachment(t.id, o.record!.id, a.id, a.fileName)}>{a.fileName}</Button>
                ))}
              </Box>
              <OccurrenceChip status={o.status} daysOverdue={o.daysOverdue} />
            </Stack>
          ))}
        </Card>

        <Card>
          <Typography variant="h6" sx={{ px: 2, pt: 2, pb: 1 }}>Kural geçmişi</Typography>
          {[...versions].reverse().map((v, i) => (
            <Stack key={i} direction="row" spacing={2} sx={{ px: 2, py: 1.25, borderTop: 1, borderColor: 'divider' }}>
              <Typography sx={{ width: 220 }}>{fmtDay(v.validFrom)} – {v.validTo ? fmtDay(v.validTo) : 'devam ediyor'}</Typography>
              <Typography color="textSecondary">{scheduleText(v, t.kind)}</Typography>
            </Stack>
          ))}
        </Card>
      </Stack>
    </>
  )
}
