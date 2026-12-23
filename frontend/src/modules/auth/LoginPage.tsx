import { useState } from 'react'
import { Navigate, useLocation, useNavigate } from 'react-router-dom'
import { useForm } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import { z } from 'zod'
import { Alert, Box, Button, IconButton, InputAdornment, Stack, TextField, Typography } from '@mui/material'
import ApartmentIcon from '@mui/icons-material/ApartmentOutlined'
import Visibility from '@mui/icons-material/VisibilityOutlined'
import VisibilityOff from '@mui/icons-material/VisibilityOffOutlined'
import PaymentsIcon from '@mui/icons-material/PaymentsOutlined'
import MeetingRoomIcon from '@mui/icons-material/MeetingRoomOutlined'
import CampaignIcon from '@mui/icons-material/CampaignOutlined'
import { useAuth } from '../../shared/auth/AuthContext'
import { getErrorMessage } from '../../shared/api/errors'

const schema = z.object({
  email: z.string().min(1, 'E-posta zorunludur.').email('Geçerli bir e-posta girin.'),
  password: z.string().min(1, 'Şifre zorunludur.'),
})
type Values = z.infer<typeof schema>

const features = [
  { icon: <MeetingRoomIcon />, text: 'Blok ve bağımsız bölümleri tek yerden yönetin' },
  { icon: <PaymentsIcon />, text: 'Aidat, tahsilat ve cari hesapları takip edin' },
  { icon: <CampaignIcon />, text: 'Sakinlerle duyuru ve talepler üzerinden iletişim kurun' },
]

export function LoginPage() {
  const { user, login } = useAuth()
  const nav = useNavigate()
  const from = (useLocation().state as { from?: string } | null)?.from ?? '/'
  const [show, setShow] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const { register, handleSubmit, formState: { errors, isSubmitting } } =
    useForm<Values>({ resolver: zodResolver(schema), defaultValues: { email: '', password: '' } })

  if (user) return <Navigate to={from} replace />

  const onSubmit = handleSubmit(async (v) => {
    setError(null)
    try {
      await login(v.email.trim(), v.password)
      nav(from, { replace: true })
    } catch (e) {
      setError(getErrorMessage(e))
    }
  })

  return (
    <Box sx={{ minHeight: '100%', display: 'grid', gridTemplateColumns: { xs: '1fr', md: '1.1fr 1fr' } }}>
      <Box sx={{
        display: { xs: 'none', md: 'flex' }, flexDirection: 'column', justifyContent: 'space-between', p: 6, color: '#fff', position: 'relative', overflow: 'hidden',
        background: 'linear-gradient(145deg,#0B1B3F 0%,#1D4ED8 70%,#3B82F6 120%)',
        '&::after': { content: '""', position: 'absolute', width: 520, height: 520, right: -160, bottom: -160, borderRadius: '50%', background: 'rgba(255,255,255,.07)' },
        '&::before': { content: '""', position: 'absolute', width: 300, height: 300, right: 120, top: -120, borderRadius: '50%', background: 'rgba(255,255,255,.05)' },
      }}>
        <Stack direction="row" spacing={1.5} sx={{ alignItems: 'center' }}>
          <Box sx={{ width: 40, height: 40, borderRadius: '10px', display: 'grid', placeItems: 'center', bgcolor: 'rgba(255,255,255,.16)' }}><ApartmentIcon /></Box>
          <Typography variant="h6">Siteteskop</Typography>
        </Stack>
        <Box sx={{ position: 'relative', zIndex: 1 }}>
          <Typography variant="h3" sx={{ mb: 2, lineHeight: 1.15 }}>Site yönetimi,<br />artık çok daha sade.</Typography>
          <Typography sx={{ opacity: 0.8, mb: 4, maxWidth: 440 }}>Apartman ve sitelerinizi modern, hızlı ve güvenli bir panelden yönetin.</Typography>
          <Stack spacing={2}>
            {features.map((f) => (
              <Stack key={f.text} direction="row" spacing={1.5} sx={{ alignItems: 'center' }}>
                <Box sx={{ width: 36, height: 36, borderRadius: '10px', display: 'grid', placeItems: 'center', bgcolor: 'rgba(255,255,255,.14)' }}>{f.icon}</Box>
                <Typography sx={{ opacity: 0.92 }}>{f.text}</Typography>
              </Stack>
            ))}
          </Stack>
        </Box>
        <Typography variant="body2" sx={{ opacity: 0.55 }}>© Siteteskop</Typography>
      </Box>

      <Box sx={{ display: 'grid', placeItems: 'center', p: 3, bgcolor: 'background.default' }}>
        <Box component="form" noValidate onSubmit={onSubmit} sx={{ width: '100%', maxWidth: 400 }}>
          <Stack direction="row" spacing={1.5} sx={{ display: { md: 'none' }, alignItems: 'center', mb: 4 }}>
            <Box sx={{ width: 40, height: 40, borderRadius: '10px', display: 'grid', placeItems: 'center', bgcolor: 'primary.main', color: '#fff' }}><ApartmentIcon /></Box>
            <Typography variant="h6" component="p">Siteteskop</Typography>
          </Stack>
          <Typography variant="h4" component="h1" sx={{ mb: 0.5 }}>Hoş geldiniz</Typography>
          <Typography color="textSecondary" sx={{ mb: 3 }}>Hesabınızla giriş yapın.</Typography>
          {error && <Alert severity="error" sx={{ mb: 2 }} role="alert">{error}</Alert>}
          <Stack spacing={2.5}>
            <TextField
              label="E-posta" type="email" autoComplete="email" autoFocus size="medium"
              error={!!errors.email} helperText={errors.email?.message} {...register('email')}
            />
            <TextField
              label="Şifre" type={show ? 'text' : 'password'} autoComplete="current-password" size="medium"
              error={!!errors.password} helperText={errors.password?.message} {...register('password')}
              slotProps={{ input: { endAdornment: (
                <InputAdornment position="end">
                  <IconButton aria-label={show ? 'Şifreyi gizle' : 'Şifreyi göster'} onClick={() => setShow((s) => !s)} edge="end">
                    {show ? <VisibilityOff /> : <Visibility />}
                  </IconButton>
                </InputAdornment>
              ) } }}
            />
            <Button type="submit" variant="contained" size="large" disabled={isSubmitting} sx={{ minHeight: 48 }}>
              {isSubmitting ? 'Giriş yapılıyor…' : 'Giriş yap'}
            </Button>
          </Stack>
        </Box>
      </Box>
    </Box>
  )
}
