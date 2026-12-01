import { Routes } from '@angular/router';
import { EditorPage } from './pages/editor-page/editor-page';
import { ScriptsPage } from './pages/scripts-page/scripts-page';

export const routes: Routes = [
  {
    path: '',
    component: EditorPage,
  },
  {
    path: 'scripts',
    component: ScriptsPage,
  },
  {
    path: '**',
    redirectTo: '',
  },
];
