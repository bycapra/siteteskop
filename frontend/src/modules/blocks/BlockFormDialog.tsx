import { useEffect } from 'react'
import { useForm } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import { z } from 'zod'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { TextField } from '@mui/material'
import { api } from '../../shared/api/client'
import type { Block, BlockRequest } from '../../shared/api/types'
import { FormDialog, FormGrid } from '../../shared/ui/FormDialog'
import { toNum, toStr, useServerErrors } from '../../shared/ui/useFormErrors'

const schema = z.object({
  name: z.string().trim().min(1, 'Blok adı zorunludur.').max(100),
  floorCount: z.string().refine((v) => v === '' || (/^\d+$/.test(v) && +v >= 1 && +v <= 200), 'Kat sayısı 1-200 arasında olmalı.'),
  description: z.string().max(500),
})
type Values = z.infer<typeof schema>

export function BlockFormDialog({ open, block, onClose }: { open: boolean; block: Block | null; onClose: () => void }) {
  const qc = useQueryClient()
  const { register, handleSubmit, reset, setError, formState: { errors } } =
    useForm<Values>({ resolver: zodResolver(schema), defaultValues: { name: '', floorCount: '', description: '' } })
  const { formError, setFormError, handle } = useServerErrors<Values>(setError)

  useEffect(() => {
    if (open) {
      reset({ name: block?.name ?? '', floorCount: block?.floorCount?.toString() ?? '', description: block?.description ?? '' })
      setFormError(null)
    }
  }, [open, block, reset, setFormError])

  const save = useMutation({
    mutationFn: (v: Values) => {
      const body: BlockRequest = { name: v.name.trim(), floorCount: toNum(v.floorCount), description: toStr(v.description) }
      return block ? api.put(`/api/blocks/${block.id}`, body) : api.post('/api/blocks', body)
    },
    onSuccess: () => { void qc.invalidateQueries({ queryKey: ['blocks'] }); onClose() },
    onError: handle,
  })

  return (
    <FormDialog open={open} title={block ? 'Bloğu düzenle' : 'Yeni blok'} maxWidth="xs" submitting={save.isPending} error={formError}
      onClose={onClose} onSubmit={handleSubmit((v) => save.mutate(v))}>
      <FormGrid>
        <TextField className="full" label="Blok adı" required autoFocus {...register('name')} error={!!errors.name} helperText={errors.name?.message} />
        <TextField className="full" label="Kat sayısı" inputMode="numeric" {...register('floorCount')} error={!!errors.floorCount} helperText={errors.floorCount?.message} />
        <TextField className="full" label="Açıklama" multiline minRows={2} {...register('description')} error={!!errors.description} helperText={errors.description?.message} />
      </FormGrid>
    </FormDialog>
  )
}
