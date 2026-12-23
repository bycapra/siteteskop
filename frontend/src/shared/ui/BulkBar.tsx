import { useState } from 'react'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { Alert, Button, Stack, Typography } from '@mui/material'
import DeleteSweepIcon from '@mui/icons-material/DeleteSweepOutlined'
import { api } from '../api/client'
import { getErrorMessage } from '../api/errors'
import { ConfirmDialog } from './ConfirmDialog'

interface Options {
  /** Toplu silme uç noktası, ör. /api/units/bulk-delete */
  url: string
  /** Başarıdan sonra geçersiz kılınacak sorgu anahtarı önekleri. */
  invalidate: string[]
  onDone: () => void
}

export function useBulkDelete({ url, invalidate, onDone }: Options) {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (ids: string[]) => api.post<{ deletedCount: number }>(url, { ids }),
    onSuccess: () => {
      invalidate.forEach((k) => void qc.invalidateQueries({ queryKey: [k] }))
      onDone()
    },
  })
}

interface BarProps {
  count: number
  noun: string
  confirmText: string
  confirmLabel?: string
  loading: boolean
  error: unknown
  onClear: () => void
  onConfirm: () => void
}

/** Seçim yapıldığında görünen toplu işlem çubuğu + onay diyaloğu. Telefonda uzun kart listesi kayarken üstte sabit kalır. */
export function BulkBar({ count, noun, confirmText, confirmLabel = 'Sil', loading, error, onClear, onConfirm }: BarProps) {
  const [open, setOpen] = useState(false)
  if (count === 0 && !error) return null
  return (
    <>
      {error != null && <Alert severity="error" sx={{ mb: 2 }}>{getErrorMessage(error)}</Alert>}
      {count > 0 && (
        <Stack direction="row" spacing={2} role="region" aria-label="Toplu işlemler"
          sx={{ position: { xs: 'sticky', md: 'static' }, top: 80, zIndex: 2, mb: 2, px: 2, py: 1, alignItems: 'center', borderRadius: '14px', bgcolor: '#E8F0FE', border: '1px solid #BFD3FB' }}>
          <Typography sx={{ fontWeight: 600, flex: 1 }}>{count} {noun} seçildi</Typography>
          <Button color="inherit" onClick={onClear}>Seçimi temizle</Button>
          <Button color="error" variant="contained" startIcon={<DeleteSweepIcon />} onClick={() => setOpen(true)}>{confirmLabel}</Button>
        </Stack>
      )}
      <ConfirmDialog open={open} title={`Seçilen ${count} ${noun}`} text={confirmText} confirmLabel={confirmLabel} loading={loading}
        onConfirm={() => { setOpen(false); onConfirm() }} onClose={() => setOpen(false)} />
    </>
  )
}
