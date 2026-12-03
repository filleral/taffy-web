using Taffy.Domain.Common;

namespace Taffy.Domain.Entities;

// =====================================================================
//  Gestión de la tienda (reemplaza el Excel "Caja TAFFY")
// =====================================================================

/// <summary>Métodos de pago de la caja (incluye los que no pasan por la web).</summary>
public enum StorePayment
{
    Efectivo = 0,
    Nequi = 1,
    LlaveNu = 2,
    Daviplata = 3,
    Tarjeta = 4,
    MercadoPago = 5,
    Fiado = 6,
    Trueque = 7,
    CruceDeCuentas = 8,
}

/// <summary>Cuentas donde vive la plata del negocio.</summary>
public enum StoreAccount
{
    Efectivo = 0,
    CajitaNu = 1,
    Tarjeta = 2,
    Daviplata = 3,
    MercadoPago = 4,
}

public enum SaleChannel
{
    Local = 0,
    Web = 1,
}

public enum ExpenseKind
{
    Insumos = 0,
    InversionInicial = 1,
    Servicios = 2,
    Utensilios = 3,
    Otros = 4,
}

public enum StockMovementKind
{
    Merma = 0,
    Conteo = 1,
}

public enum OwnMovementKind
{
    Salario = 0,
    Traslado = 1,
    Aporte = 2,
    Prestamo = 3,
    Ajuste = 4,
    Rendimiento = 5,

    /// <summary>Devolución de la inversión inicial al dueño.</summary>
    PagoInversion = 6,

    /// <summary>Plata que sale del negocio sin ser sueldo (retiro personal).</summary>
    Retiro = 7,
}

public enum CreditKind
{
    /// <summary>Fiado: el cliente se lleva algo y queda debiendo.</summary>
    Cargo = 0,

    /// <summary>Abono o pago de lo que debe.</summary>
    Abono = 1,
}

public static class StoreMoney
{
    /// <summary>A qué cuenta entra la plata según el método de pago (como en la hoja Saldos).</summary>
    public static StoreAccount? AccountFor(StorePayment method) => method switch
    {
        StorePayment.Efectivo => StoreAccount.Efectivo,
        StorePayment.Nequi or StorePayment.LlaveNu => StoreAccount.CajitaNu,
        StorePayment.Daviplata => StoreAccount.Daviplata,
        StorePayment.Tarjeta => StoreAccount.Tarjeta,
        StorePayment.MercadoPago => StoreAccount.MercadoPago,
        _ => null, // Fiado, trueque y cruce de cuentas no mueven plata
    };
}

/// <summary>Insumo o mercancía (masa, carne, gaseosas…). El stock está en la unidad base (g, und, ml…).</summary>
public sealed class Supply : AuditableEntity
{
    private Supply() { }

    public Supply(string name, string unit, decimal packPrice, decimal packSize, decimal minStock)
    {
        Name = name.Trim();
        Unit = unit.Trim();
        PackPrice = packPrice;
        PackSize = packSize <= 0 ? 1 : packSize;
        MinStock = minStock;
    }

    public string Name { get; private set; } = string.Empty;
    public string Unit { get; private set; } = string.Empty;

    /// <summary>Precio del paquete/bulto como se compra.</summary>
    public decimal PackPrice { get; private set; }

    /// <summary>Unidades base que trae cada paquete (ej. paca x12 = 12).</summary>
    public decimal PackSize { get; private set; }
    public decimal Stock { get; private set; }
    public decimal MinStock { get; private set; }
    public DateTimeOffset? LastCountAt { get; private set; }
    public bool IsDeleted { get; private set; }

    public decimal UnitCost => PackSize <= 0 ? 0 : PackPrice / PackSize;
    public bool NeedsRestock => Stock <= MinStock;

    public void Update(string name, string unit, decimal packPrice, decimal packSize, decimal minStock)
    {
        Name = name.Trim();
        Unit = unit.Trim();
        PackPrice = Math.Max(0, packPrice);
        PackSize = packSize <= 0 ? 1 : packSize;
        MinStock = Math.Max(0, minStock);
    }

    /// <summary>Compra: suma paquetes al stock y actualiza el precio con el de la última factura.</summary>
    public void AddPurchase(decimal packs, decimal packUnitPrice)
    {
        Stock += packs * PackSize;
        if (packUnitPrice > 0)
        {
            PackPrice = packUnitPrice;
        }
    }

    public void Consume(decimal quantity) => Stock -= quantity;

