import type { ReactNode } from 'react'
import { Box } from '@mui/material'

/**
 * Liste sayfalarının filtre çubuğu. Masaüstünde alanlar yan yana dizilir ve sığmazsa alt satıra geçer; telefonda iki sütun olur.
 * Arama alanına `className="search"` verilir: daha geniştir, telefonda tam satır kaplar.
 */
export function FilterBar({ children }: { children: ReactNode }) {
  return (
    <Box sx={{
      display: { xs: 'grid', md: 'flex' }, gridTemplateColumns: '1fr 1fr', flexWrap: 'wrap', gap: { xs: 1.5, md: 2 }, mb: 2, alignItems: 'center',
      '& > .MuiTextField-root': { minWidth: 0, flex: { md: '1 1 150px' }, maxWidth: { md: 220 } },
      '& > .MuiTextField-root.search': { flex: { md: '2 1 260px' }, maxWidth: { md: 360 } },
      '& > .search, & > .MuiFormControlLabel-root, & > .MuiButton-root': { gridColumn: '1 / -1' },
      '& > .MuiButton-root': { justifySelf: 'start' },
    }}>
      {children}
    </Box>
  )
}
