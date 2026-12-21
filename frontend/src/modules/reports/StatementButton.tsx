import { useState } from 'react'
import { Alert, Button, CircularProgress, Menu, MenuItem, Snackbar } from '@mui/material'
import DownloadIcon from '@mui/icons-material/FileDownloadOutlined'
import { downloadFile, todayIso, yearStartIso } from '../../shared/api/download'
import { getErrorMessage } from '../../shared/api/errors'

interface Props {
  /** `/api/reports/unit-statement/{id}` (finans) ya da `/api/reports/my-statement/{id}` (sakin). */
  url: string
  size?: 'small' | 'medium'
}

/** "Ekstre indir": bu yılın başından bugüne ekstre, PDF ya da Excel. */
export function StatementButton({ url, size = 'medium' }: Props) {
  const [anchor, setAnchor] = useState<HTMLElement | null>(null)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)

  const download = async (format: 'pdf' | 'xlsx') => {
    setAnchor(null)
    setBusy(true)
    try {
      await downloadFile(url, { from: yearStartIso(), to: todayIso(), format })
    } catch (err) {
      setError(getErrorMessage(err))
    } finally {
      setBusy(false)
    }
  }

  return (
    <>
      <Button variant="outlined" size={size} disabled={busy} onClick={(e) => setAnchor(e.currentTarget)}
        startIcon={busy ? <CircularProgress size={16} color="inherit" /> : <DownloadIcon />}>
        Ekstre indir
      </Button>
      <Menu anchorEl={anchor} open={!!anchor} onClose={() => setAnchor(null)}>
        <MenuItem onClick={() => download('pdf')}>PDF (bu yıl)</MenuItem>
        <MenuItem onClick={() => download('xlsx')}>Excel (bu yıl)</MenuItem>
      </Menu>
      <Snackbar open={!!error} autoHideDuration={6000} onClose={() => setError(null)}>
        <Alert severity="error" onClose={() => setError(null)}>{error}</Alert>
      </Snackbar>
    </>
  )
}
