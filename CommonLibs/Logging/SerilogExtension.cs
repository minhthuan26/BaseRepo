using AutoMapper;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.CodeAnalysis;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Serilog;
using Serilog.Context;
using Serilog.Core;
using Serilog.Debugging;
using Serilog.Events;
using System.Diagnostics;
using System.Text;

namespace CommonLibs.Logging
{

    public class LocalTimeEnricher : ILogEventEnricher
    {
        public void Enrich(LogEvent logEvent, ILogEventPropertyFactory propertyFactory)
        {
            var localTime = DateTime.Now.ToString("dd-MM-yyyy HH:mm:ss");

            logEvent.AddPropertyIfAbsent(
                propertyFactory.CreateProperty("LocalTime", localTime));
        }
    }

    public static class SerilogExtension
    {
        private const string CorrelationIdHeaderKey = "X-Correlation-ID";

        private static readonly string[] ExcludedPaths =
        {
            "/swagger",
            "/health",
            "/favicon.ico"
        };

        private static bool ShouldSkipLogging(PathString path)
        {
            return ExcludedPaths.Any(x =>
                path.StartsWithSegments(x,
                    StringComparison.OrdinalIgnoreCase));
        }

        public static void AddSharedSerilog(this WebApplicationBuilder builder)
        {

            Log.Logger = new LoggerConfiguration()
                .ReadFrom.Configuration(builder.Configuration)
                .Enrich.FromLogContext()
                .Enrich.With<LocalTimeEnricher>()
                .Enrich.WithDemystifiedStackTraces()
                .CreateLogger();

            builder.Host.UseSerilog();
        }

