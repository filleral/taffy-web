import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

// Contratos de la gestión de la tienda (espejo de Taffy.Application.Features.Store).

export type StorePayment = 'Efectivo' | 'Nequi' | 'LlaveNu' | 'Daviplata' | 'Tarjeta' | 'MercadoPago' | 'Fiado' | 'Trueque' | 'CruceDeCuentas';
export type StoreAccount = 'Efectivo' | 'CajitaNu' | 'Tarjeta' | 'Daviplata' | 'MercadoPago';
export type ExpenseKind = 'Insumos' | 'InversionInicial' | 'Servicios' | 'Utensilios' | 'Otros';
export type OwnMovementKind = 'Salario' | 'Traslado' | 'Aporte' | 'Prestamo' | 'Ajuste' | 'Rendimiento' | 'PagoInversion' | 'Retiro';
export type DayOfWeekName = 'Sunday' | 'Monday' | 'Tuesday' | 'Wednesday' | 'Thursday' | 'Friday' | 'Saturday';

export const PAYMENTS: { value: StorePayment; label: string; icon: string }[] = [
  { value: 'Efectivo', label: 'Efectivo', icon: '💵' },
  { value: 'Nequi', label: 'Nequi', icon: '📱' },
  { value: 'LlaveNu', label: 'Llave Nu', icon: '🔑' },
  { value: 'Daviplata', label: 'Daviplata', icon: '📲' },
  { value: 'Tarjeta', label: 'Tarjeta', icon: '💳' },
  { value: 'Fiado', label: 'Fiado', icon: '📒' },
  { value: 'Trueque', label: 'Trueque', icon: '🔁' },
  { value: 'CruceDeCuentas', label: 'Cruce de cuentas', icon: '⇄' },
];

export const PAYMENT_LABEL: Record<StorePayment, string> = {
  Efectivo: 'Efectivo', Nequi: 'Nequi', LlaveNu: 'Llave Nu', Daviplata: 'Daviplata', Tarjeta: 'Tarjeta',
  MercadoPago: 'Mercado Pago', Fiado: 'Fiado', Trueque: 'Trueque', CruceDeCuentas: 'Cruce de cuentas',
};

export const EXPENSE_KINDS: { value: ExpenseKind; label: string }[] = [
  { value: 'Insumos', label: 'Insumos / mercancía' },
  { value: 'Servicios', label: 'Servicios (gas, luz…)' },
  { value: 'Utensilios', label: 'Utensilios' },
  { value: 'Otros', label: 'Otros gastos' },
  { value: 'InversionInicial', label: 'Inversión inicial' },
];

export const ACCOUNTS: { value: StoreAccount; label: string }[] = [
  { value: 'Efectivo', label: 'Efectivo' },
  { value: 'CajitaNu', label: 'Cajita Nu' },
  { value: 'Daviplata', label: 'Daviplata' },
  { value: 'Tarjeta', label: 'Tarjeta' },
  { value: 'MercadoPago', label: 'Mercado Pago' },
];

export const MOVEMENT_KINDS: { value: OwnMovementKind; label: string; hint: string }[] = [
  { value: 'Salario', label: 'Sueldo', hint: 'Plata que sacas para ti' },
  { value: 'Traslado', label: 'Traslado', hint: 'Pasar de una cuenta a otra (ej. efectivo → Nu)' },
  { value: 'Aporte', label: 'Aporte', hint: 'Plata tuya que metes al negocio' },
  { value: 'Prestamo', label: 'Préstamo', hint: 'Plata prestada o devuelta' },
  { value: 'PagoInversion', label: 'Pago de inversión', hint: 'Lo que el negocio te devuelve de la inversión' },
  { value: 'Ajuste', label: 'Ajuste', hint: 'Faltante o sobrante del cierre' },
  { value: 'Retiro', label: 'Retiro', hint: 'Plata que sale sin ser sueldo' },
];

export const MOVEMENT_LABEL = Object.fromEntries(MOVEMENT_KINDS.map((k) => [k.value, k.label])) as Record<OwnMovementKind, string>;

export interface PaymentTotal { method: StorePayment; label: string; total: number; count: number }

export interface SaleLine { productId: string | null; product: string; category: string; quantity: number; amount: number; listPrice: number; cost: number }

export interface Sale {
  id: string; at: string; channel: 'Local' | 'Web'; payment: StorePayment; paymentLabel: string; customer: string | null;
  total: number; cost: number; profit: number; isVoided: boolean; lines: SaleLine[];
}

export interface DaySales { date: string; total: number; profit: number; count: number; averageTicket: number; byPayment: PaymentTotal[]; sales: Sale[] }

export interface SaleLineRequest { productId: string | null; quantity: number; unitPrice: number | null; name?: string | null }

