import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import {
  Alert, Box, Button, Dialog, DialogActions, DialogContent, DialogTitle, Skeleton, Stack, Table, TableBody, TableCell,
  TableHead, TableRow, TextField, Typography,
} from '@mui/material'
import { api } from '../../shared/api/client'
import { getErrorMessage } from '../../shared/api/errors'
import { invalidateLedger } from '../../shared/api/invalidate'
import type { PaymentDetail } from '../../shared/api/types'
import { useSite } from '../../shared/site/SiteContext'
import { allocationKindLabels, fmtDate, fmtDay, fmtMoney, paymentMethodLabels } from '../../shared/i18n/tr'
import { PaymentStatusChip } from './PaymentStatusChip'

function Info({ label, value }: { label: string; value: React.ReactNode }) {
  return (
    <Box>
      <Typography variant="caption" color="textSecondary">{label}</Typography>
      <Typography sx={{ fontWeight: 600 }}>{value}</Typography>
    </Box>
  )
}

/** Tahsilat detayı: mahsuplar ve iptal (ters kayıt). */
export function PaymentDetailDialog({ id, onClose, onOpen }: { id: string | null; onClose: () => void; onOpen: (id: string) => void }) {
  const qc = useQueryClient()
  const { activeSite } = useSite()
  const [reversing, setReversing] = useState(false)
  const [reason, setReason] = useState('')

  const q = useQuery({
    queryKey: ['payments', activeSite?.id, 'detail', id],
    queryFn: async () => (await api.get<PaymentDetail>(`/api/payments/${id}`)).data,
    enabled: !!id,
  })
  const reverse = useMutation({
    mutationFn: async () => (await api.post<PaymentDetail>(`/api/payments/${id}/reverse`, { reason: reason.trim() })).data,
    onSuccess: () => { invalidateLedger(qc); setReversing(false); setReason('') },
  })
  const close = () => { setReversing(false); setReason(''); reverse.reset(); onClose() }

  const p = q.data?.payment
  const title = p ? (p.receiptNo ? `Tahsilat #${p.receiptNo}` : 'Tahsilat iptali') : 'Tahsilat'

  return (
    <Dialog open={!!id} onClose={close} maxWidth="md" fullWidth>
      <DialogTitle>
        <Stack direction="row" spacing={1.5} sx={{ alignItems: 'center', flexWrap: 'wrap' }}><span>{title}</span>{p && <PaymentStatusChip status={p.status} />}</Stack>
      </DialogTitle>
      <DialogContent dividers>
        {q.isError && <Alert severity="error">{getErrorMessage(q.error)}</Alert>}
        {q.isLoading || !p ? <Skeleton variant="rounded" height={200} /> : (
          <>
            {p.status === 'Reversal' && (
              <Alert severity="warning" sx={{ mb: 2 }} action={p.reversalOfId && <Button color="inherit" size="small" onClick={() => onOpen(p.reversalOfId!)}>Asıl kaydı aç</Button>}>
                Bu bir iptal kaydıdır. Gerekçe: {p.reversalReason}
              </Alert>
            )}
            {p.status === 'Reversed' && (
              <Alert severity="info" sx={{ mb: 2 }} action={p.reversedById && <Button color="inherit" size="small" onClick={() => onOpen(p.reversedById!)}>İptal kaydını aç</Button>}>
                Bu tahsilat iptal edildi; kapattığı borçlar yeniden açıldı.
              </Alert>
            )}

            <Box sx={{ display: 'grid', gap: 2, gridTemplateColumns: { xs: '1fr 1fr', sm: 'repeat(4, 1fr)' }, mb: 2.5 }}>
              <Info label="Bağımsız bölüm" value={`${p.blockName} / ${p.unitNumber}`} />
              <Info label="Ödeme tarihi" value={fmtDay(p.paymentDate)} />
              <Info label="Yöntem / hesap" value={`${paymentMethodLabels[p.method]} · ${p.accountName}`} />
              <Info label="Tutar" value={fmtMoney(p.amount)} />
              <Info label="Anapara" value={fmtMoney(p.principalAmount)} />
              <Info label="Gecikme tazminatı" value={fmtMoney(p.lateFeeAmount)} />
              {p.waivedAmount !== 0 && <Info label="Vazgeçilen tazminat" value={fmtMoney(p.waivedAmount)} />}
              {p.status === 'Active' && <Info label="Avans (mahsup edilmemiş)" value={fmtMoney(p.advanceAmount)} />}
              {p.payerName && <Info label="Ödeyen" value={p.payerName} />}
              {p.reference && <Info label="Referans" value={p.reference} />}
            </Box>
            {p.description && <Typography color="textSecondary" sx={{ mb: 2, whiteSpace: 'pre-line' }}>{p.description}</Typography>}
            <Typography variant="caption" color="textSecondary" component="p" sx={{ mb: 1 }}>
              {p.createdByName ?? 'Sistem'} tarafından {fmtDate(p.createdAt)} tarihinde kaydedildi.
            </Typography>

            {q.data!.allocations.length > 0 ? (
              <Box sx={{ maxHeight: 300, overflow: 'auto', border: 1, borderColor: 'divider', borderRadius: '10px' }}>
                <Table size="small" stickyHeader>
                  <TableHead>
                    <TableRow><TableCell>Borç</TableCell><TableCell sx={{ display: { xs: 'none', sm: 'table-cell' } }}>Son ödeme</TableCell><TableCell sx={{ display: { xs: 'none', sm: 'table-cell' } }}>Tür</TableCell><TableCell align="right">Tutar</TableCell></TableRow>
                  </TableHead>
                  <TableBody>
                    {q.data!.allocations.map((a, i) => (
                      <TableRow key={i}>
                        <TableCell>
                            {a.title}
                            <Typography variant="body2" color="textSecondary" sx={{ display: { sm: 'none' } }}>{allocationKindLabels[a.kind]} · {fmtDay(a.dueDate)}</Typography>
                          </TableCell>
                        <TableCell sx={{ display: { xs: 'none', sm: 'table-cell' } }}>{fmtDay(a.dueDate)}</TableCell>
                        <TableCell sx={{ display: { xs: 'none', sm: 'table-cell' } }}>{allocationKindLabels[a.kind]}</TableCell>
                        <TableCell align="right" sx={{ fontWeight: 600, color: a.amount < 0 ? 'warning.dark' : undefined }}>{fmtMoney(a.amount)}</TableCell>
                      </TableRow>
                    ))}
                  </TableBody>
                </Table>
              </Box>
            ) : (
              <Typography color="textSecondary">Mahsup yok.</Typography>
            )}

            {reversing && (
              <Box sx={{ mt: 2.5 }}>
                {reverse.isError && <Alert severity="error" sx={{ mb: 1.5 }}>{getErrorMessage(reverse.error)}</Alert>}
                <Alert severity="warning" sx={{ mb: 1.5 }}>
                  İptal, {fmtMoney(-p.amount)} tutarında ters kayıt yazar; bu tahsilatın kapattığı borçlar yeniden açılır ve gecikme tazminatı vadeden
                  itibaren işler. Asıl kayıt silinmez; işlem geri alınamaz.
                </Alert>
                <TextField fullWidth required autoFocus label="İptal gerekçesi" value={reason} onChange={(e) => setReason(e.target.value)}
                  slotProps={{ htmlInput: { maxLength: 500 } }} />
              </Box>
            )}
          </>
        )}
      </DialogContent>
      <DialogActions sx={{ px: 3, py: 2 }}>
        {p?.status === 'Active' && !reversing && <Button color="error" onClick={() => setReversing(true)} sx={{ mr: 'auto' }}>Tahsilatı iptal et</Button>}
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
