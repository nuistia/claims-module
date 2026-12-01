import {
  BytesPerMegabyte,
  FullPercent,
  MaxDocumentSizeBytes,
} from '../../../core/constants/documents';
import { fileProblem, formatFileSize, uploadPercent } from './document-rules';

describe('document rules', () => {
  describe('fileProblem', () => {
    // Spec s.13: 50 MB is the limit, so exactly 50 MB passes and one byte more does not.
    it.each([
      [MaxDocumentSizeBytes, null],
      [MaxDocumentSizeBytes + 1, 'tooLarge'],
      [1, null],
    ] as const)('a %d byte PDF: %s', (size, expected) => {
      expect(fileProblem({ name: 'report.pdf', size })).toBe(expected);
    });

    it.each(['a.pdf', 'a.JPG', 'a.jpeg', 'a.png', 'a.docx', 'a.xlsx', 'a.txt', 'a.csv'])(
      'allows %s',
      (name) => {
        expect(fileProblem({ name, size: 1 })).toBeNull();
      },
    );

    it.each(['a.exe', 'a.doc', 'a.pdf.zip', 'pdf'])('refuses %s', (name) => {
      expect(fileProblem({ name, size: 1 })).toBe('typeNotAllowed');
    });

    it('reports the size first for a large file of a wrong type', () => {
      expect(fileProblem({ name: 'a.exe', size: MaxDocumentSizeBytes + 1 })).toBe('tooLarge');
    });
  });

  describe('formatFileSize', () => {
    it.each([
      [0, '0 B'],
      [1023, '1,023 B'],
      [1024, '1 KB'],
      [1536, '1.5 KB'],
      [5 * BytesPerMegabyte, '5 MB'],
      [50 * BytesPerMegabyte, '50 MB'],
    ])('%d bytes read %s', (bytes, expected) => {
      expect(formatFileSize(bytes, 'en-US')).toBe(expected);
    });
  });

  describe('uploadPercent', () => {
    it('rounds to whole percent', () => {
      expect(uploadPercent(1, 3, FullPercent)).toBe(33);
      expect(uploadPercent(3, 3, FullPercent)).toBe(100);
    });

    it('is unknown without a total', () => {
      expect(uploadPercent(10, undefined, FullPercent)).toBeNull();
    });
  });
});
