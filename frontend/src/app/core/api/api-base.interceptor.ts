import { HttpInterceptorFn } from '@angular/common/http';
import { environment } from '../../../environments/environment';

/** Antepone la URL de la API (Render en producción) a las peticiones relativas /api/... */
export const apiBaseInterceptor: HttpInterceptorFn = (req, next) =>
  environment.apiUrl && req.url.startsWith('/api/') ? next(req.clone({ url: environment.apiUrl + req.url })) : next(req);
