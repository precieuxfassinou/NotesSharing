namespace Auth.Infrastructure.Keycloak;

public class KeycloakOptions
{
    public string ServerUrl { get; set; } = null!;
    public string Realm { get; set; } = null!;
    public string ClientId { get; set; } = null!;
    public string ClientSecret { get; set; } = null!;
    public string AdminUser { get; set; } = null!;
    public string AdminPassword { get; set; } = null!;
}
