using CommonLibs.Options;
using CommonLibs.Services;
using CommonLibs.Utils;
using Dapper;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Threading.Tasks;

namespace CommonLibs.Middlewares
{
    public class AuthorizationMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly IConfiguration _configuration;
        private readonly AppOptions _options;

        public AuthorizationMiddleware(RequestDelegate next, IConfiguration configuration, IOptions<AppOptions> options)
        {
            _next = next;
            _configuration = configuration;
            _options = options.Value;
        }

        public async Task Invoke(HttpContext context, IJwtTokenService jwtTokenService, ISqlConnectionFactory sqlConnectionFactory, IRedisService redisService)
        {
            try
            {
                var endpoint = context.GetEndpoint();
                if (endpoint != null)
                {
                    var hasAllowAnonymous = endpoint.Metadata.GetMetadata<Microsoft.AspNetCore.Authorization.AllowAnonymousAttribute>() != null;

                    var authorizeData = endpoint.Metadata.GetMetadata<Microsoft.AspNetCore.Authorization.IAuthorizeData>();

                    if (hasAllowAnonymous || authorizeData == null)
                    {
                        await _next(context);
                        return;
                    }
                }
                else
                {
                    context.Response.StatusCode = (int)HttpStatusCode.NotFound;
                    context.Response.ContentType = "application/json";
                    await context.Response.WriteAsJsonAsync(new { code = HttpStatusCode.NotFound, message = "Route không tồn tại trên Gateway." });
                    return;
                }

                string bearerToken = context.Request.Headers["Authorization"];
                if (string.IsNullOrEmpty(bearerToken) || !bearerToken.StartsWith("Bearer "))
                {
                    throw new AppException("Unauthorized.", HttpStatusCode.Unauthorized);
                }

                string accessToken = bearerToken.Split(" ")[1];

                if (!context.Request.Headers.TryGetValue("X-Device-ID", out var deviceId) || string.IsNullOrEmpty(deviceId))
                {
                    throw new AppException("Missing X-Device-ID header.", HttpStatusCode.BadRequest);
                }

                if (!context.Request.Headers.TryGetValue("X-Device-Name", out var deviceName) || string.IsNullOrEmpty(deviceName))
                {
                    throw new AppException("Missing X-Device-Name header.", HttpStatusCode.BadRequest);
                }

                List<Claim> claims = await jwtTokenService.VerifyToken(accessToken, _options.ActualAccessKey);

                var roleNames = claims.Where(claim => claim.Type == "role" || claim.Type == ClaimTypes.Role).Select(claim => claim.Value).ToList();
                var userIdClaim = claims.FirstOrDefault(claim => claim.Type == "id" || claim.Type == ClaimTypes.NameIdentifier);
                var autoIdClaim = claims.FirstOrDefault(claim => claim.Type == "auto_id");
                var siteIdClaim = claims.FirstOrDefault(claim => claim.Type == "site_id");

                if (roleNames.Count == 0 || userIdClaim == null || autoIdClaim == null || siteIdClaim == null)
                {
                    throw new AppException("Token payload is not valid.", HttpStatusCode.BadRequest);
                }

                string userId = userIdClaim.Value;
                string autoId = autoIdClaim.Value;
                string siteId = siteIdClaim.Value;

                var identity = new ClaimsIdentity(claims, "Bearer");
                context.User = new ClaimsPrincipal(identity);

                var authData = endpoint?.Metadata.GetMetadata<Microsoft.AspNetCore.Authorization.IAuthorizeData>();
                if (authData != null && !string.IsNullOrEmpty(authData.Roles))
                {
                    var acceptedRoles = authData.Roles.Split(',');
                    if (!roleNames.Any(roleName => acceptedRoles.Contains(roleName)))
                    {
                        throw new AppException("Access denied. You do not have permission.", HttpStatusCode.Forbidden);
                    }
                }

                var tokenDeviceIdClaim = claims.FirstOrDefault(claim => claim.Type == "device_id")?.Value;
                if (!string.IsNullOrEmpty(tokenDeviceIdClaim) && tokenDeviceIdClaim != deviceId)
                {
                    throw new AppException("Token is not valid for this device.", HttpStatusCode.Forbidden);
                }

                context.Request.Headers["X-User-Id"] = userId;
                context.Request.Headers["X-Site-Id"] = siteId;
                context.Request.Headers["X-User-Role"] = Uri.EscapeDataString(string.Join(",", roleNames));
                context.Request.Headers["X-Validated-Device-Id"] = deviceId;
                context.Request.Headers["X-Validated-Device-Name"] = deviceName;

                string cacheKey = UserPermissionCache.GetCacheKey(autoId);
                var cached = await redisService.GetAsync<UserPermissionCache>(cacheKey);
                List<string> allowedFunctionIds;
                if (cached != null)
                {
                    allowedFunctionIds = cached.Functions;
                }
                else
                {
                    using var connection = sqlConnectionFactory.CreateConnection();
                    allowedFunctionIds = (await connection.QueryAsync<string>(@"
                            Select Distinct RF.FunctionId
                            From tbl_User_Role UR
                            Inner Join tbl_Roles R On R.RoleId = UR.RoleId
                            Inner Join tbl_Role_Function RF On RF.RoleId = R.RoleId
                            Where UR.UserId = @UserId And UR.SiteId = @SiteId And UR.Status = 1 And R.Status = 1 And RF.Status = 1
                        ", new { UserId = userId, SiteId = siteId })).ToList();

                    await redisService.SetAsync(
                        cacheKey,
                        new UserPermissionCache { Roles = roleNames, Functions = allowedFunctionIds },
                        TimeSpan.FromHours(1));
                }

                context.Items["allowedFunctions"] = allowedFunctionIds;
                context.Request.Headers["X-User-Functions"] = Uri.EscapeDataString(string.Join(",", allowedFunctionIds));

                var requireFunction = endpoint?.Metadata.GetMetadata<RequireFunctionAttribute>();
                if (requireFunction != null && !allowedFunctionIds.Contains(requireFunction.FunctionId))
                {
                    throw new AppException($"Access denied. Missing required function permission: '{requireFunction.FunctionId}'.", HttpStatusCode.Forbidden);
                }

                context.Items["claims"] = claims;

                await _next(context);
            }
            catch (AppException ex)
            {
                var response = new Response<object>
                {
                    Success = false,
                    Code = (HttpStatusCode)(int)ex.Code,
                    Message = ex.Message,
                    Data = null
                };

                context.Response.StatusCode = (int)ex.Code;
                context.Response.ContentType = "application/json";
                await context.Response.WriteAsync(
                   JsonSerializer.Serialize(response, new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping })
                );
            }
        }
    }
}
