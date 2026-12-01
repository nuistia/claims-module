import { AuditEntry } from '../../../api/models';
import { eventTypeLabel, relatedLink } from './audit-rules';

function entry(
  relatedEntityType: string | null,
  relatedEntityId: string | null = 'x1',
): AuditEntry {
  return {
    id: 'a1',
    eventType: 'PARTY_ADDED',
    description: 'Party added',
    oldValue: null,
    newValue: null,
    relatedEntityId,
    relatedEntityType,
    correlationId: null,
    createdAt: '2025-06-15T10:00:00Z',
    createdByUserId: null,
    createdByName: null,
  };
}

describe('audit rules', () => {
  it.each([
    ['CLAIM_CREATED', 'Claim created'],
    ['RESERVE_AUTO_APPROVED', 'Reserve auto approved'],
    ['SLA_BREACH_DETECTED', 'SLA breach detected'],
    ['GL_POSTING_FAILED', 'GL posting failed'],
  ])('labels %s as "%s"', (code, label) => {
    expect(eventTypeLabel(code)).toBe(label);
  });

  // Spec s.11.3 tab 5: a related entity link where there is one.
  it.each([
    ['ReserveTransaction', 'reserves'],
    ['ClaimDocument', 'documents'],
    ['ClaimParty', 'parties'],
    ['ClaimValidationIssue', 'overview'],
    ['Policy', 'overview'],
  ])('links a %s to the %s tab', (type, tab) => {
    expect(relatedLink(entry(type))?.tab).toBe(tab);
  });

  it.each([
    ['no type', null, 'x1'],
    ['no id', 'ClaimParty', null],
    ['an unknown type', 'Something', 'x1'],
    ['an inherited property name', 'toString', 'x1'],
  ])('has no link for %s', (_, type, id) => {
    expect(relatedLink(entry(type, id))).toBeNull();
  });
});
