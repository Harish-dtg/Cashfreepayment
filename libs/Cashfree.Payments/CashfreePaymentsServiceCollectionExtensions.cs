using Cashfree.Payments.Configuration;
using Cashfree.Payments.Data;
using Cashfree.Payments.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Cashfree.Payments;

public static class CashfreePaymentsServiceCollectionExtensions
{
    /// <summary>
    /// Registers the Cashfree payment module: validated settings, the Cashfree HTTP client,
    /// the payments DbContext and the payment service. The controller is discovered automatically
    /// because it lives in this assembly.
    /// </summary>
    /// <param name="configureDatabase">
    /// Configures the database, for example: options => options.UseSqlServer(connectionString).
    /// </param>
    public static IServiceCollection AddCashfreePayments(
        this IServiceCollection services,
        IConfiguration configuration,
        Action<DbContextOptionsBuilder> configureDatabase,
        string settingsSection = CashfreeSettings.SectionName)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(configureDatabase);

        services
            .AddOptions<CashfreeSettings>()
            .Bind(configuration.GetSection(settingsSection))
            .Validate(s => !string.IsNullOrWhiteSpace(s.AppId), "Cashfree:AppId is required.")
            .Validate(s => !string.IsNullOrWhiteSpace(s.SecretKey), "Cashfree:SecretKey is required (use user-secrets or an environment variable).")
            .Validate(s => CashfreeSettings.IsValidEnvironment(s.Environment), "Cashfree:Environment must be 'Sandbox' or 'Production'.")
            .Validate(s => !string.IsNullOrWhiteSpace(s.ReturnUrl), "Cashfree:ReturnUrl is required.")
            .ValidateOnStart();

        services.AddHttpClient(CashfreePaymentService.HttpClientName, (sp, client) =>
        {
            var settings = sp.GetRequiredService<IOptions<CashfreeSettings>>().Value;
            client.BaseAddress = new Uri(settings.BaseUrl);
            client.Timeout = TimeSpan.FromSeconds(30);
        });

        services.AddDbContext<PaymentsDbContext>(configureDatabase);
        services.AddScoped<ICashfreePaymentService, CashfreePaymentService>();

        return services;
    }
}
