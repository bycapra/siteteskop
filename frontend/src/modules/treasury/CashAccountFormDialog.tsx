import { useEffect } from 'react'
import { Controller, useForm, useWatch } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import { z } from 'zod'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { Alert, FormControlLabel, MenuItem, Switch, TextField } from '@mui/material'
import { api } from '../../shared/api/client'
import type { CashAccount, CashAccountRequest } from '../../shared/api/types'
import { FormDialog, FormGrid } from '../../shared/ui/FormDialog'
import { toStr, useServerErrors } from '../../shared/ui/useFormErrors'
import { cashAccountTypeLabels, fmtIban } from '../../shared/i18n/tr'

const schema = z.object({
  name: z.string().trim().min(1, 'Hesap adı zorunludur.').max(100),
  type: z.enum(['Cash', 'Bank']),
  bankName: z.string().max(100),
  iban: z.string(),
  isActive: z.boolean(),
  isDefault: z.boolean(),
})
type Values = z.infer<typeof schema>

const empty: Values = { name: '', type: 'Bank', bankName: '', iban: '', isActive: true, isDefault: false }
const fromAccount = (a: CashAccount): Values => ({
  name: a.name, type: a.type, bankName: a.bankName ?? '', iban: a.iban ? fmtIban(a.iban) : '', isActive: a.isActive, isDefault: a.isDefault,
})

export function CashAccountFormDialog({ open, account, onClose }: { open: boolean; account: CashAccount | null; onClose: () => void }) {
  const qc = useQueryClient()
  const { register, control, handleSubmit, reset, setError, formState: { errors } } =
    useForm<Values>({ resolver: zodResolver(schema), defaultValues: empty })
  const { formError, setFormError, handle } = useServerErrors<Values>(setError)

  useEffect(() => {
    if (open) { reset(account ? fromAccount(account) : empty); setFormError(null) }
  }, [open, account, reset, setFormError])

  const save = useMutation({
    mutationFn: async (v: Values) => {
      const body: CashAccountRequest = {
        name: v.name.trim(), type: v.type, bankName: v.type === 'Bank' ? toStr(v.bankName) : null,
        iban: v.type === 'Bank' ? toStr(v.iban.replace(/\s/g, '').toUpperCase()) : null, isActive: v.isActive, isDefault: v.isDefault,
      }
      return account ? api.put(`/api/cash-accounts/${account.id}`, body) : api.post('/api/cash-accounts', body)
    },
    onSuccess: () => { void qc.invalidateQueries({ queryKey: ['cash'] }); onClose() },
    onError: handle,
  })

  const f = (name: keyof Values) => ({ error: !!errors[name], helperText: errors[name]?.message as string | undefined })
  const type = useWatch({ control, name: 'type' })
  const wasDefault = !!account?.isDefault

  return (
    <FormDialog open={open} title={account ? 'Hesabı düzenle' : 'Yeni hesap'} submitting={save.isPending} error={formError}
      onClose={onClose} onSubmit={handleSubmit((v) => save.mutate(v))}>
      <FormGrid>
        <TextField label="Hesap adı" required placeholder="ör. Ziraat aidat hesabı" {...register('name')} {...f('name')} />
        <Controller name="type" control={control} render={({ field }) => (
          <TextField select label="Tür" {...field}>
            {(['Cash', 'Bank'] as const).map((t) => <MenuItem key={t} value={t}>{cashAccountTypeLabels[t]}</MenuItem>)}
          </TextField>
        )} />
        {type === 'Bank' && <>
          <TextField label="Banka" {...register('bankName')} {...f('bankName')} />
          <TextField label="IBAN" placeholder="TR00 0000 0000 0000 0000 0000 00" {...register('iban')} {...f('iban')} />
        </>}
        <Controller name="isDefault" control={control} render={({ field }) => (
          <FormControlLabel className="full" disabled={wasDefault}
            control={<Switch checked={field.value} onChange={(e) => field.onChange(e.target.checked)} />}
            label="Varsayılan hesap (tahsilat formunda seçili gelir)" />
        )} />
        {!wasDefault && (
          <Controller name="isActive" control={control} render={({ field }) => (
            <FormControlLabel className="full" control={<Switch checked={field.value} onChange={(e) => field.onChange(e.target.checked)} />}
              label="Aktif (pasif hesaba yeni kayıt yapılamaz)" />
          )} />
        )}
        {wasDefault && <Alert severity="info" className="full">Varsayılan hesap pasife alınamaz. Önce başka bir hesabı varsayılan yapın.</Alert>}
      </FormGrid>
    </FormDialog>
  )
}
