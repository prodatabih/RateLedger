export class ApiError extends Error {
  status: number;
  code: string;
  correlationId?: string;

  constructor(status: number, code: string, message: string, correlationId?: string) {
    super(message);
    this.name = 'ApiError';
    this.status = status;
    this.code = code;
    this.correlationId = correlationId;
  }
}

const MESSAGES_BY_CODE: Record<string, string> = {
  SESSION_EXPIRED: 'Sesija je istekla — prijavite se ponovo.',
  INVALID_CREDENTIALS: 'Neispravan e-mail ili lozinka.',
  FORBIDDEN: 'Nemate pravo za ovu radnju.',
  TENANT_CODE_EXISTS: 'Šifra firme već postoji — izaberite drugu.',
  TENANT_JIB_EXISTS: 'JIB već postoji u registru firmi.',
  TENANT_NOT_FOUND: 'Firma nije pronađena.',
  CASE_NUMBER_EXISTS: 'Oznaka kamatnog lista već postoji — izaberite drugu.',
  TOKEN_LIMIT_REACHED: 'Dosegnut je limit od 10 aktivnih tokena. Opozovite neki stari token.',
  PASSWORD_CHANGE_REQUIRED: 'Prije nastavka rada morate promijeniti lozinku.',
  UNSUPPORTED_FILE_FORMAT: 'Podržani formati su XLSX i CSV.',
  INTERNAL_SERVER_ERROR: 'Došlo je do neočekivane greške na serveru. Pokušajte ponovo.',
};

type SessionExpiredListener = () => void;
let onSessionExpired: SessionExpiredListener | null = null;

export function registerSessionExpiredHandler(handler: SessionExpiredListener) {
  onSessionExpired = handler;
}

export async function apiFetch<T>(path: string, init?: RequestInit): Promise<T> {
  let response: Response;
  try {
    response = await fetch(path, {
      credentials: 'same-origin',
      ...init,
      headers: {
        ...(init?.body && !(init.body instanceof FormData) ? { 'Content-Type': 'application/json' } : {}),
        ...init?.headers,
      },
    });
  } catch {
    throw new ApiError(0, 'NETWORK_ERROR', 'Nije moguće uspostaviti vezu sa serverom. Provjerite mrežu i pokušajte ponovo.');
  }

  const headerCorrId = response.headers.get('X-Correlation-Id') ?? undefined;

  if (!response.ok) {
    let code = `HTTP_${response.status}`;
    let detail = 'Zahtjev nije uspio. Pokušajte ponovo.';
    let correlationId = headerCorrId;

    try {
      const problem = await response.json();
      if (problem && typeof problem === 'object') {
        if (typeof problem.code === 'string') code = problem.code;
        if (typeof problem.detail === 'string' && problem.detail.trim()) detail = problem.detail;
        if (typeof problem.correlationId === 'string') correlationId = problem.correlationId;
      }
    } catch {
      // nije JSON ProblemDetails
    }

    if (response.status === 401 && path !== '/api/v1/auth/login' && path !== '/api/v1/auth/me') {
      onSessionExpired?.();
    }

    const mapped = MESSAGES_BY_CODE[code] ?? detail;
    throw new ApiError(response.status, code, mapped, correlationId);
  }

  if (response.status === 204) return null as T;
  const text = await response.text();
  if (!text.trim()) return null as T;
  return JSON.parse(text) as T;
}

export function shouldRetryQuery(failureCount: number, error: unknown): boolean {
  if (failureCount >= 2) return false;
  if (error instanceof ApiError && error.status >= 400 && error.status < 500) return false;
  return true;
}

export async function fileToBase64(file: File): Promise<string> {
  const buf = await file.arrayBuffer();
  const bytes = new Uint8Array(buf);
  const chunkSize = 0x8000;
  let binary = '';
  for (let i = 0; i < bytes.length; i += chunkSize) {
    binary += String.fromCharCode(...bytes.subarray(i, i + chunkSize));
  }
  return btoa(binary);
}

// ─── Osnovni tipovi ──────────────────────────────────────────────────────────────────────

export interface CurrentUser {
  id: string;
  email: string;
  fullName: string;
  mustChangePassword: boolean;
  isLinkedToProfile: boolean;
  permissions: string[];
  maxTenantsAllowed?: number;
}

