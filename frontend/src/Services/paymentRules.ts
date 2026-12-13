/**
 * Local checks of the checkout fields (payment skill, PaymentCardRules / CpfCnpj): only
 * to help the user before sending — the API validates again and decides. Pure functions: nothing
 * here stores, caches or logs the values it receives.
 */

/** Keeps only the digits of a value. */
export const onlyDigits = (value: string): string => value.replace(/\D+/g, '');

const allSameDigits = (digits: string): boolean => /^(\d)\1+$/.test(digits);

/** CPF check digits (11 digits). */
export const isValidCpf = (value: string): boolean => {
  const digits = onlyDigits(value);
  if (digits.length !== 11 || allSameDigits(digits)) return false;
  const check = (length: number): number => {
    let sum = 0;
    for (let i = 0; i < length; i += 1) sum += Number(digits[i]) * (length + 1 - i);
    const rest = (sum * 10) % 11;
    return rest === 10 ? 0 : rest;
  };
  return check(9) === Number(digits[9]) && check(10) === Number(digits[10]);
};

/** CNPJ check digits (14 digits). */
export const isValidCnpj = (value: string): boolean => {
  const digits = onlyDigits(value);
  if (digits.length !== 14 || allSameDigits(digits)) return false;
  const check = (length: number): number => {
    const weights = length === 12 ? [5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2] : [6, 5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2];
    let sum = 0;
    for (let i = 0; i < length; i += 1) sum += Number(digits[i]) * weights[i];
    const rest = sum % 11;
    return rest < 2 ? 0 : 11 - rest;
  };
  return check(12) === Number(digits[12]) && check(13) === Number(digits[13]);
};

/** True for a valid CPF (11 digits) or CNPJ (14 digits). */
export const isValidCpfCnpj = (value: string): boolean => {
  const digits = onlyDigits(value);
  return digits.length === 11 ? isValidCpf(digits) : digits.length === 14 ? isValidCnpj(digits) : false;
};

/** Progressive mask: 000.000.000-00 up to 11 digits, 00.000.000/0000-00 above. */
export const formatCpfCnpj = (value: string): string => {
  const d = onlyDigits(value).slice(0, 14);
  if (d.length <= 11) {
    return d
      .replace(/^(\d{3})(\d)/, '$1.$2')
      .replace(/^(\d{3})\.(\d{3})(\d)/, '$1.$2.$3')
      .replace(/\.(\d{3})(\d{1,2})$/, '.$1-$2');
  }
  return d
    .replace(/^(\d{2})(\d)/, '$1.$2')
    .replace(/^(\d{2})\.(\d{3})(\d)/, '$1.$2.$3')
    .replace(/\.(\d{3})(\d)/, '.$1/$2')
    .replace(/(\d{4})(\d{1,2})$/, '$1-$2');
};

/** Luhn check of the card number (13–19 digits). */
export const isValidCardNumber = (value: string): boolean => {
  const digits = onlyDigits(value);
  if (digits.length < 13 || digits.length > 19) return false;
  let sum = 0;
  let double = false;
  for (let i = digits.length - 1; i >= 0; i -= 1) {
    let n = Number(digits[i]);
    if (double) {
      n *= 2;
      if (n > 9) n -= 9;
    }
    sum += n;
    double = !double;
  }
  return sum % 10 === 0;
};

/** Card brands recognized by the number prefix (only to show the icon). */
export type CardBrand = 'visa' | 'mastercard' | 'amex' | 'diners' | 'discover' | 'jcb' | 'elo' | 'hipercard' | 'unknown';

const ELO_PREFIXES = /^(4011(78|79)|43(1274|8935)|45(1416|7393|763(1|2))|50(4175|6699|67[0-7][0-9]|9[0-9]{3})|627780|63(6297|6368)|650(0(3[1-9]|[4-9][0-9])|4[0-9]{2}|5[0-2][0-9]|5(3[89]|[4-9][0-9]))|6516(5[2-9]|[6-7][0-9])|6550([0-5][0-9]))/;

