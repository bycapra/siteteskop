import type {} from '@mui/x-data-grid/themeAugmentation'
import { createTheme } from '@mui/material/styles'

export const NAVY = '#0B1B3F'
export const BORDER = '#E1E8F5'

/** Dolu durum çiplerinin yumuşak tonları: listede her satırda tekrar ettikleri için içerikle yarışmazlar. */
const chipTones = {
  primary: ['#E3ECFE', '#1D4ED8'],
  success: ['#DCFCE7', '#166534'],
  warning: ['#FEF3C7', '#92400E'],
  error: ['#FEE2E2', '#B91C1C'],
  info: ['#E0F2FE', '#075985'],
} as const

export const theme = createTheme({
  palette: {
    mode: 'light',
    primary: { main: '#2563EB', dark: '#1D4ED8', light: '#60A5FA', contrastText: '#fff' },
    secondary: { main: '#0891B2' },
    success: { main: '#15803D' },
    warning: { main: '#B45309' },
    error: { main: '#DC2626' },
    background: { default: '#F4F7FD', paper: '#FFFFFF' },
    text: { primary: '#0F1B3D', secondary: '#51607F' },
    divider: BORDER,
  },
  // sx içindeki sayısal borderRadius bu değerle çarpılır; sayfalarda '10px' gibi doğrudan piksel yazın.
  shape: { borderRadius: 12 },
  typography: {
    fontFamily: '"Inter Variable", system-ui, -apple-system, "Segoe UI", sans-serif',
    h1: { fontFamily: '"Plus Jakarta Sans Variable", "Inter Variable", sans-serif', fontWeight: 800 },
    h2: { fontFamily: '"Plus Jakarta Sans Variable", "Inter Variable", sans-serif', fontWeight: 800 },
    h3: { fontFamily: '"Plus Jakarta Sans Variable", "Inter Variable", sans-serif', fontWeight: 700 },
    h4: { fontFamily: '"Plus Jakarta Sans Variable", "Inter Variable", sans-serif', fontWeight: 700, letterSpacing: '-0.02em', fontSize: '1.75rem', lineHeight: 1.25, textWrap: 'balance', '@media (max-width:599.95px)': { fontSize: '1.5rem' } },
    h5: { fontFamily: '"Plus Jakarta Sans Variable", "Inter Variable", sans-serif', fontWeight: 700, letterSpacing: '-0.01em', fontSize: '1.375rem' },
    h6: { fontFamily: '"Plus Jakarta Sans Variable", "Inter Variable", sans-serif', fontWeight: 700, fontSize: '1.125rem', lineHeight: 1.45 },
    body1: { fontSize: '0.9375rem' },
    button: { textTransform: 'none', fontWeight: 600 },
  },
  components: {
    MuiButton: {
      defaultProps: { disableElevation: true },
      styleOverrides: {
        root: { borderRadius: 10, minHeight: 40, transition: 'background-color .2s, border-color .2s' },
      },
    },
    MuiIconButton: { styleOverrides: { root: { minWidth: 40, minHeight: 40 } } },
    MuiPaper: { styleOverrides: { root: { backgroundImage: 'none' } } },
    MuiCard: {
      defaultProps: { variant: 'outlined' },
      styleOverrides: { root: { borderColor: BORDER, boxShadow: '0 1px 2px rgba(15,27,61,.04)' } },
    },
    // Alt satıra geçen öğeler kenar boşluğu yüzünden içeri kaymasın.
    MuiStack: { defaultProps: { useFlexGap: true } },
    MuiTextField: { defaultProps: { size: 'small', fullWidth: true } },
    MuiOutlinedInput: { styleOverrides: { root: { backgroundColor: '#fff' } } },
    // Telefonda 16px altı yazı alanı iOS'ta sayfayı yakınlaştırır.
    MuiInputBase: { styleOverrides: { root: { '@media (max-width:899.95px)': { fontSize: '1rem' } } } },
    MuiFormControlLabel: { styleOverrides: { label: { whiteSpace: 'nowrap' } } },
    MuiToggleButton: { styleOverrides: { root: { textTransform: 'none', '&.Mui-selected, &.Mui-selected:hover': { backgroundColor: '#E3ECFE', color: '#1D4ED8' } } } },
    MuiTableCell: {
      styleOverrides: { root: { borderColor: BORDER, fontVariantNumeric: 'tabular-nums' }, head: { fontWeight: 700, backgroundColor: '#F1F5FD' } },
    },
    MuiDialog: { styleOverrides: { paper: { borderRadius: 16 } } },
    MuiChip: {
      styleOverrides: {
        root: {
          fontWeight: 600,
          variants: Object.entries(chipTones).map(([color, [bg, fg]]) => ({
            props: { variant: 'filled' as const, color: color as keyof typeof chipTones },
            style: {
              backgroundColor: bg, color: fg,
              '&.MuiChip-clickable:hover, &.MuiChip-clickable.Mui-focusVisible': { backgroundColor: bg, boxShadow: `inset 0 0 0 1px ${fg}` },
            },
          })),
        },
      },
    },
    MuiTooltip: { defaultProps: { arrow: true } },
    MuiDataGrid: {
      styleOverrides: {
        root: {
          border: `1px solid ${BORDER}`,
          borderRadius: 14,
          '--DataGrid-t-color-border-base': BORDER,
          fontVariantNumeric: 'tabular-nums',
          '& .MuiDataGrid-columnHeader, & .MuiDataGrid-columnHeaders .MuiDataGrid-filler': { backgroundColor: '#F1F5FD' },
          '& .MuiDataGrid-row:hover': { backgroundColor: '#F4F8FF' },
          // Odak halkası fareyle tıklamada görünmez, klavyede görünür.
          '& .MuiDataGrid-cell:focus:not(:focus-visible)': { outline: 'none' },
          // Dokunmatik ekranda sütun menüsü simgeleri dar başlıkları kesiyor.
          '@media (hover: none)': { '& .MuiDataGrid-menuIcon': { display: 'none' } },
        },
        columnHeaderTitle: { fontWeight: 700, color: '#0F1B3D' },
      },
    },
  },
})
