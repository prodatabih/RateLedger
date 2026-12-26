import { useState } from 'react';
import { DateInput } from '../components/DateInput';
import { Badge, Button, Card, CardHeader, Field, Input, KpiCard, Notice } from '../components/ui';

export function DesignPreviewPage() {
  const [date, setDate] = useState<string | null>('2026-06-15');
  return (
    <div className="flex flex-col gap-4">
      <h1 className="text-xl font-semibold text-ink">Pregled dizajna (skill-neapp)</h1>
      <Card>
        <CardHeader title="Dugmad i oznake" />
        <div className="flex flex-wrap gap-2 p-4">
          <Button variant="primary">Primarno</Button>
          <Button variant="secondary">Sekundarno</Button>
          <Button variant="ghost">Ghost</Button>
          <Button variant="danger">Opasno</Button>
          <Badge tone="neutral">Neutralno</Badge>
          <Badge tone="accent">Akcent</Badge>
          <Badge tone="good">✓ Uspjeh</Badge>
          <Badge tone="warn">Pažnja</Badge>
          <Badge tone="bad">✕ Greška</Badge>
        </div>
      </Card>
      <div className="grid grid-cols-1 gap-3 sm:grid-cols-3">
        <KpiCard label="Glavnica" value="50.000,00 BAM" />
        <KpiCard label="Stvarni EKS" value="6,85 %" tone="accent" />
        <KpiCard label="Kamata" value="8.120,40 BAM" tone="warn" />
      </div>
      <Card>
        <CardHeader title="Obavijesti i polja" />
        <div className="space-y-3 p-4">
          <Notice tone="good">✓ Sve komponente koriste isključivo tokene teme.</Notice>
          <Notice tone="warn">Pažnja — provjerite vrijednosti.</Notice>
          <Notice tone="bad">Greška — neispravan unos.</Notice>
          <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
            <Field label="Tekstualno polje" hint="Pomoćni opis polja">
              <Input placeholder="Unesite vrijednost…" />
            </Field>
            <Field label="Datum (dd.MM.yyyy)">
              <DateInput value={date} onChange={setDate} />
            </Field>
          </div>
        </div>
      </Card>
    </div>
  );
}
