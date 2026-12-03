using Taffy.Application.Abstractions.Messaging;
using Taffy.Application.Common;
using Taffy.Application.Features.Auth;
using Taffy.Domain.Common;

namespace Taffy.UnitTests;

public class SlugTests
{
    [Theory]
    [InlineData("Patacón especial", "patacon-especial")]
    [InlineData("  Coca-Cola 400 ml ", "coca-cola-400-ml")]
    [InlineData("Ñame & Café!!", "name-cafe")]
    public void Genera_slugs_limpios(string input, string expected) => Assert.Equal(expected, Slug.From(input));
}

public class RulesTests
{
    [Theory]
    [InlineData("corta1")]
    [InlineData("soloLetrasLargas")]
    [InlineData("1234567890123")]
    [InlineData("juanito2024abc")]
    public void Rechaza_contrasenas_debiles(string password) =>
        Assert.NotEmpty(Rules.Password(password, "juanito@mail.com"));

    [Fact]
    public void Acepta_contrasena_valida() =>
        Assert.Empty(Rules.Password("Empanada-con-aji-7", "ana@mail.com"));

    [Theory]
    [InlineData("no-es-correo")]
    [InlineData("ana@")]
    [InlineData("")]
    public void Rechaza_correos_invalidos(string email) => Assert.NotEmpty(Rules.Email(email));
}

public class SenderTests
{
    private sealed class FakeProvider(object? validators, object? handler) : IServiceProvider
    {
        public object? GetService(Type serviceType) =>
            serviceType.IsGenericType && serviceType.GetGenericTypeDefinition() == typeof(IEnumerable<>) ? validators : handler;
    }

    private sealed class CountingHandler : IRequestHandler<LoginCommand, AuthResult>
    {
        public int Calls { get; private set; }

        public Task<Result<AuthResult>> Handle(LoginCommand request, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(Result.Failure<AuthResult>(Error.Unauthorized("x", "x")));
        }
    }

    [Fact]
    public async Task No_llama_al_handler_si_la_validacion_falla()
    {
        var handler = new CountingHandler();
        var validators = new IValidator<LoginCommand>[] { new LoginValidator() };
        var sender = new Sender(new FakeProvider(validators, handler));

        var result = await sender.Send(new LoginCommand("", ""), TestContext.Current.CancellationToken);

        Assert.True(result.IsFailure);
        Assert.Equal(0, handler.Calls);
    }

    [Fact]
    public async Task Llama_al_handler_si_la_peticion_es_valida()
    {
        var handler = new CountingHandler();
        var validators = new IValidator<LoginCommand>[] { new LoginValidator() };
        var sender = new Sender(new FakeProvider(validators, handler));

        await sender.Send(new LoginCommand("ana@mail.com", "Empanada-con-aji-7"), TestContext.Current.CancellationToken);

        Assert.Equal(1, handler.Calls);
    }
}
