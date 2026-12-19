import { useEffect } from 'react'
import { Controller, useForm } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import { z } from 'zod'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { FormControlLabel, MenuItem, Switch, TextField } from '@mui/material'
import { api } from '../../shared/api/client'
import type { ManagementType, Site, SiteRequest } from '../../shared/api/types'
import { FormDialog, FormGrid } from '../../shared/ui/FormDialog'
import { PhoneField } from '../../shared/ui/PhoneField'
import { formatPhone, phoneSchema } from '../../shared/ui/phone'
import { toStr, useServerErrors } from '../../shared/ui/useFormErrors'
import { managementTypeLabels, managementTypes } from '../../shared/i18n/tr'

const schema = z.object({
  name: z.string().trim().min(1, 'Site adı zorunludur.').max(200),
  managementType: z.enum(['Apartment', 'Complex', 'BusinessCenter', 'Mixed']),
  address: z.string().max(500),
  city: z.string().max(100),
  district: z.string().max(100),
  taxOffice: z.string().max(100),
  taxNumber: z.string().refine((v) => v === '' || /^\d{10,11}$/.test(v), 'Vergi/TC kimlik no 10 veya 11 haneli olmalı.'),
  iban: z.string(),
  phone: phoneSchema,
  email: z.string().refine((v) => v === '' || /^\S+@\S+\.\S+$/.test(v), 'Geçerli bir e-posta girin.'),
  isActive: z.boolean(),
})
type Values = z.infer<typeof schema>

const empty: Values = { name: '', managementType: 'Complex', address: '', city: '', district: '', taxOffice: '', taxNumber: '', iban: '', phone: '', email: '', isActive: true }

const fromSite = (s: Site): Values => ({
  name: s.name, managementType: s.managementType, address: s.address ?? '', city: s.city ?? '', district: s.district ?? '',
  taxOffice: s.taxOffice ?? '', taxNumber: s.taxNumber ?? '', iban: s.iban ?? '', phone: formatPhone(s.phone ?? ''), email: s.email ?? '', isActive: s.isActive,
})

interface Props { open: boolean; site: Site | null; canDeactivate: boolean; onClose: () => void }

export function SiteFormDialog({ open, site, canDeactivate, onClose }: Props) {
  const qc = useQueryClient()
  const { register, control, handleSubmit, reset, setError, formState: { errors } } =
    useForm<Values>({ resolver: zodResolver(schema), defaultValues: empty })
  const { formError, setFormError, handle } = useServerErrors<Values>(setError)

  useEffect(() => {
    if (open) { reset(site ? fromSite(site) : empty); setFormError(null) }
  }, [open, site, reset, setFormError])

  const save = useMutation({
    mutationFn: async (v: Values) => {
      const body: SiteRequest = {
        name: v.name.trim(), managementType: v.managementType as ManagementType, address: toStr(v.address), city: toStr(v.city),
        district: toStr(v.district), taxOffice: toStr(v.taxOffice), taxNumber: toStr(v.taxNumber),
        iban: toStr(v.iban.replace(/\s/g, '').toUpperCase()), phone: toStr(v.phone), email: toStr(v.email), isActive: v.isActive,
      }
      return site ? api.put(`/api/sites/${site.id}`, body) : api.post('/api/sites', body)
    },
    onSuccess: () => { void qc.invalidateQueries({ queryKey: ['sites'] }); onClose() },
    onError: handle,
  })

  const f = (name: keyof Values) => ({ error: !!errors[name], helperText: errors[name]?.message as string | undefined })

  return (
    <FormDialog open={open} title={site ? 'Siteyi düzenle' : 'Yeni site'} submitting={save.isPending} error={formError}
      onClose={onClose} onSubmit={handleSubmit((v) => save.mutate(v))}>
      <FormGrid>
        <TextField className="full" label="Site adı" required {...register('name')} {...f('name')} />
        <Controller name="managementType" control={control} render={({ field }) => (
          <TextField select label="Yönetim türü" {...field}>
            {managementTypes.map((t) => <MenuItem key={t} value={t}>{managementTypeLabels[t]}</MenuItem>)}
          </TextField>
        )} />
        <Controller name="phone" control={control} render={({ field }) => (
          <PhoneField label="Telefon" name={field.name} value={field.value} onChange={field.onChange} onBlur={field.onBlur} inputRef={field.ref} {...f('phone')} />
        )} />
        <TextField className="full" label="Adres" multiline minRows={2} {...register('address')} {...f('address')} />
        <TextField label="İl" {...register('city')} {...f('city')} />
        <TextField label="İlçe" {...register('district')} {...f('district')} />
        <TextField label="Vergi dairesi" {...register('taxOffice')} {...f('taxOffice')} />
        <TextField label="Vergi / TC kimlik no" {...register('taxNumber')} {...f('taxNumber')} />
        <TextField className="full" label="IBAN" placeholder="TR00 0000 0000 0000 0000 0000 00" {...register('iban')} {...f('iban')} />
        <TextField className="full" label="E-posta" type="email" {...register('email')} {...f('email')} />
        {site && canDeactivate && (
          <Controller name="isActive" control={control} render={({ field }) => (
            <FormControlLabel className="full" control={<Switch checked={field.value} onChange={(e) => field.onChange(e.target.checked)} />} label="Site aktif" />
          )} />
        )}
      </FormGrid>
    </FormDialog>
  )
}
