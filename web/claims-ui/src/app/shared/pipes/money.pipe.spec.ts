import { TestBed } from '@angular/core/testing';
import { MoneyPipe } from './money.pipe';

describe('MoneyPipe', () => {
  let pipe: MoneyPipe;

  beforeEach(() => {
    pipe = TestBed.runInInjectionContext(() => new MoneyPipe());
  });

  it('formats US dollars with two decimals by default', () => {
    expect(pipe.transform(12500)).toBe('$12,500.00');
  });

  it('keeps the minus sign of a decrease', () => {
    expect(pipe.transform(-200.5)).toBe('-$200.50');
  });

  it('takes other digits, for round limits', () => {
    expect(pipe.transform(10000, 'USD', '1.0-0')).toBe('$10,000');
  });

  it('shows a dash for an empty value', () => {
    expect(pipe.transform(null)).toBe('—');
    expect(pipe.transform(undefined)).toBe('—');
  });

  it('shows zero as money, not as empty', () => {
    expect(pipe.transform(0)).toBe('$0.00');
  });
});
