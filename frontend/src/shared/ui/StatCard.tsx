import type { ReactNode } from 'react'
import { Box, Card, Skeleton, Typography } from '@mui/material'

/** Dar kartta (telefonda iki sütun, küçük dizüstünde dört sütun) simge gizlenir ve tutar küçülür; tutar hiçbir zaman taşmaz. */
const NARROW = '@container (max-width: 260px)'

export function StatCard({ label, value, hint, icon, loading }: { label: string; value: ReactNode; hint?: string; icon: ReactNode; loading?: boolean }) {
  return (
    <Card sx={{ height: '100%', containerType: 'inline-size' }}>
      <Box sx={{ p: 2.5, display: 'flex', gap: 2, alignItems: 'center', height: '100%', boxSizing: 'border-box', [NARROW]: { p: 2 } }}>
        <Box sx={{ width: 44, height: 44, borderRadius: '12px', display: 'grid', placeItems: 'center', flexShrink: 0, color: 'primary.main', bgcolor: '#E8F0FE', [NARROW]: { display: 'none' } }}>
          {icon}
        </Box>
        <Box sx={{ minWidth: 0 }}>
          <Typography variant="body2" color="textSecondary" noWrap>{label}</Typography>
          {loading ? <Skeleton width={70} height={32} /> : <Typography variant="h5" component="p" sx={{ lineHeight: 1.3, whiteSpace: 'nowrap', [NARROW]: { fontSize: '1.125rem' } }}>{value}</Typography>}
          {hint && <Typography variant="caption" component="p" color="textSecondary" sx={{ lineHeight: 1.4 }}>{hint}</Typography>}
        </Box>
      </Box>
    </Card>
  )
}