    public void Restore(decimal quantity) => Stock += quantity;

    public void SetCount(decimal counted, DateTimeOffset now)
    {
        Stock = counted;
        LastCountAt = now;
    }

    public void Delete() => IsDeleted = true;
}

/// <summary>Ingrediente de la receta de un plato.</summary>
public sealed class RecipeItem : Entity
{
    private RecipeItem() { }

    public RecipeItem(Guid productId, Guid supplyId, decimal quantity)
    {
        ProductId = productId;
        SupplyId = supplyId;
        Quantity = quantity;
    }

    public Guid ProductId { get; private set; }
    public Guid SupplyId { get; private set; }
    public Supply? Supply { get; private set; }

    /// <summary>Cantidad en la unidad base del insumo (ej. 25 g de carne).</summary>
    public decimal Quantity { get; private set; }
}

/// <summary>Venta (del local o de la web). Equivale a las filas "Venta" del Registro.</summary>
public sealed class Sale : Entity
{
    private readonly List<SaleLine> _lines = [];

    private Sale() { }

    public Sale(DateTimeOffset at, SaleChannel channel, StorePayment payment, string? customerNote, Guid? orderId)
    {
        At = at;
        Channel = channel;
        Payment = payment;
        CustomerNote = string.IsNullOrWhiteSpace(customerNote) ? null : customerNote.Trim();
        OrderId = orderId;
    }

    public DateTimeOffset At { get; private set; }
    public SaleChannel Channel { get; private set; }
    public StorePayment Payment { get; private set; }
    public string? CustomerNote { get; private set; }
    public Guid? OrderId { get; private set; }
    public decimal Total { get; private set; }
    public decimal Cost { get; private set; }
    public bool IsVoided { get; private set; }
    public IReadOnlyCollection<SaleLine> Lines => _lines;

    public void AddLine(Guid? productId, string productName, string category, int quantity, decimal amount, decimal listPrice, decimal unitCost)
    {
        _lines.Add(new SaleLine(Id, productId, productName, category, quantity, amount, listPrice, unitCost));
        Total = _lines.Sum(l => l.Amount);
        Cost = _lines.Sum(l => l.UnitCost * l.Quantity);
    }

    public void ChangePayment(StorePayment payment) => Payment = payment;

    /// <summary>Anula la venta (no se borra: queda el rastro).</summary>
    public void Void() => IsVoided = true;
}

public sealed class SaleLine : Entity
{
    private SaleLine() { }

    internal SaleLine(Guid saleId, Guid? productId, string productName, string category, int quantity, decimal amount, decimal listPrice, decimal unitCost)
    {
        SaleId = saleId;
        ProductId = productId;
        ProductName = productName;
        Category = category;
        Quantity = quantity;
        Amount = amount;
        ListPrice = listPrice;
        UnitCost = unitCost;
    }

    public Guid SaleId { get; private set; }
    public Guid? ProductId { get; private set; }
    public string ProductName { get; private set; } = string.Empty;
    public string Category { get; private set; } = string.Empty;
    public int Quantity { get; private set; }

    /// <summary>Lo que realmente se cobró (puede tener descuento).</summary>
    public decimal Amount { get; private set; }
    public decimal ListPrice { get; private set; }

    /// <summary>Costo unitario según receta al momento de la venta.</summary>
    public decimal UnitCost { get; private set; }
}

/// <summary>Compra o gasto con (o sin) factura. Equivale a la hoja Compras y a los "Gastos" del Registro.</summary>
public sealed class Expense : Entity
{
    private readonly List<ExpenseLine> _lines = [];

    private Expense() { }

    public Expense(DateTimeOffset at, string? supplier, string? invoice, ExpenseKind kind, StorePayment paidWith, string? note)
    {
        At = at;
        Supplier = string.IsNullOrWhiteSpace(supplier) ? null : supplier.Trim();
        Invoice = string.IsNullOrWhiteSpace(invoice) ? null : invoice.Trim();
        Kind = kind;
        PaidWith = paidWith;
        Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
    }

    public DateTimeOffset At { get; private set; }
    public string? Supplier { get; private set; }
    public string? Invoice { get; private set; }
    public ExpenseKind Kind { get; private set; }
    public StorePayment PaidWith { get; private set; }
    public string? Note { get; private set; }
    public decimal Total { get; private set; }
    public IReadOnlyCollection<ExpenseLine> Lines => _lines;

