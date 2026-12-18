using CommonLibs.Logging;
using CommonLibs.Middlewares;
using CommonLibs.Migrations;
using CommonLibs.Options;
using CommonLibs.Services;
using CommonLibs.Utils;
using Gateway.Infrastructure;
using Gateway.Api.Utils;
using Microsoft.OpenApi;
using System.Security.Claims;

// Ghim Current Directory về thư mục chứa file .dll đang chạy (VD: bin/Debug/net10.0/) - tránh trường hợp
// process được khởi chạy với working directory khác (Windows Service, Task Scheduler...) khiến các đường dẫn
// tương đối dùng để ghi log (Serilog "Logs/...", log4net LogRootPath) bị lệch ra ngoài thư mục host thực tế.
Directory.SetCurrentDirectory(AppContext.BaseDirectory);

var builder = WebApplication.CreateBuilder(args);

// Cấu hình Serilog tách riêng khỏi appsettings.json — nạp trước khi AddDynamicLogging() đọc section "Serilog"
builder.Configuration.AddJsonFile("appsettings.Serilog.json", optional: false, reloadOnChange: true);

// Cấu hình hosting (Kestrel + CORS) tách riêng, nằm cạnh .dll để sửa không cần build lại.
// Section "Kestrel" chỉ có tác dụng khi không host trên IIS InProcess; "Cors" có tác dụng ở mọi kiểu host.
builder.Configuration.AddJsonFile("appsettings.Hosting.json", optional: false, reloadOnChange: true);

// ==========================================================================
// ĐĂNG KÝ SERVICES (DI CONTAINER)
// ==========================================================================
builder.AddDynamicLogging();
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();

// Gộp cấu hình Swagger
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo { Title = "App API", Version = "v1" });
    options.CustomSchemaIds(type => type.ToString());
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        In = ParameterLocation.Header,
        Description = "Enter Access Token",
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        BearerFormat = "JWT",
        Scheme = "Bearer"
    });
    options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("Bearer", document)] = []
    });
    options.OperationFilter<AddRequiredHeaderParameter>();
});

builder.Services.AddGatewayInfrastructure(builder.Configuration);
// Cấu hình Bảo mật
builder.Services.AddAuthentication("Bearer").AddJwtBearer();
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("UserOrAdminPolicy", policy => policy.RequireAssertion(context =>
        context.User.Identity?.IsAuthenticated == true
        && context.User.Claims.Any(c => c.Type == ClaimTypes.Role)));
});
// Cấu hình YARP
builder.Services.AddReverseProxy()
    .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"));


// Cấu hình CORS — danh sách origin đọc từ appsettings.Hosting.json ("Cors:AllowedOrigins"); rỗng = từ chối mọi origin
var corsOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowSpecificOrigins", policy =>
    {
        if (corsOrigins.Length > 0)
        {
            policy.WithOrigins(corsOrigins)
                  .AllowAnyHeader()
                  .AllowAnyMethod()
                  .AllowCredentials();
        }
    });
});

var app = builder.Build();

await app.RunDatabaseMigrationsAsync();

// ==========================================================================
// CẤU HÌNH HTTP REQUEST PIPELINE
// ==========================================================================

app.UseDynamicLogging();
app.UseMiddleware<GlobalExceptionMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        // 1. Cấu hình đọc Swagger JSON của chính bản thân Gateway (các controller viết tại Gateway)
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "Gateway API");

        // 2. Cấu hình đọc Swagger JSON của Service Site thông qua YARP
        // Lưu ý: "/site-swagger" khớp với route "site-swagger-route" trong appsettings.json (ReverseProxy),
        // route này sẽ proxy và rewrite thành /swagger/v1/swagger.json khi gọi xuống Site.
        options.SwaggerEndpoint("/site-swagger/v1/swagger.json", "Site API");

        // 3. Cấu hình đọc Swagger JSON của Service AdministrativeUnit thông qua YARP
        options.SwaggerEndpoint("/administrativeunit-swagger/v1/swagger.json", "AdministrativeUnit API");

        // 4. Cấu hình đọc Swagger JSON của Service Booking thông qua YARP
        options.SwaggerEndpoint("/booking-swagger/v1/swagger.json", "Booking API");

    });
}

app.UseHttpsRedirection();

// 1. BẮT BUỘC: Kích hoạt khả năng định tuyến đường dẫn
app.UseRouting();

// 2. BẮT BUỘC: CORS phải đứng SAU UseRouting và TRƯỚC Authentication/Authorization
app.UseCors("AllowSpecificOrigins");

// 3. BẮT BUỘC: Phải xác thực danh tính (Authentication) TRƯỚC KHI phân quyền (Authorization)
app.UseAuthentication();
app.UseMiddleware<AuthorizationMiddleware>();
app.UseAuthorization();

// 4. BẮT BUỘC: Đóng gói các Endpoint xử lý cuối cùng
app.UseEndpoints(endpoints =>
{
    // Ưu tiên chạy các API Controller viết ngay tại Gateway trước (ví dụ: TestAPIController)
    endpoints.MapControllers();

    // Nếu không khớp Controller nào, YARP sẽ đứng sau "hứng" và bắn xuống Microservices
    endpoints.MapReverseProxy();
});

app.Run();