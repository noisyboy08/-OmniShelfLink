import { Injectable } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable, interval, switchMap, shareReplay, startWith } from 'rxjs';
import { environment } from '../../../environments/environment';

export interface OrderBatchDto {
  batchId:      number;
  storeId:      number;
  storeName:    string;
  status:       string;
  totalWeightKg: number;
  totalValueINR: number;
  clusterZone:  string;
  createdAt:    string;
  lineItems:    LineItemDto[];
}

export interface LineItemDto {
  productId:    number;
  productName:  string;
  requestedQty: number;
  unitPriceINR: number;
  lineValueINR: number;
}

export interface ClaimStockRequest {
  storeId:   number;
  productId: number;
  quantity:  number;
}

@Injectable({ providedIn: 'root' })
export class OrderService {
  private readonly base = `${environment.apiBaseUrl}/orders`;

  // Live-polling Observable — refreshes every 10 seconds automatically
  readonly pendingOrders$: Observable<OrderBatchDto[]> = interval(10_000).pipe(
    startWith(0),
    switchMap(() => this.http.get<OrderBatchDto[]>(`${this.base}/pending`)),
    shareReplay(1)
  );

  constructor(private http: HttpClient) {}

  claimStock(request: ClaimStockRequest): Observable<any> {
    return this.http.post(`${this.base}/claim`, request);
  }

  getPendingOrders(zone?: string): Observable<OrderBatchDto[]> {
    const params = zone ? new HttpParams().set('zone', zone) : undefined;
    return this.http.get<OrderBatchDto[]>(`${this.base}/pending`, { params });
  }
}
