using Lrp.Application.Auth;
using Lrp.Application.Chat;
using Lrp.Application.Common;
using Lrp.Application.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Lrp.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<IAuditService, AuditService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IUsersService, UsersService>();
        services.AddScoped<IGeographyService, GeographyService>();
        services.AddScoped<IDashboardService, DashboardService>();
        services.AddScoped<IAnalyticsService, AnalyticsService>();
        services.AddScoped<IForecastingService, ForecastingService>();
        services.AddScoped<IWhatsAppService, WhatsAppService>();
        services.AddScoped<IChatService, ChatService>();
        return services;
    }
}
