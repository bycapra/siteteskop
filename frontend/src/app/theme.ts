import type {} from '@mui/x-data-grid/themeAugmentation'
import { createTheme, alpha } from '@mui/material/styles'

export const NAVY = '#0B1B3F'
export const BORDER = '#E1E8F5'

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
  shape: { borderRadius: 12 },
  typography: {
    fontFamily: '"Inter Variable", system-ui, -apple-system, "Segoe UI", sans-serif',
    h1: { fontFamily: '"Plus Jakarta Sans Variable", "Inter Variable", sans-serif', fontWeight: 800 },
    h2: { fontFamily: '"Plus Jakarta Sans Variable", "Inter Variable", sans-serif', fontWeight: 800 },
    h3: { fontFamily: '"Plus Jakarta Sans Variable", "Inter Variable", sans-serif', fontWeight: 700 },
    h4: { fontFamily: '"Plus Jakarta Sans Variable", "Inter Variable", sans-serif', fontWeight: 700, letterSpacing: '-0.02em' },
    h5: { fontFamily: '"Plus Jakarta Sans Variable", "Inter Variable", sans-serif', fontWeight: 700, letterSpacing: '-0.01em' },
    h6: { fontFamily: '"Plus Jakarta Sans Variable", "Inter Variable", sans-serif', fontWeight: 700 },
    button: { textTransform: 'none', fontWeight: 600 },
  },
  components: {
    MuiButton: {
      defaultProps: { disableElevation: true },
      styleOverrides: {
        root: { borderRadius: 10, minHeight: 40, transition: 'background-color .2s, box-shadow .2s, transform .1s' },
        contained: { '&:hover': { boxShadow: `0 6px 16px ${alpha('#2563EB', 0.3)}` } },
      },
    },
    MuiIconButton: { styleOverrides: { root: { minWidth: 40, minHeight: 40 } } },
    MuiPaper: { styleOverrides: { root: { backgroundImage: 'none' } } },
    MuiCard: {
      defaultProps: { variant: 'outlined' },
      styleOverrides: { root: { borderColor: BORDER, boxShadow: '0 1px 2px rgba(15,27,61,.04)' } },
    },
    MuiTextField: { defaultProps: { size: 'small', fullWidth: true } },
    MuiOutlinedInput: { styleOverrides: { root: { backgroundColor: '#fff' } } },
    MuiDialog: { styleOverrides: { paper: { borderRadius: 16 } } },
    MuiChip: { styleOverrides: { root: { fontWeight: 600 } } },
    MuiTooltip: { defaultProps: { arrow: true } },
    MuiDataGrid: {
      styleOverrides: {
        root: {
          border: `1px solid ${BORDER}`,
          borderRadius: 14,
          '--DataGrid-t-header-background-base': '#F1F5FD',
        },
        columnHeaderTitle: { fontWeight: 700, color: '#0F1B3D' },
      },
    },
  },
})
