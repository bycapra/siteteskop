import { useState } from 'react'
import { Button, IconButton, InputAdornment, Stack, TextField, Tooltip, type TextFieldProps } from '@mui/material'
import KeyIcon from '@mui/icons-material/KeyOutlined'
import CopyIcon from '@mui/icons-material/ContentCopyOutlined'
import CheckIcon from '@mui/icons-material/Check'
import VisibilityIcon from '@mui/icons-material/VisibilityOutlined'
import VisibilityOffIcon from '@mui/icons-material/VisibilityOffOutlined'
import { generatePassword } from './password'

type Props = Omit<TextFieldProps, 'value' | 'onChange' | 'type' | 'slotProps'> & { value: string; onChange: (value: string) => void }

/** Başkası için şifre belirleme alanı: elle yazılır ya da “Şifre oluştur” ile doldurulur. */
export function PasswordField({ value, onChange, className, error, helperText, ...rest }: Props) {
  const [show, setShow] = useState(false)
  const [generated, setGenerated] = useState<string | null>(null)
  const [copied, setCopied] = useState<string | null>(null)
  const isCopied = !!value && copied === value
  // Pano yalnızca güvenli bağlantıda (https ya da localhost) vardır; yoksa şifre görünür halinden alınır.
  const canCopy = !!value && !!navigator.clipboard

  const generate = () => {
    const password = generatePassword()
    onChange(password)
    setGenerated(password)
    setShow(true)
  }
  const copy = () => navigator.clipboard.writeText(value).then(() => setCopied(value), () => setShow(true))

  return (
    <Stack className={className} direction={{ xs: 'column', sm: 'row' }} spacing={1} sx={{ alignItems: { xs: 'stretch', sm: 'flex-start' } }}>
      <TextField {...rest} value={value} onChange={(e) => onChange(e.target.value)} type={show ? 'text' : 'password'} autoComplete="new-password" error={error}
        helperText={error ? helperText
          : value && value === generated ? 'Kaydetmeden önce not alın veya kopyalayın; şifre sonradan görüntülenemez.'
            : 'En az 8 karakter, rakam ve küçük harf içermeli.'}
        slotProps={{
          htmlInput: { spellCheck: false, autoCapitalize: 'none' },
          input: {
            endAdornment: (
              <InputAdornment position="end">
                {canCopy && <Tooltip title={isCopied ? 'Kopyalandı' : 'Kopyala'}><IconButton size="small" aria-label={isCopied ? 'Şifre kopyalandı' : 'Şifreyi kopyala'} onClick={copy}>
                  {isCopied ? <CheckIcon fontSize="small" color="success" /> : <CopyIcon fontSize="small" />}
                </IconButton></Tooltip>}
                <Tooltip title={show ? 'Gizle' : 'Göster'}><IconButton size="small" edge="end" aria-label={show ? 'Şifreyi gizle' : 'Şifreyi göster'} onClick={() => setShow((s) => !s)}>
                  {show ? <VisibilityOffIcon fontSize="small" /> : <VisibilityIcon fontSize="small" />}
                </IconButton></Tooltip>
              </InputAdornment>
            ),
          },
        }} />
      <Button variant="outlined" startIcon={<KeyIcon />} onClick={generate} sx={{ height: 40, flexShrink: 0, whiteSpace: 'nowrap' }}>Şifre oluştur</Button>
    </Stack>
  )
}
