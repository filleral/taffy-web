import { StoreImportRequest } from '../../../core/api/store.api';

/**
 * Convierte el Excel "Caja TAFFY" (descargado de Google Sheets como .xlsx) en la petición de importación.
 * Todo ocurre en el navegador del admin: el archivo no se sube a ningún otro lado.
 * Las columnas se buscan por su título (no por posición), así funciona aunque se muevan.
 */

type Cell = string | number | boolean | Date | null;
type Rows = Cell[][];

export interface ParsedSheets {
  request: StoreImportRequest;
  found: string[];
  missing: string[];
}

const norm = (v: unknown): string =>
  String(v ?? '')
    .normalize('NFD')
    .replace(/[̀-ͯ]/g, '')
    .toLowerCase()
    .replace(/\s+/g, ' ')
    .trim();

const text = (v: Cell | undefined): string | null => {
  if (v === null || v === undefined) return null;
  if (v instanceof Date) return isoDate(v);
  const s = String(v).trim();
  return s === '' || s === '-' ? null : s;
};

/** Números en formato colombiano: "$1.234,5", "-$274.698", "9,25%", "1,". */
export function num(v: Cell | undefined): number | null {
  if (v === null || v === undefined || v === '') return null;
  if (typeof v === 'number') return Number.isFinite(v) ? v : null;
  if (typeof v === 'boolean' || v instanceof Date) return null;
  let s = v.replace(/[$\s%]/g, '').replace(/[−]/g, '-');
  if (s === '' || s === '-') return null;
  if (s.includes(',')) s = s.replace(/\./g, '').replace(',', '.');
  else if (/^-?\d{1,3}(\.\d{3})+$/.test(s)) s = s.replace(/\./g, '');
  const n = Number(s.endsWith('.') ? s.slice(0, -1) : s);
  return Number.isFinite(n) ? n : null;
}

const pad = (n: number) => String(n).padStart(2, '0');

function isoDate(d: Date): string {
  return `${d.getUTCFullYear()}-${pad(d.getUTCMonth() + 1)}-${pad(d.getUTCDate())}`;
}

/** Fecha de celda: Date, "dd/mm/yyyy" o número de serie de Excel. */
export function date(v: Cell | undefined): string | null {
  if (v === null || v === undefined || v === '') return null;
  if (v instanceof Date) return Number.isNaN(v.getTime()) ? null : isoDate(v);
  if (typeof v === 'number') {
    if (v < 20000 || v > 80000) return null;
    return isoDate(new Date(Date.UTC(1899, 11, 30) + Math.round(v) * 86_400_000));
  }
  const m = String(v).trim().match(/^(\d{1,2})\/(\d{1,2})\/(\d{4})/);
  if (m) return `${m[3]}-${pad(+m[2])}-${pad(+m[1])}`;
  const iso = String(v).trim().match(/^(\d{4})-(\d{2})-(\d{2})/);
  return iso ? `${iso[1]}-${iso[2]}-${iso[3]}` : null;
}

/** Fila de títulos que contiene todos los textos pedidos (comparación sin tildes). */
function findHeader(rows: Rows, required: string[], from = 0): number {
  for (let i = from; i < rows.length; i++) {
    const cells = (rows[i] ?? []).map(norm);
    if (required.every((r) => cells.some((c) => c === norm(r) || c.startsWith(norm(r))))) return i;
  }
  return -1;
}

function columns(header: Cell[], names: Record<string, string>): Record<string, number> {
  const cells = header.map(norm);
  const result: Record<string, number> = {};
  for (const [key, title] of Object.entries(names)) {
    const t = norm(title);
    let idx = cells.findIndex((c) => c === t);
    if (idx < 0) idx = cells.findIndex((c) => c.startsWith(t));
    result[key] = idx;
  }
  return result;
}

const at = (row: Cell[] | undefined, i: number): Cell | undefined => (i >= 0 && row ? row[i] : undefined);

function everyDays(v: Cell | undefined): number {
  const s = norm(v);
  const n = s.match(/(\d+)/);
  if (n) return Math.max(1, Math.min(365, +n[1] * (s.includes('seman') ? 7 : s.includes('mes') ? 30 : 1)));
  if (s.includes('quincen')) return 15;
  if (s.includes('seman')) return 7;
  if (s.includes('diari') || s.includes('dia')) return 1;
  return 30;
}

