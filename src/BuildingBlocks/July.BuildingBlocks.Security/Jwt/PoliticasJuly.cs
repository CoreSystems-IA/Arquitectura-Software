using Microsoft.AspNetCore.Authorization;

namespace July.BuildingBlocks.Security.Jwt;

public static class PoliticasJuly
{
    /// <summary>Solo las llamadas entre servicios cuyo claim <c>azp</c> esté en la lista.</summary>
    public static AuthorizationPolicy SoloServicios(params string[] servicios) =>
        new AuthorizationPolicyBuilder()
            .RequireAuthenticatedUser()
            .RequireClaim(ClaimsJuly.Servicio, servicios)
            .Build();

    /// <summary>Un servicio de la lista o un usuario del panel con alguno de los roles.</summary>
    public static AuthorizationPolicy ServiciosORol(string[] servicios, params string[] roles) =>
        new AuthorizationPolicyBuilder()
            .RequireAuthenticatedUser()
            .RequireAssertion(c =>
                c.User.HasClaim(x => x.Type == ClaimsJuly.Servicio && servicios.Contains(x.Value))
                || roles.Any(rol => c.User.HasClaim(ClaimsJuly.Rol, rol))
            )
            .Build();
}
