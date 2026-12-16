import { useCallback, useState } from 'react'
import type { FieldValues, Path, UseFormSetError } from 'react-hook-form'
import { getErrorMessage, getFieldErrors } from '../api/errors'

/** Sunucu hatalarını alanlara eşler; eşlenemeyenleri genel mesaj olarak döner. */
export function useServerErrors<T extends FieldValues>(setError: UseFormSetError<T>) {
  const [formError, setFormError] = useState<string | null>(null)
  const handle = useCallback((err: unknown) => {
    const fields = getFieldErrors(err)
    const keys = Object.keys(fields)
    keys.forEach((k) => setError(k as Path<T>, { message: fields[k] }))
    setFormError(keys.length ? null : getErrorMessage(err))
  }, [setError])
  return { formError, setFormError, handle }
}

export const toNum = (s: string | undefined) => (s && s.trim() !== '' ? Number(s.replace(',', '.')) : null)
export const toStr = (s: string | undefined) => (s && s.trim() !== '' ? s.trim() : null)
