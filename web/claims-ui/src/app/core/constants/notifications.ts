/** How long each kind of snackbar stays, in milliseconds. Errors stay longest, to be read. */
export const NotificationDurationsMs = {
  success: 4_000,
  info: 4_000,
  warning: 6_000,
  error: 8_000,
} as const;

/** The snackbar's dismiss button. */
export const NotificationDismissLabel = 'Close';

/** Panel class per severity, styled in styles/_snackbar.scss. */
export const NotificationPanelClasses = {
  success: 'snackbar-success',
  info: 'snackbar-info',
  warning: 'snackbar-warning',
  error: 'snackbar-error',
} as const;
