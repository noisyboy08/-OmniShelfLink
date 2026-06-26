import { HttpInterceptorFn, HttpErrorResponse } from '@angular/common/http';
import { catchError, throwError } from 'rxjs';

export const authInterceptor: HttpInterceptorFn = (req, next) => {
  const apiKey = localStorage.getItem('omnishelf_api_key') ?? 'dev-key-local';

  const authReq = req.clone({
    headers: req.headers
      .set('X-API-Key', apiKey)
      .set('X-Client-Version', '1.0.0')
  });

  return next(authReq).pipe(
    catchError((error: HttpErrorResponse) => {
      if (error.status === 401) {
        console.error('Unauthorized — API key invalid or expired.');
      }
      if (error.status === 503 || error.status === 0) {
        console.error('Backend unavailable — network or timeout error.');
      }
      return throwError(() => error);
    })
  );
};
