import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { ApiError, apiFetch, AvailableMcpTool, CreatedMcpToken, McpTokenItem } from '../lib/api';
import { formatDate, formatDateTime } from '../lib/format';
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
  Notice,
  Spinner,
  Table,
  Td,
  Th,
  Tr,
} from '../components/ui';

export function McpAccessPage() {
  const qc = useQueryClient();
  const [name, setName] = useState('');
  const [createdToken, setCreatedToken] = useState<CreatedMcpToken | null>(null);
  const [revokeTarget, setRevokeTarget] = useState<McpTokenItem | null>(null);
  const [error, setError] = useState<string | null>(null);

  const tokensQuery = useQuery<McpTokenItem[]>({
    queryKey: ['mcp-tokens'],
    queryFn: () => apiFetch<McpTokenItem[]>('/api/v1/mcp/tokens'),
  });

  const toolsQuery = useQuery<AvailableMcpTool[]>({
    queryKey: ['mcp-tools'],
    queryFn: () => apiFetch<AvailableMcpTool[]>('/api/v1/mcp/tools'),
  });

  const createMutation = useMutation({
    mutationFn: () =>
      apiFetch<CreatedMcpToken>('/api/v1/mcp/tokens', {
        method: 'POST',
        body: JSON.stringify({ name }),
      }),
    onSuccess: (tok) => {
      setCreatedToken(tok);
      setName('');
      setError(null);
      qc.invalidateQueries({ queryKey: ['mcp-tokens'] });
    },
    onError: (err) => setError(err instanceof ApiError ? err.message : 'Kreiranje tokena nije uspjelo.'),
  });

  const revokeMutation = useMutation({
    mutationFn: (id: string) => apiFetch(`/api/v1/mcp/tokens/${id}`, { method: 'DELETE' }),
    onSuccess: () => {
      setRevokeTarget(null);
      qc.invalidateQueries({ queryKey: ['mcp-tokens'] });
    },
  });

  const origin = window.location.origin;

  return (
    <div className="flex flex-col gap-4">
      <div>
        <h1 className="text-xl font-semibold text-ink">Pristup iz chata (MCP)</h1>
        <p className="text-sm text-ink-soft">
          Povežite Claude ili drugi MCP klijent sa svojim nalogom. Chat ima tačno vaša prava u aplikaciji, prije svakog upisa traži potvrdu, a sadržaj razgovora odlazi odabranom AI klijentu.
        </p>
      </div>

      <Card>
        <CardHeader title="Kreiraj novi lični token" description="Token važi 90 dana i prikazuje se samo jednom." />
        <div className="p-4 space-y-3">
          {error && <Notice tone="bad">{error}</Notice>}
          <div className="flex flex-wrap items-end gap-3">
            <Field label="Gdje se token koristi" className="w-80">
              <Input
                value={name}
                onChange={(e) => setName(e.target.value)}
                placeholder="npr. Laptop, Claude Desktop"
              />
            </Field>
            <div className="pb-4">
              <Button variant="primary" disabled={!name.trim() || createMutation.isPending} onClick={() => createMutation.mutate()}>
                {createMutation.isPending ? 'Kreiram…' : 'Generiši token'}
              </Button>
            </div>
          </div>

          {createdToken && (
            <Notice tone="good" title={`Token „${createdToken.name}“ je kreiran — sačuvajte ga odmah`}>
              <div className="mt-2 space-y-2">
                <div className="flex flex-wrap items-center gap-2">
                  <code className="rounded bg-surface-2 px-2 py-1 font-mono text-xs text-ink break-all">
                    {createdToken.plaintextToken}
                  </code>
                  <Button variant="secondary" onClick={() => navigator.clipboard?.writeText(createdToken.plaintextToken)}>
                    Kopiraj token
                  </Button>
                </div>
                <div className="text-xs text-ink-soft">Claude Code komanda:</div>
                <pre className="overflow-x-auto rounded bg-surface-2 p-2 font-mono text-xs text-ink">
                  {`claude mcp add --scope user --transport http rateledger ${origin}/mcp --header "Authorization: Bearer ${createdToken.plaintextToken}"`}
                </pre>
              </div>
            </Notice>
          )}
        </div>
      </Card>

      <Card>
        <CardHeader title="Moji tokeni" />
        {tokensQuery.isLoading ? (
          <Spinner />
        ) : tokensQuery.isError ? (
          <div className="p-4"><ErrorNotice error={tokensQuery.error} onRetry={() => tokensQuery.refetch()} /></div>
        ) : !tokensQuery.data || tokensQuery.data.length === 0 ? (
          <EmptyState title="Nemate kreiranih MCP tokena" description="Napravite lični token iznad da biste povezali chat klijent." />
        ) : (
          <Table>
            <thead>
              <tr>
                <Th>Naziv</Th>
                <Th>Oznaka</Th>
                <Th>Kreirano</Th>
                <Th>Važi do</Th>
                <Th>Zadnja upotreba</Th>
                <Th>Status</Th>
                <Th>Radnje</Th>
              </tr>
            </thead>
            <tbody>
              {tokensQuery.data.map((t) => (
                <Tr key={t.id}>
                  <Td className="font-medium">{t.name}</Td>
                  <Td className="font-mono text-xs">{t.tokenPrefix}</Td>
                  <Td className="tabular">{formatDate(t.createdAt)}</Td>
                  <Td className="tabular">{formatDate(t.expiresAt)}</Td>
                  <Td className="tabular">{t.lastUsedAt ? formatDateTime(t.lastUsedAt) : '—'}</Td>
                  <Td>
                    <Badge tone={t.status === 'aktivan' ? 'good' : t.status === 'opozvan' ? 'bad' : 'warn'}>
                      {t.status}
                    </Badge>
                  </Td>
                  <Td>
                    {t.status === 'aktivan' && (
                      <Button variant="ghost" onClick={() => setRevokeTarget(t)}>Opozovi</Button>
                    )}
                  </Td>
                </Tr>
              ))}
            </tbody>
          </Table>
        )}
      </Card>

      <Card>
        <CardHeader
          title="Šta chat može za vas"
          description="Popis alata koji su dostupni vašem nalogu po istim pravilima kao u aplikaciji."
        />
        {toolsQuery.isLoading ? (
          <Spinner />
        ) : toolsQuery.isError ? (
          <div className="p-4"><ErrorNotice error={toolsQuery.error} /></div>
        ) : (
          <Table>
            <thead>
              <tr>
                <Th>Alat</Th>
                <Th>Vrsta</Th>
                <Th>Opis</Th>
              </tr>
            </thead>
            <tbody>
              {toolsQuery.data?.map((tool) => (
                <Tr key={tool.name}>
                  <Td className="font-mono text-xs font-semibold">{tool.name}</Td>
                  <Td>
                    <Badge tone={tool.readOnly ? 'neutral' : tool.destructive ? 'bad' : 'warn'}>
                      {tool.readOnly ? 'čita' : tool.destructive ? 'briše' : 'upisuje'}
                    </Badge>
                  </Td>
                  <Td className="text-ink-soft">{tool.description}</Td>
                </Tr>
              ))}
            </tbody>
          </Table>
        )}
      </Card>

      <ConfirmDialog
        open={!!revokeTarget}
        title="Opozovi token"
        message={`Token „${revokeTarget?.name}“ bit će odmah opozvan i chat klijent više neće moći pristupiti aplikaciji.`}
        confirmLabel="Opozovi"
        busy={revokeMutation.isPending}
        onCancel={() => setRevokeTarget(null)}
        onConfirm={() => revokeTarget && revokeMutation.mutate(revokeTarget.id)}
      />
    </div>
  );
}
