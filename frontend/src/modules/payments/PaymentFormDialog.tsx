import { useMemo, useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import {
  Alert, Box, Button, Checkbox, Chip, Dialog, DialogActions, DialogContent, DialogTitle, FormControlLabel, InputAdornment,
  LinearProgress, MenuItem, Stack, Table, TableBody, TableCell, TableHead, TableRow, TextField, Typography,
} from '@mui/material'
import { api } from '../../shared/api/client'
import { getErrorMessage, getFieldErrors } from '../../shared/api/errors'
import { invalidateLedger } from '../../shared/api/invalidate'
import type { PaymentDetail, PaymentMethod, PaymentPreview, PaymentRequest, UnitBalance, UnitLedger } from '../../shared/api/types'
import { useSite } from '../../shared/site/SiteContext'
import { useDebounced } from '../../shared/ui/useDebounced'
import { parseMoney } from '../../shared/ui/money'
import { allocationKindLabels, fmtDay, fmtMoney, paymentMethodLabels, paymentMethods, todayIso } from '../../shared/i18n/tr'
import { UnitPicker } from './UnitPicker'
import { useCashAccounts } from '../treasury/queries'

const toText = (n: number) => n.toLocaleString('tr-TR', { minimumFractionDigits: 2, maximumFractionDigits: 2 })

/** Yeni tahsilat: mahsup planı (önce gecikme tazminatı, sonra en eski vade) ve avans canlı önizlenir. */
export function PaymentFormDialog({ open, unit: presetUnit, onClose, onCreated }: {
  open: boolean
  /** Verilirse bölüm seçili gelir ve değiştirilemez (cari sayfasından). */
  unit?: UnitBalance | null
  onClose: () => void
  onCreated?: (p: PaymentDetail) => void
}) {
  const qc = useQueryClient()
  const { activeSite } = useSite()
  const [pickedUnit, setUnit] = useState<UnitBalance | null>(null)
  const unit = presetUnit ?? pickedUnit
  const [paymentDate, setPaymentDate] = useState(todayIso())
  const [amountText, setAmountText] = useState('')
  const [method, setMethod] = useState<PaymentMethod>('Cash')
  const [pickedAccount, setAccountId] = useState('')
  const [payerName, setPayerName] = useState('')
  const [reference, setReference] = useState('')
  const [description, setDescription] = useState('')
  const [waive, setWaive] = useState(false)

  const amount = parseMoney(amountText)
  const accounts = useCashAccounts(open)
  const activeAccounts = (accounts.data ?? []).filter((a) => a.isActive)
  const accountId = pickedAccount || activeAccounts.find((a) => a.isDefault)?.id || ''
  const ledger = useQuery({
    queryKey: ['ledger', activeSite?.id, 'unit', unit?.unitId],
    queryFn: async () => (await api.get<UnitLedger>(`/api/ledger/units/${unit!.unitId}`)).data,
    enabled: open && !!unit,
  })

  const request: PaymentRequest | null = !unit || amount === null || !paymentDate || !accountId ? null : {
    unitId: unit.unitId, paymentDate, amount, method, payerName: payerName.trim() || null, reference: reference.trim() || null,
    description: description.trim() || null, waiveLateFee: waive, accountId,
  }
  const requestKey = JSON.stringify(request)
  const previewKey = useDebounced(requestKey, 350)
  const debounced = useMemo(() => JSON.parse(previewKey) as PaymentRequest | null, [previewKey])
  const preview = useQuery({
    queryKey: ['payments', 'preview', activeSite?.id, previewKey],
    queryFn: async () => (await api.post<PaymentPreview>('/api/payments/preview', debounced)).data,
    enabled: open && debounced !== null,
    retry: false,
    staleTime: 0,
  })
  const upToDate = requestKey === previewKey

  const save = useMutation({
    mutationFn: async () => (await api.post<PaymentDetail>('/api/payments', request)).data,
    onSuccess: (created) => { invalidateLedger(qc); close(); onCreated?.(created) },
  })

  const close = () => {
    save.reset()
    setUnit(null); setPaymentDate(todayIso()); setAmountText(''); setMethod('Cash'); setAccountId('')
    setPayerName(''); setReference(''); setDescription(''); setWaive(false)
    onClose()
  }

  const fieldErrors = { ...getFieldErrors(preview.error), ...getFieldErrors(save.error) }
  const generalError = save.error && Object.keys(getFieldErrors(save.error)).length === 0 ? getErrorMessage(save.error) : null
  const previewError = preview.error ? getErrorMessage(preview.error) : null
  const canSave = !!request && upToDate && preview.isSuccess && !save.isPending
  const l = ledger.data
  const totalDebt = l ? Math.max(0, l.unit.balance + l.unit.lateFeeDue) : 0
  const p = preview.data

  return (
    <Dialog open={open} onClose={save.isPending ? undefined : close} maxWidth="md" fullWidth>
      <DialogTitle>Yeni tahsilat</DialogTitle>
      <DialogContent dividers>
        {generalError && <Alert severity="error" sx={{ mb: 2 }} role="alert">{generalError}</Alert>}

        <Box sx={{ display: 'grid', gap: 2, gridTemplateColumns: { xs: '1fr', sm: 'repeat(4, 1fr)' }, '& .half': { gridColumn: { sm: 'span 2' } }, '& .full': { gridColumn: '1 / -1' } }}>
          <Box className="half">
            <UnitPicker value={unit} onChange={setUnit} disabled={!!presetUnit} error={!!fieldErrors.unitId} helperText={fieldErrors.unitId} />
          </Box>
          <TextField className="half" type="date" label="Ödeme tarihi" required value={paymentDate} onChange={(e) => setPaymentDate(e.target.value)}
            slotProps={{ inputLabel: { shrink: true }, htmlInput: { max: todayIso() } }}
            error={!!fieldErrors.paymentDate} helperText={fieldErrors.paymentDate} />

          {unit && (
            <Box className="full">
              {ledger.isLoading ? <LinearProgress /> : l && (
                <Stack direction="row" sx={{ flexWrap: 'wrap', gap: 1, alignItems: 'center' }}>
                  <Chip variant="outlined" color={l.unit.balance > 0 ? 'error' : 'success'}
                    label={l.unit.balance >= 0 ? `Bakiye ${fmtMoney(l.unit.balance)}` : `Avans ${fmtMoney(-l.unit.balance)}`} />
                  {l.unit.lateFeeDue > 0 && <Chip variant="outlined" color="warning" label={`Bugüne kadar işlemiş tazminat ${fmtMoney(l.unit.lateFeeDue)}`} />}
                  {l.dueNow > 0 && <Button size="small" onClick={() => setAmountText(toText(l.dueNow))}>Vadesi geçmiş: {fmtMoney(l.dueNow)}</Button>}
                  {totalDebt > 0 && totalDebt !== l.dueNow && <Button size="small" onClick={() => setAmountText(toText(totalDebt))}>Tüm borç: {fmtMoney(totalDebt)}</Button>}
                </Stack>
              )}
            </Box>
          )}

          <TextField className="half" required label="Tutar" value={amountText} onChange={(e) => setAmountText(e.target.value)} placeholder="0,00"
            error={(!!amountText && amount === null) || !!fieldErrors.amount}
            helperText={amountText && amount === null ? 'Geçerli bir tutar girin (ör. 1.500,00).' : fieldErrors.amount}
            slotProps={{ input: { endAdornment: <InputAdornment position="end">₺</InputAdornment> }, htmlInput: { inputMode: 'decimal' } }} />
          <TextField select label="Yöntem" value={method} onChange={(e) => setMethod(e.target.value as PaymentMethod)}>
            {paymentMethods.map((m) => <MenuItem key={m} value={m}>{paymentMethodLabels[m]}</MenuItem>)}
          </TextField>
          <TextField select required label="Hesap" value={accountId} onChange={(e) => setAccountId(e.target.value)}
            error={!!fieldErrors.accountId} helperText={fieldErrors.accountId}>
            {activeAccounts.map((a) => <MenuItem key={a.id} value={a.id}>{a.name}</MenuItem>)}
          </TextField>
          <TextField className="half" label="Ödeyen (isteğe bağlı)" value={payerName} onChange={(e) => setPayerName(e.target.value)}
            slotProps={{ htmlInput: { maxLength: 200 } }} />
          <TextField className="half" label="Dekont / referans no (isteğe bağlı)" value={reference} onChange={(e) => setReference(e.target.value)}
            slotProps={{ htmlInput: { maxLength: 100 } }} />
          <TextField className="full" label="Açıklama (isteğe bağlı)" multiline minRows={2} value={description} onChange={(e) => setDescription(e.target.value)} />
          <FormControlLabel className="full" control={<Checkbox checked={waive} onChange={(e) => setWaive(e.target.checked)} />}
            label="Ödeme tarihine kadar işlemiş gecikme tazminatından vazgeç" />
        </Box>

        <Box sx={{ mt: 3 }}>
          <Typography variant="subtitle1" sx={{ fontWeight: 700, mb: 1 }}>Mahsup önizlemesi</Typography>
          {!request ? (
            <Typography color="textSecondary">Bölüm, tarih ve tutar girin.</Typography>
          ) : previewError && upToDate ? (
            <Alert severity="warning">{previewError}</Alert>
          ) : p ? (
            <Box sx={{ opacity: upToDate ? 1 : 0.5, transition: 'opacity .2s' }}>
              {!upToDate || preview.isFetching ? <LinearProgress sx={{ mb: 1 }} /> : null}
              <Stack direction="row" sx={{ flexWrap: 'wrap', gap: 1, mb: 1.5 }}>
                <Chip color="primary" label={`Anapara ${fmtMoney(p.principalAmount)}`} />
                {p.lateFeeAmount > 0 && <Chip color="warning" label={`Gecikme tazminatı ${fmtMoney(p.lateFeeAmount)}`} />}
                {p.waivedAmount > 0 && <Chip variant="outlined" label={`Vazgeçilen tazminat ${fmtMoney(p.waivedAmount)}`} />}
                {p.advanceAmount > 0 && <Chip color="success" label={`Avans ${fmtMoney(p.advanceAmount)}`} />}
                <Chip variant="outlined" label={`Kalan anapara ${fmtMoney(p.openPrincipalAfter)}`} />
              </Stack>
              {p.allocations.length > 0 ? (
                <Box sx={{ maxHeight: 240, overflow: 'auto', border: 1, borderColor: 'divider', borderRadius: '10px' }}>
                  <Table size="small" stickyHeader>
                    <TableHead>
                      <TableRow><TableCell>Borç</TableCell><TableCell sx={{ display: { xs: 'none', sm: 'table-cell' } }}>Son ödeme</TableCell><TableCell sx={{ display: { xs: 'none', sm: 'table-cell' } }}>Tür</TableCell><TableCell align="right">Tutar</TableCell></TableRow>
                    </TableHead>
                    <TableBody>
                      {p.allocations.map((a, i) => (
                        <TableRow key={i}>
                          <TableCell>
                            {a.title}
                            <Typography variant="body2" color="textSecondary" sx={{ display: { sm: 'none' } }}>{allocationKindLabels[a.kind]} · {fmtDay(a.dueDate)}</Typography>
                          </TableCell>
                          <TableCell sx={{ display: { xs: 'none', sm: 'table-cell' } }}>{fmtDay(a.dueDate)}</TableCell>
                          <TableCell sx={{ display: { xs: 'none', sm: 'table-cell' } }}>{allocationKindLabels[a.kind]}</TableCell>
                          <TableCell align="right" sx={{ fontWeight: 600 }}>{fmtMoney(a.amount)}</TableCell>
                        </TableRow>
                      ))}
                    </TableBody>
                  </Table>
                </Box>
              ) : (
                <Typography color="textSecondary">Açık borç yok; tutarın tamamı avans olarak kaydedilir ve sonraki tahakkuklara mahsup edilir.</Typography>
              )}
            </Box>
          ) : preview.isFetching || !upToDate ? <LinearProgress /> : null}
        </Box>

        <Alert severity="info" sx={{ mt: 2 }}>
          Tutar önce işlemiş gecikme tazminatına (KMK md. 20, aylık %5), sonra en eski vadeli borca mahsup edilir. Tahsilat kaydedildikten sonra
          değiştirilemez; hata olursa iptal edilir ve iptal, ters kayıt olarak saklanır.
        </Alert>
      </DialogContent>
      <DialogActions sx={{ px: 3, py: 2 }}>
        <Button onClick={close} color="inherit" disabled={save.isPending}>Vazgeç</Button>
        <Button variant="contained" disabled={!canSave} onClick={() => save.mutate()}>
          {save.isPending ? 'Kaydediliyor…' : 'Tahsilatı kaydet'}
        </Button>
      </DialogActions>
    </Dialog>
  )
}
