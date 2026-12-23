import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import {
  Alert, Box, Button, Dialog, DialogActions, DialogContent, DialogTitle, Skeleton, Stack, Table, TableBody, TableCell,
  TableFooter, TableHead, TableRow, TextField, Typography,
} from '@mui/material'
import { api } from '../../shared/api/client'
import { getErrorMessage } from '../../shared/api/errors'
import type { Accrual, AccrualDetail } from '../../shared/api/types'
import { useSite } from '../../shared/site/SiteContext'
import { invalidateLedger } from '../../shared/api/invalidate'
import {
  accrualKindLabels, basisLabels, fmtDate, fmtDay, fmtMoney, fmtNumber, fmtPeriod, methodLabels, unitTypeLabels,
} from '../../shared/i18n/tr'
import { AccrualStatusChip } from './AccrualStatusChip'

function Info({ label, value }: { label: string; value: React.ReactNode }) {
  return (
    <Box>
      <Typography variant="caption" color="textSecondary">{label}</Typography>
      <Typography sx={{ fontWeight: 600 }}>{value}</Typography>
    </Box>
  )
}

/** Tahakkuk detayı: bölüm satırları ve iptal (ters kayıt). */
export function AccrualDetailDialog({ id, onClose, onOpen }: { id: string | null; onClose: () => void; onOpen: (id: string) => void }) {
  const qc = useQueryClient()
  const { activeSite } = useSite()
  const [reversing, setReversing] = useState(false)
  const [reason, setReason] = useState('')

  const q = useQuery({
    queryKey: ['accruals', activeSite?.id, 'detail', id],
    queryFn: async () => (await api.get<AccrualDetail>(`/api/accruals/${id}`)).data,
    enabled: !!id,
  })
  const reverse = useMutation({
    mutationFn: async () => (await api.post<Accrual>(`/api/accruals/${id}/reverse`, { reason: reason.trim() })).data,
    onSuccess: () => { invalidateLedger(qc); setReversing(false); setReason('') },
  })
  const close = () => { setReversing(false); setReason(''); reverse.reset(); onClose() }

  const a = q.data?.accrual
  const showWeight = a && a.method !== 'Equal'

  return (
    <Dialog open={!!id} onClose={close} maxWidth="md" fullWidth>
      <DialogTitle>
        {a ? <Stack direction="row" spacing={1.5} sx={{ alignItems: 'center', flexWrap: 'wrap' }}><span>{a.title}</span><AccrualStatusChip status={a.status} /></Stack> : 'Tahakkuk'}
      </DialogTitle>
      <DialogContent dividers>
        {q.isError && <Alert severity="error">{getErrorMessage(q.error)}</Alert>}
        {q.isLoading || !a ? <Skeleton variant="rounded" height={200} /> : (
          <>
            {a.status === 'Reversal' && (
              <Alert severity="warning" sx={{ mb: 2 }} action={a.reversalOfId && <Button color="inherit" size="small" onClick={() => onOpen(a.reversalOfId!)}>Asıl kaydı aç</Button>}>
                Bu bir iptal kaydıdır. Gerekçe: {a.reversalReason}
              </Alert>
            )}
            {a.status === 'Reversed' && (
              <Alert severity="info" sx={{ mb: 2 }} action={a.reversedById && <Button color="inherit" size="small" onClick={() => onOpen(a.reversedById!)}>İptal kaydını aç</Button>}>
                Bu tahakkuk iptal edildi; tutarlar ters kayıtla sıfırlandı.
              </Alert>
            )}

            <Box sx={{ display: 'grid', gap: 2, gridTemplateColumns: { xs: '1fr 1fr', sm: 'repeat(4, 1fr)' }, mb: 2.5 }}>
              <Info label="Tür" value={accrualKindLabels[a.kind]} />
              <Info label="Dönem" value={fmtPeriod(a.periodYear, a.periodMonth)} />
              <Info label="Tahakkuk tarihi" value={fmtDay(a.accrualDate)} />
              <Info label="Son ödeme" value={fmtDay(a.dueDate)} />
              <Info label="Dağıtım" value={methodLabels[a.method]} />
              <Info label={basisLabels[a.basis]} value={fmtMoney(a.inputAmount)} />
              <Info label="Bölüm sayısı" value={a.unitCount} />
              <Info label="Toplam" value={fmtMoney(a.totalAmount)} />
            </Box>
            {a.description && <Typography color="textSecondary" sx={{ mb: 2, whiteSpace: 'pre-line' }}>{a.description}</Typography>}
            <Typography variant="caption" color="textSecondary" component="p" sx={{ mb: 1 }}>
              {a.createdByName ?? 'Sistem'} tarafından {fmtDate(a.createdAt)} tarihinde oluşturuldu.
            </Typography>

            <Box sx={{ maxHeight: 340, overflow: 'auto', border: 1, borderColor: 'divider', borderRadius: '10px' }}>
              <Table size="small" stickyHeader>
                <TableHead>
                  <TableRow>
                    <TableCell>Bölüm</TableCell><TableCell>Tip</TableCell>
                    {showWeight && <TableCell align="right">{a.method === 'LandShare' ? 'Arsa payı' : 'm²'}</TableCell>}
                    <TableCell align="right">Tutar</TableCell>
                  </TableRow>
                </TableHead>
                <TableBody>
                  {q.data!.lines.map((l) => (
                    <TableRow key={l.unitId}>
                      <TableCell>{l.blockName} / {l.unitNumber}</TableCell>
                      <TableCell>{unitTypeLabels[l.unitType] ?? l.unitType}</TableCell>
                      {showWeight && <TableCell align="right">{a.method === 'LandShare' ? `%${fmtNumber(l.weight * 100, 3)}` : fmtNumber(l.weight, 2)}</TableCell>}
                      <TableCell align="right" sx={{ fontWeight: 600, color: l.amount < 0 ? 'warning.dark' : undefined }}>{fmtMoney(l.amount)}</TableCell>
                    </TableRow>
                  ))}
                </TableBody>
                <TableFooter>
                  <TableRow>
                    <TableCell colSpan={showWeight ? 3 : 2} sx={{ fontWeight: 700 }}>Toplam</TableCell>
                    <TableCell align="right" sx={{ fontWeight: 700 }}>{fmtMoney(a.totalAmount)}</TableCell>
                  </TableRow>
                </TableFooter>
              </Table>
            </Box>

            {reversing && (
              <Box sx={{ mt: 2.5 }}>
                {reverse.isError && <Alert severity="error" sx={{ mb: 1.5 }}>{getErrorMessage(reverse.error)}</Alert>}
                <Alert severity="warning" sx={{ mb: 1.5 }}>
                  İptal, {a.unitCount} bölüme {fmtMoney(-a.totalAmount)} tutarında ters kayıt yazar. Asıl kayıt silinmez; işlem geri alınamaz.
                </Alert>
                <TextField fullWidth required autoFocus label="İptal gerekçesi" value={reason} onChange={(e) => setReason(e.target.value)}
                  slotProps={{ htmlInput: { maxLength: 500 } }} />
              </Box>
            )}
          </>
        )}
      </DialogContent>
      <DialogActions sx={{ px: 3, py: 2 }}>
        {a?.status === 'Active' && !reversing && <Button color="error" onClick={() => setReversing(true)} sx={{ mr: 'auto' }}>Tahakkuku iptal et</Button>}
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