        public static void UseSharedSerilogRequestLogging(this WebApplication app, Action<LoggingOptions>? configure = null)
        {
            var options = app.Services.GetRequiredService<IOptions<LoggingOptions>>().Value;

            app.Use(async (context, next) =>
            {
                if (ShouldSkipLogging(context.Request.Path))
                {
                    await next();
                    return;
                }

                #region Xử lý CorrelationId
                if (!context.Request.Headers.TryGetValue(CorrelationIdHeaderKey, out var correlationId))
                {
                    correlationId = Guid.NewGuid().ToString();
                }

                if (!context.Response.Headers.ContainsKey(CorrelationIdHeaderKey))
                {
                    context.Response.Headers[CorrelationIdHeaderKey] = correlationId;
                }
                #endregion

                using (LogContext.PushProperty("CorrelationId", correlationId.ToString()))
                using (LogContext.PushProperty("TraceId", Activity.Current?.TraceId.ToString() ?? context.TraceIdentifier))
                using (LogContext.PushProperty("SpanId", Activity.Current?.SpanId.ToString()))
                {
                    string requestBody = string.Empty;
                    Dictionary<string, string> requestHeaders = new();
                    var disableBodyLogging = SensitiveDataMasker.IsBodyLoggingDisabled(context.Request.Path);

                    var originalResponseBody = context.Response.Body;

                    await using var responseBodyStream = new MemoryStream();
                    context.Response.Body = responseBodyStream;

                    try
                    {
                        #region Xử lý và đọc nội dung Request
                        requestHeaders = context.Request.Headers.ToDictionary(
                            h => h.Key,
                            h => SensitiveHeaderMasker.Mask(h.Key, h.Value.ToString())
                        );

                        if (!disableBodyLogging && options.LogRequestBody && context.Request.ContentLength > 0)
                        {
                            try
                            {
                                if (SensitiveDataMasker.IsJsonOrFormContentType(context.Request.ContentType) && context.Request.Body.CanRead)
                                {
                                    context.Request.EnableBuffering();
                                    context.Request.Body.Position = 0;
                                    try
                                    {
                                        using (var reader = new StreamReader(context.Request.Body, Encoding.UTF8, leaveOpen: true))
                                        {
                                            requestBody = await reader.ReadToEndAsync();
                                        }
                                    }
                                    finally
                                    {
                                        if (context.Request.Body.CanSeek)
                                        {
                                            context.Request.Body.Position = 0;
                                        }
                                    }
                                    requestBody = SensitiveDataMasker.MaskBody(requestBody, context.Request.ContentType);
                                    requestBody = SensitiveDataMasker.TrimBody(requestBody, options.MaxBodyLength);
                                }
                                else
                                {
                                    requestBody = SensitiveDataMasker.BodyNotLogged;
                                }
                            }
                            catch (Exception ex)
                            {
                                requestBody = SensitiveDataMasker.BodyNotLogged;
                                SelfLog.WriteLine($"[Serilog Extension Error] Không thể đọc Request Body: {ex.Message}");
                            }
                        }
                        #endregion

                        await next();

                        var isSuccess = context.Response.StatusCode < 400;
                        var shouldLog = (isSuccess && options.LogSuccessResponse) || (!isSuccess && options.LogFailedResponse);

                        if (shouldLog)
                        {
                            #region Xử lý và đọc nội dung Response Headers (Luôn an toàn)
                            var responseHeaders = context.Response.Headers.ToDictionary(
                                h => h.Key,
                                h => SensitiveHeaderMasker.Mask(h.Key, h.Value.ToString())
                            );
                            #endregion

                            #region Xử lý và đọc nội dung Response Body (Được bọc bẫy lỗi riêng biệt)
                            string responseBody = string.Empty;
                            if (!disableBodyLogging && options.LogResponseBody)
                            {
                                try
                                {
                                    if (context.Response.Body.CanSeek && context.Response.Body.Length > 0)
                                    {
                                        if (SensitiveDataMasker.IsJsonOrFormContentType(context.Response.ContentType))
                                        {
                                            context.Response.Body.Seek(0, SeekOrigin.Begin);
                                            using (var responseReader = new StreamReader(context.Response.Body, Encoding.UTF8, leaveOpen: true))
                                            {
                                                responseBody = await responseReader.ReadToEndAsync();
                                            }
                                            context.Response.Body.Seek(0, SeekOrigin.Begin);
                                            responseBody = SensitiveDataMasker.MaskBody(responseBody, context.Response.ContentType);
                                            responseBody = SensitiveDataMasker.TrimBody(responseBody, options.MaxBodyLength);
                                        }
                                        else
                                        {
                                            responseBody = SensitiveDataMasker.BodyNotLogged;
                                        }
                                    }
                                }
                                catch (Exception ex)
                                {
                                    SelfLog.WriteLine($"[Serilog Extension Error] Không thể đọc Response Body: {ex.Message}");
                                }
                            }
                            #endregion

                            #region Thực hiện tạo Structured Logging chi tiết (Headers luôn xuất hiện ở đây)
                            var logger = Log.ForContext("RequestMethod", context.Request.Method)
                                           .ForContext("RequestPath", context.Request.Path.ToString())
                                           .ForContext("QueryString", SensitiveDataMasker.MaskQueryString(context.Request.QueryString.ToString()))
                                           .ForContext("StatusCode", context.Response.StatusCode)
                                           .ForContext("RequestHeaders", requestHeaders, true)
                                           .ForContext("ResponseHeaders", responseHeaders, true);

                            if (!string.IsNullOrWhiteSpace(requestBody))
                                logger = logger.ForContext("RequestBody", requestBody, destructureObjects: true);

                            if (!string.IsNullOrWhiteSpace(responseBody))
                                logger = logger.ForContext("ResponseBody", responseBody, destructureObjects: true);

                            if (isSuccess)
                                logger.Information("HTTP Request Completed");
                            else
                                logger.Warning("HTTP Request Failed");
                            #endregion
                        }

                        responseBodyStream.Seek(0, SeekOrigin.Begin);
                        await responseBodyStream.CopyToAsync(originalResponseBody);
                    }
                    catch (Exception ex)
                    {
                        Log.ForContext("RequestMethod", context.Request.Method)
                           .ForContext("RequestPath", context.Request.Path.ToString())
                           .ForContext("RequestHeaders", requestHeaders, true)
                           .Error(ex, "HTTP Request Fatal Error");
                        throw;
                    }
                    finally
                    {
                        context.Response.Body = originalResponseBody;
                    }
                }
            });

            app.UseSerilogRequestLogging(serilogOptions =>
            {
                serilogOptions.MessageTemplate = "HTTP {RequestMethod} {RequestPath} responded {StatusCode} in {Elapsed:0.0000}ms";

                serilogOptions.EnrichDiagnosticContext = (diagnosticContext, httpContext) =>
                {
                    if (httpContext.Response.Headers.TryGetValue(CorrelationIdHeaderKey, out var correlationIdValue))
                    {
                        diagnosticContext.Set("CorrelationId", correlationIdValue.ToString());
                    }
                };
            });

            var lifetime = app.Services.GetRequiredService<IHostApplicationLifetime>();
            lifetime.ApplicationStopped.Register(Log.CloseAndFlush);
        }
    }
}
