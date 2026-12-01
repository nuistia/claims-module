import { DOCUMENT, DatePipe } from '@angular/common';
import { HttpEventType } from '@angular/common/http';
import { Component, DestroyRef, LOCALE_ID, inject, input, signal } from '@angular/core';
import { rxResource, takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatSelectModule } from '@angular/material/select';
import { MatTableModule } from '@angular/material/table';
import { finalize } from 'rxjs';
import { DocumentsService } from '../../../api/documents.service';
import {
  ClaimDetail,
  ClaimDocumentWithLink,
  DocumentType,
  DocumentTypes,
  Guid,
} from '../../../api/models';
import { DisplayDateTimeFormat, EmptyValue } from '../../../core/constants/display-labels';
import {
  AllowedDocumentExtensions,
  DocumentColumns,
  DocumentLabels,
  DocumentLimits,
  DocumentTypeLabels,
  FullPercent,
} from '../../../core/constants/documents';
import { ButtonSpinnerDiameter, lengthCounterLabel } from '../../../core/constants/forms';
import { problemDetailsOf } from '../../../core/http/problem-details';
import { NotificationService } from '../../../core/notifications/notification.service';
import { fieldError } from '../../../shared/forms/field-error';
import { applyServerErrors } from '../../../shared/forms/server-errors';
import { ClaimDetailState } from '../claim-detail-state';
import { fileProblem, formatFileSize, uploadPercent } from './document-rules';

/**
 * Tab 4, Documents (spec s.11.3): the claim's documents with name, type, upload date, uploader and
 * size. Download asks the API for a fresh one-hour link and opens it in a new tab (decisions.md
 * F8). Upload opens the file picker, then a row for the document type and notes, then sends the
 * multipart upload with a progress bar.
 */
@Component({
  selector: 'app-documents-tab',
  imports: [
    DatePipe,
    ReactiveFormsModule,
    MatButtonModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatProgressBarModule,
    MatProgressSpinnerModule,
    MatSelectModule,
    MatTableModule,
  ],
  templateUrl: './documents-tab.html',
  styleUrl: './documents-tab.scss',
})
export class DocumentsTab {
  readonly claim = input.required<ClaimDetail>();

  private readonly _state = inject(ClaimDetailState);
  private readonly _documents = inject(DocumentsService);
  private readonly _notifications = inject(NotificationService);
  private readonly _window = inject(DOCUMENT).defaultView;
  private readonly _locale = inject(LOCALE_ID);
  private readonly _destroyRef = inject(DestroyRef);

  protected readonly labels = DocumentLabels;
  protected readonly limits = DocumentLimits;
  protected readonly columns = DocumentColumns;
  protected readonly types = DocumentTypes;
  protected readonly typeLabels = DocumentTypeLabels;
  protected readonly accept = AllowedDocumentExtensions.join(',');
  protected readonly dateTimeFormat = DisplayDateTimeFormat;
  protected readonly emptyValue = EmptyValue;
  protected readonly spinnerDiameter = ButtonSpinnerDiameter;
  protected readonly fieldError = fieldError;
  protected readonly lengthCounter = lengthCounterLabel;
  protected readonly locked = this._state.locked;

  /** The claim's documents; rxResource loads them again on `reload()`. */
  protected readonly documents = rxResource({
    params: () => this.claim().id,
    stream: ({ params }) => this._documents.list(params),
  });

  /** The picked file, waiting for its type and notes; null while the upload row is closed. */
  protected readonly file = signal<File | null>(null);
  /** Control names match the API's form fields, so 422 messages land under them. */
  protected readonly form = new FormGroup({
    documentType: new FormControl<DocumentType | null>(null, Validators.required),
    notes: new FormControl('', {
      nonNullable: true,
      validators: Validators.maxLength(DocumentLimits.notesMaxLength),
    }),
  });

  protected readonly uploading = signal(false);
  /** Whole percent sent, or null while the browser doesn't know the size yet. */
  protected readonly progress = signal<number | null>(null);
  /** The document whose download link is being fetched. */
  protected readonly downloading = signal<Guid | null>(null);

  /** Typed here: mat-table's row variable is untyped in the template. */
  protected row(document: ClaimDocumentWithLink): ClaimDocumentWithLink {
    return document;
  }

  protected size(bytes: number): string {
    return formatFileSize(bytes, this._locale);
  }

  /** The file picker's change: checks the file, then opens the upload row. */
  protected picked(input: HTMLInputElement): void {
    const file = input.files?.item(0) ?? null;
    // Cleared, so picking the same file again fires `change` again.
    input.value = '';
    if (!file) {
      return;
    }

    const problem = fileProblem(file);
    if (problem) {
      this._notifications.warning(
        problem === 'tooLarge' ? this.labels.fileTooLarge : this.labels.fileTypeNotAllowed,
      );
      return;
    }

    this.form.reset();
    this.file.set(file);
  }

  protected cancel(): void {
    this.file.set(null);
  }

  protected upload(): void {
    const file = this.file();
    if (!file || this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    const value = this.form.getRawValue();
    this.uploading.set(true);
    this.progress.set(null);
    this._documents
      .upload(this.claim().id, {
        file,
        documentType: value.documentType!,
        notes: value.notes.trim() || null,
      })
      .pipe(
        finalize(() => this.uploading.set(false)),
        takeUntilDestroyed(this._destroyRef),
      )
      .subscribe({
        // Progress events arrive while the body is sent; the response comes last.
        next: (event) => {
          if (event.type === HttpEventType.UploadProgress) {
            this.progress.set(uploadPercent(event.loaded, event.total, FullPercent));
          } else if (event.type === HttpEventType.Response) {
            this.file.set(null);
            this._notifications.success(this.labels.uploaded);
            this.documents.reload();
            this._state.reload();
          }
        },
        // The snackbar has shown the error; a 422's field messages also go under the fields.
        error: (error: unknown) => {
          const problem = problemDetailsOf(error);
          if (problem) {
            applyServerErrors(this.form, problem);
          }
        },
      });
  }

  /**
   * Opens a fresh download link in a new tab (decisions.md F8). The tab opens at once, inside the
   * click, because browsers block a window opened later from a response; it gets the link when it
   * arrives and closes again when the request fails.
   */
  protected download(document: ClaimDocumentWithLink): void {
    const tab = this._window?.open('', '_blank') ?? null;
    if (!tab) {
      this._notifications.warning(this.labels.popupBlocked);
      return;
    }

    // The new tab gets no handle back to this app.
    tab.opener = null;
    this.downloading.set(document.id);
    this._documents
      .downloadUrl(this.claim().id, document.id)
      .pipe(
        finalize(() => this.downloading.set(null)),
        takeUntilDestroyed(this._destroyRef),
      )
      .subscribe({
        next: (link) => tab.location.assign(link.url),
        // The error interceptor has shown the snackbar.
        error: () => tab.close(),
      });
  }
}