const percent = (v: Cell | undefined): number | null => {
  const n = num(v);
  if (n === null) return null;
  return typeof v === 'number' && n < 1 ? +(n * 100).toFixed(4) : n;
};

export function parseCajaTaffy(sheets: { sheet: string; data: Rows }[]): ParsedSheets {
  const byName = new Map(sheets.map((s) => [norm(s.sheet), s.data]));
  const wanted = ['registro', 'insumos', 'recetas', 'compras', 'cierre', 'saldos', 'metas', 'por comprar'];
  const found = wanted.filter((w) => byName.has(w));
  const missing = wanted.filter((w) => !byName.has(w));
  const get = (name: string): Rows => byName.get(name) ?? [];

  const request: StoreImportRequest = {
    force: false, supplies: [], recipes: [], registro: [], purchases: [], closings: [], movements: [], fixedCosts: [], shopping: [], balances: null,
  };

  // ---- Registro ----
  {
    const rows = get('registro');
    const h = findHeader(rows, ['fecha', 'tipo', 'producto', 'valor']);
    if (h >= 0) {
      const c = columns(rows[h], {
        date: 'Fecha', type: 'Tipo', category: 'Categoría', product: 'Producto', qty: 'Cant', amount: 'Valor',
        method: 'Método de pago', note: 'Cliente', cost: 'Costo',
      });
      // La fila de títulos del Excel es la 4: el número real de fila = 4 + desplazamiento.
      const headerRowNumber = 4;
      for (let i = h + 1; i < rows.length; i++) {
        const r = rows[i];
        const d = date(at(r, c['date'])), type = text(at(r, c['type'])), product = text(at(r, c['product']));
        if (!d || !type || !product) continue;
        request.registro.push({
          row: headerRowNumber + (i - h), date: d, type, category: text(at(r, c['category'])), product,
          quantity: num(at(r, c['qty'])) ?? 1, amount: num(at(r, c['amount'])) ?? 0, method: text(at(r, c['method'])),
          note: text(at(r, c['note'])), cost: num(at(r, c['cost'])),
        });
      }
    }
  }

  // ---- Insumos ----
  {
    const rows = get('insumos');
    const h = findHeader(rows, ['insumo', 'unidad']);
    if (h >= 0) {
      const c = columns(rows[h], {
        name: 'Insumo', unit: 'Unidad', price: 'Precio de compra', size: 'Cantidad que trae', counted: 'Stock contado',
        min: 'Stock mínimo', today: 'STOCK HOY',
      });
      for (let i = h + 1; i < rows.length; i++) {
        const r = rows[i];
        const name = text(at(r, c['name']));
        if (!name) continue;
        const stock = num(at(r, c['today'])) ?? num(at(r, c['counted']));
        request.supplies.push({
          name, unit: text(at(r, c['unit'])) ?? 'und', packPrice: num(at(r, c['price'])) ?? 0, packSize: num(at(r, c['size'])) ?? 1,
          stock, minStock: num(at(r, c['min'])),
        });
      }
    }
  }

  // ---- Recetas (matriz producto × insumo) ----
  {
    const rows = get('recetas');
    const h = findHeader(rows, ['producto']);
    if (h >= 0) {
      const header = rows[h];
      for (let i = h + 1; i < rows.length; i++) {
        const r = rows[i];
        const product = text(at(r, 0));
        if (!product) continue;
        for (let j = 1; j < header.length; j++) {
          const supply = text(header[j]);
          const qty = num(at(r, j));
          if (supply && qty && qty > 0) request.recipes.push({ product, supply, quantity: qty });
        }
      }
    }
  }

  // ---- Compras con factura ----
  {
    const rows = get('compras');
    const h = findHeader(rows, ['fecha', 'proveedor']);
    if (h >= 0) {
      const c = columns(rows[h], {
        date: 'Fecha', supplier: 'Proveedor', invoice: 'Factura', product: 'Producto', qty: 'Cantidad', unit: 'Valor unitario',
        total: 'Total', type: 'Tipo de compra', paid: 'Pagado con',
      });
      for (let i = h + 1; i < rows.length; i++) {
        const r = rows[i];
        const d = date(at(r, c['date'])), product = text(at(r, c['product']));
        if (!d || !product) continue;
        const qty = num(at(r, c['qty'])) ?? 1, unit = num(at(r, c['unit'])) ?? 0;
        request.purchases.push({
          date: d, supplier: text(at(r, c['supplier'])), invoice: text(at(r, c['invoice'])), product, quantity: qty, unitPrice: unit,
          total: num(at(r, c['total'])) ?? qty * unit, type: text(at(r, c['type'])), paidWith: text(at(r, c['paid'])),
        });
      }
    }
  }

  // ---- Cierre ----
  {
    const rows = get('cierre');
    const h = findHeader(rows, ['fecha', 'base inicial']);
    if (h >= 0) {
      const c = columns(rows[h], { date: 'Fecha', base: 'Base inicial', counted: 'Efectivo contado', note: 'Nota' });
      for (let i = h + 1; i < rows.length; i++) {
        const r = rows[i];
        const d = date(at(r, c['date']));
        if (!d) continue;
        request.closings.push({ date: d, base: num(at(r, c['base'])) ?? 0, counted: num(at(r, c['counted'])), note: text(at(r, c['note'])) });
      }
    }
  }

  // ---- Saldos: punto de partida y movimientos propios ----
  {
    const rows = get('saldos');
    const label = (start: string) => rows.find((r) => norm(r?.[0]).startsWith(norm(start)));
    const countDate = date(label('Fecha del conteo')?.[1]);
    const afterRow = num(label('El Registro estaba contado')?.[1]);
    const nuYield = percent(label('Rendimiento cajita Nu')?.[1]);
    const t = findHeader(rows, ['cuenta', 'saldo de partida']);
    let cash: number | null = null, nu: number | null = null;
    if (t >= 0) {
      for (let i = t + 1; i < Math.min(rows.length, t + 8); i++) {
        const name = norm(rows[i]?.[0]);
        if (name === 'efectivo') cash = num(rows[i][1]);
        if (name === 'cajita nu') nu = num(rows[i][1]);
      }
    }
    if (countDate && (cash !== null || nu !== null)) {
      request.balances = { date: countDate, afterRow: afterRow ? Math.round(afterRow) : null, cash: cash ?? 0, nu: nu ?? 0, nuYieldPercent: nuYield };
    }

    const m = findHeader(rows, ['fecha', 'sale de', 'entra a', 'valor']);
    if (m >= 0) {
      const c = columns(rows[m], { date: 'Fecha', from: 'Sale de', to: 'Entra a', amount: 'Valor', note: 'Nota' });
      for (let i = m + 1; i < rows.length; i++) {
        const r = rows[i];
        const d = date(at(r, c['date'])), amount = num(at(r, c['amount']));
        if (!d) {
          if (r?.some((x) => x !== null && x !== '')) break; // empieza otra tabla
          continue;
        }
        if (!amount) continue;
        request.movements.push({ date: d, from: text(at(r, c['from'])), to: text(at(r, c['to'])), amount: Math.abs(amount), note: text(at(r, c['note'])) });
      }
    }
  }

  // ---- Metas: gastos fijos ----
  {
    const rows = get('metas');
    const h = findHeader(rows, ['concepto', 'valor', 'cada cuanto']);
    if (h >= 0) {
      const c = columns(rows[h], { concept: 'Concepto', amount: 'Valor', every: 'Cada cuánto' });
      for (let i = h + 1; i < rows.length; i++) {
        const r = rows[i];
        const concept = text(at(r, c['concept']));
        if (concept && norm(concept).startsWith('total')) break;
        const amount = num(at(r, c['amount']));
        if (!concept || !amount) continue;
        request.fixedCosts.push({ concept, amount, everyDays: everyDays(at(r, c['every'])) });
      }
    }
  }

  // ---- Por comprar ----
  {
    const rows = get('por comprar');
    const h = findHeader(rows, ['producto', 'para que']);
    if (h >= 0) {
      const c = columns(rows[h], {
        name: 'Producto', purpose: 'Para qué', qty: 'Cantidad', est: 'Precio estimado', real: 'Precio real', bought: '¿Comprado?', note: 'Nota',
      });
      for (let i = h + 1; i < rows.length; i++) {
        const r = rows[i];
        const name = text(at(r, c['name']));
        if (!name) continue;
        const b = at(r, c['bought']);
        request.shopping.push({
          name, purpose: text(at(r, c['purpose'])), quantity: text(at(r, c['qty']))?.slice(0, 40) ?? null, estimated: num(at(r, c['est'])) ?? 0,
          real: num(at(r, c['real'])), bought: b === true || norm(b) === 'true' || norm(b) === 'verdadero', note: text(at(r, c['note'])),
        });
      }
    }
  }

  return { request, found, missing };
}
