using Clinica.Domain.Constantes;
using Clinica.Infrastructure.Data;
using Clinica.Infrastructure.Identity;
using Clinica.Web.Features.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Authorization;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using QuestPDF.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// Configurar licencia QuestPDF (Community)
QuestPDF.Settings.License = LicenseType.Community;

// Conexión a la base de datos.
// Prioridad: variable de entorno CLINICA_DB_CONNECTION > appsettings ConnectionStrings:ClinicaDb
var connectionString = Environment.GetEnvironmentVariable("CLINICA_DB_CONNECTION")
                       ?? builder.Configuration.GetConnectionString("ClinicaDb")
                       ?? throw new InvalidOperationException(
                           "No se encontró la cadena de conexión. " +
                           "Configurá la variable de entorno CLINICA_DB_CONNECTION o el valor ConnectionStrings:ClinicaDb en appsettings.");

builder.Services.AddDbContext<ClinicaDbContext>(options =>
    options.UseSqlServer(connectionString));

// Identity + Roles (API sin UI Razor heredada)
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
    {
        options.SignIn.RequireConfirmedAccount = false;
        options.User.RequireUniqueEmail = true;
    })
    .AddEntityFrameworkStores<ClinicaDbContext>()
    .AddDefaultTokenProviders();

// Respuestas HTTP 401/403 JSON sin redirecciones a vistas MVC heredadas
builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
        ? CookieSecurePolicy.SameAsRequest
        : CookieSecurePolicy.Always;
    options.Events.OnRedirectToLogin = context =>
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        return Task.CompletedTask;
    };
    options.Events.OnRedirectToAccessDenied = context =>
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return Task.CompletedTask;
    };
});

// Exigir usuario autenticado por defecto en controladores API y serializar Enums como string
builder.Services.AddControllers(options =>
{
    var policy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();
    options.Filters.Add(new AuthorizeFilter(policy));
}).AddJsonOptions(options =>
{
    options.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
    options.JsonSerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
    options.JsonSerializerOptions.DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull;
});

// Servicio de bitácora (auditoría) y turnos
builder.Services.AddScoped<Clinica.Web.Services.IBitacoraService, Clinica.Web.Services.BitacoraService>();
builder.Services.AddScoped<Clinica.Web.Services.ITurnosService, Clinica.Web.Services.TurnosService>();

// Configurar CORS desde configuración (orígenes explícitos para React)
var configuredOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? Array.Empty<string>();
if (configuredOrigins.Length == 0 && builder.Environment.IsDevelopment())
{
    configuredOrigins = new[] { "http://localhost:3000", "http://localhost:5173" };
}

builder.Services.AddCors(options =>
{
    options.AddPolicy("FrontendCors", policy =>
    {
        if (configuredOrigins.Length > 0)
        {
            policy.WithOrigins(configuredOrigins)
                  .AllowAnyHeader()
                  .AllowAnyMethod()
                  .AllowCredentials();
        }
    });
});

// Swagger / OpenAPI para documentación y pruebas de la API
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new Microsoft.OpenApi.Models.OpenApiInfo
    {
        Title = "Clínica API",
        Version = "v1",
        Description = "API REST de Clínica Anahí para consumo del Frontend (React) y herramientas externas"
    });
    // Solo documentar endpoints de la API REST (rutas que inicien con /api)
    options.DocInclusionPredicate((docName, apiDesc) =>
    {
        return apiDesc.RelativePath != null && apiDesc.RelativePath.StartsWith("api", StringComparison.OrdinalIgnoreCase);
    });
});

var app = builder.Build();

// Inicializar base de datos (crear si no existe) + aplicar migraciones + seed de roles/usuario admin
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("Startup");
    var configuration = services.GetRequiredService<IConfiguration>();

    EnsureDatabaseCreatedAndMigrated<ClinicaDbContext>(services, logger);

    // Seed de datos maestros y de prueba para ClinicaDbContext
    DbInitializer.SeedData(services.GetRequiredService<ClinicaDbContext>());

    // Seed de roles y usuario administrador inicial
    var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
    var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
    SeedIdentity(roleManager, userManager, configuration, app.Environment.IsDevelopment());
}

// Manejo global de excepciones en formato JSON (API REST)
app.UseExceptionHandler(errorApp =>
{
    errorApp.Run(async context =>
    {
        var exceptionFeature = context.Features.Get<IExceptionHandlerFeature>();
        var logger = context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("GlobalExceptionHandler");
        if (exceptionFeature?.Error != null)
        {
            logger.LogError(exceptionFeature.Error, "Error no controlado procesando {Method} {Path}", context.Request.Method, context.Request.Path);
        }

        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsJsonAsync(ApiResponseDto.Fail("Ocurrió un error interno en el servidor."));
    });
});

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
    app.UseHttpsRedirection();
}
app.UseDefaultFiles();
app.UseStaticFiles();

