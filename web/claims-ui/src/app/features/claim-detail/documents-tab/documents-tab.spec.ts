import { DOCUMENT } from '@angular/common';
import { HttpEventType, HttpResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { Subject, of, throwError } from 'rxjs';
import { DocumentsService } from '../../../api/documents.service';
import { ClaimDocumentWithLink, UploadDocumentRequest } from '../../../api/models';
import { DocumentLabels, MaxDocumentSizeBytes } from '../../../core/constants/documents';
import { NotificationService } from '../../../core/notifications/notification.service';
import { claimDetail, fakeState } from '../testing';
import { DocumentsTab } from './documents-tab';

interface TabApi {
  picked(input: { files: { item(i: number): File | null } | null; value: string }): void;
  upload(): void;
  download(document: ClaimDocumentWithLink): void;
  form: { setValue(value: { documentType: string; notes: string }): void };
  progress(): number | null;
  file(): File | null;
}

const Document: ClaimDocumentWithLink = {
  id: 'd1',
  claimId: 'c1',
  documentType: 'Invoice',
  documentName: 'invoice.pdf',
  contentType: 'application/pdf',
  fileSizeBytes: 1536,
  uploadedAt: '2025-06-15T10:00:00Z',
  uploadedByUserId: 'u1',
  uploadedByName: 'Claims Handler',
  notes: null,
  downloadUrl: 'https://old',
  downloadUrlExpiresAt: '2025-06-15T11:00:00Z',
};

describe('DocumentsTab', () => {
  let uploads: UploadDocumentRequest[];
  let upload$: Subject<unknown>;
  let warnings: string[];
  let opened: {
    location: { assign: ReturnType<typeof vi.fn> };
    close: ReturnType<typeof vi.fn>;
    opener: unknown;
  } | null;
  let linkFails: boolean;

  async function render() {
    uploads = [];
    warnings = [];
    upload$ = new Subject();
    const { state, provider } = fakeState();
    TestBed.configureTestingModule({
      providers: [
        provider,
        {
          provide: DocumentsService,
          useValue: {
            list: () => of([Document]),
            upload: (_: string, request: UploadDocumentRequest) => {
              uploads.push(request);
              return upload$;
            },
            downloadUrl: () =>
              linkFails ? throwError(() => new Error('403')) : of({ url: 'https://fresh' }),
          },
        },
        {
          provide: NotificationService,
          useValue: { success: vi.fn(), warning: (m: string) => warnings.push(m) },
        },
        {
          provide: DOCUMENT,
          useValue: Object.assign(document, {}),
        },
      ],
    });
    vi.spyOn(window, 'open').mockImplementation(() => opened as unknown as Window);
    const fixture = TestBed.createComponent(DocumentsTab);
    fixture.componentRef.setInput('claim', claimDetail());
    await fixture.whenStable();
    return {
      element: fixture.nativeElement as HTMLElement,
      tab: fixture.componentInstance as unknown as TabApi,
      fixture,
      state,
    };
  }

  function pick(tab: TabApi, file: File | { name: string; size: number }) {
    tab.picked({ files: { item: () => file as File }, value: 'C:\\fakepath' });
  }

  beforeEach(() => {
    opened = { location: { assign: vi.fn() }, close: vi.fn(), opener: window };
    linkFails = false;
  });

  afterEach(() => vi.restoreAllMocks());

  // Spec s.11.3 tab 4: name, type, upload date, uploader and file size.
  it('lists the documents', async () => {
    const { element } = await render();

    const cells = [...element.querySelectorAll('td')].map((td) => td.textContent?.trim());
    expect(cells).toContain('invoice.pdf');
    expect(cells).toContain('Invoice');
    expect(cells).toContain('Claims Handler');
    expect(cells).toContain('1.5 KB');
  });

  it('refuses a file above 50 MB before sending it', async () => {
    const { tab } = await render();

    pick(tab, { name: 'big.pdf', size: MaxDocumentSizeBytes + 1 });

    expect(warnings).toEqual([DocumentLabels.fileTooLarge]);
    expect(tab.file()).toBeNull();
  });

  // Spec s.11.3 tab 4: multipart upload with a progress indicator.
  it('uploads with progress and reloads when the response arrives', async () => {
    const { tab, fixture, state } = await render();
    const file = new File(['x'], 'photo.png');
    pick(tab, file);
    tab.form.setValue({ documentType: 'Photo', notes: '  ' });

    tab.upload();
    upload$.next({ type: HttpEventType.UploadProgress, loaded: 1, total: 4 });
    expect(tab.progress()).toBe(25);

    upload$.next(new HttpResponse({ body: Document }));
    upload$.complete();
    await fixture.whenStable();

    expect(uploads).toEqual([{ file, documentType: 'Photo', notes: null }]);
    expect(tab.file()).toBeNull();
    expect(state.reload).toHaveBeenCalled();
  });

  // Decisions.md F8: a fresh link per click, opened in a new tab.
  it('opens a fresh download link in a new tab', async () => {
    const { tab } = await render();

    tab.download(Document);

    expect(opened!.opener).toBeNull();
    expect(opened!.location.assign).toHaveBeenCalledWith('https://fresh');
  });

  it('closes the new tab when the link request fails', async () => {
    linkFails = true;
    const { tab } = await render();

    tab.download(Document);

    expect(opened!.close).toHaveBeenCalled();
  });

  it('says so when the browser blocks the new tab', async () => {
    opened = null;
    const { tab } = await render();

    tab.download(Document);

    expect(warnings).toEqual([DocumentLabels.popupBlocked]);
  });
});
