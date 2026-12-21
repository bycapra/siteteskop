import { useState, type ReactNode } from 'react'
import { Alert, Box, Button, Card, CircularProgress, Stack, Typography } from '@mui/material'
import PdfIcon from '@mui/icons-material/PictureAsPdfOutlined'
import ExcelIcon from '@mui/icons-material/TableChartOutlined'
import { downloadFile } from '../../shared/api/download'
import { getErrorMessage } from '../../shared/api/errors'

type Format = 'pdf' | 'xlsx'

interface Props {
  title: string
  description: string
  url: string
  params: Record<string, string | undefined>
  /** Raporu indirmeye engel olan durum (ör. bölüm seçilmedi). */
  disabledReason?: string
  /** Kartın içinde düğmelerin üstünde gösterilecek ek alanlar. */
  children?: ReactNode
}

/** Bir rapor: ad, açıklama, PDF ve Excel indirme düğmeleri. */
export function ReportCard({ title, description, url, params, disabledReason, children }: Props) {
  const [busy, setBusy] = useState<Format | null>(null)
  const [error, setError] = useState<string | null>(null)

  const download = async (format: Format) => {
    setBusy(format)
    setError(null)
    try {
      await downloadFile(url, { ...params, format })
    } catch (err) {
      setError(getErrorMessage(err))
    } finally {
      setBusy(null)
    }
  }

  const button = (format: Format, label: string, icon: ReactNode) => (
    <Button variant={format === 'pdf' ? 'contained' : 'outlined'} disabled={!!disabledReason || busy !== null}
      startIcon={busy === format ? <CircularProgress size={16} color="inherit" /> : icon} onClick={() => download(format)}>
      {label}
    </Button>
  )

  return (
    <Card sx={{ p: 3, display: 'flex', flexDirection: 'column', gap: 2 }}>
      <Box>
        <Typography variant="h6">{title}</Typography>
        <Typography variant="body2" color="text.secondary">{description}</Typography>
      </Box>
      {children}
      <Box sx={{ flexGrow: 1 }} />
      {error && <Alert severity="error" onClose={() => setError(null)}>{error}</Alert>}
      {disabledReason && <Typography variant="body2" color="text.secondary">{disabledReason}</Typography>}
      <Stack direction="row" spacing={1}>
        {button('pdf', 'PDF indir', <PdfIcon />)}
        {button('xlsx', 'Excel indir', <ExcelIcon />)}
      </Stack>
    </Card>
  )
}
