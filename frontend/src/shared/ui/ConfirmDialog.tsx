import { Button, Dialog, DialogActions, DialogContent, DialogContentText, DialogTitle } from '@mui/material'

interface Props {
  open: boolean
  title: string
  text: string
  confirmLabel?: string
  /** Geri alınamayan işlemde kırmızı (varsayılan), sıradan onayda `primary`. */
  confirmColor?: 'error' | 'primary'
  loading?: boolean
  onConfirm: () => void
  onClose: () => void
}

export function ConfirmDialog({ open, title, text, confirmLabel = 'Sil', confirmColor = 'error', loading, onConfirm, onClose }: Props) {
  return (
    <Dialog open={open} onClose={onClose} maxWidth="xs" fullWidth>
      <DialogTitle>{title}</DialogTitle>
      <DialogContent><DialogContentText>{text}</DialogContentText></DialogContent>
      <DialogActions sx={{ px: 3, pb: 2 }}>
        <Button onClick={onClose} color="inherit">Vazgeç</Button>
        <Button onClick={onConfirm} color={confirmColor} variant="contained" disabled={loading}>{confirmLabel}</Button>
      </DialogActions>
    </Dialog>
  )
}
