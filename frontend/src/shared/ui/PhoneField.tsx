import { forwardRef } from 'react'
import { TextField, type TextFieldProps } from '@mui/material'
import { formatPhone, PHONE_PLACEHOLDER } from './phone'

const firstDiff = (a: string, b: string) => { let i = 0; while (i < a.length && a[i] === b[i]) i++; return i }

/** Silinen ayracın solundaki son haneyi siler (imleç neredeyse oradaki hane gider). */
function dropDigitBefore(text: string, index: number): string {
  for (let i = index - 1; i >= 0; i--) if (/\d/.test(text[i])) return text.slice(0, i) + text.slice(i + 1)
  return text
}

type Props = Omit<TextFieldProps, 'value' | 'onChange'> & { value: string; onChange: (value: string) => void }

/** Metin alanı; yazılanı (999) 999 99 99 biçimine zorlar. Değer yine string olarak tutulur. */
export const PhoneField = forwardRef<HTMLDivElement, Props>(function PhoneField({ value, onChange, slotProps, ...rest }, ref) {
  return (
    <TextField ref={ref} {...rest} value={value} placeholder={PHONE_PLACEHOLDER}
      onChange={(e) => {
        const next = e.target.value
        // Tek tuşla yalnızca bir ayraç silindiyse (ör. sondaki boşluk) bir haneyi de sil; yoksa maske silmeyi geri alır.
        const removedSeparatorOnly = next.length === value.length - 1 && next.replace(/\D/g, '') === value.replace(/\D/g, '')
        onChange(formatPhone(removedSeparatorOnly ? dropDigitBefore(next, firstDiff(next, value)) : next))
      }}
      slotProps={{ ...slotProps, htmlInput: { inputMode: 'tel', autoComplete: 'tel', ...(slotProps?.htmlInput as object) } }} />
  )
})