export interface ExpenseLine { description: string; supplyId: string | null; quantity: number; unitPrice: number; total: number }

export interface Expense {
  id: string; at: string; supplier: string | null; invoice: string | null; kind: ExpenseKind; paidWith: StorePayment;
  paidWithLabel: string; note: string | null; total: number; lines: ExpenseLine[];
}

export interface CreateExpense {
  date: string | null; supplier: string | null; invoice: string | null; kind: ExpenseKind; paidWith: StorePayment; note: string | null;
  lines: { description: string; supplyId: string | null; quantity: number; unitPrice: number }[];
}

export interface Supply {
  id: string; name: string; unit: string; packPrice: number; packSize: number; unitCost: number; stock: number; minStock: number;
  lastCountAt: string | null; state: 'Comprar ya' | 'OK' | 'Sin contar'; dailyUse: number; daysLeft: number | null; usedInProducts: number;
}

export interface UpsertSupply { name: string; unit: string; packPrice: number; packSize: number; minStock: number; stock?: number | null }

export interface StockMovement { id: string; supplyId: string; supply: string; unit: string; kind: 'Merma' | 'Conteo'; quantity: number; value: number; at: string; note: string | null }

export interface RecipeLine { supplyId: string; supply: string; unit: string; quantity: number; cost: number }

export interface ProductCost {
  productId: string; name: string; category: string; isFood: boolean; price: number; cost: number; margin: number;
  targetMargin: number; recommendedPrice: number; action: 'OK' | 'Subir precio' | 'Sin receta'; recipe: RecipeLine[];
}

export interface CreditEntry { id: string; kind: 'Cargo' | 'Abono'; amount: number; at: string; methodLabel: string | null; note: string | null; fromSale: boolean }

export interface CreditCustomer { customer: string; balance: number; charged: number; paid: number; daysUnpaid: number | null; lastMovement: string; entries: CreditEntry[] }

export interface Credits { totalOwed: number; customersOwing: number; customers: CreditCustomer[] }

export interface Closing {
  date: string; saved: boolean; openingBase: number; cashSales: number; cashCreditPayments: number; cashExpenses: number;
  cashOwnIn: number; cashOwnOut: number; expectedCash: number; countedCash: number | null; difference: number | null;
  state: 'Cuadra' | 'Sobra' | 'Falta' | 'Sin contar'; note: string | null; totalSales: number; salesByPayment: PaymentTotal[];
}

export interface AccountBalance {
  account: StoreAccount; label: string; startBalance: number; sales: number; creditPayments: number; expenses: number;
  ownIn: number; ownOut: number; yield: number; expected: number;
}

export interface OwnMovement { id: string; at: string; kind: OwnMovementKind; from: string | null; to: string | null; amount: number; note: string | null }

export interface Balances { countedAt: string | null; total: number; accounts: AccountBalance[]; movements: OwnMovement[] }

export interface FixedCost { id: string; concept: string; amount: number; everyDays: number; monthly: number }

export interface StoreSettings {
  monthlySalesGoal: number; monthlySalaryGoal: number; initialInvestment: number; investmentSharePercent: number;
  businessStartDate: string | null; foodTargetMargin: number; otherTargetMargin: number; nuAnnualYieldPercent: number;
  restDay: DayOfWeekName; fixedCosts: FixedCost[]; fixedMonthly: number;
}

export interface ShoppingItem { id: string; name: string; purpose: string | null; quantity: string | null; estimatedPrice: number; realPrice: number | null; bought: boolean; note: string | null; supplyId: string | null }
export interface ShoppingSuggestion { supplyId: string; name: string; unit: string; stock: number; minStock: number; packPrice: number }
export interface ShoppingList { items: ShoppingItem[]; suggestions: ShoppingSuggestion[]; estimatedTotal: number }

export interface PeriodStats { sales: number; expenses: number; profit: number; grossProfit: number; count: number; averageTicket: number; margin: number }
export interface DailyRow {
  date: string; day: string; isRestDay: boolean; sales: number; expenses: number; profit: number; margin: number;
  cash: number; digital: number; fiado: number; count: number; averageTicket: number; cumulativeProfit: number;
}
export interface Projection {
  daysWithSales: number; remainingWorkDays: number; monthWorkDays: number; averageSalesPerDay: number; averageExpensesPerDay: number;
  fixedMonthly: number; projectedSales: number; projectedExpenses: number; projectedProfit: number; projectedSalesRecommended: number;
  projectedProfitRecommended: number; fullMonthSales: number; fullMonthProfit: number; salesGoal: number; goalPercent: number;
  projectedGoalPercent: number; projectedToInvestment: number; projectedSalary: number;
}
export interface Investment {
  initial: number; profitSinceStart: number; recovered: number; left: number; percentRecovered: number; salaryEarned: number;
  salaryPaid: number; salaryPending: number; salaryGoal: number; estimatedDaysToRecover: number | null; sharePercent: number; investmentPaid: number;
}
export interface Weekday { day: string; sales: number; daysWorked: number; average: number; profit: number }
export interface NamedTotal { name: string; total: number; count: number }
export interface Alert { level: 'ok' | 'info' | 'warn' | 'danger'; title: string; detail: string; link: string | null }
export interface StorePanel {
  today: string; monthStart: string; todayStats: PeriodStats; monthStats: PeriodStats; days: DailyRow[]; projection: Projection;
  investment: Investment; weekdays: Weekday[]; bestDay: string | null; topProducts: { name: string; units: number; sales: number; profit: number }[];
  byPayment: NamedTotal[]; byCategory: NamedTotal[]; creditsOwed: number; alerts: Alert[];
}

