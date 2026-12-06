namespace Taffy.Infrastructure.Persistence.Seed;

/// <summary>
/// Menú inicial tomado del menú impreso de Comidas Taffy (diciembre 2026), en el mismo orden.
/// Solo se carga en una base vacía: después del primer arranque el menú se administra desde el panel de admin.
/// </summary>
internal static class MenuSeed
{
    public sealed record SeedProduct(string Name, decimal Price, string? Description = null, string? Badge = null, bool Featured = false);

    public sealed record SeedCategory(string Name, string Icon, IReadOnlyList<SeedProduct> Products);

    public static readonly IReadOnlyList<SeedCategory> Categories =
    [
        new("Combos", "combo",
        [
            new("Combo 1", 5000, "Empanada + gaseosa."),
            new("Combo 2", 10000, "Hamburguesa + gaseosa."),
            new("Combo 3", 5000, "Arepa con queso + gaseosa."),
            new("Combo 4", 14000, "Hamburguesa + papa a la francesa + gaseosa.", "El más pedido", true),
            new("Combo 5", 9500, "Perro caliente + gaseosa."),
            new("Combo Pareja", 24000, "2 hamburguesas + 2 papas + 2 gaseosas. Para compartir (o no).", "Ahorras $4.000", true),
        ]),
        new("Hamburguesas", "burger",
        [
            new("Hamburguesa", 9000, "Carne, queso y salsas de la casa."),
            new("Hamburguesa doble carne", 13000, "Doble carne, doble queso y salsas."),
            new("Hamburguesa de la casa", 17000, "Doble carne, doble queso, jamón, tocineta, maíz, lechuga y tomate.", "Nuevo", true),
        ]),
        new("Empanadas y arepas", "empanada",
        [
            new("Empanada de carne", 3000, "Crocante, rellena de carne molida y arroz.", "La favorita", true),
            new("Empanada de pollo", 3000, "Crocante, rellena de pollo y arroz."),
            new("Arepa con queso", 2800, "Arepa asada con queso derretido."),
            new("Chorizo con arepa", 8000, "Chorizo asado con arepa."),
        ]),
        new("Perros y salchipapas", "hotdog",
        [
            new("Perro caliente", 7500, "Pan suave, salchicha americana Angus y salsas."),
            new("Salchipapa mini", 4000, "La versión pequeña para el antojo."),
            new("Salchipapa sencilla", 8000, "Papa a la francesa con salchicha americana y salsas."),
            new("Salchipapa especial", 15000, "Papa a la francesa, doble salchicha americana y extra salsas.", "Para antojados", true),
            new("Papa a la francesa", 5000, "Porción de papa a la francesa."),
        ]),
        new("Patacones y yuca", "patacon",
        [
            new("Patacón con carne", 8000, "Patacón crocante con carne y salsas."),
            new("Yuca con carne", 8000, "Yuca frita con carne y salsas."),
            new("Patacón especial", 10000, "Patacón con carne, queso y salsas."),
            new("Yuca especial", 10000, "Yuca con carne, queso y salsas."),
        ]),
        new("Dorilocos", "share",
        [
            new("Dorilocos pequeño", 12000, "Tamaño personal."),
            new("Dorilocos mediano", 17000, "Tamaño mediano."),
            new("Dorilocos familiar", 33000, "Tamaño familiar, para compartir."),
        ]),
        new("Bebidas", "drink",
        [
            new("Coca-Cola 250 ml", 2500),
            new("Coca-Cola 400 ml", 3500),
            new("Agua", 2000),
            new("Tinto", 1000),
            new("Café en leche", 2000),
            new("Aromática", 1000),
        ]),
    ];
}
