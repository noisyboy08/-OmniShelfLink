import { Routes } from '@angular/router';

export const routes: Routes = [
  {
    path: '',
    redirectTo: 'dispatch',
    pathMatch: 'full'
  },
  {
    path: 'dispatch',
    loadComponent: () =>
      import('./features/dispatch-desk/dispatch-desk.component')
        .then(m => m.DispatchDeskComponent),
    title: 'Dispatch Desk — OmniShelfLink'
  },
  {
    path: 'batch',
    loadComponent: () =>
      import('./features/batch-config/batch-config.component')
        .then(m => m.BatchConfigComponent),
    title: 'Batch Config — OmniShelfLink'
  },
  {
    path: 'alerts',
    loadComponent: () =>
      import('./features/stock-alerts/stock-alerts.component')
        .then(m => m.StockAlertsComponent),
    title: 'Stock Alerts — OmniShelfLink'
  },
  {
    path: '**',
    redirectTo: 'dispatch'
  }
];