export interface ForgotPasswordResponse {
  sent: boolean;
  smtpConfigured: boolean;
  message: string;
}

export type Jurisdiction = 'FBiH' | 'RS' | 'BrckoDistrikt';

export interface TenantItem {
  id: string;
  code: string;
  name: string;
  taxIdJib: string;
  jurisdiction: Jurisdiction;
  currency: string;
  address?: string | null;
  city?: string | null;
  isActive: boolean;
  internalNotes?: string | null;
  createdAt: string;
}

// ─── Kamatni list tipovi ─────────────────────────────────────────────────────────────────

export type InterestRateType = 'StatutoryFBiH' | 'StatutoryRS' | 'StatutoryBrcko' | 'ContractualFixed';
export type InterestCalculationMethod = 'Proportional' | 'Conformal';
export type DayCountConvention = 'ActualActual' | 'Actual365' | 'Actual360';
export type PaymentAllocationOrder = 'LegalZoo313' | 'PrincipalFirst' | 'LinkedInvoiceThenFifo';

export interface InterestRateEntryItem {
  id: string;
  jurisdiction: Jurisdiction;
  effectiveFrom: string;
  effectiveTo?: string | null;
  annualRatePct: number;
  legalBasis: string;
  isSystem: boolean;
  createdAt: string;
}

export interface InterestCaseSummary {
  id: string;
  tenantId: string;
  caseNumber: string;
  title: string;
  partnerName: string;
  partnerJib?: string | null;
  currency: string;
  calculationDate: string;
  rateType: InterestRateType;
  customAnnualRatePct?: number | null;
  method: InterestCalculationMethod;
  dayCount: DayCountConvention;
  allocationOrder: PaymentAllocationOrder;
  capInterestAtPrincipal: boolean;
  invoiceCount: number;
  paymentCount: number;
  totalInvoiced: number;
  totalPaid: number;
  updatedAt: string;
}

export interface InterestInvoiceItem {
  id: string;
  invoiceNumber: string;
  issueDate: string;
  dueDate: string;
  amount: number;
  description?: string | null;
}

export interface InterestPaymentItem {
  id: string;
  referenceNumber: string;
  paymentDate: string;
  amount: number;
  linkedInvoiceId?: string | null;
  description?: string | null;
}

export interface InterestExpenseItem {
  id: string;
  expenseDate: string;
  amount: number;
  description: string;
}

export interface InterestTimelineRow {
  sequence: number;
  periodFrom: string;
  periodTo: string;
  days: number;
  eventType: string;
  documentNumber: string;
  description: string;
  debitAmount: number;
  creditAmount: number;
  principalBase: number;
  annualRatePct: number;
  daysInYear: number;
  periodInterest: number;
  interestPaidInEvent: number;
  cumulativeUnpaidInterest: number;
  remainingPrincipal: number;
  totalBalance: number;
}

export interface InterestInvoiceSummary {
  invoiceId: string;
  invoiceNumber: string;
  issueDate: string;
  dueDate: string;
  originalAmount: number;
  paidPrincipal: number;
  remainingPrincipal: number;
  accruedInterest: number;
  cappedInterestReduction: number;
  paidInterest: number;
  remainingInterest: number;
  delayDays: number;
  wasCapped: boolean;
  status: string;
}

export interface InterestStatementResult {
  caseId?: string | null;
  caseNumber: string;
  title: string;
  creditorName: string;
  creditorJib: string;
  creditorAddress?: string | null;
  partnerName: string;
  partnerJib?: string | null;
  partnerAddress?: string | null;
  currency: string;
  calculationDate: string;
  rateType: InterestRateType;
  customAnnualRatePct?: number | null;
  method: InterestCalculationMethod;
  dayCount: DayCountConvention;
  allocationOrder: PaymentAllocationOrder;
  capInterestAtPrincipal: boolean;
  totalInvoiced: number;
  totalExpenses: number;
  totalPaid: number;
  paidPrincipal: number;
  remainingPrincipal: number;
  paidExpenses: number;
  remainingExpenses: number;
  totalAccruedInterest: number;
  totalCappedReduction: number;
  paidInterest: number;
  remainingInterest: number;
  overpaymentCredit: number;
  grandTotalDue: number;
  totalOverdueDays: number;
  weightedAverageRatePct: number;
  invoiceSummaries: InterestInvoiceSummary[];
  timelineRows: InterestTimelineRow[];
  computedAt: string;
}