    public void AddLine(string description, Guid? supplyId, decimal quantity, decimal unitPrice)
    {
        _lines.Add(new ExpenseLine(Id, description, supplyId, quantity, unitPrice));
        Total = _lines.Sum(l => l.Total);
    }
}

public sealed class ExpenseLine : Entity
{
    private ExpenseLine() { }

    internal ExpenseLine(Guid expenseId, string description, Guid? supplyId, decimal quantity, decimal unitPrice)
    {
        ExpenseId = expenseId;
        Description = description.Trim();
        SupplyId = supplyId;
        Quantity = quantity;
        UnitPrice = unitPrice;
        Total = Math.Round(quantity * unitPrice, 2);
    }

    public Guid ExpenseId { get; private set; }
    public string Description { get; private set; } = string.Empty;

    /// <summary>Si es un insumo, la compra suma al inventario (cantidad = paquetes).</summary>
    public Guid? SupplyId { get; private set; }
    public decimal Quantity { get; private set; }
    public decimal UnitPrice { get; private set; }
    public decimal Total { get; private set; }
}

/// <summary>Merma o conteo físico de un insumo.</summary>
public sealed class StockMovement : Entity
{
    private StockMovement() { }

    public StockMovement(Guid supplyId, StockMovementKind kind, decimal quantity, DateTimeOffset at, string? note)
    {
        SupplyId = supplyId;
        Kind = kind;
        Quantity = quantity;
        At = at;
        Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
    }

    public Guid SupplyId { get; private set; }
    public Supply? Supply { get; private set; }
    public StockMovementKind Kind { get; private set; }
    public decimal Quantity { get; private set; }
    public DateTimeOffset At { get; private set; }
    public string? Note { get; private set; }
}

/// <summary>Movimiento de fiados: cargo (queda debiendo) o abono (paga).</summary>
public sealed class CreditEntry : Entity
{
    private CreditEntry() { }

    public CreditEntry(string customer, CreditKind kind, decimal amount, DateTimeOffset at, StorePayment? method, string? note, Guid? saleId)
    {
        Customer = customer.Trim();
        Kind = kind;
        Amount = amount;
        At = at;
        Method = method;
        Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        SaleId = saleId;
    }

    public string Customer { get; private set; } = string.Empty;
    public CreditKind Kind { get; private set; }
    public decimal Amount { get; private set; }
    public DateTimeOffset At { get; private set; }

    /// <summary>Para abonos: con qué pagó (efectivo, Nequi…).</summary>
    public StorePayment? Method { get; private set; }
    public string? Note { get; private set; }
    public Guid? SaleId { get; private set; }
}

/// <summary>Cierre de caja del día.</summary>
public sealed class CashClosing : Entity
{
    private CashClosing() { }

    public CashClosing(DateOnly date, decimal openingBase, decimal? countedCash, string? note)
    {
        Date = date;
        Update(openingBase, countedCash, note);
    }

    public DateOnly Date { get; private set; }
    public decimal OpeningBase { get; private set; }
    public decimal? CountedCash { get; private set; }
    public string? Note { get; private set; }

    public void Update(decimal openingBase, decimal? countedCash, string? note)
    {
        OpeningBase = openingBase;
        CountedCash = countedCash;
        Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
    }
}

/// <summary>Movimientos propios: salario, traslados entre cuentas, aportes, préstamos, ajustes.</summary>
public sealed class OwnMovement : Entity
{
    private OwnMovement() { }

    public OwnMovement(DateTimeOffset at, OwnMovementKind kind, StoreAccount? from, StoreAccount? to, decimal amount, string? note)
    {
        At = at;
        Kind = kind;
        From = from;
        To = to;
        Amount = amount;
        Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
    }

    public DateTimeOffset At { get; private set; }
    public OwnMovementKind Kind { get; private set; }
    public StoreAccount? From { get; private set; }
    public StoreAccount? To { get; private set; }
    public decimal Amount { get; private set; }
    public string? Note { get; private set; }
}

/// <summary>Gasto fijo (gas, arriendo, transporte…) con su periodicidad.</summary>
public sealed class FixedCost : Entity
{
    private FixedCost() { }

    public FixedCost(string concept, decimal amount, int everyDays)
    {
        Update(concept, amount, everyDays);
    }

    public string Concept { get; private set; } = string.Empty;
    public decimal Amount { get; private set; }
    public int EveryDays { get; private set; }

    public decimal Monthly => EveryDays <= 0 ? 0 : Math.Round(Amount * 30m / EveryDays, 0);

