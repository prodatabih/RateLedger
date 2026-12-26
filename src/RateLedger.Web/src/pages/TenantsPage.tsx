import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { ApiError, apiFetch, CurrentUser, Jurisdiction, TenantItem } from '../lib/api';
import { formatDate } from '../lib/format';
import { hasAnyPermission, hasPermission, P } from '../lib/permissions';
import {
  Badge,
  Button,
  Card,
  CardHeader,
  Checkbox,
  ConfirmDialog,
  EmptyState,
  ErrorNotice,
  Field,
  Input,
  Modal,
  Notice,
  Select,
  Spinner,
  Table,
  Td,
  Textarea,
  Th,
  Toolbar,
  Tr,
} from '../components/ui';

export function TenantsPage({ user }: { user: CurrentUser }) {
  const qc = useQueryClient();
  const canWrite = hasAnyPermission(user.permissions, [P.TenantsAssignedWrite, P.TenantsAllWrite]);
  const canDelete = hasPermission(user.permissions, P.TenantsAllWrite);

  const [search, setSearch] = useState('');
  const [modalOpen, setModalOpen] = useState(false);
  const [editing, setEditing] = useState<TenantItem | null>(null);
  const [deleteTarget, setDeleteTarget] = useState<TenantItem | null>(null);
  const [notice, setNotice] = useState<{ tone: 'good' | 'bad'; text: string } | null>(null);
  const [modalError, setModalError] = useState<string | null>(null);

  const [code, setCode] = useState('');
  const [name, setName] = useState('');
  const [jib, setJib] = useState('');
  const [jurisdiction, setJurisdiction] = useState<Jurisdiction>('FBiH');
  const [currency, setCurrency] = useState('BAM');
  const [address, setAddress] = useState('');
  const [city, setCity] = useState('');
  const [isActive, setIsActive] = useState(true);
  const [internalNotes, setInternalNotes] = useState('');

  const query = useQuery<TenantItem[]>({
    queryKey: ['tenants', search],
    queryFn: () => apiFetch<TenantItem[]>(`/api/v1/tenants${search.trim() ? `?search=${encodeURIComponent(search.trim())}` : ''}`),
  });

  const openCreate = () => {
    setEditing(null);
    setModalError(null);
    setCode('');
    setName('');
    setJib('');
    setJurisdiction('FBiH');
    setCurrency('BAM');
    setAddress('');
    setCity('');
    setIsActive(true);
    setInternalNotes('');
    setModalOpen(true);
  };

  const openEdit = (t: TenantItem) => {
    setEditing(t);
    setModalError(null);
    setCode(t.code);
    setName(t.name);
    setJib(t.taxIdJib);
    setJurisdiction(t.jurisdiction);
    setCurrency(t.currency);
    setAddress(t.address ?? '');
    setCity(t.city ?? '');
    setIsActive(t.isActive);
    setInternalNotes(t.internalNotes ?? '');
    setModalOpen(true);
  };

  const saveMutation = useMutation({
    mutationFn: () => {
      if (editing) {
        return apiFetch(`/api/v1/tenants/${editing.id}`, {
          method: 'PUT',
          body: JSON.stringify({ name, jurisdiction, currency, address: address || null, city: city || null, isActive, internalNotes: internalNotes || null }),
        });
      }
      return apiFetch('/api/v1/tenants', {
        method: 'POST',
        body: JSON.stringify({ code, name, taxIdJib: jib, jurisdiction, currency, address: address || null, city: city || null, internalNotes: internalNotes || null }),
      });
    },
    onSuccess: () => {
      setModalOpen(false);
      setNotice({ tone: 'good', text: editing ? 'Podaci o firmi su ažurirani.' : 'Firma je uspješno dodata.' });
      qc.invalidateQueries({ queryKey: ['tenants'] });
    },
    onError: (err) => setModalError(err instanceof ApiError ? err.message : 'Snimanje nije uspjelo.'),
  });

  const deleteMutation = useMutation({
    mutationFn: (id: string) => apiFetch(`/api/v1/tenants/${id}`, { method: 'DELETE' }),
    onSuccess: () => {
      setDeleteTarget(null);
      setNotice({ tone: 'good', text: 'Firma je trajno obrisana.' });
      qc.invalidateQueries({ queryKey: ['tenants'] });
    },
    onError: (err) => setNotice({ tone: 'bad', text: err instanceof ApiError ? err.message : 'Brisanje nije uspjelo.' }),
  });

  return (
    <div className="flex flex-col gap-4">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div>
          <h1 className="text-xl font-semibold text-ink">Firme</h1>
          <p className="text-sm text-ink-soft">
            Registar firmi za koje vodite kamatne listove i kreditne planove (izolacija putem PostgreSQL RLS-a).
          </p>
        </div>
        {canWrite && (
          <Button variant="primary" onClick={openCreate}>Nova firma</Button>
        )}
      </div>

      {notice && <Notice tone={notice.tone}>{notice.text}</Notice>}

      <Card>
        <CardHeader title="Lista firmi" />
        <Toolbar>
          <Field label="Pretraga" className="w-64">
            <Input value={search} onChange={(e) => setSearch(e.target.value)} placeholder="Naziv, šifra ili JIB…" />
          </Field>
        </Toolbar>

        {query.isLoading ? (
          <Spinner />
        ) : query.isError ? (
          <div className="p-4"><ErrorNotice error={query.error} onRetry={() => query.refetch()} /></div>
        ) : !query.data || query.data.length === 0 ? (
          <EmptyState
            title="Nema pronađenih firmi"
            description="Dodajte firmu da biste mogli kreirati kamatne listove i kreditne planove."
            action={canWrite ? <Button variant="primary" onClick={openCreate}>Dodaj firmu</Button> : undefined}
          />
        ) : (
          <Table>
            <thead>
              <tr>
                <Th>Šifra</Th>
                <Th>Naziv firme</Th>
                <Th>JIB</Th>
                <Th>Entitet</Th>
                <Th>Valuta</Th>
                <Th>Status</Th>
                <Th>Kreirano</Th>
                {canWrite && <Th>Radnje</Th>}
              </tr>
            </thead>
            <tbody>
              {query.data.map((t) => (
                <Tr key={t.id}>
                  <Td className="font-mono text-xs font-semibold">{t.code}</Td>
                  <Td>
                    <div className="font-medium text-ink">{t.name}</div>
                    {(t.address || t.city) && (
                      <div className="text-xs text-ink-faint">{[t.address, t.city].filter(Boolean).join(', ')}</div>
                    )}
                  </Td>
                  <Td className="font-mono text-xs">{t.taxIdJib}</Td>
                  <Td><Badge tone="neutral">{t.jurisdiction}</Badge></Td>
                  <Td>{t.currency}</Td>
                  <Td><Badge tone={t.isActive ? 'good' : 'neutral'}>{t.isActive ? '✓ Aktivna' : 'Neaktivna'}</Badge></Td>
                  <Td className="tabular">{formatDate(t.createdAt)}</Td>
                  {canWrite && (
                    <Td>
                      <div className="flex gap-1">
                        <Button variant="ghost" onClick={() => openEdit(t)}>Izmijeni</Button>
                        {canDelete && <Button variant="ghost" onClick={() => setDeleteTarget(t)}>Obriši</Button>}
                      </div>
                    </Td>
                  )}
                </Tr>
              ))}
            </tbody>
          </Table>
        )}
      </Card>

      <Modal
        open={modalOpen}
        title={editing ? `Izmjena firme ${editing.code}` : 'Nova firma'}
        onClose={() => setModalOpen(false)}
        footer={
          <>
            <Button variant="secondary" onClick={() => setModalOpen(false)}>Odustani</Button>
            <Button variant="primary" disabled={saveMutation.isPending} onClick={() => saveMutation.mutate()}>
              {saveMutation.isPending ? 'Snimam…' : 'Sačuvaj'}
            </Button>
          </>
        }
      >
        {modalError && <Notice tone="bad" className="mb-3">{modalError}</Notice>}
        <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
          <Field label="Šifra" required>
            <Input value={code} onChange={(e) => setCode(e.target.value.toUpperCase())} disabled={!!editing} placeholder="npr. FIRMA1" />
          </Field>
          <Field label="JIB" required>
            <Input value={jib} onChange={(e) => setJib(e.target.value)} disabled={!!editing} placeholder="4200000000000" />
          </Field>
          <Field label="Naziv firme" required className="sm:col-span-2">
            <Input value={name} onChange={(e) => setName(e.target.value)} />
          </Field>
          <Field label="Entitet" required>
            <Select value={jurisdiction} onChange={(e) => setJurisdiction(e.target.value as Jurisdiction)}>
              <option value="FBiH">Federacija BiH</option>
              <option value="RS">Republika Srpska</option>
              <option value="BrckoDistrikt">Brčko distrikt BiH</option>
            </Select>
          </Field>
          <Field label="Valuta" required>
            <Input value={currency} onChange={(e) => setCurrency(e.target.value.toUpperCase())} maxLength={3} />
          </Field>
          <Field label="Adresa">
            <Input value={address} onChange={(e) => setAddress(e.target.value)} />
          </Field>
          <Field label="Grad">
            <Input value={city} onChange={(e) => setCity(e.target.value)} />
          </Field>
          <Field label="Interne napomene" hint="Ne šalje se u MCP chat" className="sm:col-span-2">
            <Textarea rows={2} value={internalNotes} onChange={(e) => setInternalNotes(e.target.value)} />
          </Field>
          {editing && (
            <div className="sm:col-span-2">
              <Checkbox label="Firma je aktivna" checked={isActive} onChange={(e) => setIsActive(e.target.checked)} />
            </div>
          )}
        </div>
      </Modal>

      <ConfirmDialog
        open={!!deleteTarget}
        title="Obriši firmu"
        message={`Firma ${deleteTarget?.name} (${deleteTarget?.code}) se briše zajedno sa svim kamatnim listovima i kreditnim planovima. Ovo se ne može vratiti.`}
        confirmLabel="Obriši"
        busy={deleteMutation.isPending}
        onCancel={() => setDeleteTarget(null)}
        onConfirm={() => deleteTarget && deleteMutation.mutate(deleteTarget.id)}
      />
    </div>
  );
}
