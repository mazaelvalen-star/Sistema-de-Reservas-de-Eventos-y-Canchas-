using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;
using AtepReservas.Api.Auditoria;
using AtepReservas.Api.Correo;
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
//    RN31: el DbContext anota cada cambio en el historial con RegistroDeCambios, uno por pedido.
var cadena = builder.Configuration.GetConnectionString("AtepReservas")
    ?? throw new InvalidOperationException("Falta la cadena de conexión 'AtepReservas'.");
builder.Services.AddScoped<RegistroDeCambios>();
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
builder.Services.AddScoped<HistorialService>();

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

//    b2) RN30: bloqueo por claves incorrectas y RN29: códigos para recuperar la clave (sección "Seguridad").
builder.Services.Configure<OpcionesSeguridad>(builder.Configuration.GetSection("Seguridad"));

//    b3) RN29: el correo con el código. Con un servidor en la sección "Correo" se manda de verdad; si no,
//        queda como archivo en la carpeta de prueba, para poder probarlo sin una cuenta (ver README).
builder.Services.Configure<OpcionesCorreo>(builder.Configuration.GetSection("Correo"));
var hayServidorDeCorreo = !string.IsNullOrWhiteSpace(builder.Configuration["Correo:Servidor"]);
if (hayServidorDeCorreo)
    builder.Services.AddSingleton<IEnviadorDeCorreo, EnviadorSmtp>();
else
    builder.Services.AddSingleton<IEnviadorDeCorreo, EnviadorACarpeta>();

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
//    Los datos mal cargados (un texto donde va un número, por ejemplo) se responden con un mensaje en
//    castellano por campo (Errors/ErroresDeDatos.cs).
builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()))
    .ConfigureApiBehaviorOptions(o => o.InvalidModelStateResponseFactory = ErroresDeDatos.Responder);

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
if (!hayServidorDeCorreo)
    app.Logger.LogWarning("Falta Correo:Servidor: los correos para recuperar la clave no se mandan; quedan en la carpeta {Carpeta}.",
        Path.GetFullPath(Path.Combine(app.Environment.ContentRootPath, app.Configuration["Correo:CarpetaDePrueba"] ?? "correos-de-prueba")));

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();   // http://localhost:5080/swagger
}

app.UseCors("Front");
app.UseAuthentication();   // lee el token y arma el usuario del pedido
app.UseMiddleware<ExigirCambioDeClave>();   // RN29: con una clave temporal, solo se puede cambiarla
app.UseAuthorization();    // decide si ese usuario puede usar la ruta
app.MapControllers();

app.Run();
