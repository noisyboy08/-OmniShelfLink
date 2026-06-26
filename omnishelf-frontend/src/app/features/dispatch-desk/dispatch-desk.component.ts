import { Component, OnInit, OnDestroy } from '@angular/core';
import { CommonModule, DecimalPipe, DatePipe, SlicePipe, UpperCasePipe } from '@angular/common';
import { Subject, takeUntil } from 'rxjs';
import { OrderService, OrderBatchDto } from '../../core/services/order.service';
import { DispatchService, ClusterMapDto } from '../../core/services/dispatch.service';

@Component({
  selector: 'app-dispatch-desk',
  standalone: true,
  imports: [CommonModule, DecimalPipe, DatePipe, SlicePipe, UpperCasePipe],
  templateUrl: './dispatch-desk.component.html',
  styleUrl:    './dispatch-desk.component.scss'
})
export class DispatchDeskComponent implements OnInit, OnDestroy {
  pendingOrders: OrderBatchDto[] = [];
  clusters:      ClusterMapDto[] = [];
  isLoading      = true;
  lastRefreshed: Date | null = null;

  readonly marqueeItems = [
    'PENDING ORDERS',
    'STOCK ALERTS',
    'DISPATCH BATCHES',
    'CLUSTER ROUTING',
    'TRANSIT MANIFESTS',
    'KIRANA RESTOCKING',
    'FMCG DISTRIBUTION',
    'REAL-TIME TRACKING',
  ];

  private destroy$ = new Subject<void>();

  constructor(
    private orderService:    OrderService,
    private dispatchService: DispatchService
  ) {}

  ngOnInit(): void {
    this.orderService.pendingOrders$
      .pipe(takeUntil(this.destroy$))
      .subscribe({
        next: orders => {
          this.pendingOrders = orders;
          this.lastRefreshed = new Date();
          this.isLoading     = false;
        },
        error: () => { this.isLoading = false; }
      });

    this.dispatchService.getClusters()
      .pipe(takeUntil(this.destroy$))
      .subscribe({ next: c => this.clusters = c, error: () => {} });
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
  }

  get totalWeight(): number {
    return this.pendingOrders.reduce((sum, o) => sum + o.totalWeightKg, 0);
  }

  getStatusColor(status: string): string {
    const map: Record<string, string> = {
      'Pending':    '#f59e0b',
      'Dispatched': '#3b82f6',
      'Delivered':  '#10b981',
      'Cancelled':  '#ef4444'
    };
    return map[status] ?? '#6b7280';
  }
}
