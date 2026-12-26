import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { apiFetch, AuditLogItem } from '../lib/api';
import { formatDateTime } from '../lib/format';
import { Badge, Card, CardHeader, EmptyState, ErrorNotice, Field, Select, Spinner, Table, Td, Th, Toolbar, Tr } from '../components/ui';

export function AuditLogPage() {
  const [entityType, setEntityType] = useState('');

  const query = useQuery<AuditLogItem[]>({
    queryKey: ['audit-logs', entityType],
    queryFn: () => apiFetch<AuditLogItem[]>(`/api/v1/audit/logs${entityType ? `?entityType=${encodeURIComponent(entityType)}` : ''}`),
  });

  return (
    <div className="flex flex-col gap-4">
      <div>
        <h1 className="text-xl font-semibold text-ink">Revizijski log</h1>
        <p className="text-sm text-ink-soft">Hronološki trag svih izmjena nad firmama, kamatnim listovima, kreditima i korisnicima.</p>
      </div>

      <Card>
        <CardHeader title="Posljednje radnje" />
        <Toolbar>
          <Field label="Tip entiteta" className="w-56">
            <Select value={entityType} onChange={(e) => setEntityType(e.target.value)}>
              <option value="">Svi entiteti</option>
              <option value="InterestCase">Kamatni list</option>
              <option value="InterestInvoice">Račun</option>
              <option value="InterestPayment">Uplata</option>
              <option value="LoanPlan">Kreditni plan</option>
              <option value="Tenant">Firma</option>
              <option value="AppUser">Korisnik</option>
            </Select>
          </Field>
        </Toolbar>

        {query.isLoading ? (
          <Spinner />
        ) : query.isError ? (
          <div className="p-4"><ErrorNotice error={query.error} onRetry={() => query.refetch()} /></div>
        ) : !query.data || query.data.length === 0 ? (
          <EmptyState title="Nema zapisa u revizijskom logu" description="Izmjene u aplikaciji automatski se bilježe ovdje." />
        ) : (
          <Table>
            <thead>
              <tr>
                <Th>Vrijeme</Th>
                <Th>Korisnik</Th>
                <Th>Entitet</Th>
                <Th>Radnja</Th>
                <Th>Detalji</Th>
              </tr>
            </thead>
            <tbody>
              {query.data.map((row) => (
                <Tr key={row.id}>
                  <Td className="tabular whitespace-nowrap">{formatDateTime(row.occurredAt)}</Td>
                  <Td>{row.userEmail ?? '—'}</Td>
                  <Td className="font-mono text-xs">{row.entityType}</Td>
                  <Td><Badge tone="neutral">{row.action}</Badge></Td>
                  <Td className="font-mono text-xs text-ink-soft max-w-md truncate">{row.changesJson ?? row.reason ?? '—'}</Td>
                </Tr>
              ))}
            </tbody>
          </Table>
        )}
      </Card>
    </div>
  );
}
