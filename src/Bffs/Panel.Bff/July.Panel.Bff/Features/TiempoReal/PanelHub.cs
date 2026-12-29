using July.BuildingBlocks.Security.Jwt;
using July.Services.Shared.Seguridad;
using Microsoft.AspNetCore.SignalR;

namespace July.Panel.Bff.Features.TiempoReal;

/// <summary>Los grupos a los que se avisa; cada conexión entra en los suyos según su token.</summary>
public static class Grupos
{
    public static string Rol(string rol) => $"rol:{rol}";

    public static string Colaborador(Guid id) => $"colaborador:{id}";

    public static string Agencia(string agencia) => $"agencia:{agencia}";
}

/// <summary>Solo de servidor a cliente: no tiene métodos que el panel pueda invocar.</summary>
public sealed class PanelHub(Reparto reparto) : Hub
{
    public override Task OnConnectedAsync()
    {
        var usuario = Context.User!;
        List<string> grupos = [];
        if (Guid.TryParse(usuario.FindFirst("sub")?.Value, out var id))
        {
            grupos.Add(Grupos.Colaborador(id));
        }

        grupos.AddRange(usuario.FindAll(ClaimsJuly.Rol).Select(r => Grupos.Rol(r.Value)));
        if (usuario.IsInRole(RolesPanel.Agencia) && usuario.FindFirst(ClaimsJuly.Agencia)?.Value is { } agencia)
        {
            grupos.Add(Grupos.Agencia(agencia));
        }

        reparto.Conectar(Context.ConnectionId, grupos);
        return Task.CompletedTask;
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        reparto.Desconectar(Context.ConnectionId);
        return Task.CompletedTask;
    }
}
