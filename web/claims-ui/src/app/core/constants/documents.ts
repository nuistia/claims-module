import { DocumentType } from '../../api/models';

/**
 * The file types the API accepts (FileTypes.Allowed), for the file picker's `accept`. The API
 * checks the type and the file's first bytes again; this only narrows the picker.
 */
export const AllowedDocumentExtensions = [
  '.pdf',
  '.jpg',
  '.jpeg',
  '.png',
  '.docx',
  '.xlsx',
  '.txt',
  '.csv',
] as const;

/** Bytes in a kilobyte and a megabyte (binary units, as the API counts them). */
export const BytesPerKilobyte = 1024;
export const BytesPerMegabyte = BytesPerKilobyte * BytesPerKilobyte;

/** The largest file, in megabytes (DocumentRules.MaxFileSizeMegabytes, spec s.13). */
export const MaxDocumentSizeMegabytes = 50;
export const MaxDocumentSizeBytes = MaxDocumentSizeMegabytes * BytesPerMegabyte;

/** Field limits of the upload form (ClaimDocument.NotesMaxLength). */
export const DocumentLimits = {
  notesMaxLength: 500,
} as const;

/** Upload progress is shown in whole percent. */
export const FullPercent = 100;

/** The documents table's columns, in order (spec s.11.3 tab 4). */
export const DocumentColumns = [
  'name',
  'type',
  'uploadedAt',
  'uploadedBy',
  'size',
  'actions',
] as const;

/** Texts of the Documents tab. */
export const DocumentLabels = {
  title: 'Documents',
  upload: 'Upload',
  uploadFile: 'Upload',
  uploaded: 'Document uploaded.',
  uploading: 'Uploading',
  noDocuments: 'No documents yet.',
  name: 'Name',
  type: 'Type',
  uploadedAt: 'Uploaded',
  uploadedBy: 'Uploaded by',
  size: 'Size',
  download: 'Download',
  documentType: 'Document type',
  notes: 'Notes',
  cancel: 'Cancel',
  fileTooLarge: `The file is larger than ${MaxDocumentSizeMegabytes} MB.`,
  fileTypeNotAllowed: `Allowed file types: ${AllowedDocumentExtensions.join(', ')}.`,
  popupBlocked: 'The browser blocked the new tab. Allow pop-ups for this site and try again.',
} as const;

/** File size units, smallest first. */
export const FileSizeUnits = ['B', 'KB', 'MB'] as const;

/** How each document type reads on screen (spec s.9.7). */
export const DocumentTypeLabels: Readonly<Record<DocumentType, string>> = {
  PoliceReport: 'Police report',
  MedicalReport: 'Medical report',
  Invoice: 'Invoice',
  Estimate: 'Estimate',
  Photo: 'Photo',
  Correspondence: 'Correspondence',
  Other: 'Other',
};