export interface StoreImportRequest {
  force: boolean;
  supplies: { name: string; unit: string; packPrice: number; packSize: number; stock: number | null; minStock: number | null }[];
  recipes: { product: string; supply: string; quantity: number }[];
  registro: { row: number; date: string; type: string; category: string | null; product: string; quantity: number; amount: number; method: string | null; note: string | null; cost: number | null }[];
  purchases: { date: string; supplier: string | null; invoice: string | null; product: string; quantity: number; unitPrice: number; total: number; type: string | null; paidWith: string | null }[];
  closings: { date: string; base: number; counted: number | null; note: string | null }[];
  movements: { date: string; from: string | null; to: string | null; amount: number; note: string | null }[];
  fixedCosts: { concept: string; amount: number; everyDays: number }[];
  shopping: { name: string; purpose: string | null; quantity: string | null; estimated: number; real: number | null; bought: boolean; note: string | null }[];
  balances: { date: string; afterRow: number | null; cash: number; nu: number; nuYieldPercent: number | null } | null;
}

export interface StoreImportResult {
  supplies: number; recipes: number; sales: number; expenses: number; mermas: number; credits: number; closings: number;
  movements: number; fixedCosts: number; shopping: number; unmatchedProducts: string[]; warnings: string[];
}

/** Fecha local (Colombia) en formato yyyy-MM-dd. */
export function todayIso(): string {
  return new Intl.DateTimeFormat('en-CA', { timeZone: 'America/Bogota' }).format(new Date());
}

/** Acceso HTTP a /api/admin/store (SRP: los componentes no usan HttpClient). */
@Injectable({ providedIn: 'root' })
export class StoreApi {
  private readonly http = inject(HttpClient);
  private readonly base = '/api/admin/store';

  panel(month?: string): Observable<StorePanel> {
    return this.http.get<StorePanel>(`${this.base}/panel`, { params: month ? { month } : {} });
  }

  // Caja
  daySales(date?: string): Observable<DaySales> {
    return this.http.get<DaySales>(`${this.base}/sales`, { params: date ? { date } : {} });
  }
  createSale(body: { payment: StorePayment; customer: string | null; lines: SaleLineRequest[]; date?: string | null }): Observable<Sale> {
    return this.http.post<Sale>(`${this.base}/sales`, { ...body, date: body.date ?? null });
  }
  voidSale(id: string): Observable<void> {
    return this.http.post<void>(`${this.base}/sales/${encodeURIComponent(id)}/void`, {});
  }

  // Compras
  expenses(from?: string, to?: string): Observable<Expense[]> {
    let params = new HttpParams();
    if (from) params = params.set('from', from);
    if (to) params = params.set('to', to);
    return this.http.get<Expense[]>(`${this.base}/expenses`, { params });
  }
  createExpense(body: CreateExpense): Observable<Expense> {
    return this.http.post<Expense>(`${this.base}/expenses`, body);
  }
  updateExpense(id: string, body: CreateExpense): Observable<Expense> {
    return this.http.put<Expense>(`${this.base}/expenses/${encodeURIComponent(id)}`, body);
  }
  deleteExpense(id: string): Observable<void> {
    return this.http.delete<void>(`${this.base}/expenses/${encodeURIComponent(id)}`);
  }

  // Insumos
  supplies(): Observable<Supply[]> {
    return this.http.get<Supply[]>(`${this.base}/supplies`);
  }
  createSupply(body: UpsertSupply): Observable<{ id: string }> {
    return this.http.post<{ id: string }>(`${this.base}/supplies`, { ...body, stock: body.stock ?? null });
  }
  updateSupply(id: string, body: UpsertSupply): Observable<void> {
    return this.http.put<void>(`${this.base}/supplies/${encodeURIComponent(id)}`, { ...body, stock: null });
  }
  deleteSupply(id: string): Observable<void> {
    return this.http.delete<void>(`${this.base}/supplies/${encodeURIComponent(id)}`);
  }
  adjustSupply(id: string, kind: 'Merma' | 'Conteo', quantity: number, note: string | null): Observable<void> {
    return this.http.post<void>(`${this.base}/supplies/${encodeURIComponent(id)}/adjust`, { kind, quantity, note });
  }
  wasteProduct(productId: string, quantity: number, note: string | null): Observable<{ value: number }> {
    return this.http.post<{ value: number }>(`${this.base}/waste`, { productId, quantity, note });
  }
  movements(days = 30): Observable<StockMovement[]> {
    return this.http.get<StockMovement[]>(`${this.base}/movements`, { params: { days } });
  }

