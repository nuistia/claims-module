import { HttpEventType, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { DocumentsService } from './documents.service';

describe('DocumentsService', () => {
  let service: DocumentsService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(DocumentsService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('uploads a multipart form and reports progress events (spec s.11.3 tab 4)', () => {
    const file = new File(['hello'], 'note.txt', { type: 'text/plain' });
    const events: HttpEventType[] = [];

    service
      .upload('c1', { file, documentType: 'Correspondence', notes: 'From the claimant' })
      .subscribe((event) => events.push(event.type));

    const request = http.expectOne('/api/claims/c1/documents');
    const form = request.request.body as FormData;
    expect(request.request.reportProgress).toBe(true);
    expect((form.get('file') as File).name).toBe('note.txt');
    expect(form.get('documentType')).toBe('Correspondence');
    expect(form.get('notes')).toBe('From the claimant');

    request.event({ type: HttpEventType.UploadProgress, loaded: 5, total: 5 });
    request.flush({});
    expect(events).toContain(HttpEventType.UploadProgress);
    expect(events).toContain(HttpEventType.Response);
  });

  it('asks for a fresh download link (decisions.md F8)', () => {
    service.downloadUrl('c1', 'd1').subscribe();

    http.expectOne('/api/claims/c1/documents/d1/download-url').flush({ url: 'x', expiresAt: 'y' });
  });
});
