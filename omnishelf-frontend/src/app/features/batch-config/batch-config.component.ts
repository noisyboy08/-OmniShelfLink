import { Component } from '@angular/core';
import { CommonModule } from '@angular/common';
import { ReactiveFormsModule, FormBuilder, Validators, AbstractControl, ValidationErrors } from '@angular/forms';
import { DispatchService, DispatchRequest, DispatchResult } from '../../core/services/dispatch.service';

// Custom cross-field validator duplicated here for colocation

// Custom cross-field validator: at least one threshold must be met
function atLeastOneThreshold(control: AbstractControl): ValidationErrors | null {
  const weight = control.get('minimumWeightKg')?.value ?? 0;
  const value  = control.get('minimumValueINR')?.value ?? 0;
  return (weight > 0 || value > 0) ? null : { thresholdRequired: true };
}

@Component({
  selector: 'app-batch-config',
  standalone: true,
  imports: [CommonModule, ReactiveFormsModule],
  templateUrl: './batch-config.component.html'
})
export class BatchConfigComponent {
  dispatchResult: DispatchResult | null = null;
  errorMessage:   string | null         = null;
  isDispatching   = false;

  readonly tickers = [
    'BATCH DISPATCH', 'FLEET ROUTING', 'WEIGHT THRESHOLD',
    'VALUE THRESHOLD', 'CLUSTER ZONES', 'TRANSIT MANIFEST',
    'DRIVER ASSIGNMENT', 'VEHICLE TRACKING',
  ];

  form = this.fb.group({
    batchId:         [null as number | null, [Validators.required, Validators.min(1)]],
    minimumWeightKg: [150,                   [Validators.min(0)]],
    minimumValueINR: [15000,                 [Validators.min(0)]],
    vehicleNumber:   [''],
    driverName:      ['']
  }, { validators: atLeastOneThreshold });

  constructor(
    private fb:              FormBuilder,
    private dispatchService: DispatchService
  ) {}

  get isFormValid(): boolean {
    return this.form.valid && !this.isDispatching;
  }

  get thresholdError(): boolean {
    return this.form.hasError('thresholdRequired') && this.form.touched;
  }

  onDispatch(): void {
    if (!this.isFormValid) return;

    this.isDispatching = true;
    this.errorMessage  = null;

    const payload: DispatchRequest = {
      batchId:         this.form.value.batchId!,
      minimumWeightKg: this.form.value.minimumWeightKg!,
      minimumValueINR: this.form.value.minimumValueINR!,
      vehicleNumber:   this.form.value.vehicleNumber || undefined,
      driverName:      this.form.value.driverName    || undefined
    };

    this.dispatchService.dispatchBatch(payload).subscribe({
      next:  result  => { this.dispatchResult = result; this.isDispatching = false; },
      error: err     => {
        this.errorMessage  = err.error?.message ?? 'Dispatch failed. Please retry.';
        this.isDispatching = false;
      }
    });
  }
}
