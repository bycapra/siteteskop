import { Link as RouterLink, useNavigate } from 'react-router-dom'
import { Box, Button, Card, Stack, Typography } from '@mui/material'
import TaskIcon from '@mui/icons-material/TaskAltOutlined'
import { useWorkTaskSummary } from './queries'

function Count({ label, value, color, onClick }: { label: string; value: string | number | undefined; color: string; onClick: () => void }) {
  return (
    <Box component="button" type="button" onClick={onClick}
      sx={{ textAlign: 'left', p: 1.5, borderRadius: 2.5, border: 1, borderColor: 'divider', bgcolor: '#fff', cursor: 'pointer', font: 'inherit',
        '&:hover': { borderColor: color } }}>
      <Typography variant="h5" sx={{ fontWeight: 800, color, fontVariantNumeric: 'tabular-nums' }}>{value ?? '–'}</Typography>
      <Typography variant="body2" color="text.secondary">{label}</Typography>
    </Box>
  )
}

/** Genel bakış: bugün yapılan / toplam, bu hafta kaçırılan, gecikmiş. */
export function WorkTasksWidget() {
  const nav = useNavigate()
  const s = useWorkTaskSummary().data
  const go = () => nav('/gorevler')
  return (
    <Card sx={{ p: 3 }}>
      <Stack direction="row" sx={{ alignItems: 'center', justifyContent: 'space-between', mb: 2 }}>
        <Stack direction="row" spacing={1} sx={{ alignItems: 'center' }}>
          <TaskIcon color="primary" />
          <Typography variant="h6">Görevler</Typography>
        </Stack>
        <Button component={RouterLink} to="/gorevler" size="small">Bugün</Button>
      </Stack>
      <Box sx={{ display: 'grid', gap: 1.5, gridTemplateColumns: { xs: '1fr 1fr', md: 'repeat(3, 1fr)' } }}>
        <Count label="Bugün yapıldı" value={s ? `${s.todayDone}/${s.todayTotal}` : undefined} color="#059669" onClick={go} />
        <Count label="Bu hafta kaçırıldı" value={s?.missedThisWeek} color="#DC2626" onClick={go} />
        <Count label="Gecikmiş" value={s?.overdue} color="#D97706" onClick={go} />
      </Box>
    </Card>
  )
}
