import { Component, inject } from '@angular/core';
import { ReactiveFormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { AssetTypes } from '../../../api/models';
import {
  AssetTypeLabels,
  PartyRoleLabels,
  PartyTypeLabels,
} from '../../../core/constants/display-labels';
import { FnolLabels } from '../../../core/constants/fnol-intake';
import { serverErrorMessages } from '../../../shared/forms/field-error';
import { PartyFields } from '../../../shared/party-form/party-fields';
import { contactLine, copyPartyForm, partyName } from '../../../shared/party-form/party-form';
import { copyRiskObjectForm, fieldError, hasClaimant } from '../fnol-intake-form';
import { FnolIntakeState } from '../fnol-intake-state';

/**
 * Step 2, Parties & Risk Objects (spec s.11.2): Add opens an inline row; a saved row becomes a
 * card with a remove button. A missing Claimant and a missing risk object show a warning, but
 * don't block the step: the API records them as validation issues on the Draft claim (spec s.5.4).
 */
@Component({
  selector: 'app-parties-step',
  imports: [
    ReactiveFormsModule,
    MatButtonModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatSelectModule,
    PartyFields,
  ],
  templateUrl: './parties-step.html',
  styleUrl: './parties-step.scss',
})
export class PartiesStep {
  protected readonly form = inject(FnolIntakeState).partiesAndRisks;
  protected readonly parties = this.form.controls.parties;
  protected readonly riskObjects = this.form.controls.riskObjects;
  protected readonly partyDraft = this.form.controls.partyDraft;
  protected readonly riskObjectDraft = this.form.controls.riskObjectDraft;

  protected readonly labels = FnolLabels;
  protected readonly assetTypes = AssetTypes;
  protected readonly partyRoleLabels = PartyRoleLabels;
  protected readonly partyTypeLabels = PartyTypeLabels;
  protected readonly assetTypeLabels = AssetTypeLabels;
  protected readonly fieldError = fieldError;
  protected readonly partyName = partyName;
  protected readonly serverErrorMessages = serverErrorMessages;
  protected readonly contactLine = contactLine;

  protected hasClaimant(): boolean {
    return hasClaimant(this.parties);
  }

  protected addParty(): void {
    this.partyDraft.reset();
    this.partyDraft.enable();
  }

  protected saveParty(): void {
    if (this.partyDraft.invalid) {
      this.partyDraft.markAllAsTouched();
      return;
    }

    this.parties.push(copyPartyForm(this.partyDraft));
    this.partyDraft.disable();
  }

  protected cancelParty(): void {
    this.partyDraft.disable();
  }

  protected removeParty(index: number): void {
    this.parties.removeAt(index);
  }

  protected addRiskObject(): void {
    this.riskObjectDraft.reset();
    this.riskObjectDraft.enable();
  }

  protected saveRiskObject(): void {
    if (this.riskObjectDraft.invalid) {
      this.riskObjectDraft.markAllAsTouched();
      return;
    }

    this.riskObjects.push(copyRiskObjectForm(this.riskObjectDraft));
    this.riskObjectDraft.disable();
  }

  protected cancelRiskObject(): void {
    this.riskObjectDraft.disable();
  }

  protected removeRiskObject(index: number): void {
    this.riskObjects.removeAt(index);
  }
}
