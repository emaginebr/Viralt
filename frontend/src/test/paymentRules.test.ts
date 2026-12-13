// T023/T027 (feature 017): local checks of the checkout fields — CPF/CNPJ check digits, Luhn,
// expiry, security code length and brand detection (Services/paymentRules.ts).
import {
  detectCardBrand,
  formatCardNumber,
  formatCpfCnpj,
  isValidCardNumber,
  isValidCnpj,
  isValidCpf,
  isValidCpfCnpj,
  isValidCvv,
  parseExpiry,
  toCardBrand,
} from '../Services/paymentRules';

describe('CPF / CNPJ', () => {
  it('accepts valid CPFs with or without mask', () => {
    expect(isValidCpf('529.982.247-25')).toBe(true);
    expect(isValidCpf('12345678909')).toBe(true);
    expect(isValidCpfCnpj('529.982.247-25')).toBe(true);
  });

  it('rejects wrong check digits, wrong lengths and repeated digits', () => {
    expect(isValidCpf('529.982.247-24')).toBe(false);
    expect(isValidCpf('12345678900')).toBe(false);
    expect(isValidCpf('1234567890')).toBe(false);
    expect(isValidCpf('111.111.111-11')).toBe(false);
    expect(isValidCpf('00000000000')).toBe(false);
  });

  it('accepts valid CNPJs and rejects invalid ones', () => {
    expect(isValidCnpj('11.222.333/0001-81')).toBe(true);
    expect(isValidCpfCnpj('11222333000181')).toBe(true);
    expect(isValidCnpj('11.222.333/0001-82')).toBe(false);
    expect(isValidCnpj('11111111111111')).toBe(false);
    expect(isValidCnpj('1122233300018')).toBe(false);
  });

  it('isValidCpfCnpj refuses other lengths', () => {
    expect(isValidCpfCnpj('')).toBe(false);
    expect(isValidCpfCnpj('123')).toBe(false);
    expect(isValidCpfCnpj('123456789012')).toBe(false);
  });

  it('masks progressively', () => {
    expect(formatCpfCnpj('52998224725')).toBe('529.982.247-25');
    expect(formatCpfCnpj('11222333000181')).toBe('11.222.333/0001-81');
  });
});

describe('card number (Luhn)', () => {
  it('accepts valid test numbers', () => {
    expect(isValidCardNumber('4111 1111 1111 1111')).toBe(true);
    expect(isValidCardNumber('5555555555554444')).toBe(true);
    expect(isValidCardNumber('378282246310005')).toBe(true);
  });

  it('rejects wrong check digit and wrong lengths', () => {
    expect(isValidCardNumber('4111111111111112')).toBe(false);
    expect(isValidCardNumber('411111111111')).toBe(false);
    expect(isValidCardNumber('41111111111111111111')).toBe(false);
    expect(isValidCardNumber('')).toBe(false);
  });

  it('groups digits (Amex 4-6-5)', () => {
    expect(formatCardNumber('4111111111111111')).toBe('4111 1111 1111 1111');
    expect(formatCardNumber('378282246310005')).toBe('3782 822463 10005');
  });
});

describe('expiry', () => {
  const now = new Date(2026, 11, 13); // December 2026

  it('accepts the current month and future dates', () => {
    expect(parseExpiry('12/26', now)).toEqual({ month: '12', year: '2026' });
    expect(parseExpiry('0130', now)).toEqual({ month: '01', year: '2030' });
  });

  it('rejects past dates, invalid months and incomplete values', () => {
    expect(parseExpiry('11/26', now)).toBeNull();
    expect(parseExpiry('12/25', now)).toBeNull();
    expect(parseExpiry('13/30', now)).toBeNull();
    expect(parseExpiry('00/30', now)).toBeNull();
    expect(parseExpiry('1/3', now)).toBeNull();
  });
});

describe('security code', () => {
  it('Amex needs 4 digits', () => {
    expect(isValidCvv('1234', 'amex')).toBe(true);
    expect(isValidCvv('123', 'amex')).toBe(false);
  });

  it('other brands take 3 digits', () => {
    expect(isValidCvv('123', 'visa')).toBe(true);
    expect(isValidCvv('12', 'visa')).toBe(false);
    expect(isValidCvv('', 'mastercard')).toBe(false);
  });
});

describe('brand detection', () => {
  it('detects by prefix', () => {
    expect(detectCardBrand('4111 1111')).toBe('visa');
    expect(detectCardBrand('5555 5555')).toBe('mastercard');
    expect(detectCardBrand('2221 0000')).toBe('mastercard');
    expect(detectCardBrand('3782 8224')).toBe('amex');
    expect(detectCardBrand('3056 9309')).toBe('diners');
    expect(detectCardBrand('6011 1111')).toBe('discover');
    expect(detectCardBrand('3530 1113')).toBe('jcb');
    expect(detectCardBrand('6362 9700')).toBe('elo');
    expect(detectCardBrand('6062 8288')).toBe('hipercard');
    expect(detectCardBrand('9999')).toBe('unknown');
    expect(detectCardBrand('')).toBe('unknown');
  });

  it('normalizes the brand names of the API', () => {
    expect(toCardBrand('VISA')).toBe('visa');
    expect(toCardBrand('MasterCard')).toBe('mastercard');
    expect(toCardBrand('AMERICAN_EXPRESS')).toBe('amex');
    expect(toCardBrand(null)).toBe('unknown');
  });
});
