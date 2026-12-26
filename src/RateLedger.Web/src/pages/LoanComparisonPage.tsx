import { useEffect, useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { Link } from 'react-router-dom';
import { apiFetch, LoanComparisonResult, TenantItem } from '../lib/api';
import { formatMoney, formatRate } from '../lib/format';
import {
  Badge,
  Button,
  Card,
  CardHeader,
  EmptyState,
  ErrorNotice,
  Field,
  Notice,
  Select,
  Spinner,
  Table,
  Td,
  Th,
  Toolbar,
  Tr,
} from '../components/ui';

export function LoanComparisonPage() {
  const [selectedTenantId, setSelectedTenantId] = useState('');

  const tenantsQuery = useQuery<TenantItem[]>({
    queryKey: ['tenants'],
    queryFn: () => apiFetch<TenantItem[]>('/api/v1/tenants'),
  });

  useEffect(() => {
    if (!selectedTenantId && tenantsQuery.data && tenantsQuery.data.length > 0) {
      setSelectedTenantId(tenantsQuery.data[0].id);
    }
  }, [tenantsQuery.data, selectedTenantId]);

  const compareQuery = useQuery<LoanComparisonResult>({
    queryKey: ['loan-compare', selectedTenantId],
    enabled: !!selectedTenantId,
    queryFn: () => apiFetch<LoanComparisonResult>(`/api/v1/tenants/${selectedTenantId}/loan-plans/compare`),
  });

  if (tenantsQuery.isLoading) return <Spinner />;
  if (tenantsQuery.isError) return <ErrorNotice error={tenantsQuery.error} onRetry={() => tenantsQuery.refetch()} />;
  if (!tenantsQuery.data || tenantsQuery.data.length === 0) {
    return <Card><EmptyState title="Nema firmi" description="Dodajte firmu u Upravljanje → Firme." /></Card>;
  }

  return (
    <div className="flex flex-col gap-4">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div>
          <h1 className="text-xl font-semibold text-ink">Uporedni pregled ponuda banaka</h1>
          <p className="text-sm text-ink-soft">
            Uporedite sve sačuvane kreditne ponude po stvarnom EKS-u, mjesečnoj rati, naknadama i ukupnom trošku kredita.
          </p>
        </div>
        <Link to="/planer-kredita">
          <Button variant="primary">Dodaj novu ponudu</Button>
        </Link>
      </div>

      <Card>
        <CardHeader title="Rang-lista ponuda po ukupnom trošku kredita" />
        <Toolbar>
          <Field label="Firma" className="w-60">
            <Select value={selectedTenantId} onChange={(e) => setSelectedTenantId(e.target.value)}>
              {tenantsQuery.data.map((t) => (
                <option key={t.id} value={t.id}>
                  {t.name} ({t.code})
                </option>
              ))}
            </Select>
          </Field>
        </Toolbar>

        {compareQuery.isLoading ? (
          <Spinner />
        ) : compareQuery.isError ? (
          <div className="p-4"><ErrorNotice error={compareQuery.error} onRetry={() => compareQuery.refetch()} /></div>
        ) : !compareQuery.data || compareQuery.data.offers.length === 0 ? (
          <EmptyState
            title="Nema sačuvanih ponuda za poređenje"
            description="Sačuvajte najmanje dvije ponude banaka u Planeru kredita kako biste vidjeli detaljno poređenje troškova i EKS-a."
            action={
              <Link to="/planer-kredita">
                <Button variant="primary">Otvori Planer kredita</Button>
              </Link>
            }
          />
        ) : (
          <>
            <div className="p-4">
              <Notice tone="good" title="Preporuka na osnovu ukupnog troška">
                {compareQuery.data.recommendation}
              </Notice>
            </div>
            <Table>
              <thead>
                <tr>
                  <Th>Ponuda / Banka</Th>
                  <Th numeric>Glavnica</Th>
                  <Th numeric>Neto isplata</Th>
                  <Th numeric>Rok</Th>
                  <Th numeric>NKS</Th>
                  <Th numeric>Stvarni EKS</Th>
                  <Th numeric>Mjesečna rata</Th>
                  <Th numeric>Kamata</Th>
                  <Th numeric>Naknade</Th>
                  <Th numeric>Ukupan trošak</Th>
                  <Th numeric>Razlika</Th>
                </tr>
              </thead>
              <tbody>
                {compareQuery.data.offers.map((o) => (
                  <Tr key={o.planId} className={o.isBestOffer ? 'bg-good-wash/40 font-medium' : ''}>
                    <Td>
                      <div className="flex items-center gap-2">
                        <span>{o.name}</span>
                        {o.isBestOffer && <Badge tone="good">✓ Najpovoljnija</Badge>}
                      </div>
                      <div className="text-xs text-ink-soft">{o.bankName}</div>
                    </Td>
                    <Td numeric>{formatMoney(o.principalAmount, o.currency)}</Td>
                    <Td numeric>{formatMoney(o.netDisbursedAmount, o.currency)}</Td>
                    <Td numeric>{o.actualMonths} mj.</Td>
                    <Td numeric>{formatRate(o.nominalAnnualRatePct)}</Td>
                    <Td numeric className="font-semibold text-accent">{formatRate(o.computedEksPct)}</Td>
                    <Td numeric>{formatMoney(o.firstRegularInstallment, o.currency)}</Td>
                    <Td numeric>{formatMoney(o.totalInterest, o.currency)}</Td>
                    <Td numeric>{formatMoney(o.totalFeesAndCosts, o.currency)}</Td>
                    <Td numeric className="font-semibold">{formatMoney(o.totalCreditCost, o.currency)}</Td>
                    <Td numeric className={o.isBestOffer ? 'text-good' : 'text-bad'}>
                      {o.isBestOffer ? 'Bazna (0,00)' : `+${formatMoney(o.costDifferenceVsBest, o.currency)}`}
                    </Td>
                  </Tr>
                ))}
              </tbody>
            </Table>
          </>
        )}
      </Card>
    </div>
  );
}
