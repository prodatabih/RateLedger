import { useEffect, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  ApiError,
  apiFetch,
  CurrentUser,
  ExtraPaymentEffect,
  GracePeriodMode,
  LoanCalculationResult,
  LoanExtraPaymentItem,
  LoanFeeHandling,
  LoanPlanDetail,
  LoanPlanSummary,
  LoanRatePhaseItem,
  LoanRepaymentType,
  ReverseSolveResult,
  TenantItem,
} from '../lib/api';
import { formatDate, formatDecimal, formatMoney, formatRate, todayIso } from '../lib/format';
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
  KpiCard,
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

function num(raw: string): number {
  const n = Number(raw.replace(/\s+/g, '').replace(',', '.'));
  return Number.isFinite(n) ? n : 0;
}

export function LoanPlannerPage({ user }: { user: CurrentUser }) {
  const qc = useQueryClient();
  const canWrite = hasPermission(user.permissions, P.LoansAssignedWrite);
  const canExport = hasPermission(user.permissions, P.LoansAssignedExport);

  const [selectedTenantId, setSelectedTenantId] = useState('');
  const [selectedPlanId, setSelectedPlanId] = useState<string | null>(null);
  const [notice, setNotice] = useState<{ tone: 'good' | 'warn' | 'bad' | 'accent'; text: string } | null>(null);
  const [scheduleView, setScheduleView] = useState<'yearly' | 'monthly' | 'stress'>('yearly');
  const [deleteTarget, setDeleteTarget] = useState<LoanPlanSummary | null>(null);

  // Parametri kredita (interaktivni formular)
  const [name, setName] = useState('Kreditna ponuda 1');
  const [bankName, setBankName] = useState('Banka A');
  const [currency, setCurrency] = useState('BAM');
  const [disbursementDate, setDisbursementDate] = useState<string | null>(todayIso());
  const [principalAmount, setPrincipalAmount] = useState('50000');
  const [termMonths, setTermMonths] = useState('60');
  const [nominalRate, setNominalRate] = useState('5,90');
  const [bankQuotedEks, setBankQuotedEks] = useState('');
  const [repaymentType, setRepaymentType] = useState<LoanRepaymentType>('Annuity');

  // Troškovi i naknade
  const [processingFeePct, setProcessingFeePct] = useState('1,00');
  const [processingFeeFixed, setProcessingFeeFixed] = useState('0');
  const [processingFeeHandling, setProcessingFeeHandling] = useState<LoanFeeHandling>('DeductedUpfront');
  const [monthlyAccountFee, setMonthlyAccountFee] = useState('5,00');
  const [upfrontOtherCosts, setUpfrontOtherCosts] = useState('150');
  const [insuranceUpfront, setInsuranceUpfront] = useState('0');
  const [insuranceMonthly, setInsuranceMonthly] = useState('0');
  const [insuranceAnnual, setInsuranceAnnual] = useState('0');
  const [graceMonths, setGraceMonths] = useState('0');
  const [graceMode, setGraceMode] = useState<GracePeriodMode>('InterestOnly');
  const [intercalaryDays, setIntercalaryDays] = useState('0');
  const [notes, setNotes] = useState('');

  // Vanredne uplate & promjene stope
  const [extraPayments, setExtraPayments] = useState<LoanExtraPaymentItem[]>([]);
  const [ratePhases, setRatePhases] = useState<LoanRatePhaseItem[]>([]);
  const [showAdvanced, setShowAdvanced] = useState(false);

  // Rezultat trenutnog proračuna (bilo simulacija ili sačuvani plan)
  const [calcResult, setCalcResult] = useState<LoanCalculationResult | null>(null);

  // Obrnuti kalkulator modal (iz EKS-a ili iz mjesečne rate)
  const [reverseOpen, setReverseOpen] = useState(false);
  const [reverseMode, setReverseMode] = useState<'FROM_EKS' | 'FROM_INSTALLMENT'>('FROM_EKS');
  const [reverseTarget, setReverseTarget] = useState('6,85');
  const [reverseError, setReverseError] = useState<string | null>(null);

  const tenantsQuery = useQuery<TenantItem[]>({
    queryKey: ['tenants'],
    queryFn: () => apiFetch<TenantItem[]>('/api/v1/tenants'),
  });

  useEffect(() => {
    if (!selectedTenantId && tenantsQuery.data && tenantsQuery.data.length > 0) {
      setSelectedTenantId(tenantsQuery.data[0].id);
    }
  }, [tenantsQuery.data, selectedTenantId]);

  const plansQuery = useQuery<LoanPlanSummary[]>({
    queryKey: ['loan-plans', selectedTenantId],
    enabled: !!selectedTenantId,
    queryFn: () => apiFetch<LoanPlanSummary[]>(`/api/v1/tenants/${selectedTenantId}/loan-plans`),
  });

  const buildPayload = () => ({
    name,
    bankName,
    currency,
    disbursementDate: disbursementDate ?? todayIso(),
    firstPaymentDate: null,
    principalAmount: num(principalAmount),
    termMonths: Math.max(1, Math.round(num(termMonths))),
    nominalAnnualRatePct: num(nominalRate),
    bankQuotedEksPct: bankQuotedEks.trim() ? num(bankQuotedEks) : null,
    repaymentType,
    processingFeePct: num(processingFeePct),
    processingFeeFixed: num(processingFeeFixed),
    processingFeeHandling,
    monthlyAccountFee: num(monthlyAccountFee),
    upfrontOtherCosts: num(upfrontOtherCosts),
    insuranceUpfront: num(insuranceUpfront),
    insuranceMonthly: num(insuranceMonthly),
    insuranceAnnual: num(insuranceAnnual),
    gracePeriodMonths: Math.max(0, Math.round(num(graceMonths))),
    graceMode,
    intercalaryDays: Math.max(0, Math.round(num(intercalaryDays))),
    notes: notes || null,
    extraPayments,
    ratePhases,
  });

  const populateFromDetail = (d: LoanPlanDetail) => {
    setSelectedPlanId(d.id);
    setName(d.name);
    setBankName(d.bankName);
    setCurrency(d.currency);
    setDisbursementDate(d.disbursementDate);
    setPrincipalAmount(String(d.principalAmount));
    setTermMonths(String(d.termMonths));
    setNominalRate(formatDecimal(d.nominalAnnualRatePct, 2));
    setBankQuotedEks(d.bankQuotedEksPct != null ? formatDecimal(d.bankQuotedEksPct, 2) : '');
    setRepaymentType(d.repaymentType);
    setProcessingFeePct(formatDecimal(d.processingFeePct, 2));
    setProcessingFeeFixed(formatDecimal(d.processingFeeFixed, 2));
    setProcessingFeeHandling(d.processingFeeHandling);
    setMonthlyAccountFee(formatDecimal(d.monthlyAccountFee, 2));
    setUpfrontOtherCosts(formatDecimal(d.upfrontOtherCosts, 2));
    setInsuranceUpfront(formatDecimal(d.insuranceUpfront, 2));
    setInsuranceMonthly(formatDecimal(d.insuranceMonthly, 2));
    setInsuranceAnnual(formatDecimal(d.insuranceAnnual, 2));
    setGraceMonths(String(d.gracePeriodMonths));
    setGraceMode(d.graceMode);
    setIntercalaryDays(String(d.intercalaryDays));
    setNotes(d.notes ?? '');
    setExtraPayments(d.extraPayments ?? []);
    setRatePhases(d.ratePhases ?? []);
    setCalcResult(d.calculation);
    setNotice(null);
  };

  const resetForNew = () => {
    setSelectedPlanId(null);
    setName(`Ponuda ${(plansQuery.data?.length ?? 0) + 1}`);
    setBankName('');
    setBankQuotedEks('');
    setExtraPayments([]);
    setRatePhases([]);
    setNotes('');
    setNotice({ tone: 'accent', text: 'Unesite parametre nove ponude banke i kliknite „Izračunaj“ ili „Sačuvaj ponudu“.' });
  };

  const loadPlanMutation = useMutation({
    mutationFn: (planId: string) =>
      apiFetch<LoanPlanDetail>(`/api/v1/tenants/${selectedTenantId}/loan-plans/${planId}`),
    onSuccess: populateFromDetail,
    onError: (err) => setNotice({ tone: 'bad', text: err instanceof ApiError ? err.message : 'Učitavanje plana nije uspjelo.' }),
  });

  const simulateMutation = useMutation({
    mutationFn: () =>
      apiFetch<LoanCalculationResult>(`/api/v1/tenants/${selectedTenantId}/loan-plans/simulate`, {
        method: 'POST',
        body: JSON.stringify(buildPayload()),
      }),
    onSuccess: (res) => {
      setCalcResult(res);
      setNotice(null);
    },
    onError: (err) => setNotice({ tone: 'bad', text: err instanceof ApiError ? err.message : 'Proračun nije uspio.' }),
  });

  const savePlanMutation = useMutation({
    mutationFn: () => {
      const payload = buildPayload();
      if (selectedPlanId) {
        return apiFetch<LoanPlanDetail>(`/api/v1/tenants/${selectedTenantId}/loan-plans/${selectedPlanId}`, {
          method: 'PUT',
          body: JSON.stringify(payload),
        });
      }
      return apiFetch<LoanPlanDetail>(`/api/v1/tenants/${selectedTenantId}/loan-plans`, {
        method: 'POST',
        body: JSON.stringify(payload),
      });
    },
    onSuccess: (saved) => {
      populateFromDetail(saved);
      setNotice({ tone: 'good', text: `Kreditna ponuda „${saved.name}“ (${saved.bankName}) je sačuvana.` });
      qc.invalidateQueries({ queryKey: ['loan-plans', selectedTenantId] });
    },
    onError: (err) => setNotice({ tone: 'bad', text: err instanceof ApiError ? err.message : 'Snimanje ponude nije uspjelo.' }),
  });

  const deletePlanMutation = useMutation({
    mutationFn: (id: string) =>
      apiFetch(`/api/v1/tenants/${selectedTenantId}/loan-plans/${id}`, { method: 'DELETE' }),
    onSuccess: () => {
      if (deleteTarget && selectedPlanId === deleteTarget.id) {
        setSelectedPlanId(null);
        setCalcResult(null);
      }
      setDeleteTarget(null);
      setNotice({ tone: 'good', text: 'Kreditna ponuda je obrisana.' });
      qc.invalidateQueries({ queryKey: ['loan-plans', selectedTenantId] });
    },
    onError: (err) => setNotice({ tone: 'bad', text: err instanceof ApiError ? err.message : 'Brisanje nije uspjelo.' }),
  });

  const reverseSolveMutation = useMutation({
    mutationFn: () =>
      apiFetch<ReverseSolveResult>(`/api/v1/tenants/${selectedTenantId}/loan-plans/reverse-solve`, {
        method: 'POST',
        body: JSON.stringify({
          mode: reverseMode,
          targetValue: num(reverseTarget),
          loanParams: buildPayload(),
        }),
      }),
    onSuccess: (res) => {
      setNominalRate(formatDecimal(res.solvedNominalAnnualRatePct, 4));
      if (reverseMode === 'FROM_EKS') {
        setBankQuotedEks(formatDecimal(res.targetValue, 2));
      }
      setCalcResult(res.calculation);
      setReverseOpen(false);
      setReverseError(null);
      setNotice({
        tone: 'good',
        text:
          reverseMode === 'FROM_EKS'
            ? `Pronađena nominalna stopa (NKS) iz zadanog EKS-a (${formatRate(res.targetValue)}): ${formatRate(res.solvedNominalAnnualRatePct, 4)}.`
            : `Pronađena nominalna stopa (NKS) iz zadane rate (${formatMoney(res.targetValue, currency)}): ${formatRate(res.solvedNominalAnnualRatePct, 4)} (EKS ${formatRate(res.calculation.computedEksPct)}).`,
      });
    },
    onError: (err) => setReverseError(err instanceof ApiError ? err.message : 'Obrnuti izračun nije uspio.'),
  });

  // Automatski uradi prvu simulaciju čim se firma učita
  useEffect(() => {
    if (selectedTenantId && !calcResult && !simulateMutation.isPending) {
      simulateMutation.mutate();
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [selectedTenantId]);

  if (tenantsQuery.isLoading) return <Spinner />;
  if (tenantsQuery.isError) return <ErrorNotice error={tenantsQuery.error} onRetry={() => tenantsQuery.refetch()} />;
  if (!tenantsQuery.data || tenantsQuery.data.length === 0) {
    return (
      <Card>
        <EmptyState
          title="Nema evidentiranih firmi"
          description="Dodajte firmu u Upravljanje → Firme da biste koristili planer kredita."
        />
      </Card>
    );
  }

  return (
    <div className="flex flex-col gap-4">
      <div className="flex flex-wrap items-start justify-between gap-3 print:hidden">
        <div>
          <h1 className="text-xl font-semibold text-ink">Planer kredita i EKS</h1>
          <p className="text-sm text-ink-soft">
            Izračunajte mjesečnu ratu, stvarni EKS sa svim troškovima obrade i vođenja, ili obrnuto pronađite NKS iz ponude banke.
          </p>
        </div>
        <div className="flex flex-wrap items-center gap-2">
          <Button variant="secondary" onClick={() => { setReverseError(null); setReverseOpen(true); }}>
            Obrnuti izračun (iz EKS / rate)
          </Button>
          {canWrite && (
            <Button variant="secondary" onClick={resetForNew}>
              Nova ponuda
            </Button>
          )}
        </div>
      </div>

      {notice && <Notice tone={notice.tone}>{notice.text}</Notice>}

      {/* Izbor firme i sačuvane ponude */}
      <Card className="print:hidden">
        <Toolbar>
          <Field label="Firma" className="w-60">
            <Select
              value={selectedTenantId}
              onChange={(e) => {
                setSelectedTenantId(e.target.value);
                setSelectedPlanId(null);
              }}
            >
              {tenantsQuery.data.map((t) => (
                <option key={t.id} value={t.id}>
                  {t.name} ({t.code})
                </option>
              ))}
            </Select>
          </Field>
          <div className="text-xs text-ink-faint">
            Sačuvane ponude: {plansQuery.data?.length ?? 0}
          </div>
        </Toolbar>

        {plansQuery.data && plansQuery.data.length > 0 && (
          <Table>
            <thead>
              <tr>
                <Th>Ponuda / Banka</Th>
                <Th numeric>Glavnica</Th>
                <Th numeric>Rok</Th>
                <Th numeric>NKS</Th>
                <Th numeric>EKS</Th>
                <Th numeric>Mj. rata</Th>
                <Th numeric>Ukupan trošak</Th>
                <Th>Radnje</Th>
              </tr>
            </thead>
            <tbody>
              {plansQuery.data.map((p) => (
                <Tr
                  key={p.id}
                  clickable
                  onClick={() => loadPlanMutation.mutate(p.id)}
                  className={selectedPlanId === p.id ? 'bg-accent-wash' : ''}
                >
                  <Td>
                    <div className="font-medium text-ink">{p.name}</div>
                    <div className="text-xs text-ink-soft">{p.bankName}</div>
                  </Td>
                  <Td numeric>{formatMoney(p.principalAmount, p.currency)}</Td>
                  <Td numeric>{p.termMonths} mj.</Td>
                  <Td numeric>{formatRate(p.nominalAnnualRatePct)}</Td>
                  <Td numeric className="font-semibold text-accent">{formatRate(p.computedEksPct)}</Td>
                  <Td numeric>{formatMoney(p.firstRegularInstallment, p.currency)}</Td>
                  <Td numeric className="text-warn">{formatMoney(p.totalCreditCost, p.currency)}</Td>
                  <Td>
                    {canWrite && (
                      <Button
                        variant="ghost"
                        onClick={(e) => {
                          e.stopPropagation();
                          setDeleteTarget(p);
                        }}
                      >
                        Obriši
                      </Button>
                    )}
                  </Td>
                </Tr>
              ))}
            </tbody>
          </Table>
        )}
      </Card>

      {/* Formular parametara kredita */}
      <Card className="print:hidden">
        <CardHeader
          title={selectedPlanId ? `Uređivanje ponude: ${name}` : 'Parametri kredita i troškovi banke'}
          description="Svi troškovi (obrada, mjesečno vođenje, polise, procjena) automatski ulaze u izračun efektivne kamatne stope (EKS)."
          actions={
            <div className="flex flex-wrap gap-2">
              <Button variant="secondary" disabled={simulateMutation.isPending} onClick={() => simulateMutation.mutate()}>
                {simulateMutation.isPending ? 'Računam…' : 'Izračunaj'}
              </Button>
              {canWrite && (
                <Button variant="primary" disabled={savePlanMutation.isPending} onClick={() => savePlanMutation.mutate()}>
                  {savePlanMutation.isPending ? 'Snimam…' : selectedPlanId ? 'Sačuvaj izmjene' : 'Sačuvaj ponudu'}
                </Button>
              )}
            </div>
          }
        />

        <div className="p-4 space-y-4">
          <div className="grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-4">
            <Field label="Naziv ponude" required>
              <Input value={name} onChange={(e) => setName(e.target.value)} placeholder="npr. Investicijski kredit" />
            </Field>
            <Field label="Banka" required>
              <Input value={bankName} onChange={(e) => setBankName(e.target.value)} placeholder="npr. UniCredit / Raiffeisen" />
            </Field>
            <Field label="Valuta">
              <Select value={currency} onChange={(e) => setCurrency(e.target.value)}>
                <option value="BAM">BAM (KM)</option>
                <option value="EUR">EUR</option>
                <option value="USD">USD</option>
              </Select>
            </Field>
            <Field label="Datum isplate">
              <DateInput value={disbursementDate} onChange={setDisbursementDate} />
            </Field>

            <Field label={`Iznos kredita (${currency})`} required>
              <Input value={principalAmount} onChange={(e) => setPrincipalAmount(e.target.value)} />
            </Field>
            <Field label="Rok otplate (mjeseci)" required hint={`${formatDecimal(num(termMonths) / 12, 1)} god.`}>
              <Input value={termMonths} onChange={(e) => setTermMonths(e.target.value)} />
            </Field>
            <Field label="Nominalna stopa NKS (%)" required>
              <Input value={nominalRate} onChange={(e) => setNominalRate(e.target.value)} />
            </Field>
            <Field label="EKS po ponudi banke (%)" hint="Opciono — za provjeru razlike">
              <Input value={bankQuotedEks} onChange={(e) => setBankQuotedEks(e.target.value)} placeholder="npr. 6,85" />
            </Field>

            <Field label="Tip otplate">
              <Select value={repaymentType} onChange={(e) => setRepaymentType(e.target.value as LoanRepaymentType)}>
                <option value="Annuity">Jednaki anuiteti (standardno)</option>
                <option value="Linear">Jednake glavnice (degresivna rata)</option>
              </Select>
            </Field>
            <Field label="Naknada za obradu (%)">
              <Input value={processingFeePct} onChange={(e) => setProcessingFeePct(e.target.value)} />
            </Field>
            <Field label={`Fiksna obrada (${currency})`}>
              <Input value={processingFeeFixed} onChange={(e) => setProcessingFeeFixed(e.target.value)} />
            </Field>
            <Field label="Način naplate obrade">
              <Select
                value={processingFeeHandling}
                onChange={(e) => setProcessingFeeHandling(e.target.value as LoanFeeHandling)}
              >
                <option value="DeductedUpfront">Plaća se unaprijed (umanjuje isplatu)</option>
                <option value="CapitalizedIntoPrincipal">Dodaje se na glavnicu kredita</option>
              </Select>
            </Field>

            <Field label={`Mjesečna naknada (${currency})`} hint="Vođenje kreditnog računa">
              <Input value={monthlyAccountFee} onChange={(e) => setMonthlyAccountFee(e.target.value)} />
            </Field>
            <Field label={`Jednokratni troškovi (${currency})`} hint="Mjenice, ovjera, procjena, CRK">
              <Input value={upfrontOtherCosts} onChange={(e) => setUpfrontOtherCosts(e.target.value)} />
            </Field>
            <Field label={`Osiguranje jednokratno (${currency})`}>
              <Input value={insuranceUpfront} onChange={(e) => setInsuranceUpfront(e.target.value)} />
            </Field>
            <Field label={`Osiguranje mjesečno (${currency})`}>
              <Input value={insuranceMonthly} onChange={(e) => setInsuranceMonthly(e.target.value)} />
            </Field>
          </div>

          <div className="border-t border-rule pt-3">
            <Button variant="ghost" onClick={() => setShowAdvanced((v) => !v)}>
              {showAdvanced ? '▾ Sakrij napredne opcije' : '▸ Napredne opcije (grejs period, godišnje osiguranje, vanredne uplate, promjena stope)'}
            </Button>

            {showAdvanced && (
              <div className="mt-3 space-y-4">
                <div className="grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-4">
                  <Field label="Grejs period (mjeseci)">
                    <Input value={graceMonths} onChange={(e) => setGraceMonths(e.target.value)} />
                  </Field>
                  <Field label="Režim grejs perioda">
                    <Select value={graceMode} onChange={(e) => setGraceMode(e.target.value as GracePeriodMode)}>
                      <option value="InterestOnly">Plaća se samo kamata</option>
                      <option value="CapitalizeInterest">Kamata se pripisuje glavnici</option>
                    </Select>
                  </Field>
                  <Field label={`Godišnje osiguranje (${currency})`}>
                    <Input value={insuranceAnnual} onChange={(e) => setInsuranceAnnual(e.target.value)} />
                  </Field>
                  <Field label="Interkalarna kamata (dana)">
                    <Input value={intercalaryDays} onChange={(e) => setIntercalaryDays(e.target.value)} />
                  </Field>
                </div>

                {/* Vanredne uplate */}
                <div className="rounded border border-rule bg-ground p-3">
                  <div className="mb-2 flex items-center justify-between">
                    <span className="text-sm font-semibold text-ink">Vanredne / prijevremene uplate</span>
                    <Button
                      variant="secondary"
                      onClick={() =>
                        setExtraPayments((prev) => [
                          ...prev,
                          { monthNumber: Math.min(12, Math.max(1, Math.round(num(termMonths)))), amount: 5000, feePct: 0, effect: 'ShortenTerm', description: '' },
                        ])
                      }
                    >
                      + Dodaj vanrednu uplatu
                    </Button>
                  </div>
                  {extraPayments.length === 0 ? (
                    <p className="text-xs text-ink-faint">Nema planiranih vanrednih uplata.</p>
                  ) : (
                    <div className="space-y-2">
                      {extraPayments.map((ex, idx) => (
                        <div key={idx} className="grid grid-cols-2 gap-2 sm:grid-cols-5 items-end">
                          <Field label="Mjesec">
                            <Input
                              value={String(ex.monthNumber)}
                              onChange={(e) =>
                                setExtraPayments((arr) => arr.map((item, i) => (i === idx ? { ...item, monthNumber: Math.max(1, Math.round(num(e.target.value))) } : item)))
                              }
                            />
                          </Field>
                          <Field label={`Iznos (${currency})`}>
                            <Input
                              value={String(ex.amount)}
                              onChange={(e) =>
                                setExtraPayments((arr) => arr.map((item, i) => (i === idx ? { ...item, amount: num(e.target.value) } : item)))
                              }
                            />
                          </Field>
                          <Field label="Naknada (%)">
                            <Input
                              value={String(ex.feePct)}
                              onChange={(e) =>
                                setExtraPayments((arr) => arr.map((item, i) => (i === idx ? { ...item, feePct: num(e.target.value) } : item)))
                              }
                            />
                          </Field>
                          <Field label="Efekat">
                            <Select
                              value={ex.effect}
                              onChange={(e) =>
                                setExtraPayments((arr) => arr.map((item, i) => (i === idx ? { ...item, effect: e.target.value as ExtraPaymentEffect } : item)))
                              }
                            >
                              <option value="ShortenTerm">Skraćuje rok</option>
                              <option value="ReduceInstallment">Smanjuje ratu</option>
                            </Select>
                          </Field>
                          <div className="pb-4">
                            <Button variant="ghost" onClick={() => setExtraPayments((arr) => arr.filter((_, i) => i !== idx))}>
                              Ukloni
                            </Button>
                          </div>
                        </div>
                      ))}
                    </div>
                  )}
                </div>

                {/* Promjene kamatne stope */}
                <div className="rounded border border-rule bg-ground p-3">
                  <div className="mb-2 flex items-center justify-between">
                    <span className="text-sm font-semibold text-ink">Promjenjiva kamatna stopa po fazama</span>
                    <Button
                      variant="secondary"
                      onClick={() =>
                        setRatePhases((prev) => [
                          ...prev,
                          { fromMonth: Math.min(37, Math.max(2, Math.round(num(termMonths)))), annualRatePct: num(nominalRate) + 1.0, description: 'Nakon fiksne faze' },
                        ])
                      }
                    >
                      + Dodaj fazu stope
                    </Button>
                  </div>
                  {ratePhases.length === 0 ? (
                    <p className="text-xs text-ink-faint">Fiksna kamatna stopa tokom cijelog roka.</p>
                  ) : (
                    <div className="space-y-2">
                      {ratePhases.map((ph, idx) => (
                        <div key={idx} className="grid grid-cols-2 gap-2 sm:grid-cols-4 items-end">
                          <Field label="Od mjeseca">
                            <Input
                              value={String(ph.fromMonth)}
                              onChange={(e) =>
                                setRatePhases((arr) => arr.map((item, i) => (i === idx ? { ...item, fromMonth: Math.max(1, Math.round(num(e.target.value))) } : item)))
                              }
                            />
                          </Field>
                          <Field label="Nova NKS (%)">
                            <Input
                              value={String(ph.annualRatePct)}
                              onChange={(e) =>
                                setRatePhases((arr) => arr.map((item, i) => (i === idx ? { ...item, annualRatePct: num(e.target.value) } : item)))
                              }
                            />
                          </Field>
                          <Field label="Opis">
                            <Input
                              value={ph.description ?? ''}
                              onChange={(e) =>
                                setRatePhases((arr) => arr.map((item, i) => (i === idx ? { ...item, description: e.target.value } : item)))
                              }
                            />
                          </Field>
                          <div className="pb-4">
                            <Button variant="ghost" onClick={() => setRatePhases((arr) => arr.filter((_, i) => i !== idx))}>
                              Ukloni
                            </Button>
                          </div>
                        </div>
                      ))}
                    </div>
                  )}
                </div>

                <Field label="Napomena uz ponudu">
                  <Textarea rows={2} value={notes} onChange={(e) => setNotes(e.target.value)} />
                </Field>
              </div>
            )}
          </div>
        </div>
      </Card>

      {/* Rezultati proračuna */}
      {calcResult && (
        <Card>
          <CardHeader
            title={`Rezultat obračuna — ${calcResult.bankName} · ${calcResult.name}`}
            description={`Isplata ${formatDate(calcResult.disbursementDate)} · Rok ${calcResult.actualMonths} mj. (${calcResult.repaymentType === 'Annuity' ? 'jednaki anuiteti' : 'jednake glavnice'})`}
            actions={
              <div className="flex flex-wrap items-center gap-2 print:hidden">
                {selectedPlanId && canExport && (
                  <>
                    <a
                      href={`/api/v1/tenants/${selectedTenantId}/loan-plans/${selectedPlanId}/export/pdf`}
                      className="inline-flex items-center rounded border border-rule-strong bg-surface px-3 py-1.5 text-sm font-medium text-ink hover:bg-surface-2"
                    >
                      PDF plan
                    </a>
                    <a
                      href={`/api/v1/tenants/${selectedTenantId}/loan-plans/${selectedPlanId}/export/excel`}
                      className="inline-flex items-center rounded border border-rule-strong bg-surface px-3 py-1.5 text-sm font-medium text-ink hover:bg-surface-2"
                    >
                      Excel
                    </a>
                  </>
                )}
                <Button variant="ghost" onClick={() => window.print()}>Štampaj</Button>
              </div>
            }
          />

          <div className="grid grid-cols-2 gap-3 p-4 sm:grid-cols-3 lg:grid-cols-6">
            <KpiCard
              label="Mjesečna rata"
              value={formatMoney(calcResult.firstRegularInstallment, calcResult.currency)}
              subtext={calcResult.minInstallment !== calcResult.maxInstallment ? `Raspon: ${formatDecimal(calcResult.minInstallment)}–${formatDecimal(calcResult.maxInstallment)}` : 'Redovni anuitet'}
              tone="accent"
            />
            <KpiCard
              label="Stvarni EKS"
              value={formatRate(calcResult.computedEksPct)}
              subtext={`NKS: ${formatRate(calcResult.nominalAnnualRatePct)}`}
              tone="accent"
            />
            <KpiCard
              label="Neto isplata"
              value={formatMoney(calcResult.netDisbursedAmount, calcResult.currency)}
              subtext={`Ugovoreno: ${formatDecimal(calcResult.principalAmount)}`}
            />
            <KpiCard
              label="Ukupna kamata"
              value={formatMoney(calcResult.totalInterest, calcResult.currency)}
              tone="warn"
            />
            <KpiCard
              label="Naknade i troškovi"
              value={formatMoney(calcResult.totalFeesAndCosts, calcResult.currency)}
              subtext={`Obrada: ${formatDecimal(calcResult.processingFeeTotal)} · Vođenje: ${formatDecimal(calcResult.totalMonthlyFees)}`}
              tone="warn"
            />
            <KpiCard
              label="Ukupno za vratiti"
              value={formatMoney(calcResult.totalAmountRepaid, calcResult.currency)}
              subtext={`Trošak kredita: ${formatRate(calcResult.costToPrincipalRatioPct)} glavnice`}
            />
          </div>

          <div className="px-4 pb-4 space-y-3">
            <Notice
              tone={
                calcResult.eksDifferenceVsBankPct != null && calcResult.eksDifferenceVsBankPct > 0.1
                  ? 'warn'
                  : 'accent'
              }
            >
              {calcResult.assessmentSummary}
            </Notice>

            {calcResult.extraPaymentSavings && (
              <Notice tone="good" title="Efekat vanrednih uplata">
                Vanrednim uplatama u iznosu {formatMoney(calcResult.extraPaymentSavings.totalExtraPayments, calcResult.currency)} štedite{' '}
                <strong>{formatMoney(calcResult.extraPaymentSavings.interestSaved, calcResult.currency)}</strong> kamate i skraćujete rok za{' '}
                <strong>{calcResult.extraPaymentSavings.monthsSaved} mj.</strong> (sa {calcResult.extraPaymentSavings.baselineMonths} na {calcResult.extraPaymentSavings.actualMonths} mj.).
              </Notice>
            )}

            {/* Vizuelna struktura ukupnog iznosa za vratiti (chart-1 / chart-2 / chart-3) */}
            <div className="rounded border border-rule p-3">
              <div className="mb-2 flex flex-wrap items-center justify-between gap-2 text-xs text-ink-soft">
                <span className="font-semibold text-ink">Struktura ukupnog iznosa za vratiti</span>
                <div className="flex flex-wrap gap-3">
                  <span className="inline-flex items-center gap-1.5">
                    <span className="inline-block h-2.5 w-2.5 rounded-sm bg-chart-1" /> Glavnica ({formatDecimal(calcResult.principalAmount)})
                  </span>
                  <span className="inline-flex items-center gap-1.5">
                    <span className="inline-block h-2.5 w-2.5 rounded-sm bg-chart-2" /> Kamata ({formatDecimal(calcResult.totalInterest)})
                  </span>
                  <span className="inline-flex items-center gap-1.5">
                    <span className="inline-block h-2.5 w-2.5 rounded-sm bg-chart-3" /> Naknade i troškovi ({formatDecimal(calcResult.totalFeesAndCosts)})
                  </span>
                </div>
              </div>
              {calcResult.totalAmountRepaid > 0 && (
                <div className="flex h-3 w-full overflow-hidden rounded bg-surface-2">
                  <div
                    className="bg-chart-1"
                    style={{ width: `${(calcResult.principalAmount / calcResult.totalAmountRepaid) * 100}%` }}
                  />
                  <div
                    className="bg-chart-2"
                    style={{ width: `${(calcResult.totalInterest / calcResult.totalAmountRepaid) * 100}%` }}
                  />
                  <div
                    className="bg-chart-3"
                    style={{ width: `${(calcResult.totalFeesAndCosts / calcResult.totalAmountRepaid) * 100}%` }}
                  />
                </div>
              )}
            </div>
          </div>

          {/* Prekidač prikaza tabela */}
          <Toolbar className="print:hidden">
            <div className="inline-flex rounded border border-rule bg-ground p-0.5 text-xs">
              {(
                [
                  ['yearly', `Godišnja rekapitulacija (${calcResult.yearlySummary.length} god.)`],
                  ['monthly', `Mjesečni otplatni plan (${calcResult.schedule.length} rata)`],
                  ['stress', 'Stres-test kamatne stope (+1/+2/+3 %)'],
                ] as const
              ).map(([k, lbl]) => (
                <button
                  key={k}
                  type="button"
                  onClick={() => setScheduleView(k)}
                  className={`rounded px-2.5 py-1 font-medium cursor-pointer transition-colors ${
                    scheduleView === k ? 'bg-accent text-on-accent' : 'text-ink-soft hover:text-ink'
                  }`}
                >
                  {lbl}
                </button>
              ))}
            </div>
          </Toolbar>

          {scheduleView === 'yearly' && (
            <Table>
              <thead>
                <tr>
                  <Th>Godina otplate</Th>
                  <Th numeric>Otplata glavnice</Th>
                  <Th numeric>Kamata</Th>
                  <Th numeric>Naknade i osig.</Th>
                  <Th numeric>Vanredne uplate</Th>
                  <Th numeric>Ukupan odljev</Th>
                  <Th numeric>Preostali dug</Th>
                </tr>
              </thead>
              <tbody>
                {calcResult.yearlySummary.map((y) => (
                  <Tr key={y.yearNumber}>
                    <Td className="font-medium">Godina {y.yearNumber} ({y.calendarYear}.)</Td>
                    <Td numeric>{formatDecimal(y.principalPaid)}</Td>
                    <Td numeric className="text-warn">{formatDecimal(y.interestPaid)}</Td>
                    <Td numeric>{formatDecimal(y.feesAndInsurance)}</Td>
                    <Td numeric className="text-good">{y.extraPayments > 0 ? formatDecimal(y.extraPayments) : '—'}</Td>
                    <Td numeric className="font-medium">{formatDecimal(y.totalOutflow)}</Td>
                    <Td numeric className="font-semibold">{formatDecimal(y.endingBalance)}</Td>
                  </Tr>
                ))}
              </tbody>
            </Table>
          )}

          {scheduleView === 'monthly' && (
            <Table>
              <thead>
                <tr>
                  <Th numeric>Mj.</Th>
                  <Th>Datum</Th>
                  <Th numeric>NKS</Th>
                  <Th numeric>Početno</Th>
                  <Th numeric>Rata</Th>
                  <Th numeric>Glavnica</Th>
                  <Th numeric>Kamata</Th>
                  <Th numeric>Naknade</Th>
                  <Th numeric>Vanredna</Th>
                  <Th numeric>Uk. odljev</Th>
                  <Th numeric>Preostalo</Th>
                </tr>
              </thead>
              <tbody>
                {calcResult.schedule.map((row) => (
                  <Tr key={row.monthNumber} className={row.isGracePeriod ? 'bg-surface-2/60' : ''}>
                    <Td numeric className="text-ink-faint">
                      {row.monthNumber}
                      {row.isGracePeriod && <Badge tone="neutral" className="ml-1">grejs</Badge>}
                    </Td>
                    <Td className="tabular">{formatDate(row.paymentDate)}</Td>
                    <Td numeric>{formatRate(row.annualRatePct)}</Td>
                    <Td numeric>{formatDecimal(row.openingBalance)}</Td>
                    <Td numeric className="font-medium">{formatDecimal(row.regularInstallment)}</Td>
                    <Td numeric>{formatDecimal(row.principalPaid)}</Td>
                    <Td numeric className="text-warn">{formatDecimal(row.interestPaid)}</Td>
                    <Td numeric>{formatDecimal(row.monthlyFee + row.insuranceCost + row.extraPaymentFee)}</Td>
                    <Td numeric className="text-good">{row.extraPayment > 0 ? formatDecimal(row.extraPayment) : '—'}</Td>
                    <Td numeric className="font-medium">{formatDecimal(row.totalCashOutflow)}</Td>
                    <Td numeric className="font-semibold">{formatDecimal(row.endingBalance)}</Td>
                  </Tr>
                ))}
              </tbody>
            </Table>
          )}

          {scheduleView === 'stress' && (
            <Table>
              <thead>
                <tr>
                  <Th>Scenario rasta stope</Th>
                  <Th numeric>Nova NKS</Th>
                  <Th numeric>Novi EKS</Th>
                  <Th numeric>Nova mjesečna rata</Th>
                  <Th numeric>Povećanje rate</Th>
                  <Th numeric>Ukupna kamata</Th>
                  <Th numeric>Dodatna kamata</Th>
                </tr>
              </thead>
              <tbody>
                <Tr className="bg-accent-wash/50 font-medium">
                  <Td>Bazni scenario (trenutna ponuda)</Td>
                  <Td numeric>{formatRate(calcResult.nominalAnnualRatePct)}</Td>
                  <Td numeric>{formatRate(calcResult.computedEksPct)}</Td>
                  <Td numeric>{formatMoney(calcResult.firstRegularInstallment, calcResult.currency)}</Td>
                  <Td numeric>—</Td>
                  <Td numeric>{formatMoney(calcResult.totalInterest, calcResult.currency)}</Td>
                  <Td numeric>—</Td>
                </Tr>
                {calcResult.stressScenarios.map((s) => (
                  <Tr key={s.rateDeltaPct}>
                    <Td><Badge tone="warn">+{formatDecimal(s.rateDeltaPct, 0)} p.p.</Badge></Td>
                    <Td numeric>{formatRate(s.effectiveNominalRatePct)}</Td>
                    <Td numeric className="font-semibold">{formatRate(s.computedEksPct)}</Td>
                    <Td numeric>{formatMoney(s.firstRegularInstallment, calcResult.currency)}</Td>
                    <Td numeric className="text-bad">+{formatMoney(s.monthlyDelta, calcResult.currency)}</Td>
                    <Td numeric>{formatMoney(s.totalInterest, calcResult.currency)}</Td>
                    <Td numeric className="text-bad">+{formatMoney(s.interestDelta, calcResult.currency)}</Td>
                  </Tr>
                ))}
              </tbody>
            </Table>
          )}
        </Card>
      )}

      {/* Modal: Obrnuti izračun iz EKS-a ili mjesečne rate */}
      <Modal
        open={reverseOpen}
        title="Obrnuti izračun (iz bankinog EKS-a ili rate)"
        description="Kada banka navede efektivnu kamatnu stopu (EKS) ili mjesečnu ratu, pronađite tačnu nominalnu kamatnu stopu (NKS) uz vaše troškove obrade i vođenja."
        onClose={() => setReverseOpen(false)}
        footer={
          <>
            <Button variant="secondary" onClick={() => setReverseOpen(false)}>Odustani</Button>
            <Button variant="primary" disabled={reverseSolveMutation.isPending} onClick={() => reverseSolveMutation.mutate()}>
              {reverseSolveMutation.isPending ? 'Računam…' : 'Izračunaj NKS'}
            </Button>
          </>
        }
      >
        {reverseError && <Notice tone="bad" className="mb-3">{reverseError}</Notice>}
        <div className="space-y-3">
          <Field label="Šta vam je banka dala?">
            <Select value={reverseMode} onChange={(e) => setReverseMode(e.target.value as 'FROM_EKS' | 'FROM_INSTALLMENT')}>
              <option value="FROM_EKS">Efektivnu kamatnu stopu (EKS u %)</option>
              <option value="FROM_INSTALLMENT">Mjesečnu ratu ({currency})</option>
            </Select>
          </Field>
          <Field
            label={reverseMode === 'FROM_EKS' ? 'Ciljani EKS (%)' : `Ciljana mjesečna rata (${currency})`}
            required
            hint="Izračun uzima u obzir trenutno unesenu glavnicu, rok i sve naknade iz formulara."
          >
            <Input value={reverseTarget} onChange={(e) => setReverseTarget(e.target.value)} />
          </Field>
        </div>
      </Modal>

      <ConfirmDialog
        open={!!deleteTarget}
        title="Obriši kreditnu ponudu"
        message={`Ponuda „${deleteTarget?.name}“ (${deleteTarget?.bankName}) se trajno briše. Ovo se ne može vratiti.`}
        confirmLabel="Obriši"
        busy={deletePlanMutation.isPending}
        onCancel={() => setDeleteTarget(null)}
        onConfirm={() => deleteTarget && deletePlanMutation.mutate(deleteTarget.id)}
      />
    </div>
  );
}
