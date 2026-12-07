import { Routes } from '@angular/router';
import { DeleteScriptPage } from './pages/delete-script-page/delete-script-page';
import { EditScriptPage } from './pages/edit-script-page/edit-script-page';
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
    path: 'scripts/:id/edit',
    component: EditScriptPage,
  },
  {
    path: 'scripts/:id/delete',
    component: DeleteScriptPage,
  },
  {
    path: '**',
    redirectTo: '',
  },
];
