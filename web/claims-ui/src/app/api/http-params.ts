import { HttpParams } from '@angular/common/http';

type QueryValue = string | number | boolean | readonly (string | number)[] | null | undefined;

/**
 * Query parameters from an object, leaving out empty values. An array becomes one parameter per
 * item (`?status=Draft&status=Open`), the form ASP.NET Core binds to a list.
 */
export function toHttpParams(query: object): HttpParams {
  let params = new HttpParams();
  for (const [name, value] of Object.entries(query) as [string, QueryValue][]) {
    if (value === null || value === undefined || value === '') {
      continue;
    }

    if (Array.isArray(value)) {
      for (const item of value) {
        params = params.append(name, String(item));
      }
    } else {
      params = params.set(name, String(value));
    }
  }

  return params;
}
