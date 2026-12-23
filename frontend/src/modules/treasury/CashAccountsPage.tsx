import { useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { Alert, Box, Button, Card, Chip, Divider, IconButton, Skeleton, Stack, Tooltip, Typography } from '@mui/material'
import AddIcon from '@mui/icons-material/Add'
import EditIcon from '@mui/icons-material/EditOutlined'
import DeleteIcon from '@mui/icons-material/DeleteOutlined'
import WalletIcon from '@mui/icons-material/AccountBalanceWalletOutlined'
import BankIcon from '@mui/icons-material/AccountBalanceOutlined'
import ListIcon from '@mui/icons-material/ReceiptLongOutlined'
import { api } from '../../shared/api/client'
import { getErrorMessage } from '../../shared/api/errors'
import type { CashAccount } from '../../shared/api/types'
import { useSite } from '../../shared/site/SiteContext'
import { PageHeader } from '../../shared/ui/PageHeader'
import { ConfirmDialog } from '../../shared/ui/ConfirmDialog'
import { cashAccountTypeLabels, fmtIban, fmtMoney } from '../../shared/i18n/tr'
import { CashAccountFormDialog } from './CashAccountFormDialog'
import { useCashAccounts } from './queries'

function Row({ label, value }: { label: string; value: number }) {
  return (
    <Stack direction="row" sx={{ justifyContent: 'space-between' }}>
      <Typography variant="body2" color="textSecondary">{label}</Typography>
      <Typography variant="body2">{fmtMoney(value)}</Typography>
    </Stack>
  )
}

function AccountCard({ a, onEdit, onDelete, onEntries }: { a: CashAccount; onEdit: () => void; onDelete: () => void; onEntries: () => void }) {
  return (
    <Card sx={{ p: 2.5, display: 'flex', flexDirection: 'column', gap: 1.5, opacity: a.isActive ? 1 : 0.65 }}>
      <Stack direction="row" spacing={1.5} sx={{ alignItems: 'center' }}>
        <Box sx={{ width: 44, height: 44, borderRadius: '14px', display: 'grid', placeItems: 'center', flexShrink: 0, color: 'primary.main', bgcolor: '#E8F0FE' }}>
          {a.type === 'Bank' ? <BankIcon /> : <WalletIcon />}
        </Box>
        <Box sx={{ minWidth: 0, flex: 1 }}>
          <Stack direction="row" spacing={1} sx={{ alignItems: 'center' }}>
            <Typography sx={{ fontWeight: 700 }} noWrap>{a.name}</Typography>
            {a.isDefault && <Chip size="small" color="primary" label="Varsayılan" />}
            {!a.isActive && <Chip size="small" variant="outlined" label="Pasif" />}
          </Stack>
          <Typography variant="caption" color="textSecondary" noWrap component="p">
            {a.type === 'Bank' ? [a.bankName, fmtIban(a.iban)].filter((x) => x && x !== '—').join(' · ') || 'Banka' : cashAccountTypeLabels[a.type]}
          </Typography>
        </Box>
        <Tooltip title="Düzenle"><IconButton size="small" aria-label={`${a.name} düzenle`} onClick={onEdit}><EditIcon fontSize="small" /></IconButton></Tooltip>
        {!a.isDefault && <Tooltip title="Sil"><IconButton size="small" aria-label={`${a.name} sil`} onClick={onDelete}><DeleteIcon fontSize="small" /></IconButton></Tooltip>}
      </Stack>
      <Typography variant="h5" sx={{ color: a.balance < 0 ? 'error.main' : 'text.primary' }}>{fmtMoney(a.balance)}</Typography>
      <Divider />
      <Row label="Tahsilatlar" value={a.paymentsTotal} />
      <Row label="Diğer gelirler" value={a.incomeTotal} />
      <Row label="Giderler" value={a.expenseTotal ? -a.expenseTotal : 0} />
      <Button size="small" startIcon={<ListIcon />} onClick={onEntries} sx={{ alignSelf: 'flex-start' }}>Gelir & gider kayıtları</Button>
    </Card>
  )
}

/** Kasa ve banka hesapları: bakiye = tahsilatlar + diğer gelirler - giderler. */
export function CashAccountsPage() {
  const { activeSite } = useSite()
  const qc = useQueryClient()
  const nav = useNavigate()
  const accounts = useCashAccounts()
  const [editing, setEditing] = useState<CashAccount | null>(null)
  const [formOpen, setFormOpen] = useState(false)
  const [deleting, setDeleting] = useState<CashAccount | null>(null)

  const remove = useMutation({
    mutationFn: async (id: string) => api.delete(`/api/cash-accounts/${id}`),
    onSuccess: () => { void qc.invalidateQueries({ queryKey: ['cash'] }); setDeleting(null) },
  })

  const total = (accounts.data ?? []).reduce((s, a) => s + a.balance, 0)

  return (
    <>
      <PageHeader help="07-kasa-banka-gelir-gider#kasa--banka" title="Kasa & Banka" subtitle={accounts.data ? `${activeSite?.name ?? ''} · toplam ${fmtMoney(total)}` : activeSite?.name}
        actions={<Button variant="contained" startIcon={<AddIcon />} onClick={() => { setEditing(null); setFormOpen(true) }}>Yeni hesap</Button>} />

      {accounts.isError && <Alert severity="error" sx={{ mb: 2 }}>{getErrorMessage(accounts.error)}</Alert>}
      <Box sx={{ display: 'grid', gap: 2, gridTemplateColumns: { xs: '1fr', sm: '1fr 1fr', lg: 'repeat(3, 1fr)' } }}>
        {accounts.isLoading && [0, 1, 2].map((i) => <Skeleton key={i} variant="rounded" height={260} />)}
        {accounts.data?.map((a) => (
          <AccountCard key={a.id} a={a} onEdit={() => { setEditing(a); setFormOpen(true) }} onDelete={() => setDeleting(a)}
            onEntries={() => nav(`/gelir-gider?hesap=${a.id}`)} />
        ))}
      </Box>
      <Alert severity="info" sx={{ mt: 3 }}>
        Bakiyeler sıfırdan başlar. Hareketi olan hesap silinemez, pasife alınabilir. Tahsilatlar seçilen hesaba, hesap seçilmezse varsayılan hesaba girer.
      </Alert>

      <CashAccountFormDialog open={formOpen} account={editing} onClose={() => setFormOpen(false)} />
      <ConfirmDialog open={!!deleting} title="Hesabı sil" loading={remove.isPending}
        text={remove.isError ? getErrorMessage(remove.error) : `“${deleting?.name}” hesabı silinsin mi?`}
        onClose={() => { setDeleting(null); remove.reset() }} onConfirm={() => deleting && remove.mutate(deleting.id)} />
    </>
  )
}