/** Detects the brand from the first digits. */
export const detectCardBrand = (value: string): CardBrand => {
  const d = onlyDigits(value);
  if (!d) return 'unknown';
  if (ELO_PREFIXES.test(d)) return 'elo';
  if (/^(606282|3841)/.test(d)) return 'hipercard';
  if (/^3[47]/.test(d)) return 'amex';
  if (/^3(0[0-5]|[68])/.test(d)) return 'diners';
  if (/^35(2[89]|[3-8])/.test(d)) return 'jcb';
  if (/^(6011|65|64[4-9])/.test(d)) return 'discover';
  if (/^(5[1-5]|2(2[2-9]|[3-6]|7[01]|720))/.test(d)) return 'mastercard';
  if (/^4/.test(d)) return 'visa';
  return 'unknown';
};

/** Normalizes a brand name of the API (`VISA`, `Mastercard`…) to a `CardBrand`. */
export const toCardBrand = (value: string | null | undefined): CardBrand => {
  const v = (value ?? '').toLowerCase().replace(/[^a-z]/g, '');
  if (v.startsWith('visa')) return 'visa';
  if (v.startsWith('master')) return 'mastercard';
  if (v.startsWith('amex') || v.startsWith('americanexpress')) return 'amex';
  if (v.startsWith('diners')) return 'diners';
  if (v.startsWith('discover')) return 'discover';
  if (v.startsWith('jcb')) return 'jcb';
  if (v.startsWith('elo')) return 'elo';
  if (v.startsWith('hiper')) return 'hipercard';
  return 'unknown';
};

/** Display name of a brand ("Visa", "Mastercard"…); unknown → the raw value or "Cartão". */
export const cardBrandLabel = (value: string | null | undefined, fallback: string): string => {
  const labels: Record<CardBrand, string> = {
    visa: 'Visa', mastercard: 'Mastercard', amex: 'Amex', diners: 'Diners', discover: 'Discover',
    jcb: 'JCB', elo: 'Elo', hipercard: 'Hipercard', unknown: '',
  };
  const label = labels[toCardBrand(value)];
  return label || (value && value.trim() ? value.trim() : fallback);
};

/** Card number in groups of 4 (Amex 4-6-5), max 19 digits. */
export const formatCardNumber = (value: string): string => {
  const d = onlyDigits(value).slice(0, 19);
  if (detectCardBrand(d) === 'amex') {
    return [d.slice(0, 4), d.slice(4, 10), d.slice(10, 15)].filter(Boolean).join(' ');
  }
  return d.replace(/(\d{4})(?=\d)/g, '$1 ');
};

/** Expiry typed as MM/AA. */
export const formatExpiry = (value: string): string => {
  const d = onlyDigits(value).slice(0, 4);
  return d.length > 2 ? `${d.slice(0, 2)}/${d.slice(2)}` : d;
};

/** Splits MM/AA into `{ month: 'MM', year: 'YYYY' }`, or null when invalid or expired. */
export const parseExpiry = (value: string, now: Date = new Date()): { month: string; year: string } | null => {
  const d = onlyDigits(value);
  if (d.length !== 4) return null;
  const month = Number(d.slice(0, 2));
  const year = 2000 + Number(d.slice(2));
  if (month < 1 || month > 12) return null;
  const current = now.getFullYear() * 12 + now.getMonth();
  if (year * 12 + (month - 1) < current) return null;
  return { month: d.slice(0, 2), year: String(year) };
};

/** Security code: 3 digits (4 for Amex). */
export const isValidCvv = (value: string, brand: CardBrand): boolean => {
  const d = onlyDigits(value);
  return brand === 'amex' ? d.length === 4 : d.length === 3 || d.length === 4;
};

/** CEP 00000-000. */
export const formatPostalCode = (value: string): string => {
  const d = onlyDigits(value).slice(0, 8);
  return d.length > 5 ? `${d.slice(0, 5)}-${d.slice(5)}` : d;
};

/** Brazilian phone (10 or 11 digits) as (00) 00000-0000. */
export const formatPhone = (value: string): string => {
  const d = onlyDigits(value).slice(0, 11);
  if (d.length <= 2) return d;
  if (d.length <= 6) return `(${d.slice(0, 2)}) ${d.slice(2)}`;
  const split = d.length === 11 ? 7 : 6;
  return `(${d.slice(0, 2)}) ${d.slice(2, split)}-${d.slice(split)}`;
};
