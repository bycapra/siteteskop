import type { ReactNode } from 'react'
import { Link as RouterLink } from 'react-router-dom'
import Markdown, { type Components } from 'react-markdown'
import remarkGfm from 'remark-gfm'
import { Box, Link } from '@mui/material'
import { headingId, manualHref } from './manual'

/** React düğümünden düz metin (başlık kimliği için). */
function textOf(node: ReactNode): string {
  if (node == null || typeof node === 'boolean') return ''
  if (typeof node === 'string' || typeof node === 'number') return String(node)
  if (Array.isArray(node)) return node.map(textOf).join('')
  if (typeof node === 'object' && 'props' in node) return textOf((node.props as { children?: ReactNode }).children)
  return ''
}

const heading = (Tag: 'h1' | 'h2' | 'h3' | 'h4') =>
  function Heading({ children }: { children?: ReactNode }) {
    return <Tag id={headingId(textOf(children))}>{children}</Tag>
  }

const components: Components = {
  h1: heading('h1'),
  h2: heading('h2'),
  h3: heading('h3'),
  h4: heading('h4'),
  a: ({ href = '', children }) => {
    const { to, external } = manualHref(href)
    if (external) return <Link href={to} target="_blank" rel="noopener noreferrer">{children}</Link>
    if (to.startsWith('#')) return <Link href={to}>{children}</Link>
    return <Link component={RouterLink} to={to}>{children}</Link>
  },
  table: ({ children }) => <Box className="table-wrap"><table>{children}</table></Box>,
}

/** Kılavuz Markdown'ını uygulama görünümüyle gösterir. */
export function ManualContent({ markdown }: { markdown: string }) {
  return (
    <Box className="manual" sx={{
      color: 'text.primary', lineHeight: 1.7, fontSize: 15.5, maxWidth: 860,
      '& h1': { typography: 'h4', mt: 0, mb: 2 },
      '& h2': { typography: 'h5', mt: 4, mb: 1.5, pb: 0.75, borderBottom: 1, borderColor: 'divider' },
      '& h3': { typography: 'h6', mt: 3, mb: 1 },
      '& h1, & h2, & h3, & h4': { scrollMarginTop: '96px' },
      '& p': { my: 1.25 },
      '& ul, & ol': { pl: 3, my: 1 },
      '& li': { my: 0.5 },
      '& code': { fontFamily: 'monospace', fontSize: '0.9em', bgcolor: '#EEF2FA', px: 0.6, py: 0.1, borderRadius: 1 },
      '& blockquote': {
        m: 0, my: 2, px: 2, py: 1, borderLeft: 4, borderColor: 'primary.main', bgcolor: '#F4F8FF', borderRadius: 1,
        '& p': { my: 0.5 },
      },
      '& .table-wrap': { overflowX: 'auto', my: 2, border: 1, borderColor: 'divider', borderRadius: 2 },
      '& table': { borderCollapse: 'collapse', width: '100%', fontSize: 14 },
      '& th, & td': { borderBottom: 1, borderColor: 'divider', px: 1.5, py: 1, textAlign: 'left', verticalAlign: 'top' },
      '& th': { bgcolor: '#F4F7FD', fontWeight: 700 },
      '& tr:last-of-type td': { borderBottom: 0 },
      '& hr': { border: 0, borderTop: 1, borderColor: 'divider', my: 3 },
    }}>
      <Markdown remarkPlugins={[remarkGfm]} components={components}>{markdown}</Markdown>
    </Box>
  )
}
