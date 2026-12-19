import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Alert, Box, Button, Chip, Dialog, DialogActions, DialogContent, DialogTitle, Skeleton, Stack, TextField, Typography } from '@mui/material'
import { api } from '../../shared/api/client'
import { getErrorMessage } from '../../shared/api/errors'
import type { CashEntry, CashEntryStatus } from '../../shared/api/types'
import { useSite } from '../../shared/site/SiteContext'
import { cashEntryKindLabels, cashEntryStatusLabels, fmtDate, fmtDay, fmtMoney } from '../../shared/i18n/tr'

const colors: Record<CashEntryStatus, 'success' | 'default' | 'warning'> = { Active: 'success', Reversed: 'default', Reversal: 'warning' }

export function CashEntryStatusChip({ status }: { status: CashEntryStatus }) {
  return <Chip size="small" color={colors[status]} variant={status === 'Active' ? 'filled' : 'outlined'} label={cashEntryStatusLabels[status]} />
}

function Info({ label, value }: { label: string; value: React.ReactNode }) {
  return (
    <Box>
      <Typography variant="caption" color="text.secondary">{label}</Typography>
      <Typography sx={{ fontWeight: 600 }}>{value}</Typography>
    </Box>
  )
}

/** Gelir/gider kaydı detayı ve iptal (ters kayıt). */
export function CashEntryDetailDialog({ id, onClose, onOpen }: { id: string | null; onClose: () => void; onOpen: (id: string) => void }) {
  const qc = useQueryClient()
  const { activeSite } = useSite()
  const [reversing, setReversing] = useState(false)
  const [reason, setReason] = useState('')

  const q = useQuery({
    queryKey: ['cash', activeSite?.id, 'entry', id],
    queryFn: async () => (await api.get<CashEntry>(`/api/cash-entries/${id}`)).data,
    enabled: !!id,
  })
  const reverse = useMutation({
    mutationFn: async () => (await api.post<CashEntry>(`/api/cash-entries/${id}/reverse`, { reason: reason.trim() })).data,
    onSuccess: () => { void qc.invalidateQueries({ queryKey: ['cash'] }); setReversing(false); setReason('') },
  })
  const close = () => { setReversing(false); setReason(''); reverse.reset(); onClose() }
  const e = q.data

  return (
    <Dialog open={!!id} onClose={close} maxWidth="sm" fullWidth>
      <DialogTitle>
        <Stack direction="row" spacing={1.5} sx={{ alignItems: 'center', flexWrap: 'wrap' }}>
          <span>{e ? cashEntryKindLabels[e.kind] : 'Kayıt'}</span>{e && <CashEntryStatusChip status={e.status} />}
        </Stack>
      </DialogTitle>
      <DialogContent dividers>
        {q.isError && <Alert severity="error">{getErrorMessage(q.error)}</Alert>}
        {q.isLoading || !e ? <Skeleton variant="rounded" height={160} /> : (
          <>
            {e.status === 'Reversal' && (
              <Alert severity="warning" sx={{ mb: 2 }} action={e.reversalOfId && <Button color="inherit" size="small" onClick={() => onOpen(e.reversalOfId!)}>Asıl kaydı aç</Button>}>
                Bu bir iptal kaydıdır. Gerekçe: {e.reversalReason}
              </Alert>
            )}
            {e.status === 'Reversed' && (
              <Alert severity="info" sx={{ mb: 2 }} action={e.reversedById && <Button color="inherit" size="small" onClick={() => onOpen(e.reversedById!)}>İptal kaydını aç</Button>}>
                Bu kayıt iptal edildi; hesap bakiyesine etkisi sıfırlandı.
              </Alert>
            )}
            <Typography variant="h6" sx={{ mb: 2 }}>{e.description}</Typography>
            <Box sx={{ display: 'grid', gap: 2, gridTemplateColumns: '1fr 1fr', mb: 2 }}>
              <Info label="Tarih" value={fmtDay(e.date)} />
              <Info label="Tutar" value={fmtMoney(e.amount)} />
              <Info label="Hesap" value={e.accountName} />
              <Info label="Kategori" value={e.categoryName} />
              {e.counterparty && <Info label={e.kind === 'Expense' ? 'Tedarikçi / ödenen' : 'Ödeyen'} value={e.counterparty} />}
              {e.documentNo && <Info label="Belge no" value={e.documentNo} />}
            </Box>
            <Typography variant="caption" color="text.secondary">{e.createdByName ?? 'Sistem'} tarafından {fmtDate(e.createdAt)} tarihinde kaydedildi.</Typography>

            {reversing && (
              <Box sx={{ mt: 2.5 }}>
                {reverse.isError && <Alert severity="error" sx={{ mb: 1.5 }}>{getErrorMessage(reverse.error)}</Alert>}
                <Alert severity="warning" sx={{ mb: 1.5 }}>İptal, {fmtMoney(-e.amount)} tutarında ters kayıt yazar. Asıl kayıt silinmez; işlem geri alınamaz.</Alert>
                <TextField fullWidth required autoFocus label="İptal gerekçesi" value={reason} onChange={(ev) => setReason(ev.target.value)}
                  slotProps={{ htmlInput: { maxLength: 500 } }} />
              </Box>
            )}
          </>
        )}
      </DialogContent>
      <DialogActions sx={{ px: 3, py: 2 }}>
        {e?.status === 'Active' && !reversing && <Button color="error" onClick={() => setReversing(true)} sx={{ mr: 'auto' }}>Kaydı iptal et</Button>}
        {reversing && <>
          <Button color="inherit" onClick={() => { setReversing(false); reverse.reset() }} sx={{ mr: 'auto' }}>Vazgeç</Button>
          <Button color="error" variant="contained" disabled={!reason.trim() || reverse.isPending} onClick={() => reverse.mutate()}>
            {reverse.isPending ? 'İptal ediliyor…' : 'İptal kaydı oluştur'}
          </Button>
        </>}
        <Button onClick={close} color="inherit">Kapat</Button>
      </DialogActions>
    </Dialog>
  )
}
