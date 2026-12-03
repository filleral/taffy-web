import { Pipe, PipeTransform } from '@angular/core';

const formatter = new Intl.NumberFormat('es-CO', { maximumFractionDigits: 0 });

/** 24000 → "$24.000" (formato colombiano, sin decimales). */
@Pipe({ name: 'money' })
export class MoneyPipe implements PipeTransform {
  transform(value: number | null | undefined): string {
    return value == null ? '' : `$${formatter.format(value)}`;
  }
}