// Habilitar Swagger y su interfaz web interactiva en desarrollo o si se habilita por configuración
if (app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>("Swagger:Enabled"))
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "Clínica API v1");
        c.RoutePrefix = "swagger";
    });
}

app.UseRouting();

app.UseCors("FrontendCors");

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

// Servir SPA React desde wwwroot si existe index.html (despliegue unificado), sin interceptar /api ni /swagger
app.MapFallback(async context =>
{
    if (context.Request.Path.StartsWithSegments("/api") || context.Request.Path.StartsWithSegments("/swagger"))
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        await context.Response.WriteAsJsonAsync(ApiResponseDto.Fail("Recurso no encontrado."));
        return;
    }

    var webRoot = app.Environment.WebRootPath ?? Path.Combine(app.Environment.ContentRootPath, "wwwroot");
    var indexPath = Path.Combine(webRoot, "index.html");
    if (File.Exists(indexPath))
    {
        context.Response.ContentType = "text/html; charset=utf-8";
        await context.Response.SendFileAsync(indexPath);
        return;
    }

    context.Response.StatusCode = StatusCodes.Status404NotFound;
});

app.Run();

// Crea la base de datos si no existe (cuando el provider es relacional) y luego aplica migraciones.
static void EnsureDatabaseCreatedAndMigrated<TContext>(IServiceProvider services, ILogger logger)
    where TContext : DbContext
{
    var db = services.GetRequiredService<TContext>();

    try
    {
        var creator = db.Database.GetService<IRelationalDatabaseCreator>();
        if (!creator.Exists())
        {
            logger.LogInformation("La base de datos para {DbContext} no existe. Creando...", typeof(TContext).Name);
            creator.Create();
        }

        db.Database.Migrate();
    }
    catch (SqlException ex) when (
        db.Database.IsSqlServer()
        && (db.Database.GetConnectionString()?.Contains("(localdb)", StringComparison.OrdinalIgnoreCase) ?? false))
    {
        logger.LogError(ex, "No se pudo conectar a SQL Server LocalDB inicializando {DbContext}", typeof(TContext).Name);
        throw new InvalidOperationException(
            "No se pudo inicializar la base de datos porque SQL Server LocalDB no está disponible. " +
            "Instalá 'SQL Server Express LocalDB' en esta computadora (o cambiá la cadena de conexión en appsettings.json).",
            ex);
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Error inicializando la base de datos para {DbContext}", typeof(TContext).Name);
        throw;
    }
}

// Seed de roles y usuario admin configurado
static void SeedIdentity(RoleManager<IdentityRole> roleManager, UserManager<ApplicationUser> userManager, IConfiguration configuration, bool isDevelopment)
{
    foreach (var rol in RolesSistema.ListaRoles)
    {
        if (!roleManager.RoleExistsAsync(rol).GetAwaiter().GetResult())
        {
            roleManager.CreateAsync(new IdentityRole(rol)).GetAwaiter().GetResult();
        }
    }

    // En producción solo se crea el administrador inicial si se configuran credenciales explícitas por entorno/secretos
    var adminEmail = configuration["AdminInicial:Email"] ?? (isDevelopment ? "admin@clinica.local" : null);
    var adminPassword = configuration["AdminInicial:Contrasena"] ?? (isDevelopment ? "Admin123!" : null);

    if (string.IsNullOrWhiteSpace(adminEmail) || string.IsNullOrWhiteSpace(adminPassword))
    {
        return;
    }

    var adminUser = userManager.FindByEmailAsync(adminEmail).GetAwaiter().GetResult();
    if (adminUser == null)
    {
        adminUser = new ApplicationUser
        {
            UserName = adminEmail,
            Email = adminEmail,
            EmailConfirmed = true
        };

        var result = userManager.CreateAsync(adminUser, adminPassword).GetAwaiter().GetResult();
        if (result.Succeeded)
        {
            userManager.AddToRoleAsync(adminUser, RolesSistema.Administrador).GetAwaiter().GetResult();
        }
    }
    else
    {
        if (isDevelopment)
        {
            var token = userManager.GeneratePasswordResetTokenAsync(adminUser).GetAwaiter().GetResult();
            userManager.ResetPasswordAsync(adminUser, token, adminPassword).GetAwaiter().GetResult();
        }

        if (!userManager.IsInRoleAsync(adminUser, RolesSistema.Administrador).GetAwaiter().GetResult())
        {
            userManager.AddToRoleAsync(adminUser, RolesSistema.Administrador).GetAwaiter().GetResult();
        }
    }
}
