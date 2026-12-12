using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace HospitalityOS.BuildingBlocks.Infrastructure.Security;

public static class JwtAuthenticationSetup
{
    public const string SigningAlgorithm = SecurityAlgorithms.HmacSha256;

    /// <summary>
    /// JWT bearer authentication for staff access tokens (issued by the Identity module with the same
    /// <see cref="JwtOptions"/>) and the scoped <c>ICurrentUser</c>. Fails at startup when the signing key is missing or
    /// shorter than 256 bits (fail closed).
    /// </summary>
    public static IServiceCollection AddJwtAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .ValidateDataAnnotations()
            .Validate(HasValidKey, $"{JwtOptions.SectionName}:SigningKey must be base64 of at least {JwtOptions.MinimumKeyBytes} bytes.")
            .ValidateOnStart();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearer, jwtOptions) =>
            {
                var jwt = jwtOptions.Value;

                // Keep the token's claim names (sub, tid, pid) instead of mapping them to long WS-* URIs.
                bearer.MapInboundClaims = false;
                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = jwt.Issuer,
                    ValidAudience = jwt.Audience,
                    IssuerSigningKey = new SymmetricSecurityKey(jwt.SigningKeyBytes()),
                    ValidAlgorithms = [SigningAlgorithm],
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    RequireExpirationTime = true,
                    RequireSignedTokens = true,
                    ClockSkew = TimeSpan.FromSeconds(30),
                    NameClaimType = AuthClaimTypes.Subject,
                };
            });

        services.AddHttpContextAccessor();
        services.TryAddScoped<BuildingBlocks.Security.ICurrentUser, HttpCurrentUser>();

        return services;
    }

    private static bool HasValidKey(JwtOptions options)
    {
        try
        {
            _ = options.SigningKeyBytes();
            return true;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }
}
