import { useState } from 'react'
import { Alert, Button, CircularProgress, Menu, MenuItem, Snackbar } from '@mui/material'
import DownloadIcon from '@mui/icons-material/FileDownloadOutlined'
import { downloadFile } from '../../shared/api/download'
import { getErrorMessage } from '../../shared/api/errors'
import type { Assembly } from '../../shared/api/types'
import { assembliesUrl } from './queries'

/** Toplantı belgeleri (PDF). Çağrı yapılmadan belge yoktur; tutanak toplantı başlayınca gelir. */
export function DocumentsButton({ assembly }: { assembly: Assembly }) {
  const [anchor, setAnchor] = useState<HTMLElement | null>(null)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const started = assembly.status === 'Open' || assembly.status === 'Completed'

  const download = async (path: string, round?: string) => {
    setAnchor(null)
    setBusy(true)
    try {
      await downloadFile(`${assembliesUrl}/${assembly.id}/documents/${path}`, { round })
    } catch (err) {
      setError(getErrorMessage(err))
    } finally {
      setBusy(false)
    }
  }

  return (
    <>
      <Button variant="outlined" disabled={busy} onClick={(e) => setAnchor(e.currentTarget)}
        startIcon={busy ? <CircularProgress size={16} color="inherit" /> : <DownloadIcon />}>Belgeler</Button>
      <Menu anchorEl={anchor} open={!!anchor} onClose={() => setAnchor(null)}>
        <MenuItem onClick={() => download('call')}>Çağrı ve tebliğ listesi</MenuItem>
        <MenuItem onClick={() => download('attendance', '1')}>Hazirun cetveli{assembly.round === 2 && ' (ilk toplantı)'}</MenuItem>
        {assembly.round === 2 && <MenuItem onClick={() => download('attendance', '2')}>Hazirun cetveli (ikinci toplantı)</MenuItem>}
        {started && <MenuItem onClick={() => download('minutes')}>Karar tutanağı</MenuItem>}
      </Menu>
      <Snackbar open={!!error} autoHideDuration={6000} onClose={() => setError(null)}>
        <Alert severity="error" onClose={() => setError(null)}>{error}</Alert>
      </Snackbar>
    </>
  )
}
