/** API routes (spec s.10), relative to the API base URL from config.json. */
export const ApiPaths = {
  authToken: 'api/auth/token',
  authMe: 'api/auth/me',
  claims: 'api/claims',
  /** Below `claims`: the no-save intake check (decisions.md F2). */
  intakeCheck: 'intake-check',
  policiesSearch: 'api/policies/search',
  policies: 'api/policies',
  causeOfLossCodes: 'api/reference/cause-of-loss-codes',
  claimStatuses: 'api/reference/claim-statuses',
  reserveAuthority: 'api/reference/reserve-authority',
} as const;
