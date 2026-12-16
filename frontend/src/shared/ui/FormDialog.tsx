import type { ReactNode } from 'react'
import { Alert, Box, Button, Dialog, DialogActions, DialogContent, DialogTitle } from '@mui/material'

interface Props {
  open: boolean
  title: string
  submitLabel?: string
  submitting?: boolean
  error?: string | null
  maxWidth?: 'xs' | 'sm' | 'md'
  onClose: () => void
  onSubmit: () => void
  children: ReactNode
}

/** Form içeren diyalog: başlık, hata özeti, Vazgeç/Kaydet. */
export function FormDialog({ open, title, submitLabel = 'Kaydet', submitting, error, maxWidth = 'sm', onClose, onSubmit, children }: Props) {
  return (
    <Dialog open={open} onClose={submitting ? undefined : onClose} maxWidth={maxWidth} fullWidth>
      <Box component="form" noValidate onSubmit={(e) => { e.preventDefault(); onSubmit() }}>
        <DialogTitle>{title}</DialogTitle>
        <DialogContent dividers>
          {error && <Alert severity="error" sx={{ mb: 2 }} role="alert">{error}</Alert>}
          {children}
        </DialogContent>
        <DialogActions sx={{ px: 3, py: 2 }}>
          <Button onClick={onClose} color="inherit" disabled={submitting}>Vazgeç</Button>
          <Button type="submit" variant="contained" disabled={submitting}>{submitting ? 'Kaydediliyor…' : submitLabel}</Button>
        </DialogActions>
      </Box>
    </Dialog>
  )
}

/** Form alanları için responsive 2 sütunlu ızgara. */
export function FormGrid({ children }: { children: ReactNode }) {
  return <Box sx={{ display: 'grid', gap: 2, gridTemplateColumns: { xs: '1fr', sm: '1fr 1fr' }, '& .full': { gridColumn: '1 / -1' } }}>{children}</Box>
}
