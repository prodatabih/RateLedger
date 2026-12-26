import { format, isValid, parseISO } from 'date-fns';

export const EMPTY_MARK = '—';
export const UNMEASURABLE_MARK = 'n/a';

function toDate(value: Date | string | null | undefined): Date | null {
  if (!value) return null;
  const d = typeof value === 'string' ? parseISO(value) : value;
  return isValid(d) ? d : null;
}

/** Datum: dd.MM.yyyy */
export function formatDate(value: Date | string | null | undefined): string {
  const d = toDate(value);
  return d ? format(d, 'dd.MM.yyyy') : EMPTY_MARK;
}

/** Datum i vrijeme: dd.MM.yyyy. HH:mm */
export function formatDateTime(value: Date | string | null | undefined): string {
  const d = toDate(value);
  return d ? format(d, 'dd.MM.yyyy. HH:mm') : EMPTY_MARK;
}

/** Decimale: zapeta, hiljade tačkom (npr. 1.234,56) */
export function formatDecimal(value: number | null | undefined, fractionDigits = 2): string {
  if (value === null || value === undefined || Number.isNaN(value) || !Number.isFinite(value)) {
    return EMPTY_MARK;
  }
  const fixed = value.toFixed(fractionDigits);
  const [intPart, decPart] = fixed.split('.');
  const formattedInt = intPart.replace(/\B(?=(\d{3})+(?!\d))/g, '.');
  return decPart !== undefined ? `${formattedInt},${decPart}` : formattedInt;
}

export function formatMoney(value: number | null | undefined, currency = 'BAM'): string {
  const formatted = formatDecimal(value, 2);
  if (formatted === EMPTY_MARK) return EMPTY_MARK;
  return `${formatted} ${currency}`;
}

export function formatRate(value: number | null | undefined, digits = 2): string {
  if (value === null || value === undefined || Number.isNaN(value) || !Number.isFinite(value)) {
    return UNMEASURABLE_MARK;
  }
  return `${formatDecimal(value, digits)} %`;
}

export function formatEmpty(value: string | null | undefined): string {
  return value && value.trim().length > 0 ? value : EMPTY_MARK;
}

export function todayIso(): string {
  return format(new Date(), 'yyyy-MM-dd');
}
