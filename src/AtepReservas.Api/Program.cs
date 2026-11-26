using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;
using AtepReservas.Api.Data;
using AtepReservas.Api.Errors;
using AtepReservas.Api.Models;
using AtepReservas.Api.Seguridad;
using AtepReservas.Api.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);

// 1) Base de datos. La cadena sale de appsettings.json o, mejor, de user-secrets (ver README).
var cadena = builder.Configuration.GetConnectionString("AtepReservas")
    ?? throw new InvalidOperationException("Falta la cadena de conexión 'AtepReservas'.");
builder.Services.AddDbContext<AtepDbContext>(opciones =>
    // Se indica la versión de MySQL a mano para que la API arranque aunque la base esté apagada.
    opciones.UseMySql(cadena, new MySqlServerVersion(new Version(8, 0, 36))));

// 2) Valores de las reglas que el complejo todavía puede cambiar (sección "Reglas").
builder.Services.Configure<ReglasOptions>(builder.Configuration.GetSection("Reglas"));

// 3) Services: acá vive la lógica de negocio. Scoped = uno nuevo por cada request.
builder.Services.AddScoped<TurnoFijoService>();
builder.Services.AddScoped<EspacioService>();
builder.Services.AddScoped<ClienteService>();
builder.Services.AddScoped<TarifaService>();
builder.Services.AddScoped<TipoPagoService>();
builder.Services.AddScoped<ReservaService>();
builder.Services.AddScoped<PagoService>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<UsuarioService>();
builder.Services.AddScoped<EmpleadoService>();
builder.Services.AddScoped<PerfilService>();

// 4) Inicio de sesión (RN25) y permisos por perfil (RN19).
//    a) La clave con que se firman los tokens. No va en el repositorio (RNF04): se carga con
//       dotnet user-secrets set "Jwt:Clave" "una frase larga de al menos 32 caracteres".
//       En desarrollo, si falta, se inventa una al arrancar: las sesiones se pierden al reiniciar la API.
builder.Services.Configure<OpcionesJwt>(builder.Configuration.GetSection("Jwt"));
var opcionesJwt = builder.Configuration.GetSection("Jwt").Get<OpcionesJwt>() ?? new OpcionesJwt();
var claveInventada = string.IsNullOrWhiteSpace(opcionesJwt.Clave);
if (claveInventada && !builder.Environment.IsDevelopment())
    throw new InvalidOperationException("Falta la clave para firmar los tokens: configurá Jwt:Clave (ver README).");
var bytesDeLaClave = claveInventada ? RandomNumberGenerator.GetBytes(64) : Encoding.UTF8.GetBytes(opcionesJwt.Clave!);
if (bytesDeLaClave.Length < 32)
    throw new InvalidOperationException("Jwt:Clave tiene que tener al menos 32 caracteres.");
var claveJwt = new ClaveJwt(new SymmetricSecurityKey(bytesDeLaClave));
builder.Services.AddSingleton(claveJwt);
builder.Services.AddSingleton<GeneradorDeToken>();

//    b) Las claves de los usuarios se guardan con el hash de ASP.NET Core (PBKDF2 con sal).
builder.Services.AddSingleton<IPasswordHasher<Usuario>, PasswordHasher<Usuario>>();

//    c) Quién hace cada pedido y qué puede hacer.
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<UsuarioActual>();
builder.Services.AddScoped<AccesoService>();
builder.Services.AddSingleton<IAuthorizationHandler, PermisoHandler>();

//    d) Cada pedido trae el token en el encabezado Authorization: Bearer {token}.
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.MapInboundClaims = false;   // los claims quedan con su nombre del token: "sub", "name"...
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = opcionesJwt.Emisor,
            ValidateAudience = true,
            ValidAudience = opcionesJwt.Audiencia,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = claveJwt.Clave,
            ClockSkew = TimeSpan.FromMinutes(1),
            NameClaimType = Reclamos.Nombre,
        };
        o.Events = EventosDeSesion.Crear();
    });

//    e) Todo pide haber iniciado sesión, salvo el login ([AllowAnonymous]). Además, cada permiso
//       es una política con su código: [Authorize(Policy = Permisos.TarifasGestionar)].
builder.Services.AddAuthorization(o =>
{
    o.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
    foreach (var codigo in Permisos.Todos)
        o.AddPolicy(codigo, p => p.RequireAuthenticatedUser().AddRequirements(new PermisoRequerido(codigo)));
});

// 5) La parte visual va a ser una página aparte, que llama a la API desde otro puerto.
//    El navegador solo lo permite para los orígenes de esta lista (sección "Front").
var origenesDelFront = builder.Configuration.GetSection("Front:Origenes").Get<string[]>() ?? Array.Empty<string>();
builder.Services.AddCors(o => o.AddPolicy("Front", p => p.WithOrigins(origenesDelFront).AllowAnyHeader().AllowAnyMethod()));

// 6) Controllers. Los enums viajan como texto en el JSON: "Pendiente" en vez de 0.
builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

// 7) Errores: las reglas de negocio que no se cumplen vuelven como JSON con el código de la regla.
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ManejadorDeErrores>();
// Las respuestas de error se escriben con otra configuración de JSON: también enums como texto.
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

// 8) Swagger, con el botón Authorize para pegar el token del login.
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(o =>
{
    o.AddSecurityDefinition("bearer", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Description = "Pegá el token que devuelve POST /api/auth/login (sin la palabra Bearer).",
    });
    o.AddSecurityRequirement(documento => new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("bearer", documento)] = [],
    });
});

var app = builder.Build();

if (claveInventada)
    app.Logger.LogWarning("Falta Jwt:Clave: se usa una clave inventada al arrancar. Las sesiones se pierden al reiniciar la API.");

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();   // http://localhost:5080/swagger
}

app.UseCors("Front");
app.UseAuthentication();   // lee el token y arma el usuario del pedido
app.UseAuthorization();    // decide si ese usuario puede usar la ruta
app.MapControllers();

app.Run();
