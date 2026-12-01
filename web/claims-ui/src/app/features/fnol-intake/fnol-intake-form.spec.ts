import { Policy } from '../../api/models';
import {
  copyPartyForm,
  createLossDetailsForm,
  createPartiesAndRisksForm,
  createPartyForm,
  createReserveForm,
  createRiskObjectForm,
  fieldError,
  hasClaimant,
  inForceStatus,
  lossDateTime,
  minTrimmedLength,
  partyName,
  revalidateNames,
  toCreateClaimCommand,
} from './fnol-intake-form';
import { FormControl } from '@angular/forms';
import { FnolLabels } from '../../core/constants/fnol-intake';
import { ServerErrorKey } from '../../shared/forms/server-errors';

/** POL-2024-001001 (spec s.5.5): 2024-01-01 to 2026-12-31. */
const Meridian: Policy = {
  id: 'p1',
  policyNumber: 'POL-2024-001001',
  clientName: 'Meridian Transport LLC',
  effectiveDate: '2024-01-01',
  expirationDate: '2026-12-31',
  status: 'Active',
  coverageTypes: ['Vehicle', 'Cargo'],
};

const Now = new Date('2026-06-15T12:00:00Z');

describe('FNOL intake form', () => {
  describe('lossDateTime', () => {
    it('takes the day from the date and the hours and minutes from the time', () => {
      const result = lossDateTime(new Date(2025, 5, 15), new Date(2000, 0, 1, 10, 30, 45));

      expect(result).toEqual(new Date(2025, 5, 15, 10, 30, 0, 0));
    });

    it('is null until both parts are set', () => {
      expect(lossDateTime(new Date(2025, 5, 15), null)).toBeNull();
      expect(lossDateTime(null, new Date())).toBeNull();
    });
  });

  describe('loss date (BR-C-01)', () => {
    function lossDetails(date: Date, time: Date) {
      const form = createLossDetailsForm(() => Now);
      form.controls.lossTime.setValue(time);
      form.controls.lossDate.setValue(date);
      return form;
    }

    it('accepts now and one minute ago, rejects one minute from now (boundaries)', () => {
      const today = new Date(Now);
      const minute = 60_000;

      expect(lossDetails(today, new Date(Now)).controls.lossDate.hasError('inFuture')).toBe(false);
      expect(
        lossDetails(today, new Date(Now.getTime() - minute)).controls.lossDate.hasError('inFuture'),
      ).toBe(false);
      expect(
        lossDetails(today, new Date(Now.getTime() + minute)).controls.lossDate.hasError('inFuture'),
      ).toBe(true);
    });

    it('requires the date and the time', () => {
      const form = createLossDetailsForm(() => Now);

      expect(form.controls.lossDate.hasError('required')).toBe(true);
      expect(form.controls.lossTime.hasError('required')).toBe(true);
    });
  });

  describe('minTrimmedLength (BR-C-07)', () => {
    const validator = minTrimmedLength(20);

    it('accepts 20 characters and rejects 19 (boundaries)', () => {
      expect(validator(new FormControl('x'.repeat(20)))).toBeNull();
      expect(validator(new FormControl('x'.repeat(19)))).toEqual({
        minTrimmedLength: { required: 20 },
      });
    });

    it('does not count surrounding spaces', () => {
      expect(validator(new FormControl(`  ${'x'.repeat(19)}  `))).not.toBeNull();
    });
  });

  describe('policy and cause of loss', () => {
    it('need an item picked from the list, not typed text', () => {
      const form = createLossDetailsForm();
      form.controls.policy.setValue('Meridian');
      form.controls.causeOfLossCode.setValue('fire');

      expect(form.controls.policy.hasError('notPicked')).toBe(true);
      expect(form.controls.causeOfLossCode.hasError('notPicked')).toBe(true);

      form.controls.policy.setValue(Meridian);
      expect(form.controls.policy.valid).toBe(true);
    });
  });

  describe('inForceStatus (spec s.11.2 step 1)', () => {
    it.each([
      ['2023-12-31T23:59:00Z', 'outsidePeriod'],
      ['2024-01-01T00:00:00Z', 'inForce'],
      ['2026-12-31T23:59:00Z', 'inForce'],
      ['2027-01-01T00:00:00Z', 'outsidePeriod'],
    ] as const)('loss on %s is %s (boundaries, UTC day like the API)', (lossDate, expected) => {
      expect(inForceStatus(Meridian, new Date(lossDate))).toBe(expected);
    });

    it('is amber for a policy that is not active, even without a loss date', () => {
      expect(inForceStatus({ ...Meridian, status: 'Expired' }, null)).toBe('notInForce');
    });

    it('waits for a loss date on an active policy', () => {
      expect(inForceStatus(Meridian, null)).toBeNull();
    });
  });

  describe('party rows (spec s.9.3)', () => {
    it('require first and last name for a person', () => {
      const party = createPartyForm();
      party.patchValue({ role: 'Claimant', type: 'Person' });

      expect(party.controls.firstName.hasError('required')).toBe(true);
      expect(party.controls.companyName.valid).toBe(true);
    });

    it('require the company name for a company', () => {
      const party = createPartyForm();
      party.patchValue({ role: 'Claimant', type: 'Company' });
      revalidateNames(party);

      expect(party.controls.companyName.hasError('required')).toBe(true);
      expect(party.controls.firstName.valid).toBe(true);
    });

    it('check the email', () => {
      const party = createPartyForm();
      party.controls.email.setValue('not-an-email');

      expect(party.controls.email.hasError('email')).toBe(true);
    });

    it('name the card by person or company', () => {
      expect(partyName({ type: 'Person', firstName: 'Ann', lastName: 'Lee' })).toBe('Ann Lee');
      expect(partyName({ type: 'Company', companyName: 'Meridian' })).toBe('Meridian');
    });
  });

  describe('step 2', () => {
    it('is invalid while an inline row is open, so its data is not lost', () => {
      const step = createPartiesAndRisksForm();
      expect(step.valid).toBe(true);

      step.controls.partyDraft.enable();
      expect(step.hasError('draftOpen')).toBe(true);

      step.controls.partyDraft.disable();
      step.controls.riskObjectDraft.enable();
      expect(step.hasError('draftOpen')).toBe(true);
    });

    it('is valid without a claimant or a risk object: they are warnings (spec s.5.4)', () => {
      const step = createPartiesAndRisksForm();

      expect(step.valid).toBe(true);
      expect(hasClaimant(step.controls.parties)).toBe(false);
    });

    it('knows when a claimant is added', () => {
      const step = createPartiesAndRisksForm();
      const witness = createPartyForm();
      witness.patchValue({ role: 'Witness' });
      const claimant = createPartyForm();
      claimant.patchValue({ role: 'Claimant' });

      step.controls.parties.push(copyPartyForm(witness));
      expect(hasClaimant(step.controls.parties)).toBe(false);

      step.controls.parties.push(copyPartyForm(claimant));
      expect(hasClaimant(step.controls.parties)).toBe(true);
    });
  });

  describe('initial reserve (spec s.11.2 step 3, BR-R-01)', () => {
    function amountErrors(component: string | null, amount: number | null) {
      const reserve = createReserveForm().controls.initialReserve;
      reserve.setValue({ component: component as never, amount });
      reserve.controls.amount.updateValueAndValidity();
      return reserve.controls.amount.errors;
    }

    it('is optional: no component needs no amount', () => {
      expect(amountErrors(null, null)).toBeNull();
    });

    it('needs a non-zero amount once a component is chosen', () => {
      expect(amountErrors('Indemnity', null)).toEqual({ required: true });
      expect(amountErrors('Indemnity', 0)).toEqual({ zero: true });
    });

    it('accepts 0.01 and rejects -0.01 on Indemnity (boundaries)', () => {
      expect(amountErrors('Indemnity', 0.01)).toBeNull();
      expect(amountErrors('Indemnity', -0.01)).toEqual({ notPositive: true });
    });

    it('lets only SubrogationRecoverable be negative (spec s.6.1)', () => {
      expect(amountErrors('SubrogationRecoverable', -500)).toBeNull();
      expect(amountErrors('Expense', -500)).toEqual({ notPositive: true });
    });
  });

  describe('fieldError', () => {
    it('shows the API message first, then the validator text, then an override', () => {
      const control = new FormControl('');
      control.setErrors({ required: true });
      expect(fieldError(control)).toBe(FnolLabels.required);
      expect(fieldError(control, { required: 'Pick one.' })).toBe('Pick one.');

      control.setErrors({ required: true, [ServerErrorKey]: 'From the API.' });
      expect(fieldError(control)).toBe('From the API.');
    });
  });

  describe('toCreateClaimCommand (spec s.5.2)', () => {
    function filledForms() {
      const details = createLossDetailsForm(() => Now);
      details.patchValue({
        policy: Meridian,
        lossDate: new Date(2025, 5, 15),
        lossTime: new Date(2025, 5, 15, 10, 30),
        causeOfLossCode: {
          code: 'COL-VEH-COL',
          name: 'Vehicle Collision',
          perilCategory: 'Auto',
          description: null,
        },
        lossDescription: '  Truck rear-ended at a red light.  ',
        lossLocation: '   ',
        estimatedLossAmount: 12_500.5,
      });

      const parties = createPartiesAndRisksForm();
      const company = createPartyForm();
      company.patchValue({
        role: 'Claimant',
        type: 'Company',
        firstName: 'left over',
        companyName: ' Meridian ',
        email: 'claims@meridian.test',
      });
      parties.controls.parties.push(copyPartyForm(company));
      const truck = createRiskObjectForm();
      truck.patchValue({ assetType: 'Vehicle', assetDescription: ' Truck ' });
      parties.controls.riskObjects.push(truck);

      const reserve = createReserveForm();
      reserve.controls.initialReserve.setValue({ component: 'Indemnity', amount: 25_000 });
      return { details, parties, reserve };
    }

    it('builds the whole request, trimmed, with empty text as null', () => {
      const { details, parties, reserve } = filledForms();

      const command = toCreateClaimCommand(details, parties, reserve);

      expect(command).toEqual({
        policyId: 'p1',
        lossDate: new Date(2025, 5, 15, 10, 30).toISOString(),
        lossDescription: 'Truck rear-ended at a red light.',
        causeOfLossCode: 'COL-VEH-COL',
        lossLocation: null,
        estimatedLossAmount: 12_500.5,
        parties: [
          {
            role: 'Claimant',
            type: 'Company',
            firstName: null,
            lastName: null,
            companyName: 'Meridian',
            email: 'claims@meridian.test',
            phone: null,
          },
        ],
        riskObjects: [
          {
            assetType: 'Vehicle',
            assetDescription: 'Truck',
            damageDescription: null,
            assetReference: null,
            isPrimary: false,
          },
        ],
        initialReserve: { component: 'Indemnity', amount: 25_000 },
      });
    });

    it('sends no policy and no reserve with Unknown Policy on (BR-C-06)', () => {
      const { details, parties, reserve } = filledForms();
      details.controls.unknownPolicy.setValue(true);
      reserve.controls.initialReserve.disable();

      const command = toCreateClaimCommand(details, parties, reserve);

      expect(command.policyId).toBeNull();
      expect(command.initialReserve).toBeNull();
    });
  });
});
