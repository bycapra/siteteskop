import type { ReactNode } from 'react'
import { Box, Typography } from '@mui/material'

export function EmptyState({ icon, title, text, action }: { icon: ReactNode; title: string; text?: string; action?: ReactNode }) {
  return (
    <Box sx={{ textAlign: 'center', py: 8, px: 2 }}>
      <Box sx={{ width: 64, height: 64, mx: 'auto', mb: 2, borderRadius: '50%', display: 'grid', placeItems: 'center', bgcolor: 'primary.50', backgroundColor: '#E8F0FE', color: 'primary.main', '& svg': { fontSize: 32 } }}>
        {icon}
      </Box>
      <Typography variant="h6">{title}</Typography>
      {text && <Typography color="text.secondary" sx={{ mt: 0.5, mb: 2.5, maxWidth: 420, mx: 'auto' }}>{text}</Typography>}
      {action}
    </Box>
  )
}
