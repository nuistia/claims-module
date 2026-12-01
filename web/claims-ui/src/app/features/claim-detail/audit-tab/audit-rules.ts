import { AuditEntry } from '../../../api/models';
import {
  AuditAcronyms,
  RelatedEntityLabels,
  RelatedEntityTabs,
} from '../../../core/constants/audit-log';
import { ClaimDetailTab } from '../../../core/constants/claim-detail';

/**
 * `RESERVE_AUTO_APPROVED` → "Reserve auto approved", `SLA_BREACH_DETECTED` → "SLA breach
 * detected": the badge text of an event type. Built from the code, so a new event type needs no
 * label first.
 */
export function eventTypeLabel(eventType: string): string {
  const words = eventType
    .split('_')
    .filter(Boolean)
    .map((word) => (AuditAcronyms.includes(word) ? word : word.toLowerCase()));
  const text = words.join(' ');
  return text.charAt(0).toUpperCase() + text.slice(1);
}

/** The related entity link of an entry: the tab that shows it and the link text; null for none. */
export function relatedLink(entry: AuditEntry): { tab: ClaimDetailTab; label: string } | null {
  const type = entry.relatedEntityType;
  if (!type || !entry.relatedEntityId || !Object.hasOwn(RelatedEntityTabs, type)) {
    return null;
  }

  return { tab: RelatedEntityTabs[type], label: RelatedEntityLabels[type] };
}
