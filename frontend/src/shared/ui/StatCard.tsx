import type { ReactNode } from 'react'
import { Box, Card, Skeleton, Typography } from '@mui/material'

export function StatCard({ label, value, hint, icon, loading }: { label: string; value: ReactNode; hint?: string; icon: ReactNode; loading?: boolean }) {
  return (
    <Card sx={{ p: 2.5, display: 'flex', gap: 2, alignItems: 'center', height: '100%' }}>
      <Box sx={{ width: 48, height: 48, borderRadius: 3, display: 'grid', placeItems: 'center', flexShrink: 0, color: 'primary.main', background: 'linear-gradient(135deg,#E8F0FE,#D6E4FF)' }}>
        {icon}
      </Box>
      <Box sx={{ minWidth: 0 }}>
        <Typography variant="body2" color="text.secondary" noWrap>{label}</Typography>
        {loading ? <Skeleton width={70} height={36} /> : <Typography variant="h5" sx={{ lineHeight: 1.2 }}>{value}</Typography>}
        {hint && <Typography variant="caption" color="text.secondary">{hint}</Typography>}
      </Box>
    </Card>
  )
}
