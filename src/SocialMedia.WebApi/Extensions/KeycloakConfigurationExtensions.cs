using SocialMedia.Application.Models;

namespace SocialMedia.WebApi.Extensions
{
    public static class KeycloakConfigurationExtensions
    {
        public static KeycloakSettings KeycloakSettingGet(this IServiceCollection services, IConfiguration configuration)
        {
            var keycloakSection = configuration.GetSection("Keycloak");
            services.Configure<KeycloakSettings>(keycloakSection);

            var settings = keycloakSection.Get<KeycloakSettings>()!;
            return settings;
        }
    }
}
