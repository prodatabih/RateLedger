import React, { useState } from 'react';
import { ApiError, apiFetch } from '../lib/api';
import { Button, Card, CardHeader, Field, Input, Notice } from '../components/ui';

export function ChangePasswordPage({
  mandatory = false,
  onLogout,
  onChanged,
}: {
  mandatory?: boolean;
  onLogout?: () => void;
  onChanged: () => void;
}) {
  const [currentPassword, setCurrentPassword] = useState('');
  const [newPassword, setNewPassword] = useState('');
  const [confirm, setConfirm] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [ok, setOk] = useState(false);

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setOk(false);
    if (newPassword !== confirm) {
      setError('Nova lozinka i potvrda se ne podudaraju.');
      return;
    }
    setBusy(true);
    try {
      await apiFetch('/api/v1/auth/change-password', {
        method: 'POST',
        body: JSON.stringify({ currentPassword, newPassword }),
      });
      setCurrentPassword('');
      setNewPassword('');
      setConfirm('');
      setOk(true);
      onChanged();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Promjena lozinke nije uspjela.');
    } finally {
      setBusy(false);
    }
  };

  const form = (
    <Card className={mandatory ? 'w-full max-w-md' : 'max-w-lg'}>
      <CardHeader
        title={mandatory ? 'Obavezna promjena lozinke' : 'Promjena lozinke'}
        description={
          mandatory
            ? 'Prije nastavka rada postavite novu ličnu lozinku.'
            : 'Lozinka mora imati najmanje 8 znakova, uključujući veliko slovo, malo slovo i broj.'
        }
      />
      <form onSubmit={handleSubmit} className="space-y-3 p-4">
        {error && <Notice tone="bad">{error}</Notice>}
        {ok && <Notice tone="good">✓ Lozinka je uspješno promijenjena.</Notice>}
        <Field label="Trenutna lozinka" required>
          <Input type="password" value={currentPassword} onChange={(e) => setCurrentPassword(e.target.value)} required />
        </Field>
        <Field label="Nova lozinka" required>
          <Input type="password" value={newPassword} onChange={(e) => setNewPassword(e.target.value)} required />
        </Field>
        <Field label="Potvrda nove lozinke" required>
          <Input type="password" value={confirm} onChange={(e) => setConfirm(e.target.value)} required />
        </Field>
        <div className="flex items-center justify-between gap-2 pt-2">
          {mandatory && onLogout ? (
            <Button variant="ghost" onClick={onLogout}>Odjava</Button>
          ) : <span />}
          <Button type="submit" variant="primary" disabled={busy}>
            {busy ? 'Snimam…' : 'Sačuvaj novu lozinku'}
          </Button>
        </div>
      </form>
    </Card>
  );

  if (mandatory) {
    return <div className="flex min-h-screen items-center justify-center bg-ground p-4">{form}</div>;
  }
  return form;
}
