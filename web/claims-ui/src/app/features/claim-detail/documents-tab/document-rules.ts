import {
  AllowedDocumentExtensions,
  BytesPerKilobyte,
  FileSizeUnits,
  MaxDocumentSizeBytes,
} from '../../../core/constants/documents';

/** Why a picked file can't be uploaded; null when it can. */
export type FileProblem = 'tooLarge' | 'typeNotAllowed' | null;

/**
 * Checks a picked file before it is sent (spec s.13): the 50 MB limit and the allowed extensions.
 * An empty file passes here; the API rejects it with its own message. The API also checks the
 * content type and the file's first bytes, which the browser can't do reliably.
 */
export function fileProblem(file: Pick<File, 'name' | 'size'>): FileProblem {
  if (file.size > MaxDocumentSizeBytes) {
    return 'tooLarge';
  }

  const name = file.name.toLowerCase();
  return AllowedDocumentExtensions.some((extension) => name.endsWith(extension))
    ? null
    : 'typeNotAllowed';
}

/** `512` → "512 B", `1536` → "1.5 KB", `5242880` → "5 MB"; one decimal at most. */
export function formatFileSize(bytes: number, locale: string): string {
  let size = bytes;
  let unit = 0;
  while (size >= BytesPerKilobyte && unit < FileSizeUnits.length - 1) {
    size /= BytesPerKilobyte;
    unit++;
  }

  const number = new Intl.NumberFormat(locale, { maximumFractionDigits: 1 }).format(size);
  return `${number} ${FileSizeUnits[unit]}`;
}

/** The upload progress in whole percent, or null while the size is unknown. */
export function uploadPercent(
  loaded: number,
  total: number | undefined,
  full: number,
): number | null {
  return total ? Math.round((loaded / total) * full) : null;
}
