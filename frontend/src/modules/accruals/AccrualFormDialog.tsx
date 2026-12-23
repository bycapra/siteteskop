import { useMemo, useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import {
  Alert, Autocomplete, Box, Button, Chip, Dialog, DialogActions, DialogContent, DialogTitle, Divider, InputAdornment,
  LinearProgress, MenuItem, Stack, Table, TableBody, TableCell, TableHead, TableRow, TextField, ToggleButton,
  ToggleButtonGroup, Typography,
} from '@mui/material'
import { api } from '../../shared/api/client'
import { getErrorMessage, getFieldErrors } from '../../shared/api/errors'
import type { AccrualKind, AccrualPreview, AccrualRequest, AmountBasis, Block, DistributionMethod, UnitType } from '../../shared/api/types'
import { useSite } from '../../shared/site/SiteContext'
import { invalidateLedger } from '../../shared/api/invalidate'
import { useDebounced } from '../../shared/ui/useDebounced'
import {
  accrualKindLabels, accrualKinds, fmtMoney, fmtNumber, methodLabels, methods, monthNames, unitTypeLabels, unitTypes,
} from '../../shared/i18n/tr'
import { isoDate, nextPeriod, parseMoney } from '../../shared/ui/money'

const amountLabel = (method: DistributionMethod, basis: AmountBasis) =>
  basis === 'Total' ? 'Toplam tutar' : method === 'Equal' ? 'Bölüm başına tutar' : 'm² başına tutar'

const weightLabel = (method: DistributionMethod) =>
  method === 'Equal' ? null : method === 'LandShare' ? 'Arsa payı' : 'm²'

/** Yeni tahakkuk: aidat (bir veya birkaç ay) ya da tek seferlik ödeme. Dağıtım canlı önizlenir. */
export function AccrualFormDialog({ open, onClose }: { open: boolean; onClose: () => void }) {
  const qc = useQueryClient()
  const { activeSite } = useSite()
  const start = nextPeriod()

  const [kind, setKind] = useState<AccrualKind>('Dues')
  const [title, setTitle] = useState('')
  const [description, setDescription] = useState('')
  const [year, setYear] = useState(start.year)
  const [month, setMonth] = useState(start.month)
  const [monthCount, setMonthCount] = useState(1)
  const [datesTouched, setDatesTouched] = useState(false)
  const [accrualDate, setAccrualDate] = useState(isoDate(start.year, start.month, 1))
  const [dueDate, setDueDate] = useState(isoDate(start.year, start.month, 10))
  const [method, setMethod] = useState<DistributionMethod>('Equal')
  const [basis, setBasis] = useState<AmountBasis>('PerUnit')
  const [amountText, setAmountText] = useState('')
  const [types, setTypes] = useState<UnitType[]>([])
  const [blockIds, setBlockIds] = useState<string[]>([])

  const isDues = kind === 'Dues'
  const amount = parseMoney(amountText)

  // Aidatta tarihler, kullanıcı elle değiştirmediyse dönemden türetilir (ayın 1'i / 10'u).
  const setPeriod = (y: number, m: number) => {
    setYear(y); setMonth(m)
    if (!datesTouched) { setAccrualDate(isoDate(y, m, 1)); setDueDate(isoDate(y, m, 10)) }
  }

  const blocks = useQuery({
    queryKey: ['blocks', activeSite?.id],
    queryFn: async () => (await api.get<Block[]>('/api/blocks')).data,
    enabled: open && !!activeSite,
  })

  const request: AccrualRequest | null = amount === null ? null : {
    kind, title: title.trim() || null, description: description.trim() || null,
    periodYear: isDues ? year : null, periodMonth: isDues ? month : null, monthCount: isDues ? monthCount : 1,
    accrualDate, dueDate, method, basis: method === 'LandShare' ? 'Total' : basis, amount, unitTypes: types, blockIds,
  }
  // Nesne her render'da yenilenir; gecikme metin anahtarı üzerinden yapılır.
  const requestKey = JSON.stringify(request)
  const previewKey = useDebounced(requestKey, 350)
  const debounced = useMemo(() => JSON.parse(previewKey) as AccrualRequest | null, [previewKey])

  const preview = useQuery({
    queryKey: ['accruals', 'preview', activeSite?.id, previewKey],
    queryFn: async () => (await api.post<AccrualPreview>('/api/accruals/preview', debounced)).data,
    enabled: open && debounced !== null && (isDues || !!debounced.title),
    retry: false,
    staleTime: 0,
  })
  const upToDate = requestKey === previewKey

  const save = useMutation({
    mutationFn: async () => (await api.post('/api/accruals', request)).data,
    onSuccess: () => { invalidateLedger(qc); close() },
  })

  const close = () => {
    save.reset()
    setKind('Dues'); setTitle(''); setDescription(''); setMonthCount(1); setDatesTouched(false)
    setPeriod(start.year, start.month); setAccrualDate(isoDate(start.year, start.month, 1)); setDueDate(isoDate(start.year, start.month, 10))
    setMethod('Equal'); setBasis('PerUnit'); setAmountText(''); setTypes([]); setBlockIds([])
    onClose()
  }

  const fieldErrors = { ...getFieldErrors(preview.error), ...getFieldErrors(save.error) }
  const generalError = save.error && Object.keys(getFieldErrors(save.error)).length === 0 ? getErrorMessage(save.error) : null
  const previewError = preview.error ? getErrorMessage(preview.error) : null
  const canSave = !!request && upToDate && preview.isSuccess && !save.isPending
  const wLabel = weightLabel(method)
  const years = Array.from({ length: 6 }, (_, i) => start.year - 2 + i)

  return (
    <Dialog open={open} onClose={save.isPending ? undefined : close} maxWidth="md" fullWidth>
      <DialogTitle>Yeni tahakkuk</DialogTitle>
      <DialogContent dividers>
        {generalError && <Alert severity="error" sx={{ mb: 2 }} role="alert">{generalError}</Alert>}

        <ToggleButtonGroup exclusive size="small" color="primary" value={kind} sx={{ mb: 2.5 }}
          onChange={(_, v: AccrualKind | null) => { if (v) { setKind(v); if (v !== 'Dues') setMonthCount(1) } }}>
          {accrualKinds.map((k) => <ToggleButton key={k} value={k} sx={{ px: 2 }}>{accrualKindLabels[k]}</ToggleButton>)}
        </ToggleButtonGroup>

        <Box sx={{ display: 'grid', gap: 2, gridTemplateColumns: { xs: '1fr', sm: 'repeat(4, 1fr)' }, '& .half': { gridColumn: { sm: 'span 2' } }, '& .full': { gridColumn: '1 / -1' } }}>
          {isDues ? (
            <>
              <TextField select label="Dönem (ay)" value={month} onChange={(e) => setPeriod(year, Number(e.target.value))}>
                {monthNames.map((m, i) => <MenuItem key={m} value={i + 1}>{m}</MenuItem>)}
              </TextField>
              <TextField select label="Yıl" value={year} onChange={(e) => setPeriod(Number(e.target.value), month)}>
                {years.map((y) => <MenuItem key={y} value={y}>{y}</MenuItem>)}
              </TextField>
              <TextField select className="half" label="Kaç ay için" value={monthCount} onChange={(e) => setMonthCount(Number(e.target.value))}
                helperText={monthCount > 1 ? `${monthNames[month - 1]} ${year} itibarıyla ${monthCount} ayrı tahakkuk oluşturulur.` : ' '}>
                {Array.from({ length: 12 }, (_, i) => i + 1).map((n) => <MenuItem key={n} value={n}>{n === 1 ? 'Yalnızca bu ay' : `${n} ay`}</MenuItem>)}
              </TextField>
              <TextField className="full" label="Başlık (isteğe bağlı)" placeholder="Aidat" value={title} onChange={(e) => setTitle(e.target.value)}
                error={!!fieldErrors.title} helperText={fieldErrors.title ?? 'Boş bırakılırsa “Aidat - Ay Yıl” olarak adlandırılır.'} />
            </>
          ) : (
            <TextField className="full" required label="Başlık" placeholder="ör. Çatı onarımı, Yakıt farkı" value={title} onChange={(e) => setTitle(e.target.value)}
              error={!!fieldErrors.title} helperText={fieldErrors.title} />
          )}

          <TextField className="half" type="date" label="Tahakkuk tarihi" value={accrualDate} slotProps={{ inputLabel: { shrink: true } }}
            onChange={(e) => { setAccrualDate(e.target.value); setDatesTouched(true) }} />
          <TextField className="half" type="date" label="Son ödeme tarihi" value={dueDate} slotProps={{ inputLabel: { shrink: true } }}
            onChange={(e) => { setDueDate(e.target.value); setDatesTouched(true) }}
            error={!!fieldErrors.dueDate} helperText={fieldErrors.dueDate} />

          <Divider className="full" />

          <TextField select className="half" label="Dağıtım" value={method} onChange={(e) => setMethod(e.target.value as DistributionMethod)}
            error={!!fieldErrors.method} helperText={fieldErrors.method}>
            {methods.map((m) => <MenuItem key={m} value={m}>{methodLabels[m]}</MenuItem>)}
          </TextField>
          <TextField select className="half" label="Tutar türü" value={method === 'LandShare' ? 'Total' : basis} disabled={method === 'LandShare'}
            onChange={(e) => setBasis(e.target.value as AmountBasis)}
            helperText={method === 'LandShare' ? 'Arsa payında toplam tutar paylaştırılır.' : ' '}>
            <MenuItem value="PerUnit">{method === 'Equal' ? 'Bölüm başına' : 'm² başına'}</MenuItem>
            <MenuItem value="Total">Toplam (paylaştır)</MenuItem>
          </TextField>
          <TextField className="half" required label={amountLabel(method, basis)} value={amountText} onChange={(e) => setAmountText(e.target.value)}
            placeholder="0,00" error={(!!amountText && amount === null) || !!fieldErrors.amount}
            helperText={amountText && amount === null ? 'Geçerli bir tutar girin (ör. 1.500,00).' : fieldErrors.amount}
            slotProps={{ input: { endAdornment: <InputAdornment position="end">₺</InputAdornment> }, htmlInput: { inputMode: 'decimal' } }} />
          <Box className="half" />

          <Autocomplete multiple className="half" options={unitTypes} value={types} onChange={(_, v) => setTypes(v)}
            getOptionLabel={(t) => unitTypeLabels[t]} renderInput={(p) => <TextField {...p} label="Bölüm tipleri" placeholder={types.length ? '' : 'Tümü'} />} />
          <Autocomplete multiple className="half" options={blocks.data ?? []} value={(blocks.data ?? []).filter((b) => blockIds.includes(b.id))}
            onChange={(_, v) => setBlockIds(v.map((b) => b.id))} getOptionLabel={(b) => b.name} isOptionEqualToValue={(a, b) => a.id === b.id}
            renderInput={(p) => <TextField {...p} label="Bloklar" placeholder={blockIds.length ? '' : 'Tümü'} error={!!fieldErrors.blockIds} helperText={fieldErrors.blockIds} />} />

          <TextField className="full" label="Açıklama (isteğe bağlı)" multiline minRows={2} value={description} onChange={(e) => setDescription(e.target.value)} />
        </Box>

        <Box sx={{ mt: 3 }}>
          <Typography variant="subtitle1" sx={{ fontWeight: 700, mb: 1 }}>Önizleme</Typography>
          {!request ? (
            <Typography color="textSecondary">Dağıtımı görmek için tutar girin.</Typography>
          ) : !isDues && !request.title ? (
            <Typography color="textSecondary">Başlık girin.</Typography>
          ) : previewError && upToDate ? (
            <Alert severity="warning">{previewError}</Alert>
          ) : preview.data ? (
            <Box sx={{ opacity: upToDate ? 1 : 0.5, transition: 'opacity .2s' }}>
              {!upToDate || preview.isFetching ? <LinearProgress sx={{ mb: 1 }} /> : null}
              <Stack direction="row" spacing={1} sx={{ flexWrap: 'wrap', gap: 1, mb: 1.5 }}>
                <Chip color="primary" label={`${preview.data.unitCount} bölüm`} />
                <Chip color="primary" variant="outlined" label={`Dönem başına ${fmtMoney(preview.data.amountPerPeriod)}`} />
                {preview.data.monthCount > 1 && <Chip color="primary" variant="outlined" label={`${preview.data.monthCount} ay toplamı ${fmtMoney(preview.data.grandTotal)}`} />}
              </Stack>
              <Typography variant="body2" color="textSecondary" sx={{ mb: 1 }}>{preview.data.titles.join(' · ')}</Typography>
              <Box sx={{ maxHeight: 260, overflow: 'auto', border: 1, borderColor: 'divider', borderRadius: '10px' }}>
                <Table size="small" stickyHeader>
                  <TableHead>
                    <TableRow>
                      <TableCell>Bölüm</TableCell><TableCell>Tip</TableCell>
                      {wLabel && <TableCell align="right">{wLabel}</TableCell>}
                      <TableCell align="right">Tutar</TableCell>
                    </TableRow>
                  </TableHead>
                  <TableBody>
                    {preview.data.lines.map((l) => (
                      <TableRow key={l.unitId}>
                        <TableCell>{l.blockName} / {l.unitNumber}</TableCell>
                        <TableCell>{unitTypeLabels[l.unitType]}</TableCell>
                        {wLabel && <TableCell align="right">{method === 'LandShare' ? `%${fmtNumber(l.weight * 100, 3)}` : fmtNumber(l.weight, 2)}</TableCell>}
                        <TableCell align="right" sx={{ fontWeight: 600 }}>{fmtMoney(l.amount)}</TableCell>
                      </TableRow>
                    ))}
                  </TableBody>
                </Table>
              </Box>
            </Box>
          ) : preview.isFetching || !upToDate ? <LinearProgress /> : null}
        </Box>

        <Alert severity="info" sx={{ mt: 2 }}>
          Tahakkuk kaydedildikten sonra değiştirilemez veya silinemez. Hata olursa kayıt iptal edilir; iptal, ters kayıt olarak saklanır.
        </Alert>
      </DialogContent>
      <DialogActions sx={{ px: 3, py: 2 }}>
        <Button onClick={close} color="inherit" disabled={save.isPending}>Vazgeç</Button>
        <Button variant="contained" disabled={!canSave} onClick={() => save.mutate()}>
          {save.isPending ? 'Kaydediliyor…' : preview.data && preview.data.monthCount > 1 ? `${preview.data.monthCount} tahakkuk oluştur` : 'Tahakkuk et'}
        </Button>
      </DialogActions>
    </Dialog>
  )
}
