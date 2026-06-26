import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { environment } from '../../../environments/environment';

export interface StockAlertDto {
  productId:         number;
  productName:       string;
  sku:               string;
  quantityAvailable: number;
  reorderThreshold:  number;
  alertLevel:        'CRITICAL' | 'WARNING' | 'OK';
}

@Component({
  selector: 'app-stock-alerts',
  standalone: true,
  imports: [CommonModule],
  templateUrl: './stock-alerts.component.html',
  styleUrl:    './stock-alerts.component.scss'
})
export class StockAlertsComponent implements OnInit {
  alerts:    StockAlertDto[] = [];
  isLoading  = true;
  error:     string | null   = null;

  readonly tickers = [
    'PHANTOM OUT-OF-STOCK', 'REORDER THRESHOLD',
    'SKU DEPLETION', 'FMCG INVENTORY', 'WAREHOUSE LEVELS',
    'CRITICAL STOCK', 'SHELF REPLENISHMENT', 'REAL-TIME ALERTS',
  ];

  constructor(private http: HttpClient) {}

  ngOnInit(): void {
    this.http.get<StockAlertDto[]>(`${environment.apiBaseUrl}/inventory/alerts`)
      .subscribe({
        next:  data  => { this.alerts = data; this.isLoading = false; },
        error: err   => { this.error = err.error?.message ?? 'Failed to load stock alerts.'; this.isLoading = false; }
      });
  }

  get criticalAlerts(): StockAlertDto[] { return this.alerts.filter(a => a.alertLevel === 'CRITICAL'); }
  get warningAlerts():  StockAlertDto[] { return this.alerts.filter(a => a.alertLevel === 'WARNING'); }
  get okAlerts():       StockAlertDto[] { return this.alerts.filter(a => a.alertLevel === 'OK'); }

  get criticalCount(): number { return this.criticalAlerts.length; }
  get warningCount():  number { return this.warningAlerts.length; }
  get okCount():       number { return this.okAlerts.length; }

  alertColor(level: string): string {
    return level === 'CRITICAL' ? '#FF3D00' : level === 'WARNING' ? '#f59e0b' : '#10b981';
  }

  stockPercent(alert: StockAlertDto): number {
    if (alert.reorderThreshold === 0) return 100;
    return Math.min(100, Math.round((alert.quantityAvailable / alert.reorderThreshold) * 100));
  }
}
