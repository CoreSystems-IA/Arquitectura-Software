using System.Buffers.Text;
using System.Security.Cryptography;
using FluentValidation;
using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Canales.Contracts;
using July.Services.Canales.Dtos.V1;

namespace July.Services.Canales.Features.AbrirSesion.V1;

public sealed record AbrirSesionComando(string? PaginaOrigen) : ICommand<SesionDto>;

public sealed class AbrirSesionValidador : AbstractValidator<AbrirSesionComando>
{
    private const int LargoPagina = 2048;

    public AbrirSesionValidador() =>
        RuleFor(c => c.PaginaOrigen)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .WithMessage("Es obligatorio.")
            .MaximumLength(LargoPagina)
            .WithMessage($"Admite hasta {LargoPagina} caracteres.")
            .Must(p =>
                Uri.TryCreate(p, UriKind.Absolute, out var uri)
                && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
            )
            .WithMessage("Debe ser una URL http o https.");
}

/// <summary>CU-08 flujo 1, pasos 1a y 2a.</summary>
public sealed class AbrirSesionManejador(ISesionesWeb sesiones) : ICommandHandler<AbrirSesionComando, SesionDto>
{
    private static readonly TimeSpan Vigencia = TimeSpan.FromHours(24);

    public async Task<Result<SesionDto>> HandleAsync(AbrirSesionComando comando, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(comando);
        var token = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
        await sesiones
            .GuardarAsync(Huella.De(token), new(comando.PaginaOrigen!), Vigencia, cancelacion)
            .ConfigureAwait(false);
        return new SesionDto(token);
    }
}
