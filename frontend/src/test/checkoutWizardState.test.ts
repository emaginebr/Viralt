// T012 (feature 018, research R1/R2): wizard params in the URL and the `resolveStep` guard.
import {
  parseWizardParams,
  resolveStep,
  wizardSearch,
  type WizardContext,
  type WizardParams,
} from '../Pages/CheckoutPage/wizardState';

const params = (overrides: Partial<WizardParams> = {}): WizardParams => ({
  plan: 'business', step: null, method: null, order: null, ...overrides,
});

const context = (overrides: Partial<WizardContext> = {}): WizardContext => ({
  plan: 'business',
  changeKind: 'upgrade',
  hasProfile: true,
  hasSavedCard: false,
  methods: ['pix', 'boleto', 'credit_card'],
  order: null,
  ...overrides,
});

const stepOf = (requested: WizardParams, ctx: WizardContext) => {
  const result = resolveStep(requested, ctx);
  if (result.kind !== 'step') throw new Error(`expected a step, got redirect ${result.to}`);
  return result.params;
};

describe('parseWizardParams', () => {
  it('reads plan, step, method and order and drops unknown values', () => {
    expect(parseWizardParams(new URLSearchParams('plan=business&step=method&method=pix&order=42'))).toEqual({
      plan: 'business', step: 'method', method: 'pix', order: 42,
    });
    expect(parseWizardParams(new URLSearchParams('plan=gold&step=x&method=cash&order=-1'))).toEqual({
      plan: null, step: null, method: null, order: null,
    });
  });

  it('never carries card data: wizardSearch only writes the four params', () => {
    expect(wizardSearch(params({ step: 'payment', method: 'credit_card' }))).toBe('plan=business&step=payment&method=credit_card');
  });
});

describe('resolveStep', () => {
  it('without a plan (or Free) goes to the plan change page', () => {
    expect(resolveStep(params({ plan: null }), context({ plan: null }))).toEqual({ kind: 'redirect', to: '/account/plan/change' });
    expect(resolveStep(params({ plan: 'free' }), context({ plan: 'free' }))).toEqual({ kind: 'redirect', to: '/account/plan/change' });
  });

  it('a downgrade goes to the confirmation of the plan change page; the current plan to /account/plan', () => {
    expect(resolveStep(params(), context({ changeKind: 'downgrade' })))
      .toEqual({ kind: 'redirect', to: '/account/plan/change?plan=business&step=confirm' });
    expect(resolveStep(params(), context({ changeKind: 'same' }))).toEqual({ kind: 'redirect', to: '/account/plan' });
  });

  it('without a step starts at "plan"', () => {
    expect(stepOf(params(), context()).step).toBe('plan');
  });

  it('without payer data, any step after "payer" goes back to "payer"', () => {
    for (const step of ['method', 'payment', 'done'] as const) {
      expect(stepOf(params({ step, method: 'pix' }), context({ hasProfile: false })).step).toBe('payer');
    }
    expect(stepOf(params({ step: 'plan' }), context({ hasProfile: false })).step).toBe('plan');
  });

  it('without a method (or an unavailable one), "payment" goes back to "method"', () => {
    expect(stepOf(params({ step: 'payment' }), context()).step).toBe('method');
    const savedGone = stepOf(params({ step: 'payment', method: 'saved_card' }), context({ hasSavedCard: false }));
    expect(savedGone).toMatchObject({ step: 'method', method: null });
    expect(stepOf(params({ step: 'payment', method: 'saved_card' }), context({ hasSavedCard: true })).step).toBe('payment');
  });

  it('"payment" without an order stays on "payment" (the charge is only created by "Gerar"/"Pagar")', () => {
    expect(stepOf(params({ step: 'payment', method: 'pix' }), context())).toEqual(params({ step: 'payment', method: 'pix' }));
  });

  it('"done" without a paid order is not reachable', () => {
    expect(stepOf(params({ step: 'done', method: 'boleto' }), context()).step).toBe('payment');
  });

  it('a paid order always leads to "done"', () => {
    const result = stepOf(params({ step: 'payment', method: 'pix', order: 7 }), context({ order: { status: 'paid', method: 'pix' } }));
    expect(result).toMatchObject({ step: 'done', order: 7 });
  });

  it('a pending order opens "payment" (also with ?order= only, plan from the order)', () => {
    const result = stepOf(params({ plan: null, order: 7 }), context({ order: { status: 'pending', method: 'boleto' } }));
    expect(result).toEqual({ plan: 'business', step: 'payment', method: 'boleto', order: 7 });
  });

  it('an expired or canceled order goes back to "method" without the order', () => {
    for (const status of ['expired', 'canceled'] as const) {
      const result = stepOf(params({ step: 'payment', method: 'pix', order: 7 }), context({ order: { status, method: 'pix' } }));
      expect(result).toMatchObject({ step: 'method', order: null });
    }
  });

  it('an order that cannot be loaded is dropped', () => {
    expect(stepOf(params({ step: 'payment', method: 'pix', order: 7 }), context({ order: null })))
      .toMatchObject({ step: 'payment', order: null });
  });
});
