/** Route path segments, so links and route definitions share one spelling. */
export const AppPaths = {
  claims: 'claims',
  newClaim: 'new',
  claimIdParam: 'id',
} as const;

/** Keys of the router's navigation state (`history.state`). */
export const NavigationStateKeys = {
  /** The dashboard URL a claim was opened from, for the claim's Back link. */
  returnUrl: 'returnUrl',
} as const;
