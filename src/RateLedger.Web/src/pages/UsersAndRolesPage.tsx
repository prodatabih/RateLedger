import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { AdminRoleItem, AdminUserItem, ApiError, apiFetch, CurrentUser, TenantItem } from '../lib/api';
import { formatDate } from '../lib/format';
import { hasPermission, P } from '../lib/permissions';
import {
  Badge,
  Button,
  Card,
  CardHeader,
  Checkbox,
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
  Tr,
} from '../components/ui';

export function UsersAndRolesPage({ user }: { user: CurrentUser }) {
  const qc = useQueryClient();
  const canManageUsers = hasPermission(user.permissions, P.UsersAllManage);
  const canManageRoles = hasPermission(user.permissions, P.RolesAllManage);

  const [tab, setTab] = useState<'users' | 'roles'>('users');
  const [notice, setNotice] = useState<{ tone: 'good' | 'bad'; text: string } | null>(null);
  const [modalError, setModalError] = useState<string | null>(null);

  // Create user modal
  const [createUserOpen, setCreateUserOpen] = useState(false);
  const [uEmail, setUEmail] = useState('');
  const [uName, setUName] = useState('');
  const [uPass, setUPass] = useState('');
  const [uRole, setURole] = useState('Finansijski operater');
  const [uMaxTenants, setUMaxTenants] = useState('1');

  // Assign tenant modal
  const [assignUser, setAssignUser] = useState<AdminUserItem | null>(null);
  const [assignTenantId, setAssignTenantId] = useState('');
  const [assignLevel, setAssignLevel] = useState<'Full' | 'ReadOnly'>('Full');

  // Role modal
  const [roleModalOpen, setRoleModalOpen] = useState(false);
  const [editingRole, setEditingRole] = useState<AdminRoleItem | null>(null);
  const [rName, setRName] = useState('');
  const [rDesc, setRDesc] = useState('');
  const [rPerms, setRPerms] = useState<string[]>([]);

  const usersQuery = useQuery<AdminUserItem[]>({
    queryKey: ['admin-users'],
    enabled: canManageUsers,
    queryFn: () => apiFetch<AdminUserItem[]>('/api/v1/admin/users'),
  });

  const rolesQuery = useQuery<AdminRoleItem[]>({
    queryKey: ['admin-roles'],
    enabled: canManageUsers || canManageRoles,
    queryFn: () => apiFetch<AdminRoleItem[]>('/api/v1/admin/roles'),
  });

  const permsQuery = useQuery<string[]>({
    queryKey: ['admin-permissions'],
    enabled: canManageRoles,
    queryFn: () => apiFetch<string[]>('/api/v1/admin/permissions'),
  });

  const tenantsQuery = useQuery<TenantItem[]>({
    queryKey: ['tenants'],
    enabled: canManageUsers,
    queryFn: () => apiFetch<TenantItem[]>('/api/v1/tenants'),
  });

  const createUserMutation = useMutation({
    mutationFn: () =>
      apiFetch('/api/v1/admin/users', {
        method: 'POST',
        body: JSON.stringify({
          email: uEmail,
          fullName: uName,
          temporaryPassword: uPass,
          roles: [uRole],
          maxTenantsAllowed: Math.max(1, Number(uMaxTenants) || 1),
        }),
      }),
    onSuccess: () => {
      setCreateUserOpen(false);
      setUEmail('');
      setUName('');
      setUPass('');
      setNotice({ tone: 'good', text: 'Korisnik je kreiran sa obaveznom promjenom lozinke pri prvoj prijavi.' });
      qc.invalidateQueries({ queryKey: ['admin-users'] });
    },
    onError: (err) => setModalError(err instanceof ApiError ? err.message : 'Kreiranje korisnika nije uspjelo.'),
  });

  const toggleActiveMutation = useMutation({
    mutationFn: ({ id, isActive }: { id: string; isActive: boolean }) =>
      apiFetch(`/api/v1/admin/users/${id}/active`, { method: 'PUT', body: JSON.stringify({ isActive }) }),
    onSuccess: () => qc.invalidateQueries({ queryKey: ['admin-users'] }),
  });

  const assignTenantMutation = useMutation({
    mutationFn: () =>
      apiFetch(`/api/v1/admin/users/${assignUser!.id}/tenants`, {
        method: 'POST',
        body: JSON.stringify({ tenantId: assignTenantId, accessLevel: assignLevel }),
      }),
    onSuccess: () => {
      setAssignUser(null);
      setNotice({ tone: 'good', text: 'Pristup firmi je dodijeljen.' });
      qc.invalidateQueries({ queryKey: ['admin-users'] });
    },
    onError: (err) => setModalError(err instanceof ApiError ? err.message : 'Dodjela firme nije uspjela.'),
  });

  const removeTenantMutation = useMutation({
    mutationFn: ({ userId, tenantId }: { userId: string; tenantId: string }) =>
      apiFetch(`/api/v1/admin/users/${userId}/tenants/${tenantId}`, { method: 'DELETE' }),
    onSuccess: () => qc.invalidateQueries({ queryKey: ['admin-users'] }),
  });

  const saveRoleMutation = useMutation({
    mutationFn: () => {
      const payload = { name: rName, description: rDesc, permissions: rPerms };
      if (editingRole) {
        return apiFetch(`/api/v1/admin/roles/${editingRole.id}`, { method: 'PUT', body: JSON.stringify(payload) });
      }
      return apiFetch('/api/v1/admin/roles', { method: 'POST', body: JSON.stringify(payload) });
    },
    onSuccess: () => {
      setRoleModalOpen(false);
      setNotice({ tone: 'good', text: editingRole ? 'Uloga je ažurirana.' : 'Uloga je kreirana.' });
      qc.invalidateQueries({ queryKey: ['admin-roles'] });
    },
    onError: (err) => setModalError(err instanceof ApiError ? err.message : 'Snimanje uloge nije uspjelo.'),
  });

  return (
    <div className="flex flex-col gap-4">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div>
          <h1 className="text-xl font-semibold text-ink">Korisnici i uloge</h1>
          <p className="text-sm text-ink-soft">Upravljanje korisničkim nalozima, dinamičkim ulogama, permisijama i pristupom firmama.</p>
        </div>
        <div className="flex gap-2">
          {canManageUsers && tab === 'users' && (
            <Button variant="primary" onClick={() => { setModalError(null); setCreateUserOpen(true); }}>
              Novi korisnik
            </Button>
          )}
          {canManageRoles && tab === 'roles' && (
            <Button
              variant="primary"
              onClick={() => {
                setEditingRole(null);
                setModalError(null);
                setRName('');
                setRDesc('');
                setRPerms([]);
                setRoleModalOpen(true);
              }}
            >
              Nova uloga
            </Button>
          )}
        </div>
      </div>

      {notice && <Notice tone={notice.tone}>{notice.text}</Notice>}

      <div className="inline-flex w-fit rounded border border-rule bg-surface p-0.5 text-xs">
        <button
          type="button"
          onClick={() => setTab('users')}
          className={`rounded px-3 py-1.5 font-medium cursor-pointer ${tab === 'users' ? 'bg-accent text-on-accent' : 'text-ink-soft hover:text-ink'}`}
        >
          Korisnici ({usersQuery.data?.length ?? 0})
        </button>
        <button
          type="button"
          onClick={() => setTab('roles')}
          className={`rounded px-3 py-1.5 font-medium cursor-pointer ${tab === 'roles' ? 'bg-accent text-on-accent' : 'text-ink-soft hover:text-ink'}`}
        >
          Uloge ({rolesQuery.data?.length ?? 0})
        </button>
      </div>

      {tab === 'users' && (
        <Card>
          <CardHeader title="Korisnički nalozi" />
          {usersQuery.isLoading ? (
            <Spinner />
          ) : usersQuery.isError ? (
            <div className="p-4"><ErrorNotice error={usersQuery.error} onRetry={() => usersQuery.refetch()} /></div>
          ) : !usersQuery.data || usersQuery.data.length === 0 ? (
            <EmptyState title="Nema korisnika" description="Dodajte prvog korisnika." />
          ) : (
            <Table>
              <thead>
                <tr>
                  <Th>Korisnik</Th>
                  <Th>Uloge</Th>
                  <Th>Dodijeljene firme</Th>
                  <Th>Status</Th>
                  <Th>Kreirano</Th>
                  <Th>Radnje</Th>
                </tr>
              </thead>
              <tbody>
                {usersQuery.data.map((u) => (
                  <Tr key={u.id}>
                    <Td>
                      <div className="font-medium text-ink">{u.fullName}</div>
                      <div className="text-xs text-ink-faint">{u.email}</div>
                    </Td>
                    <Td>
                      <div className="flex flex-wrap gap-1">
                        {u.roles.map((r) => <Badge key={r} tone="accent">{r}</Badge>)}
                      </div>
                    </Td>
                    <Td>
                      <div className="flex flex-wrap gap-1">
                        {u.tenantAccesses.length === 0 ? (
                          <span className="text-xs text-ink-faint">—</span>
                        ) : (
                          u.tenantAccesses.map((a) => (
                            <Badge key={a.tenantId} tone="neutral">
                              {a.tenantCode} ({a.accessLevel})
                              <button
                                type="button"
                                className="ml-1 text-bad cursor-pointer"
                                title="Ukloni pristup"
                                onClick={() => removeTenantMutation.mutate({ userId: u.id, tenantId: a.tenantId })}
                              >
                                ×
                              </button>
                            </Badge>
                          ))
                        )}
                      </div>
                    </Td>
                    <Td>
                      <Badge tone={u.isActive ? 'good' : 'bad'}>{u.isActive ? '✓ Aktivan' : '✕ Neaktivan'}</Badge>
                    </Td>
                    <Td className="tabular">{formatDate(u.createdAt)}</Td>
                    <Td>
                      <div className="flex gap-1">
                        <Button
                          variant="ghost"
                          onClick={() => {
                            setAssignUser(u);
                            setAssignTenantId(tenantsQuery.data?.[0]?.id ?? '');
                            setModalError(null);
                          }}
                        >
                          Dodijeli firmu
                        </Button>
                        <Button
                          variant="ghost"
                          onClick={() => toggleActiveMutation.mutate({ id: u.id, isActive: !u.isActive })}
                        >
                          {u.isActive ? 'Deaktiviraj' : 'Aktiviraj'}
                        </Button>
                      </div>
                    </Td>
                  </Tr>
                ))}
              </tbody>
            </Table>
          )}
        </Card>
      )}

      {tab === 'roles' && (
        <Card>
          <CardHeader title="Uloge i skupovi permisija" />
          {rolesQuery.isLoading ? (
            <Spinner />
          ) : rolesQuery.isError ? (
            <div className="p-4"><ErrorNotice error={rolesQuery.error} onRetry={() => rolesQuery.refetch()} /></div>
          ) : (
            <Table>
              <thead>
                <tr>
                  <Th>Naziv uloge</Th>
                  <Th>Opis</Th>
                  <Th numeric>Korisnika</Th>
                  <Th numeric>Permisija</Th>
                  {canManageRoles && <Th>Radnje</Th>}
                </tr>
              </thead>
              <tbody>
                {rolesQuery.data?.map((r) => (
                  <Tr key={r.id}>
                    <Td className="font-medium">
                      {r.name} {r.isSystem && <Badge tone="neutral" className="ml-1">sistemska</Badge>}
                    </Td>
                    <Td className="text-ink-soft">{r.description}</Td>
                    <Td numeric>{r.userCount}</Td>
                    <Td numeric>{r.permissions.length}</Td>
                    {canManageRoles && (
                      <Td>
                        <Button
                          variant="ghost"
                          onClick={() => {
                            setEditingRole(r);
                            setModalError(null);
                            setRName(r.name);
                            setRDesc(r.description);
                            setRPerms(r.permissions);
                            setRoleModalOpen(true);
                          }}
                        >
                          Uredi permisije
                        </Button>
                      </Td>
                    )}
                  </Tr>
                ))}
              </tbody>
            </Table>
          )}
        </Card>
      )}

      <Modal
        open={createUserOpen}
        title="Novi korisnik"
        onClose={() => setCreateUserOpen(false)}
        footer={
          <>
            <Button variant="secondary" onClick={() => setCreateUserOpen(false)}>Odustani</Button>
            <Button variant="primary" disabled={createUserMutation.isPending} onClick={() => createUserMutation.mutate()}>
              {createUserMutation.isPending ? 'Kreiram…' : 'Kreiraj korisnika'}
            </Button>
          </>
        }
      >
        {modalError && <Notice tone="bad" className="mb-3">{modalError}</Notice>}
        <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
          <Field label="Ime i prezime" required>
            <Input value={uName} onChange={(e) => setUName(e.target.value)} />
          </Field>
          <Field label="E-mail" required>
            <Input type="email" value={uEmail} onChange={(e) => setUEmail(e.target.value)} />
          </Field>
          <Field label="Privremena lozinka" required hint="Obavezna promjena pri prvoj prijavi">
            <Input type="password" value={uPass} onChange={(e) => setUPass(e.target.value)} />
          </Field>
          <Field label="Uloga">
            <Select value={uRole} onChange={(e) => setURole(e.target.value)}>
              {rolesQuery.data?.map((r) => <option key={r.id} value={r.name}>{r.name}</option>)}
            </Select>
          </Field>
          <Field label="Max. broj firmi">
            <Input value={uMaxTenants} onChange={(e) => setUMaxTenants(e.target.value)} />
          </Field>
        </div>
      </Modal>

      <Modal
        open={!!assignUser}
        title={`Dodijeli firmu korisniku ${assignUser?.fullName ?? ''}`}
        onClose={() => setAssignUser(null)}
        footer={
          <>
            <Button variant="secondary" onClick={() => setAssignUser(null)}>Odustani</Button>
            <Button variant="primary" disabled={assignTenantMutation.isPending || !assignTenantId} onClick={() => assignTenantMutation.mutate()}>
              Dodijeli
            </Button>
          </>
        }
      >
        {modalError && <Notice tone="bad" className="mb-3">{modalError}</Notice>}
        <div className="space-y-3">
          <Field label="Firma" required>
            <Select value={assignTenantId} onChange={(e) => setAssignTenantId(e.target.value)}>
              {tenantsQuery.data?.map((t) => <option key={t.id} value={t.id}>{t.name} ({t.code})</option>)}
            </Select>
          </Field>
          <Field label="Nivo pristupa">
            <Select value={assignLevel} onChange={(e) => setAssignLevel(e.target.value as 'Full' | 'ReadOnly')}>
              <option value="Full">Puni pristup (čitanje i upis)</option>
              <option value="ReadOnly">Samo pregled (ReadOnly)</option>
            </Select>
          </Field>
        </div>
      </Modal>

      <Modal
        open={roleModalOpen}
        wide
        title={editingRole ? `Uloga: ${editingRole.name}` : 'Nova uloga'}
        onClose={() => setRoleModalOpen(false)}
        footer={
          <>
            <Button variant="secondary" onClick={() => setRoleModalOpen(false)}>Odustani</Button>
            <Button variant="primary" disabled={saveRoleMutation.isPending} onClick={() => saveRoleMutation.mutate()}>
              Sačuvaj ulogu
            </Button>
          </>
        }
      >
        {modalError && <Notice tone="bad" className="mb-3">{modalError}</Notice>}
        <div className="space-y-3">
          <Field label="Naziv" required>
            <Input value={rName} onChange={(e) => setRName(e.target.value)} disabled={!!editingRole?.isSystem} />
          </Field>
          <Field label="Opis">
            <Input value={rDesc} onChange={(e) => setRDesc(e.target.value)} />
          </Field>
          <div>
            <div className="mb-2 text-sm font-medium text-ink">Permisije</div>
            <div className="grid grid-cols-1 gap-1.5 sm:grid-cols-2">
              {permsQuery.data?.map((p) => (
                <Checkbox
                  key={p}
                  label={p}
                  checked={rPerms.includes(p)}
                  onChange={(e) =>
                    setRPerms((prev) => (e.target.checked ? [...prev, p] : prev.filter((x) => x !== p)))
                  }
                />
              ))}
            </div>
          </div>
        </div>
      </Modal>
    </div>
  );
}
