import { Injectable, inject } from '@angular/core';
import { MatDialog } from '@angular/material/dialog';
import { Observable } from 'rxjs';
import { ConfirmDialogWidth } from '../../core/constants/dialogs';
import { ConfirmDialog, ConfirmDialogData, ConfirmDialogResult } from './confirm-dialog';

/** Opens the confirm dialog; the observable emits the result, or `undefined` when cancelled. */
@Injectable({ providedIn: 'root' })
export class ConfirmDialogService {
  private readonly _dialog = inject(MatDialog);

  confirm(data: ConfirmDialogData): Observable<ConfirmDialogResult | undefined> {
    return this._dialog
      .open<ConfirmDialog, ConfirmDialogData, ConfirmDialogResult>(ConfirmDialog, {
        data,
        width: ConfirmDialogWidth,
        autoFocus: data.reason ? 'dialog' : 'first-tabbable',
      })
      .afterClosed();
  }
}