export interface InterestCaseDetail {
  id: string;
  tenantId: string;
  caseNumber: string;
  title: string;
  partnerName: string;
  partnerJib?: string | null;
  partnerAddress?: string | null;
  currency: string;
  calculationDate: string;
  rateType: InterestRateType;
  customAnnualRatePct?: number | null;
  method: InterestCalculationMethod;
  dayCount: DayCountConvention;
  allocationOrder: PaymentAllocationOrder;
  capInterestAtPrincipal: boolean;
  notes?: string | null;
  createdAt: string;
  updatedAt: string;
  invoices: InterestInvoiceItem[];
  payments: InterestPaymentItem[];
  expenses: InterestExpenseItem[];
  statement: InterestStatementResult;
}

export interface ImportInterestItemsResult {
  invoicesImported: number;
  paymentsImported: number;
  expensesImported: number;
  warnings: string[];
}

// ─── Planer kredita tipovi ───────────────────────────────────────────────────────────────

export type LoanRepaymentType = 'Annuity' | 'Linear';
export type LoanFeeHandling = 'DeductedUpfront' | 'CapitalizedIntoPrincipal';
export type GracePeriodMode = 'InterestOnly' | 'CapitalizeInterest';
export type ExtraPaymentEffect = 'ShortenTerm' | 'ReduceInstallment';

export interface LoanExtraPaymentItem {
  id?: string;
  monthNumber: number;
  amount: number;
  feePct: number;
  effect: ExtraPaymentEffect;
  description?: string | null;
}

export interface LoanRatePhaseItem {
  id?: string;
  fromMonth: number;
  annualRatePct: number;
  description?: string | null;
}

export interface LoanPlanSummary {
  id: string;
  tenantId: string;
  name: string;
  bankName: string;
  currency: string;
  disbursementDate: string;
  principalAmount: number;
  termMonths: number;
  nominalAnnualRatePct: number;
  bankQuotedEksPct?: number | null;
  computedEksPct: number;
  firstRegularInstallment: number;
  totalInterest: number;
  totalFeesAndCosts: number;
  totalCreditCost: number;
  totalAmountRepaid: number;
  repaymentType: LoanRepaymentType;
  updatedAt: string;
}

export interface LoanInstallmentRow {
  monthNumber: number;
  paymentDate: string;
  isGracePeriod: boolean;
  annualRatePct: number;
  openingBalance: number;
  regularInstallment: number;
  principalPaid: number;
  interestPaid: number;
  monthlyFee: number;
  insuranceCost: number;
  extraPayment: number;
  extraPaymentFee: number;
  totalCashOutflow: number;
  endingBalance: number;
  cumulativeInterest: number;
  cumulativePrincipal: number;
}

export interface LoanYearlySummaryRow {
  yearNumber: number;
  calendarYear: number;
  principalPaid: number;
  interestPaid: number;
  feesAndInsurance: number;
  extraPayments: number;
  totalOutflow: number;
  endingBalance: number;
}

export interface LoanStressScenario {
  rateDeltaPct: number;
  effectiveNominalRatePct: number;
  firstRegularInstallment: number;
  monthlyDelta: number;
  totalInterest: number;
  interestDelta: number;
  computedEksPct: number;
}

export interface LoanExtraPaymentSavings {
  baselineTotalInterest: number;
  interestSaved: number;
  baselineMonths: number;
  actualMonths: number;
  monthsSaved: number;
  totalExtraPayments: number;
  totalExtraPaymentFees: number;
}

export interface LoanCalculationResult {
  planId?: string | null;
  name: string;
  bankName: string;
  currency: string;
  disbursementDate: string;
  firstPaymentDate: string;
  principalAmount: number;
  amortizedPrincipal: number;
  netDisbursedAmount: number;
  termMonths: number;
  actualMonths: number;
  nominalAnnualRatePct: number;
  bankQuotedEksPct?: number | null;
  computedEksPct: number;
  eksDifferenceVsBankPct?: number | null;
  repaymentType: LoanRepaymentType;
  processingFeeHandling: LoanFeeHandling;
  processingFeeTotal: number;
  upfrontFeesTotal: number;
  intercalaryInterest: number;
  totalMonthlyFees: number;
  totalInsuranceCosts: number;
  totalFeesAndCosts: number;
  firstRegularInstallment: number;
  minInstallment: number;
  maxInstallment: number;
  totalInterest: number;
  totalPrincipalRepaid: number;
  totalCreditCost: number;
  totalAmountRepaid: number;
  costToPrincipalRatioPct: number;
  assessmentSummary: string;
  extraPaymentSavings?: LoanExtraPaymentSavings | null;
  stressScenarios: LoanStressScenario[];
  yearlySummary: LoanYearlySummaryRow[];
  schedule: LoanInstallmentRow[];
  computedAt: string;
}

