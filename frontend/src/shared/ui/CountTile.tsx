import { Box, Typography } from '@mui/material'

interface Props {
  label: string
  value: string | number | undefined
  /** Değer sıfırdan büyükken kullanılan durum rengi; sıfır her zaman nötrdür, boşuna alarm vermez. */
  color: string
  onClick?: () => void
}

/** Bir kartın içindeki küçük sayaç. `onClick` verilirse düğme olur. */
export function CountTile({ label, value, color, onClick }: Props) {
  return (
    <Box {...(onClick ? { component: 'button', type: 'button', onClick } : {})}
      sx={{
        textAlign: 'left', px: 2, py: 1.5, borderRadius: '10px', border: '1px solid transparent', bgcolor: 'background.default',
        ...(onClick && { cursor: 'pointer', transition: 'border-color .15s, background-color .15s', '&:hover': { borderColor: 'primary.light', bgcolor: '#EDF3FF' } }),
      }}>
      <Typography variant="h5" component="p" sx={{ color: value ? color : 'text.secondary', fontVariantNumeric: 'tabular-nums' }}>{value ?? '–'}</Typography>
      <Typography variant="body2" color="textSecondary">{label}</Typography>
    </Box>
  )
}
