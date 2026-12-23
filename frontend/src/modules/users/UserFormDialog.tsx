import { useEffect } from 'react'
import { Controller, useForm } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import { z } from 'zod'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { Alert, FormControlLabel, Switch, TextField } from '@mui/material'
import { api } from '../../shared/api/client'
import type { User } from '../../shared/api/types'
import { PasswordField } from '../../shared/ui/PasswordField'
import { PhoneField } from '../../shared/ui/PhoneField'
import { formatPhone, phoneSchema } from '../../shared/ui/phone'
import { FormDialog, FormGrid } from '../../shared/ui/FormDialog'
import { toStr, useServerErrors } from '../../shared/ui/useFormErrors'

const schema = z.object({
  email: z.string().trim(),
  fullName: z.string().trim().min(1, 'Ad soyad zorunludur.').max(200),
  phoneNumber: phoneSchema,
  password: z.string(),
  isActive: z.boolean(),
  isSuperAdmin: z.boolean(),
}).superRefine((v, ctx) => {
  if (!v.email || !/^\S+@\S+\.\S+$/.test(v.email)) ctx.addIssue({ code: 'custom', path: ['email'], message: 'Geçerli bir e-posta girin.' })
})
type Values = z.infer<typeof schema>
const empty: Values = { email: '', fullName: '', phoneNumber: '', password: '', isActive: true, isSuperAdmin: false }

export function UserFormDialog({ open, user, selfId, onClose }: { open: boolean; user: User | null; selfId?: string; onClose: () => void }) {
  const qc = useQueryClient()
  const { register, control, handleSubmit, reset, setError, formState: { errors } } =
    useForm<Values>({ resolver: zodResolver(schema), defaultValues: empty })
  const { formError, setFormError, handle } = useServerErrors<Values>(setError)

  useEffect(() => {
    if (open) {
      reset(user ? { email: user.email, fullName: user.fullName, phoneNumber: formatPhone(user.phoneNumber ?? ''), password: '', isActive: user.isActive, isSuperAdmin: user.isSuperAdmin } : empty)
      setFormError(null)
    }
  }, [open, user, reset, setFormError])

  const save = useMutation({
    mutationFn: async (v: Values) => {
      if (user) {
        await api.put(`/api/users/${user.id}`, { fullName: v.fullName.trim(), phoneNumber: toStr(v.phoneNumber), isActive: v.isActive, isSuperAdmin: v.isSuperAdmin })
        if (v.password) await api.post(`/api/users/${user.id}/reset-password`, { newPassword: v.password })
      } else {
        if (!v.password) throw Object.assign(new Error('pw'), { __field: true })
        await api.post('/api/users', { email: v.email.trim(), fullName: v.fullName.trim(), phoneNumber: toStr(v.phoneNumber), password: v.password, isSuperAdmin: v.isSuperAdmin })
      }
    },
    onSuccess: () => { void qc.invalidateQueries({ queryKey: ['users'] }); onClose() },
    onError: (e) => {
      if ((e as { __field?: boolean }).__field) setError('password', { message: 'Şifre zorunludur.' })
      else handle(e)
    },
  })
  const f = (n: keyof Values) => ({ error: !!errors[n], helperText: errors[n]?.message as string | undefined })
  const isSelf = !!user && user.id === selfId

  return (
    <FormDialog open={open} title={user ? 'Kullanıcıyı düzenle' : 'Yeni kullanıcı'} submitting={save.isPending} error={formError}
      onClose={onClose} onSubmit={handleSubmit((v) => save.mutate(v))}>
      <FormGrid>
        <TextField className="full" label="E-posta" type="email" required disabled={!!user} {...register('email')} {...f('email')} />
        <TextField label="Ad soyad" required {...register('fullName')} {...f('fullName')} />
        <Controller name="phoneNumber" control={control} render={({ field }) => (
              <PhoneField label="Telefon" name={field.name} value={field.value} onChange={field.onChange} onBlur={field.onBlur} inputRef={field.ref} {...f('phoneNumber')} />
            )} />
        <Controller name="password" control={control} render={({ field }) => (
          <PasswordField className="full" label={user ? 'Yeni şifre (değiştirmek için)' : 'Şifre'} required={!user}
            name={field.name} value={field.value} onChange={field.onChange} onBlur={field.onBlur} inputRef={field.ref} {...f('password')} />
        )} />
        {user && <Controller name="isActive" control={control} render={({ field }) => (
          <FormControlLabel control={<Switch checked={field.value} disabled={isSelf} onChange={(e) => field.onChange(e.target.checked)} />} label="Hesap aktif" />
        )} />}
        <Controller name="isSuperAdmin" control={control} render={({ field }) => (
          <FormControlLabel control={<Switch checked={field.value} disabled={isSelf} onChange={(e) => field.onChange(e.target.checked)} />} label="Sistem yöneticisi" />
        )} />
        {isSelf && <Alert className="full" severity="info">Kendi hesabınızın durumunu ve yetkisini değiştiremezsiniz.</Alert>}
      </FormGrid>
    </FormDialog>
  )
}
