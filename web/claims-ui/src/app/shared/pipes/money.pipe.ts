import { formatCurrency, getCurrencySymbol } from '@angular/common';
import { LOCALE_ID, Pipe, PipeTransform, inject } from '@angular/core';
import { EmptyValue } from '../../core/constants/display-labels';
import { DefaultCurrency, MoneyDigits } from '../../core/constants/money';

/** `12500` → `$12,500.00`; an empty value → a dash. Shared by the pipe and code that builds texts. */
export function formatMoney(
  value: number | null | undefined,
  locale: string,
  currency: string = DefaultCurrency,
  digits: string = MoneyDigits,
): string {
  if (value === null || value === undefined) {
    return EmptyValue;
  }

  const symbol = getCurrencySymbol(currency, 'narrow', locale);
  return formatCurrency(value, locale, symbol, currency, digits);
}

/**
 * Formats an amount as money. A pure pipe: Angular runs it again only when its inputs change.
 *
 * Usage: `{{ amount | money }}`, `{{ amount | money: 'EUR' }}`, `{{ limit | money: 'USD' : '1.0-0' }}`.
 */
@Pipe({ name: 'money' })
export class MoneyPipe implements PipeTransform {
  private readonly _locale = inject(LOCALE_ID);

  transform(
    value: number | null | undefined,
    currency: string = DefaultCurrency,
    digits: string = MoneyDigits,
  ): string {
    return formatMoney(value, this._locale, currency, digits);
  }
}
