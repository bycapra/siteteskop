import { useEffect } from 'react'
import { Controller, useForm, useWatch } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import { z } from 'zod'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { Alert, MenuItem, TextField, Typography } from '@mui/material'
import { api } from '../../shared/api/client'
import type { Member, ResidencyType, SiteRole } from '../../shared/api/types'
import { PasswordField } from '../../shared/ui/PasswordField'
import { PhoneField } from '../../shared/ui/PhoneField'
import { phoneSchema } from '../../shared/ui/phone'
import { FormDialog, FormGrid } from '../../shared/ui/FormDialog'
import { toStr, useServerErrors } from '../../shared/ui/useFormErrors'
import { UnitAutocomplete, type UnitOption } from '../units/UnitAutocomplete'
import { getErrorMessage } from '../../shared/api/errors'
import { relationForRole } from './relation'
import { residencyLabels, residencyTypes, roleLabels, siteRoles } from '../../shared/i18n/tr'

const schema = z.object({
  email: z.string().trim().min(1, 'E-posta zorunludur.').email('Geçerli bir e-posta girin.'),
  role: z.enum(['SiteManager', 'Accountant', 'Staff', 'Owner', 'Tenant']),
  fullName: z.string().max(200),
  phoneNumber: phoneSchema,
  password: z.string(),
})
type Values = z.infer<typeof schema>
const empty: Values = { email: '', role: 'Owner', fullName: '', phoneNumber: '', password: '' }

export function MemberFormDialog({ open, member, onClose }: { open: boolean; member: Member | null; onClose: () => void }) {
  const qc = useQueryClient()
  const { register, control, handleSubmit, reset, setError, formState: { errors } } =
    useForm<Values>({ resolver: zodResolver(schema), defaultValues: empty })
  const { formError, setFormError, handle } = useServerErrors<Values>(setError)
  const [unit, setUnit] = useState<UnitOption | null>(null)
  const [relation, setRelation] = useState<ResidencyType>('Owner')
  const [moveIn, setMoveIn] = useState('')
  const role = useWatch({ control, name: 'role' })
  // Kullanıcı ilişkiyi elle değiştirmediyse rolü izler (Kiracı rolü → Kiracı ilişkisi).
  const [relationTouched, setRelationTouched] = useState(false)
  const effectiveRelation = relationTouched ? relation : relationForRole(role)

  useEffect(() => {
    if (open) { reset(member ? { ...empty, email: member.email, role: member.role, fullName: member.fullName } : empty); setFormError(null); setUnit(null); setRelation('Owner'); setRelationTouched(false); setMoveIn('') }
  }, [open, member, reset, setFormError])

  const save = useMutation({
    mutationFn: async (v: Values) => {
      if (member) {
        await api.put(`/api/members/${member.membershipId}`, { role: v.role as SiteRole })
        return
      }
      const { data: created } = await api.post<{ userId: string }>('/api/members',
        { email: v.email.trim(), role: v.role, fullName: toStr(v.fullName), phoneNumber: toStr(v.phoneNumber), password: toStr(v.password) })
      if (unit) {
        try {
          await api.post('/api/residents', { unitId: unit.id, userId: created.userId, type: effectiveRelation, moveInDate: moveIn || null })
        } catch (e) {
          void qc.invalidateQueries({ queryKey: ['members'] })
          throw new Error(`Üye eklendi, ancak bağımsız bölüme bağlanamadı: ${getErrorMessage(e)} Üyeyi listeden bölüme bağlayabilirsiniz.`)
        }
      }
    },
    onSuccess: () => { ['members', 'residents'].forEach((k) => void qc.invalidateQueries({ queryKey: [k] })); onClose() },
    onError: (e) => (e instanceof Error && !('response' in e) ? setFormError(e.message) : handle(e)),
  })
  const f = (n: keyof Values) => ({ error: !!errors[n], helperText: errors[n]?.message as string | undefined })

  return (
    <FormDialog open={open} title={member ? 'Rolü değiştir' : 'Üye ekle'} maxWidth="sm" submitting={save.isPending} error={formError}
      onClose={onClose} onSubmit={handleSubmit((v) => save.mutate(v))}>
      <FormGrid>
        {member ? (
          <Alert className="full" severity="info">{member.fullName} ({member.email}) için yalnızca rol değiştirilebilir.</Alert>
        ) : (
          <>
            <Alert className="full" severity="info">E-posta sistemde kayıtlıysa yalnızca siteye eklenir. Kayıtlı değilse ad soyad ve şifre girerek yeni kullanıcı oluşturulur.</Alert>
            <TextField className="full" label="E-posta" type="email" required {...register('email')} {...f('email')} />
            <TextField label="Ad soyad" {...register('fullName')} {...f('fullName')} />
            <Controller name="phoneNumber" control={control} render={({ field }) => (
              <PhoneField label="Telefon" name={field.name} value={field.value} onChange={field.onChange} onBlur={field.onBlur} inputRef={field.ref} {...f('phoneNumber')} />
            )} />
            <Controller name="password" control={control} render={({ field }) => (
              <PasswordField className="full" label="Geçici şifre (yeni kullanıcı için)"
                name={field.name} value={field.value} onChange={field.onChange} onBlur={field.onBlur} inputRef={field.ref} {...f('password')} />
            )} />
          </>
        )}
        <Controller name="role" control={control} render={({ field }) => (
          <TextField className="full" select label="Rol" {...field}>{siteRoles.map((r) => <MenuItem key={r} value={r}>{roleLabels[r]}</MenuItem>)}</TextField>
        )} />
        {!member && (
          <>
            <Typography className="full" variant="subtitle2" color="textSecondary" sx={{ mt: 0.5 }}>Bağımsız bölüm (isteğe bağlı)</Typography>
            <UnitAutocomplete className="full" value={unit} onChange={setUnit} />
            <TextField select label="İlişki" value={effectiveRelation} onChange={(e) => { setRelation(e.target.value as ResidencyType); setRelationTouched(true) }} disabled={!unit}>
              {residencyTypes.map((t) => <MenuItem key={t} value={t}>{residencyLabels[t]}</MenuItem>)}
            </TextField>
            <TextField label="Giriş tarihi" type="date" value={moveIn} onChange={(e) => setMoveIn(e.target.value)} disabled={!unit} slotProps={{ inputLabel: { shrink: true } }} />
          </>
        )}
      </FormGrid>
    </FormDialog>
  )
}
