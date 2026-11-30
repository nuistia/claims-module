import { Routes } from '@angular/router';
import { FnolIntakePage } from './fnol-intake-page';

export const fnolIntakeRoutes: Routes = [
  { path: '', title: 'New claim', component: FnolIntakePage },
];
