import { useQuery } from '@tanstack/react-query'
import { Link as RouterLink, useNavigate } from 'react-router-dom'
import { Box, Button, Card, LinearProgress, List, ListItemButton, ListItemText, Stack, Typography } from '@mui/material'
import { api } from '../../shared/api/client'
import type { AnnouncementListItem, PagedResult } from '../../shared/api/types'
import { useSite } from '../../shared/site/SiteContext'
import { fmtDateTime } from '../../shared/i18n/tr'
import { ImportanceChip, PinnedChip } from './AnnouncementChips'

/** Genel bakış kartı: yayındaki son duyurular. */
export function LatestAnnouncements({ limit = 4 }: { limit?: number }) {
  const { activeSite } = useSite()
  const nav = useNavigate()
  const q = useQuery({
    queryKey: ['announcements', activeSite?.id, 'latest', limit],
    queryFn: async () => (await api.get<PagedResult<AnnouncementListItem>>('/api/announcements', {
      params: { status: 'Published', pageSize: limit },
    })).data.items.filter((a) => a.status === 'Published'),
    enabled: !!activeSite,
  })

  return (
    <Card sx={{ p: 3 }}>
      <Stack direction="row" sx={{ alignItems: 'center', justifyContent: 'space-between', mb: 1 }}>
        <Typography variant="h6">Son duyurular</Typography>
        <Button size="small" component={RouterLink} to="/duyurular">Tümü</Button>
      </Stack>
      {q.isLoading ? <LinearProgress /> : !q.data?.length ? (
        <Typography color="textSecondary">Yayında duyuru yok.</Typography>
      ) : (
        <List disablePadding>
          {q.data.map((a) => (
            <ListItemButton key={a.id} onClick={() => nav('/duyurular')} sx={{ borderRadius: '10px', px: 1, mx: -1 }}>
              <ListItemText
                primary={
                  <Stack direction="row" spacing={1} sx={{ alignItems: 'center', flexWrap: 'wrap', gap: 0.5 }}>
                    {!a.isRead && <Box aria-label="Okunmadı" sx={{ width: 8, height: 8, borderRadius: '50%', bgcolor: 'primary.main' }} />}
                    <Typography sx={{ fontWeight: a.isRead ? 600 : 800 }}>{a.title}</Typography>
                    {a.isPinned && <PinnedChip />}
                    <ImportanceChip importance={a.importance} />
                  </Stack>
                }
                secondary={fmtDateTime(a.publishAt)} />
            </ListItemButton>
          ))}
        </List>
      )}
    </Card>
  )
}
