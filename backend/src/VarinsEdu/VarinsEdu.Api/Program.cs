using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Scalar.AspNetCore;
using System.Text;
using VarinsEdu.Api.Errors;
using VarinsEdu.Api.Security;
using VarinsEdu.Api.Seeding;
using VarinsEdu.Api.Setup;
using VarinsEdu.Api.Tenancy;
using VarinsEdu.Domain.Common;
using VarinsEdu.Infrastructure.Access;
using VarinsEdu.Infrastructure.Accounts;
using VarinsEdu.Infrastructure.Auditing;
using VarinsEdu.Infrastructure.Exits;
using VarinsEdu.Infrastructure.Imports;
using VarinsEdu.Infrastructure.Institutions;
using VarinsEdu.Infrastructure.Parking;
using VarinsEdu.Infrastructure.Persistence;
using VarinsEdu.Infrastructure.Preferences;
using VarinsEdu.Infrastructure.Security;
using VarinsEdu.Infrastructure.Seeding;
using VarinsEdu.Infrastructure.Students;
using VarinsEdu.Infrastructure.Summary;
using VarinsEdu.Infrastructure.Vehicles;
using VarinsEdu.Infrastructure.Visits;

var builder = WebApplication.CreateBuilder(args);

// Production refuses to start with incomplete configuration instead of failing later in odd ways.
if (builder.Environment.IsProduction())
{
    var configProblems = ProductionConfigCheck.FindProblems(builder.Configuration);
    if (configProblems.Count > 0)
    {
        throw new InvalidOperationException("Invalid production configuration: " + string.Join(" ", configProblems));
    }
}

// --- Web API basics ---
builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddFrontendCors(builder.Configuration);
builder.Services.AddProxyHeaders(builder.Configuration);
builder.Services.AddAppHealthChecks();

// --- Who is calling (read from the token) ---
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentTenant, HttpCurrentTenant>();
builder.Services.AddScoped<ICurrentUser, HttpCurrentUser>();

// --- Database (with the audit interceptor) ---
builder.Services.AddScoped<AuditSaveChangesInterceptor>();
builder.Services.AddDbContext<AppDbContext>((serviceProvider, options) =>
    options
        .UseNpgsql(builder.Configuration.GetConnectionString("Default"))
        .AddInterceptors(serviceProvider.GetRequiredService<AuditSaveChangesInterceptor>()));

// --- Security ---
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IPasswordHasher, PasswordHasherService>();

var jwtOptions = builder.Configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();

if (jwtOptions.Key.Length < 32)
{
    throw new InvalidOperationException("Jwt:Key must be configured with at least 32 characters.");
}

builder.Services.AddSingleton(jwtOptions);
builder.Services.AddSingleton<TokenService>();
builder.Services.AddScoped<BrandingService>();

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        // Keep claim names exactly as we wrote them (sub, institution_id, permission...).
        options.MapInboundClaims = false;

        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtOptions.Issuer,
            ValidateAudience = true,
            ValidAudience = jwtOptions.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.Key)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1)
        };
    });

builder.Services.AddAuthorization(options => options.AddPermissionPolicies());

// --- Application services ---
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<InstitutionService>();
builder.Services.AddScoped<DatabaseSeeder>();
builder.Services.AddHostedService<SeedHostedService>();
builder.Services.AddScoped<StudentImportService>();
builder.Services.AddScoped<AuditSuppression>();
builder.Services.AddSingleton(new ActivationCodeHasher(jwtOptions.Key));
builder.Services.AddScoped<StudentImportCommitter>();
builder.Services.AddAppRateLimiting();
builder.Services.AddScoped<StudentActivationService>();
builder.Services.AddScoped<StudentManagementService>();
builder.Services.AddSingleton<CardTokenService>(serviceProvider =>
    new CardTokenService(jwtOptions.Key, serviceProvider.GetRequiredService<TimeProvider>()));
builder.Services.AddSingleton<AccessPointTokenService>(serviceProvider =>
    new AccessPointTokenService(jwtOptions.Key, serviceProvider.GetRequiredService<TimeProvider>()));
builder.Services.AddScoped<StudentCardService>();
builder.Services.AddScoped<AccessPointService>();
builder.Services.AddScoped<AccessRegistrationService>();
builder.Services.AddScoped<AccessReportService>();
builder.Services.AddSingleton(new ResetCodeHasher(jwtOptions.Key));
builder.Services.AddScoped<PasswordService>();
builder.Services.AddScoped<UserManagementService>();
builder.Services.AddSingleton(new RefreshTokenHasher(jwtOptions.Key));
builder.Services.AddSingleton(new SessionPolicy(jwtOptions.RefreshIdleDays, jwtOptions.RefreshMaxDays));
builder.Services.AddScoped<RefreshTokenService>();
builder.Services.AddScoped<DevicePairingService>();
builder.Services.AddScoped<CardScanService>();
builder.Services.AddScoped<VehicleService>();
builder.Services.AddScoped<ParkingService>();
builder.Services.AddScoped<ExitPermitService>();
builder.Services.AddScoped<VisitService>();
builder.Services.AddScoped<PublicVisitService>();
builder.Services.AddScoped<PreferenceService>();
builder.Services.AddScoped<SummaryService>();
builder.Services.AddScoped<AuditQueryService>();

// --- Seed data at startup ---
builder.Services.AddSingleton(
    builder.Configuration.GetSection(SeedOptions.SectionName).Get<SeedOptions>() ?? new SeedOptions());

// --- Demo data: development only, and only when asked for ---
if (builder.Environment.IsDevelopment() && builder.Configuration.GetValue<bool>("Demo:Enabled"))
{
    builder.Services.AddScoped<DemoDataSeeder>();
    builder.Services.AddHostedService<DemoDataHostedService>();
}

var app = builder.Build();

// The error handler goes first so it can catch whatever happens further down the pipeline.
// First of all, so everything below sees the real client IP and scheme behind the proxy.
if (ForwardedHeadersSetup.ReadNetworks(builder.Configuration).Length > 0)
{
    app.UseForwardedHeaders();
}

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

// Behind the proxy, Caddy already handles HTTPS: redirecting here would only produce a warning.
if (ForwardedHeadersSetup.ReadNetworks(builder.Configuration).Length == 0)
{
    app.UseHttpsRedirection();
}
app.UseCors(CorsSetup.PolicyName);
app.UseAuthentication();

app.UseRateLimiter();
app.UseAuthorization();

app.MapControllers();
app.MapAppHealthChecks();

app.Run();
