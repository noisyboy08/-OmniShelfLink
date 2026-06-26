import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';

export interface DispatchRequest {
  batchId:          number;
  minimumWeightKg:  number;
  minimumValueINR:  number;
  vehicleNumber?:   string;
  driverName?:      string;
}

export interface DispatchResult {
  success:         boolean;
  batchId:         number;
  manifestId:      number;
  clusterZone:     string;
  totalRouteStops: number;
  message:         string;
}

export interface ClusterMapDto {
  zone:             string;
  storeCount:       number;
  pendingOrders:    number;
  totalWeightKg:    number;
  totalValueINR:    number;
  readyToDispatch:  boolean;
}

@Injectable({ providedIn: 'root' })
export class DispatchService {
  private readonly base = `${environment.apiBaseUrl}`;

  constructor(private http: HttpClient) {}

  dispatchBatch(request: DispatchRequest): Observable<DispatchResult> {
    return this.http.post<DispatchResult>(`${this.base}/orders/dispatch`, request);
  }

  getClusters(): Observable<ClusterMapDto[]> {
    return this.http.get<ClusterMapDto[]>(`${this.base}/routes/clusters`);
  }
}
