import { Guid, IsoDateTime } from './common.models';
import { DocumentType } from './enums';

/** A claim document on the Documents tab (spec s.11.3), with a one-hour download link. */
export interface ClaimDocumentWithLink {
  id: Guid;
  claimId: Guid;
  documentType: DocumentType;
  documentName: string;
  contentType: string;
  fileSizeBytes: number;
  uploadedAt: IsoDateTime;
  uploadedByUserId: Guid;
  uploadedByName: string | null;
  notes: string | null;
  downloadUrl: string;
  downloadUrlExpiresAt: IsoDateTime;
}

/** A fresh download link for one document (one-hour lifetime). */
export interface DocumentDownloadLink {
  url: string;
  expiresAt: IsoDateTime;
}

/** The multipart form of an upload. */
export interface UploadDocumentRequest {
  file: File;
  documentType: DocumentType;
  notes?: string | null;
}
