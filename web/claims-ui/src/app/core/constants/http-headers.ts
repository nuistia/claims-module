/** Request headers the API reads. */
export const HttpHeaders = {
  authorization: 'Authorization',
  bearerPrefix: 'Bearer ',
  /** Ties the API's log lines and audit entries of one request together. */
  correlationId: 'X-Correlation-ID',
  /** Makes a retried write safe: the API replays the first response instead of acting twice. */
  idempotencyKey: 'Idempotency-Key',
} as const;
