import { useEffect, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  ApiError,
  apiFetch,
  CurrentUser,
  DayCountConvention,
  fileToBase64,
  ImportInterestItemsResult,
  InterestCalculationMethod,
  InterestCaseDetail,
  InterestCaseSummary,
  InterestRateType,
  PaymentAllocationOrder,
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
  Checkbox,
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

const RATE_TYPE_LABELS: Record<InterestRateType, string> = {
  StatutoryFBiH: 'Zakonska stopa — FBiH',
  StatutoryRS: 'Zakonska stopa — RS',
  StatutoryBrcko: 'Zakonska stopa — Brčko distrikt',
  ContractualFixed: 'Ugovorna fiksna stopa',
};

const ALLOCATION_LABELS: Record<PaymentAllocationOrder, string> = {
  PrincipalFirst: 'Prvo glavnica (FIFO)',
  LegalZoo313: 'ZOO čl. 313 (troškovi → kamata → glavnica)',
  LinkedInvoiceThenFifo: 'Vezani račun → FIFO',
};

export function InterestCasesPage({ user }: { user: CurrentUser }) {
  const qc = useQueryClient();
  const canWrite = hasPermission(user.permissions, P.InterestAssignedWrite);
  const canExport = hasPermission(user.permissions, P.InterestAssignedExport);

  const [selectedTenantId, setSelectedTenantId] = useState<string>('');
  const [selectedCaseId, setSelectedCaseId] = useState<string>('');
  const [search, setSearch] = useState('');
  const [overrideCalcDate, setOverrideCalcDate] = useState<string | null>(null);
  const [activeTab, setActiveTab] = useState<'statement' | 'invoices' | 'items'>('statement');
  const [notice, setNotice] = useState<{ tone: 'good' | 'warn' | 'bad'; text: string } | null>(null);

  // Modali
  const [caseModalOpen, setCaseModalOpen] = useState(false);
  const [editingCase, setEditingCase] = useState<InterestCaseDetail | null>(null);
  const [deleteCaseTarget, setDeleteCaseTarget] = useState<InterestCaseSummary | null>(null);

  const [invoiceModalOpen, setInvoiceModalOpen] = useState(false);
  const [paymentModalOpen, setPaymentModalOpen] = useState(false);
  const [expenseModalOpen, setExpenseModalOpen] = useState(false);
  const [importModalOpen, setImportModalOpen] = useState(false);

  // Form state — predmet
  const [fCaseNumber, setFCaseNumber] = useState('');
  const [fTitle, setFTitle] = useState('');
  const [fPartnerName, setFPartnerName] = useState('');
  const [fPartnerJib, setFPartnerJib] = useState('');
  const [fPartnerAddress, setFPartnerAddress] = useState('');
  const [fCurrency, setFCurrency] = useState('BAM');
  const [fCalcDate, setFCalcDate] = useState<string | null>(todayIso());
  const [fRateType, setFRateType] = useState<InterestRateType>('StatutoryFBiH');
  const [fCustomRate, setFCustomRate] = useState('10');
  const [fMethod, setFMethod] = useState<InterestCalculationMethod>('Proportional');
  const [fDayCount, setFDayCount] = useState<DayCountConvention>('ActualActual');
  const [fAllocation, setFAllocation] = useState<PaymentAllocationOrder>('PrincipalFirst');
  const [fCap, setFCap] = useState(true);
  const [fNotes, setFNotes] = useState('');

  // Form state — račun
  const [invNumber, setInvNumber] = useState('');
  const [invIssueDate, setInvIssueDate] = useState<string | null>(todayIso());
  const [invDueDate, setInvDueDate] = useState<string | null>(todayIso());
  const [invAmount, setInvAmount] = useState('');
  const [invDesc, setInvDesc] = useState('');

  // Form state — uplata
  const [payRef, setPayRef] = useState('');
  const [payDate, setPayDate] = useState<string | null>(todayIso());
  const [payAmount, setPayAmount] = useState('');
  const [payLinkedId, setPayLinkedId] = useState('');
  const [payDesc, setPayDesc] = useState('');

  // Form state — trošak
  const [expDate, setExpDate] = useState<string | null>(todayIso());
  const [expAmount, setExpAmount] = useState('');
  const [expDesc, setExpDesc] = useState('');

  // Form state — import
  const [importFile, setImportFile] = useState<File | null>(null);
  const [importReplace, setImportReplace] = useState(false);
  const [modalError, setModalError] = useState<string | null>(null);

  const tenantsQuery = useQuery<TenantItem[]>({
    queryKey: ['tenants'],
    queryFn: () => apiFetch<TenantItem[]>('/api/v1/tenants'),
  });

  useEffect(() => {
    if (!selectedTenantId && tenantsQuery.data && tenantsQuery.data.length > 0) {
      setSelectedTenantId(tenantsQuery.data[0].id);
    }
  }, [tenantsQuery.data, selectedTenantId]);

  const activeTenant = tenantsQuery.data?.find((t) => t.id === selectedTenantId);

  const casesQuery = useQuery<InterestCaseSummary[]>({
    queryKey: ['interest-cases', selectedTenantId, search],
    enabled: !!selectedTenantId,
    queryFn: () => {
      const qs = search.trim() ? `?search=${encodeURIComponent(search.trim())}` : '';
      return apiFetch<InterestCaseSummary[]>(`/api/v1/tenants/${selectedTenantId}/interest-cases${qs}`);
    },
  });

  useEffect(() => {
    if (casesQuery.data && casesQuery.data.length > 0) {
      if (!selectedCaseId || !casesQuery.data.some((c) => c.id === selectedCaseId)) {
        setSelectedCaseId(casesQuery.data[0].id);
        setOverrideCalcDate(null);
      }
    } else if (casesQuery.data && casesQuery.data.length === 0) {
      setSelectedCaseId('');
    }
  }, [casesQuery.data, selectedCaseId]);

  const detailQuery = useQuery<InterestCaseDetail>({
    queryKey: ['interest-case-detail', selectedTenantId, selectedCaseId, overrideCalcDate],
    enabled: !!selectedTenantId && !!selectedCaseId,
    queryFn: () => {
      const qs = overrideCalcDate ? `?calculationDate=${overrideCalcDate}` : '';
      return apiFetch<InterestCaseDetail>(`/api/v1/tenants/${selectedTenantId}/interest-cases/${selectedCaseId}${qs}`);
    },
  });

  const openCreateCase = () => {
    setEditingCase(null);
    setModalError(null);
    const nextNum = `KL-${new Date().getFullYear()}-${String((casesQuery.data?.length ?? 0) + 1).padStart(3, '0')}`;
    setFCaseNumber(nextNum);
    setFTitle('');
    setFPartnerName('');
    setFPartnerJib('');
    setFPartnerAddress('');
    setFCurrency(activeTenant?.currency ?? 'BAM');
    setFCalcDate(todayIso());
    setFRateType(
      activeTenant?.jurisdiction === 'RS'
        ? 'StatutoryRS'
        : activeTenant?.jurisdiction === 'BrckoDistrikt'
          ? 'StatutoryBrcko'
          : 'StatutoryFBiH'
    );
    setFCustomRate('10');
    setFMethod('Proportional');
    setFDayCount('ActualActual');
    setFAllocation('PrincipalFirst');
    setFCap(activeTenant?.jurisdiction !== 'RS');
    setFNotes('');
    setCaseModalOpen(true);
  };

  const openEditCase = (detail: InterestCaseDetail) => {
    setEditingCase(detail);
    setModalError(null);
    setFCaseNumber(detail.caseNumber);
    setFTitle(detail.title);
    setFPartnerName(detail.partnerName);
    setFPartnerJib(detail.partnerJib ?? '');
    setFPartnerAddress(detail.partnerAddress ?? '');
    setFCurrency(detail.currency);
    setFCalcDate(detail.calculationDate);
    setFRateType(detail.rateType);
    setFCustomRate(detail.customAnnualRatePct ? String(detail.customAnnualRatePct) : '10');
    setFMethod(detail.method);
    setFDayCount(detail.dayCount);
    setFAllocation(detail.allocationOrder);
    setFCap(detail.capInterestAtPrincipal);
    setFNotes(detail.notes ?? '');
    setCaseModalOpen(true);
  };

  const saveCaseMutation = useMutation({
    mutationFn: async () => {
      const body = {
        caseNumber: fCaseNumber,
        title: fTitle,
        partnerName: fPartnerName,
        partnerJib: fPartnerJib || null,
        partnerAddress: fPartnerAddress || null,
        currency: fCurrency,
        calculationDate: fCalcDate ?? todayIso(),
        rateType: fRateType,
        customAnnualRatePct: fRateType === 'ContractualFixed' ? Number(fCustomRate.replace(',', '.')) : null,
        method: fMethod,
        dayCount: fDayCount,
        allocationOrder: fAllocation,
        capInterestAtPrincipal: fCap,
        notes: fNotes || null,
      };
      if (editingCase) {
        return apiFetch<InterestCaseDetail>(`/api/v1/tenants/${selectedTenantId}/interest-cases/${editingCase.id}`, {
          method: 'PUT',
          body: JSON.stringify(body),
        });
      }
      return apiFetch<InterestCaseDetail>(`/api/v1/tenants/${selectedTenantId}/interest-cases`, {
        method: 'POST',
        body: JSON.stringify(body),
      });
    },
    onSuccess: (saved) => {
      setCaseModalOpen(false);
      setSelectedCaseId(saved.id);
      setOverrideCalcDate(null);
      setNotice({ tone: 'good', text: editingCase ? 'Parametri kamatnog lista su ažurirani.' : `Kreiran je kamatni list ${saved.caseNumber}.` });
      qc.invalidateQueries({ queryKey: ['interest-cases', selectedTenantId] });
      qc.invalidateQueries({ queryKey: ['interest-case-detail', selectedTenantId, saved.id] });
    },
    onError: (err) => setModalError(err instanceof ApiError ? err.message : 'Snimanje nije uspjelo.'),
  });

  const deleteCaseMutation = useMutation({
    mutationFn: (id: string) =>
      apiFetch(`/api/v1/tenants/${selectedTenantId}/interest-cases/${id}`, { method: 'DELETE' }),
    onSuccess: () => {
      setDeleteCaseTarget(null);
      setSelectedCaseId('');
      setNotice({ tone: 'good', text: 'Kamatni list je obrisan.' });
      qc.invalidateQueries({ queryKey: ['interest-cases', selectedTenantId] });
    },
    onError: (err) => setNotice({ tone: 'bad', text: err instanceof ApiError ? err.message : 'Brisanje nije uspjelo.' }),
  });

  const addInvoiceMutation = useMutation({
    mutationFn: () =>
      apiFetch(`/api/v1/tenants/${selectedTenantId}/interest-cases/${selectedCaseId}/invoices`, {
        method: 'POST',
        body: JSON.stringify({
          invoiceNumber: invNumber,
          issueDate: invIssueDate ?? todayIso(),
          dueDate: invDueDate ?? invIssueDate ?? todayIso(),
          amount: Number(invAmount.replace(',', '.')),
          description: invDesc || null,
        }),
      }),
    onSuccess: () => {
      setInvoiceModalOpen(false);
      setInvNumber('');
      setInvAmount('');
      setInvDesc('');
      setNotice({ tone: 'good', text: 'Račun je dodat i kamatni list je automatski preračunat.' });
      qc.invalidateQueries({ queryKey: ['interest-case-detail', selectedTenantId, selectedCaseId] });
      qc.invalidateQueries({ queryKey: ['interest-cases', selectedTenantId] });
    },
    onError: (err) => setModalError(err instanceof ApiError ? err.message : 'Dodavanje računa nije uspjelo.'),
  });

  const deleteInvoiceMutation = useMutation({
    mutationFn: (invoiceId: string) =>
      apiFetch(`/api/v1/tenants/${selectedTenantId}/interest-cases/${selectedCaseId}/invoices/${invoiceId}`, { method: 'DELETE' }),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['interest-case-detail', selectedTenantId, selectedCaseId] });
      qc.invalidateQueries({ queryKey: ['interest-cases', selectedTenantId] });
    },
  });

  const addPaymentMutation = useMutation({
    mutationFn: () =>
      apiFetch(`/api/v1/tenants/${selectedTenantId}/interest-cases/${selectedCaseId}/payments`, {
        method: 'POST',
        body: JSON.stringify({
          referenceNumber: payRef || 'UPLATA',
          paymentDate: payDate ?? todayIso(),
          amount: Number(payAmount.replace(',', '.')),
          linkedInvoiceId: payLinkedId || null,
          description: payDesc || null,
        }),
      }),
    onSuccess: () => {
      setPaymentModalOpen(false);
      setPayRef('');
      setPayAmount('');
      setPayLinkedId('');
      setPayDesc('');
      setNotice({ tone: 'good', text: 'Uplata je evidentirana i kamatni list je automatski preračunat.' });
      qc.invalidateQueries({ queryKey: ['interest-case-detail', selectedTenantId, selectedCaseId] });
      qc.invalidateQueries({ queryKey: ['interest-cases', selectedTenantId] });
    },
    onError: (err) => setModalError(err instanceof ApiError ? err.message : 'Dodavanje uplate nije uspjelo.'),
  });

  const deletePaymentMutation = useMutation({
    mutationFn: (paymentId: string) =>
      apiFetch(`/api/v1/tenants/${selectedTenantId}/interest-cases/${selectedCaseId}/payments/${paymentId}`, { method: 'DELETE' }),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['interest-case-detail', selectedTenantId, selectedCaseId] });
      qc.invalidateQueries({ queryKey: ['interest-cases', selectedTenantId] });
    },
  });

  const addExpenseMutation = useMutation({
    mutationFn: () =>
      apiFetch(`/api/v1/tenants/${selectedTenantId}/interest-cases/${selectedCaseId}/expenses`, {
        method: 'POST',
        body: JSON.stringify({
          expenseDate: expDate ?? todayIso(),
          amount: Number(expAmount.replace(',', '.')),
          description: expDesc,
        }),
      }),
    onSuccess: () => {
      setExpenseModalOpen(false);
      setExpAmount('');
      setExpDesc('');
      setNotice({ tone: 'good', text: 'Trošak je dodat u obračun.' });
      qc.invalidateQueries({ queryKey: ['interest-case-detail', selectedTenantId, selectedCaseId] });
    },
    onError: (err) => setModalError(err instanceof ApiError ? err.message : 'Dodavanje troška nije uspjelo.'),
  });

  const deleteExpenseMutation = useMutation({
    mutationFn: (expenseId: string) =>
      apiFetch(`/api/v1/tenants/${selectedTenantId}/interest-cases/${selectedCaseId}/expenses/${expenseId}`, { method: 'DELETE' }),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['interest-case-detail', selectedTenantId, selectedCaseId] });
    },
  });

  const importMutation = useMutation({
    mutationFn: async () => {
      if (!importFile) throw new Error('Odaberite XLSX ili CSV fajl.');
      const base64 = await fileToBase64(importFile);
      return apiFetch<ImportInterestItemsResult>(
        `/api/v1/tenants/${selectedTenantId}/interest-cases/${selectedCaseId}/import`,
        {
          method: 'POST',
          body: JSON.stringify({
            fileName: importFile.name,
            fileContentBase64: base64,
            replaceExisting: importReplace,
          }),
        }
      );
    },
    onSuccess: (res) => {
      setImportModalOpen(false);
      setImportFile(null);
      setNotice({
        tone: res.warnings.length > 0 ? 'warn' : 'good',
        text: `Uvezeno: ${res.invoicesImported} računa, ${res.paymentsImported} uplata, ${res.expensesImported} troškova.` +
          (res.warnings.length > 0 ? ` Upozorenja: ${res.warnings.slice(0, 3).join(' ')}` : ''),
      });
      qc.invalidateQueries({ queryKey: ['interest-case-detail', selectedTenantId, selectedCaseId] });
      qc.invalidateQueries({ queryKey: ['interest-cases', selectedTenantId] });
    },
    onError: (err) => setModalError(err instanceof ApiError ? err.message : err instanceof Error ? err.message : 'Uvoz nije uspio.'),
  });

  if (tenantsQuery.isLoading) return <Spinner />;
  if (tenantsQuery.isError) return <ErrorNotice error={tenantsQuery.error} onRetry={() => tenantsQuery.refetch()} />;

  if (!tenantsQuery.data || tenantsQuery.data.length === 0) {
    return (
      <Card>
        <EmptyState
          title="Nema evidentiranih firmi"
          description="Prije kreiranja kamatnog lista dodajte firmu u meniju Upravljanje → Firme."
        />
      </Card>
    );
  }

  const detail = detailQuery.data;
  const stmt = detail?.statement;
  const exportQuery = overrideCalcDate ? `?calculationDate=${overrideCalcDate}` : '';

  return (
    <div className="flex flex-col gap-4">
      <div className="flex flex-wrap items-start justify-between gap-3 print:hidden">
        <div>
          <h1 className="text-xl font-semibold text-ink">Kamatni list</h1>
          <p className="text-sm text-ink-soft">
            Unesite račune i uplate za automatski obračun zakonske (FBiH / RS / Brčko distrikt) ili ugovorne zatezne kamate.
          </p>
        </div>
        <div className="flex flex-wrap items-center gap-2">
          {canWrite && (
            <Button variant="primary" onClick={openCreateCase}>
              Novi kamatni list
            </Button>
          )}
        </div>
      </div>

      {notice && <Notice tone={notice.tone}>{notice.text}</Notice>}

      {/* Izbor firme i predmeta */}
      <Card className="print:hidden">
        <Toolbar>
          <div className="flex flex-wrap items-end gap-3">
            <Field label="Firma" className="w-60">
              <Select
                value={selectedTenantId}
                onChange={(e) => {
                  setSelectedTenantId(e.target.value);
                  setSelectedCaseId('');
                }}
              >
                {tenantsQuery.data.map((t) => (
                  <option key={t.id} value={t.id}>
                    {t.name} ({t.code})
                  </option>
                ))}
              </Select>
            </Field>
            <Field label="Pretraga predmeta" className="w-56">
              <Input
                value={search}
                onChange={(e) => setSearch(e.target.value)}
                placeholder="Oznaka, naziv ili dužnik…"
              />
            </Field>
          </div>

          {casesQuery.data && casesQuery.data.length > 0 && (
            <div className="text-xs text-ink-faint">Ukupno predmeta: {casesQuery.data.length}</div>
          )}
        </Toolbar>

        {casesQuery.isLoading ? (
          <Spinner />
        ) : casesQuery.isError ? (
          <div className="p-4">
            <ErrorNotice error={casesQuery.error} onRetry={() => casesQuery.refetch()} />
          </div>
        ) : !casesQuery.data || casesQuery.data.length === 0 ? (
          <EmptyState
            title="Još nema kamatnih listova za odabranu firmu"
            description="Kreirajte prvi kamatni list, unesite račune i uplate i odmah preuzmite obračun u PDF ili Excel formatu."
            action={
              canWrite ? (
                <Button variant="primary" onClick={openCreateCase}>
                  Kreiraj prvi kamatni list
                </Button>
              ) : undefined
            }
          />
        ) : (
          <Table>
            <thead>
              <tr>
                <Th>Oznaka</Th>
                <Th>Naziv / Dužnik</Th>
                <Th>Režim stope</Th>
                <Th>Datum obračuna</Th>
                <Th numeric>Računi</Th>
                <Th numeric>Uplate</Th>
                <Th>Radnje</Th>
              </tr>
            </thead>
            <tbody>
              {casesQuery.data.map((c) => {
                const isSelected = c.id === selectedCaseId;
                return (
                  <Tr
                    key={c.id}
                    clickable
                    onClick={() => {
                      setSelectedCaseId(c.id);
                      setOverrideCalcDate(null);
                    }}
                    className={isSelected ? 'bg-accent-wash' : ''}
                  >
                    <Td className="font-mono text-xs font-semibold">{c.caseNumber}</Td>
                    <Td>
                      <div className="font-medium text-ink">{c.title}</div>
                      <div className="text-xs text-ink-soft">{c.partnerName}</div>
                    </Td>
                    <Td>
                      <Badge tone="neutral">
                        {c.rateType === 'ContractualFixed'
                          ? `Ugovorna ${formatRate(c.customAnnualRatePct)}`
                          : RATE_TYPE_LABELS[c.rateType]}
                      </Badge>
                    </Td>
                    <Td className="tabular">{formatDate(c.calculationDate)}</Td>
                    <Td numeric>
                      {formatMoney(c.totalInvoiced, c.currency)}
                      <div className="text-xs text-ink-faint">{c.invoiceCount} kom</div>
                    </Td>
                    <Td numeric>
                      {formatMoney(c.totalPaid, c.currency)}
                      <div className="text-xs text-ink-faint">{c.paymentCount} kom</div>
                    </Td>
                    <Td>
                      {canWrite && (
                        <Button
                          variant="ghost"
                          onClick={(e) => {
                            e.stopPropagation();
                            setDeleteCaseTarget(c);
                          }}
                        >
                          Obriši
                        </Button>
                      )}
                    </Td>
                  </Tr>
                );
              })}
            </tbody>
          </Table>
        )}
      </Card>

      {/* Detalj odabranog kamatnog lista */}
      {selectedCaseId && (
        detailQuery.isLoading ? (
          <Card><Spinner label="Preračunavam kamatni list…" /></Card>
        ) : detailQuery.isError ? (
          <ErrorNotice error={detailQuery.error} onRetry={() => detailQuery.refetch()} />
        ) : detail && stmt ? (
          <>
            {/* Zaglavlje predmeta + brze akcije */}
            <Card>
              <CardHeader
                title={`${detail.caseNumber} · ${detail.title}`}
                description={`Dužnik: ${detail.partnerName}${detail.partnerJib ? ` (JIB ${detail.partnerJib})` : ''} · ${RATE_TYPE_LABELS[detail.rateType]}${detail.rateType === 'ContractualFixed' ? ` (${formatRate(detail.customAnnualRatePct)})` : ''} · ${ALLOCATION_LABELS[detail.allocationOrder]}`}
                actions={
                  <div className="flex flex-wrap items-center gap-2 print:hidden">
                    {canWrite && (
                      <>
                        <Button variant="secondary" onClick={() => { setModalError(null); setInvoiceModalOpen(true); }}>
                          + Račun
                        </Button>
                        <Button variant="secondary" onClick={() => { setModalError(null); setPaymentModalOpen(true); }}>
                          + Uplata
                        </Button>
                        <Button variant="secondary" onClick={() => { setModalError(null); setExpenseModalOpen(true); }}>
                          + Trošak
                        </Button>
                        <Button variant="secondary" onClick={() => { setModalError(null); setImportModalOpen(true); }}>
                          Uvoz Excel/CSV
                        </Button>
                        <Button variant="ghost" onClick={() => openEditCase(detail)}>
                          Postavke
                        </Button>
                      </>
                    )}
                    {canExport && (
                      <>
                        <a
                          href={`/api/v1/tenants/${selectedTenantId}/interest-cases/${detail.id}/export/pdf${exportQuery}`}
                          className="inline-flex items-center rounded border border-rule-strong bg-surface px-3 py-1.5 text-sm font-medium text-ink hover:bg-surface-2"
                        >
                          PDF list
                        </a>
                        <a
                          href={`/api/v1/tenants/${selectedTenantId}/interest-cases/${detail.id}/export/excel${exportQuery}`}
                          className="inline-flex items-center rounded border border-rule-strong bg-surface px-3 py-1.5 text-sm font-medium text-ink hover:bg-surface-2"
                        >
                          Excel
                        </a>
                      </>
                    )}
                    <Button variant="ghost" onClick={() => window.print()}>
                      Štampaj
                    </Button>
                  </div>
                }
              />

              {/* Presjek na proizvoljni datum */}
              <Toolbar className="print:hidden">
                <div className="flex flex-wrap items-end gap-3">
                  <Field label="Presjek obračuna na datum" className="w-52">
                    <DateInput
                      value={overrideCalcDate ?? detail.calculationDate}
                      onChange={(iso) => setOverrideCalcDate(iso)}
                    />
                  </Field>
                  {overrideCalcDate && overrideCalcDate !== detail.calculationDate && (
                    <Button variant="ghost" onClick={() => setOverrideCalcDate(null)}>
                      Vrati na sačuvani datum ({formatDate(detail.calculationDate)})
                    </Button>
                  )}
                </div>

                <div className="inline-flex rounded border border-rule bg-ground p-0.5 text-xs">
                  {(
                    [
                      ['statement', 'Kamatni list (hronološki)'],
                      ['invoices', `Po računima (${stmt.invoiceSummaries.length})`],
                      ['items', `Unesene stavke (${detail.invoices.length + detail.payments.length + detail.expenses.length})`],
                    ] as const
                  ).map(([key, label]) => (
                    <button
                      key={key}
                      type="button"
                      onClick={() => setActiveTab(key)}
                      className={`rounded px-2.5 py-1 font-medium cursor-pointer transition-colors ${
                        activeTab === key ? 'bg-accent text-on-accent' : 'text-ink-soft hover:text-ink'
                      }`}
                    >
                      {label}
                    </button>
                  ))}
                </div>
              </Toolbar>

              {/* KPI sažetak */}
              <div className="grid grid-cols-2 gap-3 p-4 sm:grid-cols-3 lg:grid-cols-6">
                <KpiCard label="Ukupno fakturisano" value={formatMoney(stmt.totalInvoiced, stmt.currency)} />
                <KpiCard label="Ukupno uplaćeno" value={formatMoney(stmt.totalPaid, stmt.currency)} tone="good" />
                <KpiCard label="Preostala glavnica" value={formatMoney(stmt.remainingPrincipal, stmt.currency)} />
                <KpiCard
                  label="Obračunata kamata"
                  value={formatMoney(stmt.totalAccruedInterest, stmt.currency)}
                  subtext={stmt.totalCappedReduction > 0 ? `Ograničeno (čl. 3): -${formatDecimal(stmt.totalCappedReduction)}` : `Prosj. stopa: ${formatRate(stmt.weightedAverageRatePct)}`}
                  tone="warn"
                />
                <KpiCard label="Preostala kamata" value={formatMoney(stmt.remainingInterest, stmt.currency)} tone="warn" />
                <KpiCard
                  label="Ukupan dug na dan"
                  value={formatMoney(stmt.grandTotalDue, stmt.currency)}
                  subtext={`Datum: ${formatDate(stmt.calculationDate)}`}
                  tone="accent"
                />
              </div>

              {stmt.totalCappedReduction > 0 && (
                <div className="px-4 pb-3">
                  <Notice tone="warn">
                    Primijenjeno je zakonsko ograničenje kamate na iznos glavnice (član 3. Zakona FBiH) — obračunata kamata je umanjena za {formatMoney(stmt.totalCappedReduction, stmt.currency)}.
                  </Notice>
                </div>
              )}

              {/* Tab 1: Hronološki kamatni list */}
              {activeTab === 'statement' && (
                stmt.timelineRows.length === 0 ? (
                  <EmptyState
                    title="Nema stavki za obračun"
                    description="Dodajte najmanje jedan račun (ili uvezite Excel/CSV fajl) kako bi sistem izračunao kamatni list."
                    action={
                      canWrite ? (
                        <Button variant="primary" onClick={() => { setModalError(null); setInvoiceModalOpen(true); }}>
                          Dodaj prvi račun
                        </Button>
                      ) : undefined
                    }
                  />
                ) : (
                  <Table>
                    <thead>
                      <tr>
                        <Th numeric>#</Th>
                        <Th>Period od</Th>
                        <Th>Period do</Th>
                        <Th numeric>Dani</Th>
                        <Th>Dokument</Th>
                        <Th>Opis promjene</Th>
                        <Th numeric>Duguje</Th>
                        <Th numeric>Potražuje</Th>
                        <Th numeric>Osnovica</Th>
                        <Th numeric>Stopa</Th>
                        <Th numeric>Kamata</Th>
                        <Th numeric>Nepl. kamata</Th>
                        <Th numeric>Ukupan dug</Th>
                      </tr>
                    </thead>
                    <tbody>
                      {stmt.timelineRows.map((row) => (
                        <Tr
                          key={row.sequence}
                          className={
                            row.eventType === 'RACUN'
                              ? 'bg-surface-2/60 font-medium'
                              : row.eventType === 'UPLATA'
                                ? 'bg-good-wash/40'
                                : ''
                          }
                        >
                          <Td numeric className="text-ink-faint">{row.sequence}</Td>
                          <Td className="tabular whitespace-nowrap">{formatDate(row.periodFrom)}</Td>
                          <Td className="tabular whitespace-nowrap">{formatDate(row.periodTo)}</Td>
                          <Td numeric>{row.days > 0 ? row.days : '—'}</Td>
                          <Td className="font-mono text-xs">{row.documentNumber}</Td>
                          <Td>{row.description}</Td>
                          <Td numeric>{row.debitAmount > 0 ? formatDecimal(row.debitAmount) : '—'}</Td>
                          <Td numeric className="text-good">{row.creditAmount > 0 ? formatDecimal(row.creditAmount) : '—'}</Td>
                          <Td numeric>{formatDecimal(row.principalBase)}</Td>
                          <Td numeric>{formatRate(row.annualRatePct)}</Td>
                          <Td numeric className={row.periodInterest > 0 ? 'font-medium text-warn' : ''}>
                            {row.periodInterest > 0 ? formatDecimal(row.periodInterest) : '—'}
                          </Td>
                          <Td numeric>{formatDecimal(row.cumulativeUnpaidInterest)}</Td>
                          <Td numeric className="font-semibold">{formatDecimal(row.totalBalance)}</Td>
                        </Tr>
                      ))}
                    </tbody>
                  </Table>
                )
              )}

              {/* Tab 2: Pregled po računima */}
              {activeTab === 'invoices' && (
                stmt.invoiceSummaries.length === 0 ? (
                  <EmptyState title="Nema unesenih računa" description="Dodajte račune da vidite pojedinačni status i kamatu po svakom računu." />
                ) : (
                  <Table>
                    <thead>
                      <tr>
                        <Th>Broj računa</Th>
                        <Th>Izdato</Th>
                        <Th>Dospijeće</Th>
                        <Th numeric>Iznos</Th>
                        <Th numeric>Plaćena gl.</Th>
                        <Th numeric>Preostala gl.</Th>
                        <Th numeric>Dani kašnjenja</Th>
                        <Th numeric>Obrač. kamata</Th>
                        <Th numeric>Preostala kam.</Th>
                        <Th>Status</Th>
                      </tr>
                    </thead>
                    <tbody>
                      {stmt.invoiceSummaries.map((inv) => (
                        <Tr key={inv.invoiceId}>
                          <Td className="font-mono text-xs font-semibold">{inv.invoiceNumber}</Td>
                          <Td className="tabular">{formatDate(inv.issueDate)}</Td>
                          <Td className="tabular">{formatDate(inv.dueDate)}</Td>
                          <Td numeric>{formatDecimal(inv.originalAmount)}</Td>
                          <Td numeric className="text-good">{formatDecimal(inv.paidPrincipal)}</Td>
                          <Td numeric className="font-medium">{formatDecimal(inv.remainingPrincipal)}</Td>
                          <Td numeric>{inv.delayDays}</Td>
                          <Td numeric className="text-warn">
                            {formatDecimal(inv.accruedInterest)}
                            {inv.wasCapped && <span className="ml-1 text-xs">(cap)</span>}
                          </Td>
                          <Td numeric className="font-semibold">{formatDecimal(inv.remainingInterest)}</Td>
                          <Td>
                            <Badge
                              tone={
                                inv.status === 'Zatvoreno'
                                  ? 'good'
                                  : inv.status === 'Nije dospjelo'
                                    ? 'neutral'
                                    : inv.status === 'Djelimično'
                                      ? 'warn'
                                      : 'bad'
                              }
                            >
                              {inv.status}
                            </Badge>
                          </Td>
                        </Tr>
                      ))}
                    </tbody>
                  </Table>
                )
              )}

              {/* Tab 3: Unesene stavke (računi, uplate, troškovi) */}
              {activeTab === 'items' && (
                <div className="space-y-4 p-4">
                  <div>
                    <h3 className="mb-2 text-sm font-semibold text-ink">Računi ({detail.invoices.length})</h3>
                    {detail.invoices.length === 0 ? (
                      <p className="text-sm text-ink-soft">Nema unesenih računa.</p>
                    ) : (
                      <Table>
                        <thead>
                          <tr>
                            <Th>Broj računa</Th>
                            <Th>Datum izdavanja</Th>
                            <Th>Dospijeće</Th>
                            <Th numeric>Iznos</Th>
                            <Th>Opis</Th>
                            {canWrite && <Th>Radnja</Th>}
                          </tr>
                        </thead>
                        <tbody>
                          {detail.invoices.map((inv) => (
                            <Tr key={inv.id}>
                              <Td className="font-mono text-xs">{inv.invoiceNumber}</Td>
                              <Td className="tabular">{formatDate(inv.issueDate)}</Td>
                              <Td className="tabular">{formatDate(inv.dueDate)}</Td>
                              <Td numeric>{formatMoney(inv.amount, detail.currency)}</Td>
                              <Td>{inv.description || '—'}</Td>
                              {canWrite && (
                                <Td>
                                  <Button variant="ghost" onClick={() => deleteInvoiceMutation.mutate(inv.id)}>
                                    Ukloni
                                  </Button>
                                </Td>
                              )}
                            </Tr>
                          ))}
                        </tbody>
                      </Table>
                    )}
                  </div>

                  <div>
                    <h3 className="mb-2 text-sm font-semibold text-ink">Plaćanja / Uplate ({detail.payments.length})</h3>
                    {detail.payments.length === 0 ? (
                      <p className="text-sm text-ink-soft">Nema unesenih uplata.</p>
                    ) : (
                      <Table>
                        <thead>
                          <tr>
                            <Th>Referenca / Izvod</Th>
                            <Th>Datum uplate</Th>
                            <Th numeric>Iznos</Th>
                            <Th>Vezani račun</Th>
                            <Th>Opis</Th>
                            {canWrite && <Th>Radnja</Th>}
                          </tr>
                        </thead>
                        <tbody>
                          {detail.payments.map((p) => {
                            const linked = detail.invoices.find((i) => i.id === p.linkedInvoiceId);
                            return (
                              <Tr key={p.id}>
                                <Td className="font-mono text-xs">{p.referenceNumber}</Td>
                                <Td className="tabular">{formatDate(p.paymentDate)}</Td>
                                <Td numeric className="text-good">{formatMoney(p.amount, detail.currency)}</Td>
                                <Td className="font-mono text-xs">{linked ? linked.invoiceNumber : 'Automatski (FIFO)'}</Td>
                                <Td>{p.description || '—'}</Td>
                                {canWrite && (
                                  <Td>
                                    <Button variant="ghost" onClick={() => deletePaymentMutation.mutate(p.id)}>
                                      Ukloni
                                    </Button>
                                  </Td>
                                )}
                              </Tr>
                            );
                          })}
                        </tbody>
                      </Table>
                    )}
                  </div>

                  {detail.expenses.length > 0 && (
                    <div>
                      <h3 className="mb-2 text-sm font-semibold text-ink">Troškovi postupka / opomena ({detail.expenses.length})</h3>
                      <Table>
                        <thead>
                          <tr>
                            <Th>Datum</Th>
                            <Th numeric>Iznos</Th>
                            <Th>Opis</Th>
                            {canWrite && <Th>Radnja</Th>}
                          </tr>
                        </thead>
                        <tbody>
                          {detail.expenses.map((ex) => (
                            <Tr key={ex.id}>
                              <Td className="tabular">{formatDate(ex.expenseDate)}</Td>
                              <Td numeric>{formatMoney(ex.amount, detail.currency)}</Td>
                              <Td>{ex.description}</Td>
                              {canWrite && (
                                <Td>
                                  <Button variant="ghost" onClick={() => deleteExpenseMutation.mutate(ex.id)}>
                                    Ukloni
                                  </Button>
                                </Td>
                              )}
                            </Tr>
                          ))}
                        </tbody>
                      </Table>
                    </div>
                  )}
                </div>
              )}
            </Card>
          </>
        ) : null
      )}

      {/* Modal: Novi / Uredi kamatni list */}
      <Modal
        open={caseModalOpen}
        wide
        title={editingCase ? `Postavke kamatnog lista ${editingCase.caseNumber}` : 'Novi kamatni list'}
        onClose={() => setCaseModalOpen(false)}
        footer={
          <>
            <Button variant="secondary" onClick={() => setCaseModalOpen(false)}>Odustani</Button>
            <Button variant="primary" disabled={saveCaseMutation.isPending} onClick={() => saveCaseMutation.mutate()}>
              {saveCaseMutation.isPending ? 'Snimam…' : 'Sačuvaj'}
            </Button>
          </>
        }
      >
        {modalError && <Notice tone="bad" className="mb-3">{modalError}</Notice>}
        <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
          <Field label="Oznaka predmeta" required>
            <Input value={fCaseNumber} onChange={(e) => setFCaseNumber(e.target.value)} placeholder="KL-2026-001" />
          </Field>
          <Field label="Naziv obračuna" required>
            <Input value={fTitle} onChange={(e) => setFTitle(e.target.value)} placeholder="npr. Obračun zatezne kamate — Kupac X" />
          </Field>
          <Field label="Naziv dužnika / partnera" required>
            <Input value={fPartnerName} onChange={(e) => setFPartnerName(e.target.value)} placeholder="npr. Partner d.o.o." />
          </Field>
          <Field label="JIB dužnika">
            <Input value={fPartnerJib} onChange={(e) => setFPartnerJib(e.target.value)} placeholder="4200000000000" />
          </Field>
          <Field label="Adresa dužnika">
            <Input value={fPartnerAddress} onChange={(e) => setFPartnerAddress(e.target.value)} />
          </Field>
          <Field label="Valuta" required>
            <Select value={fCurrency} onChange={(e) => setFCurrency(e.target.value)}>
              <option value="BAM">BAM (KM)</option>
              <option value="EUR">EUR</option>
              <option value="USD">USD</option>
            </Select>
          </Field>
          <Field label="Datum obračuna (presjeka)" required>
            <DateInput value={fCalcDate} onChange={setFCalcDate} />
          </Field>
          <Field label="Režim kamatne stope" required>
            <Select value={fRateType} onChange={(e) => setFRateType(e.target.value as InterestRateType)}>
              <option value="StatutoryFBiH">Zakonska zatezna kamata — FBiH</option>
              <option value="StatutoryRS">Zakonska zatezna kamata — RS</option>
              <option value="StatutoryBrcko">Zakonska zatezna kamata — Brčko distrikt</option>
              <option value="ContractualFixed">Ugovorna fiksna stopa (%)</option>
            </Select>
          </Field>
          {fRateType === 'ContractualFixed' && (
            <Field label="Ugovorna godišnja stopa (%)" required>
              <Input value={fCustomRate} onChange={(e) => setFCustomRate(e.target.value)} placeholder="npr. 8,5" />
            </Field>
          )}
          <Field label="Metod obračuna">
            <Select value={fMethod} onChange={(e) => setFMethod(e.target.value as InterestCalculationMethod)}>
              <option value="Proportional">Proporcionalni (prosti — standard BiH)</option>
              <option value="Conformal">Konformni (složeni)</option>
            </Select>
          </Field>
          <Field label="Brojanje dana u godini">
            <Select value={fDayCount} onChange={(e) => setFDayCount(e.target.value as DayCountConvention)}>
              <option value="ActualActual">Actual / 365-366 (stvarni dani)</option>
              <option value="Actual365">Actual / 365 fiksno</option>
              <option value="Actual360">Actual / 360 (bankarski)</option>
            </Select>
          </Field>
          <Field label="Redoslijed zatvaranja uplata">
            <Select value={fAllocation} onChange={(e) => setFAllocation(e.target.value as PaymentAllocationOrder)}>
              <option value="PrincipalFirst">Prvo glavnica (FIFO po dospijeću)</option>
              <option value="LegalZoo313">ZOO čl. 313 (troškovi → kamata → glavnica)</option>
              <option value="LinkedInvoiceThenFifo">Vezani račun prvo → FIFO</option>
            </Select>
          </Field>
        </div>
        <div className="mt-3">
          <Checkbox
            label="Ograniči obračunatu kamatu na iznos glavnice (čl. 3. Zakona o visini stope zatezne kamate FBiH)"
            checked={fCap}
            onChange={(e) => setFCap(e.target.checked)}
          />
        </div>
        <div className="mt-3">
          <Field label="Napomena">
            <Textarea rows={2} value={fNotes} onChange={(e) => setFNotes(e.target.value)} />
          </Field>
        </div>
      </Modal>

      {/* Modal: Dodaj račun */}
      <Modal
        open={invoiceModalOpen}
        title="Dodaj račun u kamatni list"
        onClose={() => setInvoiceModalOpen(false)}
        footer={
          <>
            <Button variant="secondary" onClick={() => setInvoiceModalOpen(false)}>Odustani</Button>
            <Button variant="primary" disabled={addInvoiceMutation.isPending} onClick={() => addInvoiceMutation.mutate()}>
              {addInvoiceMutation.isPending ? 'Dodajem…' : 'Dodaj račun'}
            </Button>
          </>
        }
      >
        {modalError && <Notice tone="bad" className="mb-3">{modalError}</Notice>}
        <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
          <Field label="Broj računa" required>
            <Input value={invNumber} onChange={(e) => setInvNumber(e.target.value)} placeholder="npr. RN-2025-104" />
          </Field>
          <Field label={`Iznos (${detail?.currency ?? 'BAM'})`} required>
            <Input value={invAmount} onChange={(e) => setInvAmount(e.target.value)} placeholder="npr. 5000,00" />
          </Field>
          <Field label="Datum izdavanja" required>
            <DateInput value={invIssueDate} onChange={setInvIssueDate} />
          </Field>
          <Field label="Datum dospijeća" required hint="Kamata počinje teći narednog dana.">
            <DateInput value={invDueDate} onChange={setInvDueDate} />
          </Field>
          <Field label="Opis" className="sm:col-span-2">
            <Input value={invDesc} onChange={(e) => setInvDesc(e.target.value)} placeholder="Opciono: opis fakture" />
          </Field>
        </div>
      </Modal>

      {/* Modal: Dodaj uplatu */}
      <Modal
        open={paymentModalOpen}
        title="Dodaj uplatu / plaćanje"
        onClose={() => setPaymentModalOpen(false)}
        footer={
          <>
            <Button variant="secondary" onClick={() => setPaymentModalOpen(false)}>Odustani</Button>
            <Button variant="primary" disabled={addPaymentMutation.isPending} onClick={() => addPaymentMutation.mutate()}>
              {addPaymentMutation.isPending ? 'Dodajem…' : 'Dodaj uplatu'}
            </Button>
          </>
        }
      >
        {modalError && <Notice tone="bad" className="mb-3">{modalError}</Notice>}
        <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
          <Field label="Broj izvoda / referenca">
            <Input value={payRef} onChange={(e) => setPayRef(e.target.value)} placeholder="npr. IZV-045" />
          </Field>
          <Field label={`Iznos uplate (${detail?.currency ?? 'BAM'})`} required>
            <Input value={payAmount} onChange={(e) => setPayAmount(e.target.value)} placeholder="npr. 2500,00" />
          </Field>
          <Field label="Datum uplate" required>
            <DateInput value={payDate} onChange={setPayDate} />
          </Field>
          <Field label="Vezani račun (opciono)">
            <Select value={payLinkedId} onChange={(e) => setPayLinkedId(e.target.value)}>
              <option value="">Automatsko zatvaranje (FIFO)</option>
              {detail?.invoices.map((i) => (
                <option key={i.id} value={i.id}>
                  {i.invoiceNumber} ({formatMoney(i.amount, detail.currency)})
                </option>
              ))}
            </Select>
          </Field>
          <Field label="Opis" className="sm:col-span-2">
            <Input value={payDesc} onChange={(e) => setPayDesc(e.target.value)} placeholder="Opciono: djelimična uplata" />
          </Field>
        </div>
      </Modal>

      {/* Modal: Dodaj trošak */}
      <Modal
        open={expenseModalOpen}
        title="Dodaj trošak opomene ili postupka"
        onClose={() => setExpenseModalOpen(false)}
        footer={
          <>
            <Button variant="secondary" onClick={() => setExpenseModalOpen(false)}>Odustani</Button>
            <Button variant="primary" disabled={addExpenseMutation.isPending} onClick={() => addExpenseMutation.mutate()}>
              {addExpenseMutation.isPending ? 'Dodajem…' : 'Dodaj trošak'}
            </Button>
          </>
        }
      >
        {modalError && <Notice tone="bad" className="mb-3">{modalError}</Notice>}
        <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
          <Field label="Datum troška" required>
            <DateInput value={expDate} onChange={setExpDate} />
          </Field>
          <Field label={`Iznos (${detail?.currency ?? 'BAM'})`} required>
            <Input value={expAmount} onChange={(e) => setExpAmount(e.target.value)} placeholder="npr. 50,00" />
          </Field>
          <Field label="Opis troška" required className="sm:col-span-2">
            <Input value={expDesc} onChange={(e) => setExpDesc(e.target.value)} placeholder="npr. Sudska taksa / trošak opomene" />
          </Field>
        </div>
      </Modal>

      {/* Modal: Excel / CSV uvoz */}
      <Modal
        open={importModalOpen}
        title="Uvoz računa i uplata (Excel / CSV)"
        description="Uvezite više računa, uplata i troškova jednim fajlom."
        onClose={() => setImportModalOpen(false)}
        footer={
          <>
            <Button variant="secondary" onClick={() => setImportModalOpen(false)}>Odustani</Button>
            <Button variant="primary" disabled={!importFile || importMutation.isPending} onClick={() => importMutation.mutate()}>
              {importMutation.isPending ? 'Uvozim…' : 'Uvezi stavke'}
            </Button>
          </>
        }
      >
        {modalError && <Notice tone="bad" className="mb-3">{modalError}</Notice>}
        <div className="space-y-3">
          <Notice tone="accent">
            Preuzmite gotov Excel šablon sa tačnim kolonama:{' '}
            <a
              href={`/api/v1/tenants/${selectedTenantId}/interest-cases/import-template`}
              className="font-semibold underline"
            >
              Preuzmi kamatni_list_sablon.xlsx
            </a>
          </Notice>
          <Field label="Odaberite fajl (.xlsx ili .csv)" required>
            <Input
              type="file"
              accept=".xlsx,.csv,.txt"
              onChange={(e) => setImportFile(e.target.files?.[0] ?? null)}
            />
          </Field>
          <Checkbox
            label="Zamijeni postojeće stavke u ovom kamatnom listu"
            checked={importReplace}
            onChange={(e) => setImportReplace(e.target.checked)}
          />
        </div>
      </Modal>

      <ConfirmDialog
        open={!!deleteCaseTarget}
        title="Obriši kamatni list"
        message={`Kamatni list ${deleteCaseTarget?.caseNumber} (${deleteCaseTarget?.title}) se trajno briše zajedno sa svim računima i uplatama. Ovo se ne može vratiti.`}
        confirmLabel="Obriši"
        busy={deleteCaseMutation.isPending}
        onCancel={() => setDeleteCaseTarget(null)}
        onConfirm={() => deleteCaseTarget && deleteCaseMutation.mutate(deleteCaseTarget.id)}
      />
    </div>
  );
}
