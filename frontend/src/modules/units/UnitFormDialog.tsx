import { useEffect } from 'react'
import { Controller, useForm } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import { z } from 'zod'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { MenuItem, TextField, Typography } from '@mui/material'
import { api } from '../../shared/api/client'
import type { Block, Unit, UnitRequest, UnitType } from '../../shared/api/types'
import { FormDialog, FormGrid } from '../../shared/ui/FormDialog'
import { toNum, toStr, useServerErrors } from '../../shared/ui/useFormErrors'
import { unitTypeLabels, unitTypes } from '../../shared/i18n/tr'

const dec = z.string().refine((v) => v === '' || (!Number.isNaN(Number(v.replace(',', '.'))) && Number(v.replace(',', '.')) > 0), 'Sıfırdan büyük olmalı.')
const posInt = z.string().refine((v) => v === '' || (/^\d+$/.test(v) && +v > 0), 'Sıfırdan büyük tam sayı olmalı.')

const schema = z.object({
  blockId: z.string().min(1, 'Blok seçilmelidir.'),
  number: z.string().trim().min(1, 'Bağımsız bölüm no zorunludur.').max(20),
  floor: z.string().refine((v) => /^-?\d+$/.test(v) && +v >= -10 && +v <= 200, 'Kat -10 ile 200 arasında olmalı.'),
  type: z.enum(['Apartment', 'Shop', 'Office', 'Storage', 'Parking', 'Other']),
  grossArea: dec, netArea: dec,
  landShareNumerator: posInt, landShareDenominator: posInt,
  roomCount: z.string().max(20),
  notes: z.string().max(1000),
}).refine((v) => v.netArea === '' || v.grossArea === '' || Number(v.netArea.replace(',', '.')) <= Number(v.grossArea.replace(',', '.')),
  { path: ['netArea'], message: 'Net alan brüt alandan büyük olamaz.' })
  .refine((v) => (v.landShareNumerator === '') === (v.landShareDenominator === ''), { path: ['landShareDenominator'], message: 'Arsa payının hem payı hem paydası girilmeli.' })
  .refine((v) => v.landShareNumerator === '' || +v.landShareNumerator <= +v.landShareDenominator, { path: ['landShareNumerator'], message: 'Pay, paydadan büyük olamaz.' })
type Values = z.infer<typeof schema>

const empty = (blockId = ''): Values => ({ blockId, number: '', floor: '0', type: 'Apartment', grossArea: '', netArea: '', landShareNumerator: '', landShareDenominator: '', roomCount: '', notes: '' })

interface Props { open: boolean; unit: Unit | null; blocks: Block[]; defaultBlockId?: string; onClose: () => void }

export function UnitFormDialog({ open, unit, blocks, defaultBlockId, onClose }: Props) {
  const qc = useQueryClient()
  const { register, control, handleSubmit, reset, setError, formState: { errors } } =
    useForm<Values>({ resolver: zodResolver(schema), defaultValues: empty() })
  const { formError, setFormError, handle } = useServerErrors<Values>(setError)

  useEffect(() => {
    if (!open) return
    setFormError(null)
    reset(unit ? {
      blockId: unit.blockId, number: unit.number, floor: String(unit.floor), type: unit.type,
      grossArea: unit.grossArea?.toString() ?? '', netArea: unit.netArea?.toString() ?? '',
      landShareNumerator: unit.landShareNumerator?.toString() ?? '', landShareDenominator: unit.landShareDenominator?.toString() ?? '',
      roomCount: unit.roomCount ?? '', notes: unit.notes ?? '',
    } : empty(defaultBlockId || blocks[0]?.id || ''))
  }, [open, unit, blocks, defaultBlockId, reset, setFormError])

  const save = useMutation({
    mutationFn: (v: Values) => {
      const body: UnitRequest = {
        blockId: v.blockId, number: v.number.trim(), floor: +v.floor, type: v.type as UnitType,
        grossArea: toNum(v.grossArea), netArea: toNum(v.netArea),
        landShareNumerator: toNum(v.landShareNumerator), landShareDenominator: toNum(v.landShareDenominator),
        roomCount: toStr(v.roomCount), notes: toStr(v.notes),
      }
      return unit ? api.put(`/api/units/${unit.id}`, body) : api.post('/api/units', body)
    },
    onSuccess: () => { void qc.invalidateQueries({ queryKey: ['units'] }); void qc.invalidateQueries({ queryKey: ['blocks'] }); onClose() },
    onError: handle,
  })

  const f = (n: keyof Values) => ({ error: !!errors[n], helperText: errors[n]?.message as string | undefined })

  return (
    <FormDialog open={open} title={unit ? 'Bağımsız bölümü düzenle' : 'Yeni bağımsız bölüm'} submitting={save.isPending} error={formError}
      onClose={onClose} onSubmit={handleSubmit((v) => save.mutate(v))}>
      <FormGrid>
        <Controller name="blockId" control={control} render={({ field }) => (
          <TextField select label="Blok" required {...field} {...f('blockId')}>
            {blocks.map((b) => <MenuItem key={b.id} value={b.id}>{b.name}</MenuItem>)}
          </TextField>
        )} />
        <Controller name="type" control={control} render={({ field }) => (
          <TextField select label="Tür" {...field}>{unitTypes.map((t) => <MenuItem key={t} value={t}>{unitTypeLabels[t]}</MenuItem>)}</TextField>
        )} />
        <TextField label="Bağımsız bölüm no" required {...register('number')} {...f('number')} />
        <TextField label="Kat" inputMode="numeric" {...register('floor')} {...f('floor')} />
        <TextField label="Brüt alan (m²)" inputMode="decimal" {...register('grossArea')} {...f('grossArea')} />
        <TextField label="Net alan (m²)" inputMode="decimal" {...register('netArea')} {...f('netArea')} />
        <Typography className="full" variant="subtitle2" color="text.secondary" sx={{ mt: 0.5 }}>Arsa payı (pay / payda)</Typography>
        <TextField label="Pay" inputMode="numeric" {...register('landShareNumerator')} {...f('landShareNumerator')} />
        <TextField label="Payda" inputMode="numeric" {...register('landShareDenominator')} {...f('landShareDenominator')} />
        <TextField label="Oda sayısı" placeholder="3+1" {...register('roomCount')} {...f('roomCount')} />
        <TextField className="full" label="Notlar" multiline minRows={2} {...register('notes')} {...f('notes')} />
      </FormGrid>
    </FormDialog>
  )
}