    public void Update(string concept, decimal amount, int everyDays)
    {
        Concept = concept.Trim();
        Amount = Math.Max(0, amount);
        EveryDays = Math.Clamp(everyDays, 1, 365);
    }
}

/// <summary>Ítem de la lista "Por comprar".</summary>
public sealed class ShoppingItem : Entity
{
    private ShoppingItem() { }

    public ShoppingItem(string name, string? purpose, string? quantity, decimal estimatedPrice, string? note, Guid? supplyId)
    {
        Update(name, purpose, quantity, estimatedPrice, note);
        SupplyId = supplyId;
    }

    public string Name { get; private set; } = string.Empty;
    public string? Purpose { get; private set; }
    public string? QuantityText { get; private set; }
    public decimal EstimatedPrice { get; private set; }
    public decimal? RealPrice { get; private set; }
    public bool Bought { get; private set; }
    public string? Note { get; private set; }
    public Guid? SupplyId { get; private set; }

    public void Update(string name, string? purpose, string? quantity, decimal estimatedPrice, string? note)
    {
        Name = name.Trim();
        Purpose = string.IsNullOrWhiteSpace(purpose) ? null : purpose.Trim();
        QuantityText = string.IsNullOrWhiteSpace(quantity) ? null : quantity.Trim();
        EstimatedPrice = Math.Max(0, estimatedPrice);
        Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
    }

    public void MarkBought(bool bought, decimal? realPrice)
    {
        Bought = bought;
        RealPrice = realPrice;
    }
}

/// <summary>Configuración financiera del negocio (una sola fila).</summary>
public sealed class StoreSettings : Entity
{
    public static readonly Guid SingletonId = new("7a1f0c2e-0000-4000-8000-000000000001");

    private StoreSettings() { }

    public static StoreSettings CreateDefault() => new()
    {
        Id = SingletonId,
        MonthlySalesGoal = 1_500_000,
        MonthlySalaryGoal = 2_000_000,
        InitialInvestment = 360_000,
        InvestmentSharePercent = 50,
        FoodTargetMargin = 55,
        OtherTargetMargin = 35,
        NuAnnualYieldPercent = 9.25m,
    };

    public decimal MonthlySalesGoal { get; private set; }
    public decimal MonthlySalaryGoal { get; private set; }
    public decimal InitialInvestment { get; private set; }

    /// <summary>% de la ganancia libre que se aparta para pagar la inversión (el resto es tu salario).</summary>
    public decimal InvestmentSharePercent { get; private set; }
    public DateOnly? BusinessStartDate { get; private set; }

    /// <summary>Margen objetivo para comidas (Excel: 55 %).</summary>
    public decimal FoodTargetMargin { get; private set; }

    /// <summary>Margen objetivo para bebidas, mecato y arepas (Excel: 35 %).</summary>
    public decimal OtherTargetMargin { get; private set; }
    public decimal NuAnnualYieldPercent { get; private set; }

    /// <summary>Día de descanso (no se cuenta en las proyecciones). Por defecto lunes.</summary>
    public DayOfWeek RestDay { get; private set; } = DayOfWeek.Monday;

    /// <summary>Punto de partida de las cuentas (último conteo real).</summary>
    public DateTimeOffset? BalancesCountedAt { get; private set; }
    public decimal CashStartBalance { get; private set; }
    public decimal NuStartBalance { get; private set; }

    public void Update(decimal salesGoal, decimal salaryGoal, decimal investment, decimal investmentShare, DateOnly? startDate,
        decimal foodMargin, decimal otherMargin, decimal nuYield, DayOfWeek restDay)
    {
        RestDay = restDay;
        MonthlySalesGoal = Math.Max(0, salesGoal);
        MonthlySalaryGoal = Math.Max(0, salaryGoal);
        InitialInvestment = Math.Max(0, investment);
        InvestmentSharePercent = Math.Clamp(investmentShare, 0, 100);
        BusinessStartDate = startDate;
        FoodTargetMargin = Math.Clamp(foodMargin, 0, 95);
        OtherTargetMargin = Math.Clamp(otherMargin, 0, 95);
        NuAnnualYieldPercent = Math.Clamp(nuYield, 0, 100);
    }

    public void SetBalances(DateTimeOffset countedAt, decimal cash, decimal nu)
    {
        BalancesCountedAt = countedAt;
        CashStartBalance = cash;
        NuStartBalance = nu;
    }
}