export interface LoanPlanDetail {
  id: string;
  tenantId: string;
  name: string;
  bankName: string;
  currency: string;
  disbursementDate: string;
  firstPaymentDate?: string | null;
  principalAmount: number;
  termMonths: number;
  nominalAnnualRatePct: number;
  bankQuotedEksPct?: number | null;
  repaymentType: LoanRepaymentType;
  processingFeePct: number;
  processingFeeFixed: number;
  processingFeeHandling: LoanFeeHandling;
  monthlyAccountFee: number;
  upfrontOtherCosts: number;
  insuranceUpfront: number;
  insuranceMonthly: number;
  insuranceAnnual: number;
  gracePeriodMonths: number;
  graceMode: GracePeriodMode;
  intercalaryDays: number;
  notes?: string | null;
  createdAt: string;
  updatedAt: string;
  extraPayments: LoanExtraPaymentItem[];
  ratePhases: LoanRatePhaseItem[];
  calculation: LoanCalculationResult;
}

export interface ReverseSolveResult {
  mode: string;
  targetValue: number;
  solvedNominalAnnualRatePct: number;
  calculation: LoanCalculationResult;
}

export interface LoanComparisonItem {
  planId: string;
  name: string;
  bankName: string;
  currency: string;
  principalAmount: number;
  netDisbursedAmount: number;
  termMonths: number;
  actualMonths: number;
  repaymentType: LoanRepaymentType;
  nominalAnnualRatePct: number;
  bankQuotedEksPct?: number | null;
  computedEksPct: number;
  firstRegularInstallment: number;
  totalInterest: number;
  totalFeesAndCosts: number;
  totalCreditCost: number;
  totalAmountRepaid: number;
  costDifferenceVsBest: number;
  isBestOffer: boolean;
}

export interface LoanComparisonResult {
  tenantId: string;
  offers: LoanComparisonItem[];
  bestOfferPlanId?: string | null;
  recommendation: string;
}

// ─── Admin, Audit & MCP tipovi ───────────────────────────────────────────────────────────

export interface McpTokenItem {
  id: string;
  name: string;
  tokenPrefix: string;
  createdAt: string;
  expiresAt: string;
  lastUsedAt?: string | null;
  revokedAt?: string | null;
  status: 'aktivan' | 'opozvan' | 'istekao';
}

export interface CreatedMcpToken {
  id: string;
  name: string;
  plaintextToken: string;
  tokenPrefix: string;
  createdAt: string;
  expiresAt: string;
}

export interface AvailableMcpTool {
  name: string;
  title: string;
  description: string;
  readOnly: boolean;
  destructive: boolean;
}

export interface McpCallItem {
  id: string;
  calledAt: string;
  userEmail: string;
  tokenName?: string | null;
  toolName: string;
  argumentsJson: string;
  durationMs: number;
  rowCount: number;
  outcome: string;
  correlationId?: string | null;
}

export interface AuditLogItem {
  id: string;
  occurredAt: string;
  userEmail?: string | null;
  tenantId?: string | null;
  entityType: string;
  entityId: string;
  action: string;
  reason?: string | null;
  changesJson?: string | null;
  correlationId?: string | null;
}

export interface AdminUserItem {
  id: string;
  email: string;
  fullName: string;
  isActive: boolean;
  mustChangePassword: boolean;
  createdAt: string;
  roles: string[];
  permissionOverrides: { permission: string; isGrant: boolean }[];
  tenantAccesses: { tenantId: string; tenantName: string; tenantCode: string; accessLevel: 'ReadOnly' | 'Full' }[];
  maxTenantsAllowed?: number;
}

export interface AdminRoleItem {
  id: string;
  name: string;
  description: string;
  isSystem: boolean;
  userCount: number;
  permissions: string[];
}
