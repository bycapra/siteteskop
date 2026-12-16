import { useState } from 'react'
import { useQuery } from '@tanstack/react-query'
import { Autocomplete, TextField } from '@mui/material'
import { api } from '../../shared/api/client'
import type { PagedResult, Unit } from '../../shared/api/types'
import { useSite } from '../../shared/site/SiteContext'
import { useDebounced } from '../../shared/ui/useDebounced'

export interface UnitOption { id: string; label: string }

interface Props {
  value: UnitOption | null
  onChange: (v: UnitOption | null) => void
  label?: string
  /** Seçeneklerden çıkarılacak bölüm kimlikleri. */
  excludeIds?: Set<string>
  className?: string
}

/** Blok adı veya numaraya göre sunucuda arama yapan bağımsız bölüm seçici. */
export function UnitAutocomplete({ value, onChange, label = 'Bağımsız bölüm (blok veya no ile ara)', excludeIds, className }: Props) {
  const { activeSite } = useSite()
  const [input, setInput] = useState('')
  const debounced = useDebounced(input)
  const units = useQuery({
    queryKey: ['units', activeSite?.id, 'picker', debounced],
    queryFn: async () => (await api.get<PagedResult<Unit>>('/api/units', { params: { search: debounced || undefined, pageSize: 30 } })).data,
    enabled: !!activeSite,
  })
  const options: UnitOption[] = (units.data?.items ?? [])
    .filter((u) => !excludeIds?.has(u.id))
    .map((u) => ({ id: u.id, label: `${u.blockName} / ${u.number}` }))

  return (
    <Autocomplete className={className} options={options} value={value} loading={units.isFetching}
      onChange={(_, v) => onChange(v)} onInputChange={(_, v) => setInput(v)} filterOptions={(o) => o}
      isOptionEqualToValue={(a, b) => a.id === b.id} noOptionsText="Bağımsız bölüm bulunamadı"
      renderInput={(p) => <TextField {...p} label={label} />} />
  )
}
