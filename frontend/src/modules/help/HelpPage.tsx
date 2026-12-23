import { useEffect, useMemo, useState } from 'react'
import { Link as RouterLink, useLocation, useNavigate, useParams, useSearchParams } from 'react-router-dom'
import { useQuery } from '@tanstack/react-query'
import {
  Alert, Box, Button, Card, CardActionArea, InputAdornment, List, ListItemButton, ListItemText, Stack, TextField, Typography,
} from '@mui/material'
import SearchIcon from '@mui/icons-material/Search'
import PrintIcon from '@mui/icons-material/PrintOutlined'
import DescriptionIcon from '@mui/icons-material/DescriptionOutlined'
import ArrowBackIcon from '@mui/icons-material/ArrowBack'
import ArrowForwardIcon from '@mui/icons-material/ArrowForward'
import MenuBookIcon from '@mui/icons-material/MenuBookOutlined'
import { useSite } from '../../shared/site/SiteContext'
import { PageHeader } from '../../shared/ui/PageHeader'
import { EmptyState } from '../../shared/ui/EmptyState'
import { useDebounced } from '../../shared/ui/useDebounced'
import { DOCX_URL, canSee, chapters, search, type ManualChapter } from './manual'
import { ManualContent } from './ManualContent'

const ALL = 'tumu'

/** Word dosyası yayında mı? (Geliştirmede üretilmemiş olabilir; SPA yedeği HTML döner.) */
function useDocxAvailable() {
  return useQuery({
    queryKey: ['help', 'docx'],
    queryFn: async () => {
      const res = await fetch(DOCX_URL, { method: 'HEAD' })
      return res.ok && !(res.headers.get('content-type') ?? '').includes('text/html')
    },
    staleTime: Infinity,
    retry: false,
  })
}

function ChapterNav({ list, active, onPick }: { list: ManualChapter[]; active?: string; onPick: () => void }) {
  return (
    <List dense disablePadding>
      <ListItemButton component={RouterLink} to="/yardim" selected={!active} onClick={onPick} sx={{ borderRadius: '10px' }}>
        <ListItemText primary="Giriş" slotProps={{ primary: { sx: { fontWeight: 600 } } }} />
      </ListItemButton>
      {list.map((c) => (
        <ListItemButton key={c.slug} component={RouterLink} to={`/yardim/${c.slug}`} selected={active === c.slug} onClick={onPick} sx={{ borderRadius: '10px' }}>
          <ListItemText primary={`${c.number ? `${c.number}. ` : ''}${c.title}`} slotProps={{ primary: { sx: { fontWeight: 600 } } }} />
        </ListItemButton>
      ))}
    </List>
  )
}

