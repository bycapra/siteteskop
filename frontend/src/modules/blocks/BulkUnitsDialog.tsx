import { useEffect } from 'react'
import { Controller, useForm } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import { z } from 'zod'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { Alert, MenuItem, TextField } from '@mui/material'
import { api } from '../../shared/api/client'
import type { Block, BulkUnitsRequest, UnitNumbering, UnitType } from '../../shared/api/types'
import { FormDialog, FormGrid } from '../../shared/ui/FormDialog'
import { toNum, toStr, useServerErrors } from '../../shared/ui/useFormErrors'
import { unitTypeLabels, unitTypes } from '../../shared/i18n/tr'

const int = (min: number, max: number, msg: string) => z.string().refine((v) => /^-?\d+$/.test(v) && +v >= min && +v <= max, msg)
const dec = z.string().refine((v) => v === '' || (!Number.isNaN(Number(v.replace(',', '.'))) && Number(v.replace(',', '.')) > 0), 'Sıfırdan büyük olmalı.')

const schema = z.object({
  fromFloor: int(-10, 200, 'Kat -10 ile 200 arasında olmalı.'),
  toFloor: int(-10, 200, 'Kat -10 ile 200 arasında olmalı.'),
  unitsPerFloor: int(1, 50, 'Kat başına birim 1-50 arasında olmalı.'),
  numbering: z.enum(['Sequential', 'FloorBased']),
  startNumber: z.string().refine((v) => v === '' || (/^\d+$/.test(v) && +v > 0), 'Sıfırdan büyük olmalı.'),
  type: z.enum(['Apartment', 'Shop', 'Office', 'Storage', 'Parking', 'Other']),
  grossArea: dec, netArea: dec,
  roomCount: z.string().max(20),
}).refine((v) => +v.toFloor >= +v.fromFloor, { path: ['toFloor'], message: 'Bitiş katı başlangıç katından küçük olamaz.' })
  .refine((v) => (+v.toFloor - +v.fromFloor + 1) * +v.unitsPerFloor <= 500, { path: ['unitsPerFloor'], message: 'Tek seferde en fazla 500 birim oluşturulabilir.' })
type Values = z.infer<typeof schema>

const defaults: Values = { fromFloor: '1', toFloor: '5', unitsPerFloor: '2', numbering: 'FloorBased', startNumber: '', type: 'Apartment', grossArea: '', netArea: '', roomCount: '' }

export function BulkUnitsDialog({ open, block, onClose }: { open: boolean; block: Block | null; onClose: () => void }) {
  const qc = useQueryClient()
  const { register, control, handleSubmit, reset, setError, watch, formState: { errors } } =
    useForm<Values>({ resolver: zodResolver(schema), defaultValues: defaults })
  const { formError, setFormError, handle } = useServerErrors<Values>(setError)
  useEffect(() => { if (open) { reset(defaults); setFormError(null) } }, [open, reset, setFormError])

  const [from, to, per] = watch(['fromFloor', 'toFloor', 'unitsPerFloor'])
  const total = (+to - +from + 1) * +per
  const e = (n: keyof Values) => ({ error: !!errors[n], helperText: errors[n]?.message as string | undefined })

  const save = useMutation({
    mutationFn: async (v: Values) => {
      const body: BulkUnitsRequest = {
        fromFloor: +v.fromFloor, toFloor: +v.toFloor, unitsPerFloor: +v.unitsPerFloor, numbering: v.numbering as UnitNumbering,
        startNumber: toNum(v.startNumber), type: v.type as UnitType, grossArea: toNum(v.grossArea), netArea: toNum(v.netArea), roomCount: toStr(v.roomCount),
      }
      return api.post(`/api/blocks/${block!.id}/units/bulk`, body)
    },
    onSuccess: () => { void qc.invalidateQueries({ queryKey: ['blocks'] }); void qc.invalidateQueries({ queryKey: ['units'] }); onClose() },
    onError: handle,
  })

  return (
    <FormDialog open={open} title={`Toplu birim oluştur — ${block?.name ?? ''}`} submitLabel="Oluştur" submitting={save.isPending} error={formError}
      onClose={onClose} onSubmit={handleSubmit((v) => save.mutate(v))}>
      <FormGrid>
        <TextField label="Başlangıç katı" inputMode="numeric" {...register('fromFloor')} {...e('fromFloor')} />
        <TextField label="Bitiş katı" inputMode="numeric" {...register('toFloor')} {...e('toFloor')} />
        <TextField label="Kat başına birim" inputMode="numeric" {...register('unitsPerFloor')} {...e('unitsPerFloor')} />
        <Controller name="type" control={control} render={({ field }) => (
          <TextField select label="Birim türü" {...field}>{unitTypes.map((t) => <MenuItem key={t} value={t}>{unitTypeLabels[t]}</MenuItem>)}</TextField>
        )} />
        <Controller name="numbering" control={control} render={({ field }) => (
          <TextField select label="Numaralandırma" {...field} helperText={field.value === 'FloorBased' ? 'Kat bazlı: 101, 102, 201… (zemin Z1, bodrum B1-1)' : 'Sıralı: 1, 2, 3…'}>
            <MenuItem value="FloorBased">Kat bazlı</MenuItem><MenuItem value="Sequential">Sıralı</MenuItem>
          </TextField>
        )} />
        <TextField label="Başlangıç no (ops.)" inputMode="numeric" {...register('startNumber')} {...e('startNumber')} />
        <TextField label="Brüt alan m² (ops.)" inputMode="decimal" {...register('grossArea')} {...e('grossArea')} />
        <TextField label="Net alan m² (ops.)" inputMode="decimal" {...register('netArea')} {...e('netArea')} />
        <TextField className="full" label="Oda sayısı (ops.)" placeholder="3+1" {...register('roomCount')} {...e('roomCount')} />
        <Alert className="full" severity="info">{Number.isFinite(total) && total > 0 ? `${total} bağımsız bölüm oluşturulacak.` : 'Kat aralığını ve kat başına birimi girin.'}</Alert>
      </FormGrid>
    </FormDialog>
  )
}
