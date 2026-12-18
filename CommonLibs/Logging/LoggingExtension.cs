using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CommonLibs.Logging
{
    public static class DynamicLoggingExtension
    {
        public static void AddDynamicLogging(this WebApplicationBuilder builder)
        {
            builder.Services.Configure<LoggingOptions>(builder.Configuration.GetSection("Logging"));

            var provider = builder.Configuration.GetValue<string>("Logging:Provider") ?? "Serilog";

            if (provider.Equals("Log4net", StringComparison.OrdinalIgnoreCase))
            {
                builder.AddSharedLog4net();
            }
            else
            {
                builder.AddSharedSerilog();
            }
        }

        public static void UseDynamicLogging(this WebApplication app)
        {
            var options = app.Services.GetRequiredService<IOptions<LoggingOptions>>().Value;

            if (options.Provider.Equals("Log4net", StringComparison.OrdinalIgnoreCase))
            {
                app.UseSharedLog4netRequestLogging();
            }
            else
            {
                app.UseSharedSerilogRequestLogging();
            }
        }
    }
}
