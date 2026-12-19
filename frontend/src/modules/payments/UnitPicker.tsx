import { useState } from 'react'
import { useQuery } from '@tanstack/react-query'
import { Autocomplete, Box, TextField, Typography } from '@mui/material'
import { api } from '../../shared/api/client'
import type { PagedResult, UnitBalance } from '../../shared/api/types'
import { useSite } from '../../shared/site/SiteContext'
import { useDebounced } from '../../shared/ui/useDebounced'
import { fmtMoney } from '../../shared/i18n/tr'

const unitLabel = (u: Pick<UnitBalance, 'blockName' | 'unitNumber'>) => `${u.blockName} / ${u.unitNumber}`

/** Bağımsız bölüm seçimi (sunucuda arar); seçeneklerde güncel bakiye görünür. */
export function UnitPicker({ value, onChange, error, helperText, disabled }: {
  value: UnitBalance | null
  onChange: (u: UnitBalance | null) => void
  error?: boolean
  helperText?: string
  disabled?: boolean
}) {
  const { activeSite } = useSite()
  const [input, setInput] = useState('')
  const search = useDebounced(input)
  const term = value && input === unitLabel(value) ? '' : search

  const q = useQuery({
    queryKey: ['ledger', activeSite?.id, 'picker', term],
    queryFn: async () => (await api.get<PagedResult<UnitBalance>>('/api/ledger/units', { params: { search: term || undefined, pageSize: 50 } })).data.items,
    enabled: !!activeSite && !disabled,
    placeholderData: (p) => p,
  })

  return (
    <Autocomplete
      options={q.data ?? []} value={value} disabled={disabled} loading={q.isFetching}
      onChange={(_, v) => onChange(v)} inputValue={input} onInputChange={(_, v) => setInput(v)}
      filterOptions={(x) => x} getOptionLabel={unitLabel} isOptionEqualToValue={(a, b) => a.unitId === b.unitId}
      noOptionsText="Bölüm bulunamadı" loadingText="Yükleniyor…"
      renderOption={({ key, ...props }, u) => (
        <Box component="li" key={key} {...props} sx={{ display: 'flex', justifyContent: 'space-between', gap: 2 }}>
          <span>{unitLabel(u)}</span>
          <Typography variant="body2" sx={{ fontWeight: 600, color: u.balance > 0 ? 'error.main' : u.balance < 0 ? 'success.main' : 'text.secondary' }}>
            {u.balance === 0 ? 'Borç yok' : u.balance > 0 ? fmtMoney(u.balance) : `Avans ${fmtMoney(-u.balance)}`}
          </Typography>
        </Box>
      )}
      renderInput={(p) => <TextField {...p} required label="Bağımsız bölüm" placeholder="Numara veya blok ara…" error={error} helperText={helperText} />}
    />
  )
}
