import { useQuery } from '@tanstack/react-query';
import { apiFetch, McpCallItem } from '../lib/api';
import { formatDateTime } from '../lib/format';
import { Badge, Card, CardHeader, EmptyState, ErrorNotice, Spinner, Table, Td, Th, Tr } from '../components/ui';

export function McpCallsPage() {
  const query = useQuery<McpCallItem[]>({
    queryKey: ['mcp-calls'],
    queryFn: () => apiFetch<McpCallItem[]>('/api/v1/audit/mcp-calls'),
  });

  return (
    <div className="flex flex-col gap-4">
      <div>
        <h1 className="text-xl font-semibold text-ink">Log poziva iz chata (MCP)</h1>
        <p className="text-sm text-ink-soft">Evidencija svih poziva MCP alata, trajanja i ishoda (retencija 90 dana).</p>
      </div>

      <Card>
        <CardHeader title="Posljednji MCP pozivi" />
        {query.isLoading ? (
          <Spinner />
        ) : query.isError ? (
          <div className="p-4"><ErrorNotice error={query.error} onRetry={() => query.refetch()} /></div>
        ) : !query.data || query.data.length === 0 ? (
          <EmptyState title="Još nema zabilježenih poziva iz chata" description="Kada korisnici povežu MCP klijent, svaki poziv alata pojavit će se ovdje." />
        ) : (
          <Table>
            <thead>
              <tr>
                <Th>Vrijeme</Th>
                <Th>Korisnik / Token</Th>
                <Th>Alat</Th>
                <Th numeric>Trajanje</Th>
                <Th numeric>Redova</Th>
                <Th>Ishod</Th>
              </tr>
            </thead>
            <tbody>
              {query.data.map((c) => (
                <Tr key={c.id}>
                  <Td className="tabular whitespace-nowrap">{formatDateTime(c.calledAt)}</Td>
                  <Td>
                    <div>{c.userEmail}</div>
                    <div className="text-xs text-ink-faint">{c.tokenName ?? '—'}</div>
                  </Td>
                  <Td className="font-mono text-xs font-semibold">{c.toolName}</Td>
                  <Td numeric>{c.durationMs} ms</Td>
                  <Td numeric>{c.rowCount}</Td>
                  <Td>
                    <Badge tone={c.outcome === 'ok' ? 'good' : 'bad'}>{c.outcome}</Badge>
                  </Td>
                </Tr>
              ))}
            </tbody>
          </Table>
        )}
      </Card>
    </div>
  );
}
