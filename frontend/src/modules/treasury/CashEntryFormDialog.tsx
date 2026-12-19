import { useState } from 'react'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import {
  Alert, Box, Button, Dialog, DialogActions, DialogContent, DialogTitle, InputAdornment, MenuItem, TextField, ToggleButton, ToggleButtonGroup,
} from '@mui/material'
import { api } from '../../shared/api/client'
import { getErrorMessage, getFieldErrors } from '../../shared/api/errors'
import type { CashEntry, CashEntryKind, CashEntryRequest } from '../../shared/api/types'
import { parseMoney } from '../../shared/ui/money'
import { cashEntryKindLabels, fmtMoney, todayIso } from '../../shared/i18n/tr'
import { useCashAccounts, useCashCategories } from './queries'

/** Yeni gider veya aidat dışı gelir. */
export function CashEntryFormDialog({ open, initialKind = 'Expense', onClose, onCreated }: {
  open: boolean
  initialKind?: CashEntryKind
  onClose: () => void
  onCreated?: (e: CashEntry) => void
}) {
  const qc = useQueryClient()
  const [kind, setKind] = useState<CashEntryKind | null>(null)
  const [date, setDate] = useState(todayIso())
  const [pickedAccount, setAccountId] = useState('')
  const [categoryId, setCategoryId] = useState('')
  const [amountText, setAmountText] = useState('')
  const [description, setDescription] = useState('')
  const [counterparty, setCounterparty] = useState('')
  const [documentNo, setDocumentNo] = useState('')

  const k = kind ?? initialKind
  const accounts = useCashAccounts(open)
  const categories = useCashCategories(k, open)
  const activeAccounts = (accounts.data ?? []).filter((a) => a.isActive)
  const accountId = pickedAccount || activeAccounts.find((a) => a.isDefault)?.id || ''
  const account = activeAccounts.find((a) => a.id === accountId)
  const activeCategories = (categories.data ?? []).filter((c) => c.isActive)
  const amount = parseMoney(amountText)

  const save = useMutation({
    mutationFn: async () => {
      const body: CashEntryRequest = {
        kind: k, date, accountId, categoryId, amount: amount!, description: description.trim(),
        counterparty: counterparty.trim() || null, documentNo: documentNo.trim() || null,
      }
      return (await api.post<CashEntry>('/api/cash-entries', body)).data
    },
    onSuccess: (created) => { void qc.invalidateQueries({ queryKey: ['cash'] }); close(); onCreated?.(created) },
  })

  const close = () => {
    save.reset()
    setKind(null); setDate(todayIso()); setAccountId(''); setCategoryId(''); setAmountText(''); setDescription(''); setCounterparty(''); setDocumentNo('')
    onClose()
  }

  const fe = getFieldErrors(save.error)
  const generalError = save.error && Object.keys(fe).length === 0 ? getErrorMessage(save.error) : null
  const canSave = !!accountId && !!categoryId && amount !== null && !!description.trim() && !!date && !save.isPending
  const isExpense = k === 'Expense'
  const overdraw = isExpense && account && amount !== null && amount > account.balance

  return (
    <Dialog open={open} onClose={save.isPending ? undefined : close} maxWidth="sm" fullWidth>
      <DialogTitle>{isExpense ? 'Yeni gider' : 'Yeni gelir'}</DialogTitle>
      <DialogContent dividers>
        {generalError && <Alert severity="error" sx={{ mb: 2 }} role="alert">{generalError}</Alert>}
        <ToggleButtonGroup exclusive size="small" color="primary" value={k} sx={{ mb: 2.5 }}
          onChange={(_, v: CashEntryKind | null) => { if (v) { setKind(v); setCategoryId('') } }}>
          {(['Expense', 'Income'] as const).map((x) => <ToggleButton key={x} value={x} sx={{ px: 2.5 }}>{cashEntryKindLabels[x]}</ToggleButton>)}
        </ToggleButtonGroup>

        <Box sx={{ display: 'grid', gap: 2, gridTemplateColumns: { xs: '1fr', sm: '1fr 1fr' }, '& .full': { gridColumn: '1 / -1' } }}>
          <TextField type="date" required label="Tarih" value={date} onChange={(e) => setDate(e.target.value)}
            slotProps={{ inputLabel: { shrink: true }, htmlInput: { max: todayIso() } }} error={!!fe.date} helperText={fe.date} />
          <TextField required label="Tutar" value={amountText} onChange={(e) => setAmountText(e.target.value)} placeholder="0,00"
            error={(!!amountText && amount === null) || !!fe.amount}
            helperText={amountText && amount === null ? 'Geçerli bir tutar girin (ör. 1.500,00).' : fe.amount}
            slotProps={{ input: { endAdornment: <InputAdornment position="end">₺</InputAdornment> }, htmlInput: { inputMode: 'decimal' } }} />
          <TextField select required label={isExpense ? 'Ödendiği hesap' : 'Girdiği hesap'} value={accountId} onChange={(e) => setAccountId(e.target.value)}
            error={!!fe.accountId} helperText={fe.accountId ?? (account ? `Bakiye ${fmtMoney(account.balance)}` : ' ')}>
            {activeAccounts.map((a) => <MenuItem key={a.id} value={a.id}>{a.name}</MenuItem>)}
          </TextField>
          <TextField select required label="Kategori" value={categoryId} onChange={(e) => setCategoryId(e.target.value)}
            error={!!fe.categoryId} helperText={fe.categoryId ?? ' '}>
            {activeCategories.map((c) => <MenuItem key={c.id} value={c.id}>{c.name}</MenuItem>)}
          </TextField>
          <TextField className="full" required label="Açıklama" placeholder={isExpense ? 'ör. Aralık elektrik faturası' : 'ör. Kasım mevduat faizi'}
            value={description} onChange={(e) => setDescription(e.target.value)} error={!!fe.description} helperText={fe.description}
            slotProps={{ htmlInput: { maxLength: 500 } }} />
          <TextField label={isExpense ? 'Tedarikçi / ödenen (isteğe bağlı)' : 'Ödeyen (isteğe bağlı)'} value={counterparty}
            onChange={(e) => setCounterparty(e.target.value)} slotProps={{ htmlInput: { maxLength: 200 } }} />
          <TextField label="Fatura / belge no (isteğe bağlı)" value={documentNo} onChange={(e) => setDocumentNo(e.target.value)}
            slotProps={{ htmlInput: { maxLength: 100 } }} />
        </Box>
        {overdraw && <Alert severity="warning" sx={{ mt: 2 }}>Bu gider hesabın bakiyesini eksiye düşürecek.</Alert>}
        <Alert severity="info" sx={{ mt: 2 }}>Kayıt kaydedildikten sonra değiştirilemez; hata olursa iptal edilir ve iptal, ters kayıt olarak saklanır.</Alert>
      </DialogContent>
      <DialogActions sx={{ px: 3, py: 2 }}>
        <Button onClick={close} color="inherit" disabled={save.isPending}>Vazgeç</Button>
        <Button variant="contained" disabled={!canSave} onClick={() => save.mutate()}>{save.isPending ? 'Kaydediliyor…' : 'Kaydet'}</Button>
      </DialogActions>
    </Dialog>
  )
}
