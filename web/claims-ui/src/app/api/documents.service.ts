import { HttpClient, HttpEvent } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { AppConfigService } from '../core/config/app-config.service';
import { ApiPaths } from '../core/constants/api-paths';
import { ClaimDocumentWithLink, DocumentDownloadLink, Guid, UploadDocumentRequest } from './models';

/** Documents of a claim (spec s.10, s.13). File bytes never pass through this app's own code. */
@Injectable({ providedIn: 'root' })
export class DocumentsService {
  private readonly _http = inject(HttpClient);
  private readonly _config = inject(AppConfigService);

  list(claimId: Guid): Observable<ClaimDocumentWithLink[]> {
    return this._http.get<ClaimDocumentWithLink[]>(this.url(claimId));
  }

  /**
   * Multipart upload. The observable emits every HTTP event, so the caller can show upload
   * progress (spec s.11.3 tab 4); the last event is the response with the new document.
   */
  upload(
    claimId: Guid,
    request: UploadDocumentRequest,
  ): Observable<HttpEvent<ClaimDocumentWithLink>> {
    const form = new FormData();
    form.append('file', request.file, request.file.name);
    form.append('documentType', request.documentType);
    if (request.notes) {
      form.append('notes', request.notes);
    }

    return this._http.post<ClaimDocumentWithLink>(this.url(claimId), form, {
      reportProgress: true,
      observe: 'events',
    });
  }

  /** A fresh one-hour link for one document (decisions.md F8). */
  downloadUrl(claimId: Guid, documentId: Guid): Observable<DocumentDownloadLink> {
    return this._http.get<DocumentDownloadLink>(this.url(claimId, documentId, 'download-url'));
  }

  private url(claimId: Guid, ...segments: string[]): string {
    return this._config.apiUrl([ApiPaths.claims, claimId, 'documents', ...segments].join('/'));
  }
}
