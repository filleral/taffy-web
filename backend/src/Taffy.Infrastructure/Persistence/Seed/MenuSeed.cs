namespace Taffy.Infrastructure.Persistence.Seed;

/// <summary>
/// Menú inicial tomado de la hoja "Productos" de Caja TAFFY (precios vigentes, diciembre 2026).
/// Después del primer arranque el menú se administra desde el panel de admin.
/// </summary>
internal static class MenuSeed
{
    public sealed record SeedProduct(string Name, decimal Price, string? Description = null, string? Badge = null, bool Featured = false);

    public sealed record SeedCategory(string Name, string Icon, IReadOnlyList<SeedProduct> Products);

    private const string DrinkSwap = "Cambia la gaseosa por Coca-Cola o agua sin costo.";

    public static readonly IReadOnlyList<SeedCategory> Categories =
    [
        new("Combos", "combo",
        [
            new("Combo Pareja", 24000, "2 hamburguesas + 2 papas a la francesa + 2 gaseosas. Para compartir (o no).", "Ahorras $3.000", true),
            new("Combo Hamburguesa con papas", 14000, $"Hamburguesa + papa a la francesa + gaseosa. {DrinkSwap}", "El más pedido", true),
            new("Combo Hamburguesa", 10000, $"Hamburguesa + gaseosa. {DrinkSwap}"),
            new("Combo Full", 15000, "Hamburguesa + empanada + papas."),
            new("Combo Perro", 9500, "Perro caliente + gaseosa."),
            new("Combo Salchipapa", 9000, "Salchipapa + gaseosa."),
            new("Combo Empanada", 5000, $"Empanada + gaseosa. {DrinkSwap}"),
            new("Combo Arepa", 5000, $"Arepa con queso + gaseosa. {DrinkSwap}"),
        ]),
        new("Hamburguesas", "burger",
        [
            new("Hamburguesa de la casa", 17000, "La grande de Taffy: doble carne, doble queso y extra salsas.", "De la casa", true),
            new("Hamburguesa doble carne", 13000, "Doble carne, doble queso y salsas."),
            new("Hamburguesa", 9000, "Carne, queso y salsas de la casa."),
        ]),
        new("Perros y salchipapas", "hotdog",
        [
            new("Salchipapa especial", 15000, "Papa a la francesa, doble salchicha americana y extra salsas.", "Para antojados", true),
            new("Salchipapa", 8000, "Papa a la francesa con salchicha americana y salsas."),
            new("Perro caliente", 7500, "Pan suave, salchicha americana Angus y salsas."),
            new("Salchipapa mini", 4000, "La versión pequeña para el antojo."),
        ]),
        new("Patacones y yucas", "patacon",
        [
            new("Patacón especial", 10000, "Patacón con carne, queso y salsas."),
            new("Yuca especial", 10000, "Yuca con carne, queso y salsas."),
            new("Patacón con carne", 8000, "Patacón crocante con carne y salsas."),
            new("Yuca con carne", 8000, "Yuca frita con carne y salsas."),
        ]),
        new("Empanadas y arepas", "empanada",
        [
            new("Empanada", 3000, "Crocante, rellena de carne molida y arroz.", "La favorita", true),
            new("Empanada de pollo", 3000, "Crocante, rellena de pollo y arroz."),
            new("Arepa con queso", 2800, "Arepa asada con queso derretido."),
            new("Chorizo con arepa", 8000, "Chorizo asado con arepa."),
        ]),
        new("Para compartir", "share",
        [
            new("Dorilocos familiar", 33000, "Tamaño familiar, para compartir."),
            new("Dorilocos mediano", 17000, "Tamaño mediano."),
            new("Dorilocos pequeño", 12000, "Tamaño personal."),
            new("Papa a la francesa", 5000, "Porción de papa a la francesa."),
        ]),
        new("Bebidas", "drink",
        [
            new("Coca-Cola 400 ml", 3500),
            new("Gaseosa Postobón", 2500),
            new("Coca-Cola", 2500, "250 ml."),
            new("Agua", 2000),
            new("Tinto", 1000),
            new("Aromática", 1000),
        ]),
        new("Mecato", "snack",
        [
            new("Gomitas", 4000),
            new("Papas de paquete", 2000),
            new("Galleta Oreo grande", 2000),
            new("Ponky", 1800),
            new("Galleta Oreo", 1500),
            new("Saltín", 1500),
            new("Papitas chip", 1000),
            new("Chiricos", 1000),
            new("Waffer", 1000),
            new("Nucita", 1000),
            new("Bon Bon Bum", 800),
            new("Chicle", 200),
        ]),
    ];
}
