import { Component } from '@angular/core';
import { MatTooltipModule } from '@angular/material/tooltip';
import { SlaMarkerLabels } from '../../core/constants/display-labels';

/**
 * The "SLA breached" marker (decisions.md F7), on a dashboard row and in the claim header. The
 * flag is derived by the API; the spec has no UI for it, so it is amber like the other warnings.
 */
@Component({
  selector: 'app-sla-marker',
  imports: [MatTooltipModule],
  templateUrl: './sla-marker.html',
  styleUrl: './sla-marker.scss',
})
export class SlaMarker {
  protected readonly labels = SlaMarkerLabels;
}
