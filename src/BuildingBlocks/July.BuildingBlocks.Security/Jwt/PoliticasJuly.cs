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
}
