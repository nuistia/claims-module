import { Component, input } from '@angular/core';
import { ReactiveFormsModule } from '@angular/forms';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { PartyRoles, PartyTypes } from '../../api/models';
import { PartyRoleLabels, PartyTypeLabels } from '../../core/constants/display-labels';
import { PartyFieldLabels } from '../../core/constants/parties';
import { fieldError } from '../forms/field-error';
import { PartyForm, revalidateNames } from './party-form';

/**
 * The fields of one party (spec s.9.3): role, Person or Company, the names that type needs, email
 * and phone. The parent owns the `<form>`, its buttons and what Save does.
 */
@Component({
  selector: 'app-party-fields',
  imports: [
    ReactiveFormsModule,
    MatButtonToggleModule,
    MatFormFieldModule,
    MatInputModule,
    MatSelectModule,
  ],
  templateUrl: './party-fields.html',
  styleUrl: './party-fields.scss',
})
export class PartyFields {
  readonly form = input.required<PartyForm>();

  protected readonly labels = PartyFieldLabels;
  protected readonly partyRoles = PartyRoles;
  protected readonly partyTypes = PartyTypes;
  protected readonly partyRoleLabels = PartyRoleLabels;
  protected readonly partyTypeLabels = PartyTypeLabels;
  protected readonly fieldError = fieldError;

  /** The name fields required depend on the type, so they are checked again when it changes. */
  protected typeChanged(): void {
    revalidateNames(this.form());
  }
}