export function HelpPage() {
  const site = useSite()
  const { slug } = useParams()
  const nav = useNavigate()
  const { hash } = useLocation()
  const [params, setParams] = useSearchParams()
  const [query, setQuery] = useState('')
  const debounced = useDebounced(query, 200)
  const docx = useDocxAvailable()
  const [printDate] = useState(() => new Date().toLocaleDateString('tr-TR', { day: '2-digit', month: 'long', year: 'numeric' }))

  const visible = useMemo(() => chapters.filter((c) => canSee(c, site)), [site])
  const chapter = slug && slug !== ALL ? visible.find((c) => c.slug === slug) : undefined
  const hits = useMemo(() => search(visible, debounced), [visible, debounced])
  const printAll = slug === ALL

  // Başlık bağlantısıyla (#…) gelindiyse o başlığa kaydır; yoksa sayfanın başına dön.
  useEffect(() => {
    if (!hash) { window.scrollTo({ top: 0 }); return }
    const el = document.getElementById(decodeURIComponent(hash.slice(1)))
    el?.scrollIntoView({ block: 'start' })
  }, [slug, hash])

  // "Tüm kılavuzu PDF olarak kaydet": tüm bölümler çizildikten sonra yazdırma penceresini aç.
  useEffect(() => {
    if (!printAll || params.get('yazdir') !== '1') return
    const t = setTimeout(() => { window.print(); setParams({}, { replace: true }) }, 300)
    return () => clearTimeout(t)
  }, [printAll, params, setParams])

  const index = chapter ? visible.indexOf(chapter) : -1
  const prev = index > 0 ? visible[index - 1] : undefined
  const next = index >= 0 && index < visible.length - 1 ? visible[index + 1] : undefined

  const actions = (
    <>
      <Button startIcon={<PrintIcon />} onClick={() => nav(`/yardim/${ALL}?yazdir=1`)}>PDF olarak kaydet</Button>
      {docx.data && <Button variant="outlined" startIcon={<DescriptionIcon />} href={DOCX_URL} download>Word olarak indir</Button>}
    </>
  )

  return (
    <>
      <Box className="no-print">
        <PageHeader title="Kullanım Kılavuzu" subtitle="Siteteskop'u adım adım kullanmak için rehber" actions={actions} />
      </Box>

      <Box sx={{ display: 'grid', gap: 3, gridTemplateColumns: { xs: '1fr', md: '260px 1fr' }, alignItems: 'start' }}>
        <Card className="no-print" sx={{ p: 1.5, position: { md: 'sticky' }, top: { md: 88 } }}>
          <TextField fullWidth size="small" placeholder="Kılavuzda ara…" value={query} onChange={(e) => setQuery(e.target.value)} sx={{ mb: 1 }}
            slotProps={{ input: { startAdornment: <InputAdornment position="start"><SearchIcon /></InputAdornment> }, htmlInput: { 'aria-label': 'Kılavuzda ara' } }} />
          <ChapterNav list={visible} active={printAll ? undefined : slug} onPick={() => setQuery('')} />
        </Card>

        <Card sx={{ p: { xs: 2.5, sm: 4 }, minWidth: 0, '@media print': { p: 0, border: 0, boxShadow: 'none' } }}>
          {debounced.trim().length >= 2 ? (
            <>
              <Typography variant="h5" sx={{ mb: 2 }}>“{debounced.trim()}” için sonuçlar</Typography>
              {hits.length === 0 ? <Typography color="textSecondary">Sonuç bulunamadı. Farklı bir kelime deneyin.</Typography> : (
                <List disablePadding>
                  {hits.map((h) => (
                    <ListItemButton key={`${h.chapter.slug}#${h.section.id}`} component={RouterLink}
                      to={`/yardim/${h.chapter.slug}${h.section.level > 1 ? `#${h.section.id}` : ''}`} onClick={() => setQuery('')}
                      sx={{ borderRadius: '10px', alignItems: 'flex-start' }}>
                      <ListItemText primary={`${h.chapter.title} › ${h.section.title}`} secondary={h.snippet}
                        slotProps={{ primary: { sx: { fontWeight: 600 } } }} />
                    </ListItemButton>
                  ))}
                </List>
              )}
            </>
          ) : printAll ? (
            <>
              <Alert className="no-print" severity="info" sx={{ mb: 3 }}
                action={<Button color="inherit" size="small" startIcon={<PrintIcon />} onClick={() => window.print()}>Yazdır</Button>}>
                Rolünüzün görebildiği tüm bölümler aşağıda. Yazdırma penceresinde hedef olarak “PDF olarak kaydet”i seçin.
              </Alert>
              <Typography variant="h3" sx={{ mb: 1 }}>Siteteskop Kullanım Kılavuzu</Typography>
              <Typography color="textSecondary" sx={{ mb: 4 }}>{printDate}</Typography>
              {visible.map((c) => (
                <Box key={c.slug} className="print-break" sx={{ mb: 6 }}><ManualContent markdown={c.body} /></Box>
              ))}
            </>
          ) : chapter ? (
            <>
              <ManualContent markdown={chapter.body} />
              <Stack className="no-print" direction="row" sx={{ justifyContent: 'space-between', mt: 5, pt: 2, borderTop: 1, borderColor: 'divider', gap: 1 }}>
                {prev ? <Button component={RouterLink} to={`/yardim/${prev.slug}`} startIcon={<ArrowBackIcon />}>{prev.title}</Button> : <span />}
                {next && <Button component={RouterLink} to={`/yardim/${next.slug}`} endIcon={<ArrowForwardIcon />}>{next.title}</Button>}
              </Stack>
            </>
          ) : slug ? (
            <EmptyState icon={<MenuBookIcon />} title="Bölüm bulunamadı" text="Bu bölüm yok ya da rolünüz için gösterilmiyor."
              action={<Button component={RouterLink} to="/yardim">Kılavuz girişine dön</Button>} />
          ) : (
            <>
              <Typography variant="h4" sx={{ mb: 1 }}>Hoş geldiniz</Typography>
              <Typography color="textSecondary" sx={{ mb: 3, maxWidth: 720 }}>
                Bu kılavuz, rolünüzle kullanabileceğiniz sayfaları anlatır. Bir bölüm seçin ya da soldaki kutuda arayın.
                Uygulamada sayfa başlıklarının yanındaki <b>?</b> simgesi, o sayfanın yardım bölümünü doğrudan açar.
              </Typography>
              <Box sx={{ display: 'grid', gap: 2, gridTemplateColumns: { xs: '1fr', sm: '1fr 1fr' } }}>
                {visible.map((c) => (
                  <Card key={c.slug} variant="outlined">
                    <CardActionArea component={RouterLink} to={`/yardim/${c.slug}`} sx={{ p: 2, height: '100%' }}>
                      <Typography sx={{ fontWeight: 700 }}>{c.number ? `${c.number}. ` : ''}{c.title}</Typography>
                      <Typography variant="body2" color="textSecondary">
                        {c.sections.filter((s) => s.level === 2).slice(0, 4).map((s) => s.title).join(' · ')}
                      </Typography>
                    </CardActionArea>
                  </Card>
                ))}
              </Box>
              <Alert severity="info" sx={{ mt: 3 }}>
                <b>Önemli ilke:</b> Tahakkuk, tahsilat, gider ve gelir kayıtları kaydedildikten sonra değiştirilemez ve silinemez.
                Hatalı kayıt, gerekçe yazılarak <b>iptal</b> edilir; iptal, asıl kaydın tersini yazan ayrı bir kayıttır.
              </Alert>
            </>
          )}
        </Card>
      </Box>
    </>
  )
}
