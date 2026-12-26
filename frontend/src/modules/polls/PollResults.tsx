import { Box, LinearProgress, Stack, Typography } from '@mui/material'
import type { Poll } from '../../shared/api/types'
import { fmtNumber } from '../../shared/i18n/tr'

/** Biten anketin sonucu: seçenek başına daire sayısı ve yüzde (çubuk yalnızca görsel destektir). */
export function PollResults({ poll }: { poll: Poll }) {
  return (
    <>
      {poll.votedUnits === 0 && <Typography color="textSecondary" sx={{ mb: 2 }}>Bu ankette oy kullanılmadı.</Typography>}
      <Stack component="ul" spacing={2} sx={{ m: 0, p: 0, listStyle: 'none' }}>
        {poll.options.map((o) => (
          <Box component="li" key={o.id}>
            <Stack direction="row" spacing={2} sx={{ justifyContent: 'space-between', mb: 0.5 }}>
              <Typography sx={{ fontWeight: 600, minWidth: 0, overflowWrap: 'anywhere' }}>{o.text}</Typography>
              <Typography sx={{ whiteSpace: 'nowrap' }}>{o.votes ?? 0} daire · %{fmtNumber(o.percent ?? 0, 1)}</Typography>
            </Stack>
            <LinearProgress variant="determinate" value={o.percent ?? 0} aria-hidden sx={{ height: 10, borderRadius: '5px', bgcolor: '#E9EEF6' }} />
          </Box>
        ))}
      </Stack>
      <Typography variant="body2" color="textSecondary" sx={{ mt: 2.5 }}>
        Anket fikir almak içindir, genel kurul kararı yerine geçmez.
      </Typography>
    </>
  )
}