  // Recetas y costos
  costs(): Observable<ProductCost[]> {
    return this.http.get<ProductCost[]>(`${this.base}/costs`);
  }
  setRecipe(productId: string, items: { supplyId: string; quantity: number }[]): Observable<void> {
    return this.http.put<void>(`${this.base}/recipes/${encodeURIComponent(productId)}`, { items });
  }
  applyRecommendedPrice(productId: string): Observable<{ price: number }> {
    return this.http.post<{ price: number }>(`${this.base}/recipes/${encodeURIComponent(productId)}/apply-price`, {});
  }

  // Fiados
  credits(): Observable<Credits> {
    return this.http.get<Credits>(`${this.base}/credits`);
  }
  addCredit(body: { customer: string; kind: 'Cargo' | 'Abono'; amount: number; method: StorePayment | null; note: string | null }): Observable<void> {
    return this.http.post<void>(`${this.base}/credits`, body);
  }
  deleteCredit(id: string): Observable<void> {
    return this.http.delete<void>(`${this.base}/credits/${encodeURIComponent(id)}`);
  }

  // Cierre
  closing(date?: string): Observable<Closing> {
    return this.http.get<Closing>(`${this.base}/closing`, { params: date ? { date } : {} });
  }
  closings(days = 45): Observable<Closing[]> {
    return this.http.get<Closing[]>(`${this.base}/closings`, { params: { days } });
  }
  saveClosing(date: string, body: { openingBase: number; countedCash: number | null; note: string | null }): Observable<Closing> {
    return this.http.put<Closing>(`${this.base}/closing/${date}`, body);
  }

  // Saldos
  balances(): Observable<Balances> {
    return this.http.get<Balances>(`${this.base}/balances`);
  }
  setBalances(cash: number, nu: number): Observable<void> {
    return this.http.put<void>(`${this.base}/balances`, { cash, nu });
  }
  addOwnMovement(body: { kind: OwnMovementKind; from: StoreAccount | null; to: StoreAccount | null; amount: number; note: string | null; date: string | null }): Observable<void> {
    return this.http.post<void>(`${this.base}/own-movements`, body);
  }
  deleteOwnMovement(id: string): Observable<void> {
    return this.http.delete<void>(`${this.base}/own-movements/${encodeURIComponent(id)}`);
  }

  // Metas
  settings(): Observable<StoreSettings> {
    return this.http.get<StoreSettings>(`${this.base}/settings`);
  }
  updateSettings(body: Omit<StoreSettings, 'fixedCosts' | 'fixedMonthly'>): Observable<void> {
    return this.http.put<void>(`${this.base}/settings`, body);
  }
  upsertFixedCost(body: { id: string | null; concept: string; amount: number; everyDays: number }): Observable<{ id: string }> {
    return this.http.post<{ id: string }>(`${this.base}/fixed-costs`, body);
  }
  deleteFixedCost(id: string): Observable<void> {
    return this.http.delete<void>(`${this.base}/fixed-costs/${encodeURIComponent(id)}`);
  }

  // Por comprar
  shopping(): Observable<ShoppingList> {
    return this.http.get<ShoppingList>(`${this.base}/shopping`);
  }
  upsertShopping(body: { id: string | null; name: string; purpose: string | null; quantity: string | null; estimatedPrice: number; note: string | null; supplyId?: string | null }): Observable<{ id: string }> {
    return this.http.post<{ id: string }>(`${this.base}/shopping`, { ...body, supplyId: body.supplyId ?? null });
  }
  markShopping(id: string, bought: boolean, realPrice: number | null): Observable<void> {
    return this.http.patch<void>(`${this.base}/shopping/${encodeURIComponent(id)}`, { bought, realPrice });
  }
  deleteShopping(id: string): Observable<void> {
    return this.http.delete<void>(`${this.base}/shopping/${encodeURIComponent(id)}`);
  }
  clearBought(): Observable<void> {
    return this.http.delete<void>(`${this.base}/shopping/bought`);
  }

  // Importar
  import(body: StoreImportRequest): Observable<StoreImportResult> {
    return this.http.post<StoreImportResult>(`${this.base}/import`, body);
  }
}
