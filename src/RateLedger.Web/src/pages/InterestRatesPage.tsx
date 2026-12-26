import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { ApiError, apiFetch, CurrentUser, InterestRateEntryItem, Jurisdiction } from '../lib/api';
import { formatDate, formatRate, todayIso } from '../lib/format';
import { hasPermission, P } from '../lib/permissions';
import { DateInput } from '../components/DateInput';
import {
  Badge,
  Button,
  Card,
  CardHeader,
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
  Th,
  Toolbar,
  Tr,
} from '../components/ui';

const JUR_LABELS: Record<Jurisdiction, string> = {
  FBiH: 'Federacija BiH',
  RS: 'Republika Srpska',
  BrckoDistrikt: 'Brčko distrikt BiH',
};

export function InterestRatesPage({ user }: { user: CurrentUser }) {
  const qc = useQueryClient();
  const canWrite = hasPermission(user.permissions, P.RatesAllWrite);
  const [filterJur, setFilterJur] = useState<string>('');
  const [modalOpen, setModalOpen] = useState(false);
  const [editing, setEditing] = useState<InterestRateEntryItem | null>(null);
  const [deleteTarget, setDeleteTarget] = useState<InterestRateEntryItem | null>(null);
  const [notice, setNotice] = useState<{ tone: 'good' | 'bad'; text: string } | null>(null);
  const [modalError, setModalError] = useState<string | null>(null);

  const [jur, setJur] = useState<Jurisdiction>('FBiH');
  const [effFrom, setEffFrom] = useState<string | null>(todayIso());
  const [effTo, setEffTo] = useState<string | null>(null);
  const [ratePct, setRatePct] = useState('10');
  const [legalBasis, setLegalBasis] = useState('');

  const query = useQuery<InterestRateEntryItem[]>({
    queryKey: ['interest-rates', filterJur],
    queryFn: () => apiFetch<InterestRateEntryItem[]>(`/api/v1/interest-rates${filterJur ? `?jurisdiction=${filterJur}` : ''}`),
  });

  const openCreate = () => {
    setEditing(null);
    setModalError(null);
    setJur('FBiH');
    setEffFrom(todayIso());
    setEffTo(null);
    setRatePct('10');
    setLegalBasis('');
    setModalOpen(true);
  };

  const openEdit = (item: InterestRateEntryItem) => {
    setEditing(item);
    setModalError(null);
    setJur(item.jurisdiction);
    setEffFrom(item.effectiveFrom);
    setEffTo(item.effectiveTo ?? null);
    setRatePct(String(item.annualRatePct));
    setLegalBasis(item.legalBasis);
    setModalOpen(true);
  };

  const saveMutation = useMutation({
    mutationFn: () => {
      const payload = {
        jurisdiction: jur,
        effectiveFrom: effFrom ?? todayIso(),
        effectiveTo: effTo || null,
        annualRatePct: Number(ratePct.replace(',', '.')),
        legalBasis,
      };
      if (editing) {
        return apiFetch(`/api/v1/interest-rates/${editing.id}`, { method: 'PUT', body: JSON.stringify(payload) });
      }
      return apiFetch('/api/v1/interest-rates', { method: 'POST', body: JSON.stringify(payload) });
    },
    onSuccess: () => {
      setModalOpen(false);
      setNotice({ tone: 'good', text: editing ? 'Kamatna stopa je ažurirana.' : 'Dodata je nova zakonska stopa.' });
      qc.invalidateQueries({ queryKey: ['interest-rates'] });
    },
    onError: (err) => setModalError(err instanceof ApiError ? err.message : 'Snimanje nije uspjelo.'),
  });

  const deleteMutation = useMutation({
    mutationFn: (id: string) => apiFetch(`/api/v1/interest-rates/${id}`, { method: 'DELETE' }),
    onSuccess: () => {
      setDeleteTarget(null);
      setNotice({ tone: 'good', text: 'Stavka kamatne stope je obrisana.' });
      qc.invalidateQueries({ queryKey: ['interest-rates'] });
    },
    onError: (err) => setNotice({ tone: 'bad', text: err instanceof ApiError ? err.message : 'Brisanje nije uspjelo.' }),
  });

  return (
    <div className="flex flex-col gap-4">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div>
          <h1 className="text-xl font-semibold text-ink">Zakonske kamatne stope (BiH)</h1>
          <p className="text-sm text-ink-soft">
            Historija zakonskih stopa zatezne kamate za FBiH, RS i Brčko distrikt koje se automatski primjenjuju na kamatnom listu.
          </p>
        </div>
        {canWrite && (
          <Button variant="primary" onClick={openCreate}>
            Dodaj period stope
          </Button>
        )}
      </div>

      {notice && <Notice tone={notice.tone}>{notice.text}</Notice>}

      <Card>
        <CardHeader title="Registar zakonskih stopa" />
        <Toolbar>
          <Field label="Entitet" className="w-60">
            <Select value={filterJur} onChange={(e) => setFilterJur(e.target.value)}>
              <option value="">Svi entiteti</option>
              <option value="FBiH">Federacija BiH</option>
              <option value="RS">Republika Srpska</option>
              <option value="BrckoDistrikt">Brčko distrikt BiH</option>
            </Select>
          </Field>
        </Toolbar>

        {query.isLoading ? (
          <Spinner />
        ) : query.isError ? (
          <div className="p-4"><ErrorNotice error={query.error} onRetry={() => query.refetch()} /></div>
        ) : !query.data || query.data.length === 0 ? (
          <EmptyState title="Nema evidentiranih stopa" description="Dodajte zakonske kamatne stope po periodima." />
        ) : (
          <Table>
            <thead>
              <tr>
                <Th>Entitet</Th>
                <Th>Važi od</Th>
                <Th>Važi do</Th>
                <Th numeric>Godišnja stopa</Th>
                <Th>Pravni osnov / opis</Th>
                {canWrite && <Th>Radnje</Th>}
              </tr>
            </thead>
            <tbody>
              {query.data.map((r) => (
                <Tr key={r.id}>
                  <Td>
                    <Badge tone={r.effectiveTo ? 'neutral' : 'accent'}>{JUR_LABELS[r.jurisdiction]}</Badge>
                  </Td>
                  <Td className="tabular">{formatDate(r.effectiveFrom)}</Td>
                  <Td className="tabular">{r.effectiveTo ? formatDate(r.effectiveTo) : 'Na snazi'}</Td>
                  <Td numeric className="font-semibold">{formatRate(r.annualRatePct)}</Td>
                  <Td>{r.legalBasis}</Td>
                  {canWrite && (
                    <Td>
                      <div className="flex gap-1">
                        <Button variant="ghost" onClick={() => openEdit(r)}>Izmijeni</Button>
                        <Button variant="ghost" onClick={() => setDeleteTarget(r)}>Obriši</Button>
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
        title={editing ? 'Izmijeni kamatnu stopu' : 'Nova zakonska kamatna stopa'}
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
          <Field label="Entitet" required>
            <Select value={jur} onChange={(e) => setJur(e.target.value as Jurisdiction)}>
              <option value="FBiH">Federacija BiH</option>
              <option value="RS">Republika Srpska</option>
              <option value="BrckoDistrikt">Brčko distrikt BiH</option>
            </Select>
          </Field>
          <Field label="Godišnja stopa (%)" required>
            <Input value={ratePct} onChange={(e) => setRatePct(e.target.value)} placeholder="npr. 10,00" />
          </Field>
          <Field label="Važi od" required>
            <DateInput value={effFrom} onChange={setEffFrom} />
          </Field>
          <Field label="Važi do (prazno = trenutno važi)">
            <DateInput value={effTo} onChange={setEffTo} />
          </Field>
          <Field label="Pravni osnov / objava" required className="sm:col-span-2">
            <Input value={legalBasis} onChange={(e) => setLegalBasis(e.target.value)} placeholder="npr. Sl. novine FBiH 18/20" />
          </Field>
        </div>
      </Modal>

      <ConfirmDialog
        open={!!deleteTarget}
        title="Obriši kamatnu stopu"
        message={`Stavka za ${deleteTarget ? JUR_LABELS[deleteTarget.jurisdiction] : ''} (${formatRate(deleteTarget?.annualRatePct)}) se trajno briše.`}
        confirmLabel="Obriši"
        busy={deleteMutation.isPending}
        onCancel={() => setDeleteTarget(null)}
        onConfirm={() => deleteTarget && deleteMutation.mutate(deleteTarget.id)}
      />
    </div>
  );
}
