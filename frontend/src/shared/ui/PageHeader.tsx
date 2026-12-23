import { useEffect, type ReactNode } from 'react'
import { Link as RouterLink } from 'react-router-dom'
import { Box, IconButton, Stack, Tooltip, Typography } from '@mui/material'
import HelpIcon from '@mui/icons-material/HelpOutlineOutlined'

interface Props {
  title: string
  subtitle?: string
  actions?: ReactNode
  /** Kullanım kılavuzunda bu sayfanın bölümü, ör. "05-aidat-ve-tahakkuk" veya "07-kasa-banka-gelir-gider#gelir--gider". */
  help?: string
}

export function PageHeader({ title, subtitle, actions, help }: Props) {
  // Tarayıcı sekmesi ve geçmişi açık sayfanın adını gösterir.
  useEffect(() => {
    const previous = document.title
    document.title = `${title} · Siteteskop`
    return () => { document.title = previous }
  }, [title])

  return (
    <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2} sx={{ mb: 3, alignItems: { sm: 'center' }, justifyContent: 'space-between' }}>
      <Box>
        <Stack direction="row" spacing={0.5} sx={{ alignItems: 'center' }}>
          <Typography variant="h4" component="h1">{title}</Typography>
          {help && (
            <Tooltip title="Bu sayfanın kullanım kılavuzu">
              <IconButton component={RouterLink} to={`/yardim/${help}`} aria-label={`${title} yardım`} size="small" sx={{ color: 'text.secondary' }}>
                <HelpIcon fontSize="small" />
              </IconButton>
            </Tooltip>
          )}
        </Stack>
        {subtitle && <Typography color="textSecondary" sx={{ mt: 0.5 }}>{subtitle}</Typography>}
      </Box>
      {actions && <Stack direction="row" spacing={1.5} sx={{ flexWrap: 'wrap', gap: 1 }}>{actions}</Stack>}
    </Stack>
  )
}
