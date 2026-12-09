using System.Security.Cryptography;
using AtepReservas.Api.Auditoria;
using AtepReservas.Api.Correo;
using AtepReservas.Api.Data;
using AtepReservas.Api.DTOs;
using AtepReservas.Api.Errors;
using AtepReservas.Api.Models;
using AtepReservas.Api.Seguridad;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AtepReservas.Api.Services;

/// <summary>
/// RN25: inicio de sesión. Quien usa el sistema entra con su usuario y su clave, y recibe un
/// token que manda en cada pedido. Con ese token la API sabe quién registra cada cosa.
/// RN29: si se olvida la clave, la recupera con un código que le llega por email.
/// RN30: después de varias claves incorrectas seguidas, el usuario queda bloqueado un rato.
/// </summary>
public class AuthService
{
    // El mismo mensaje si falla el usuario o la clave: así no se puede averiguar qué usuarios existen.
    private const string Incorrectos = "Usuario o clave incorrectos.";
    private const string CodigoInvalido = "El código no es válido o ya venció. Pedí uno nuevo.";

    private readonly AtepDbContext _db;
    private readonly IPasswordHasher<Usuario> _hasher;
    private readonly GeneradorDeToken _tokens;
    private readonly UsuarioActual _actual;
    private readonly RegistroDeCambios _registro;
    private readonly IEnviadorDeCorreo _correo;
    private readonly OpcionesSeguridad _seguridad;
    private readonly ILogger<AuthService> _logger;

    public AuthService(AtepDbContext db, IPasswordHasher<Usuario> hasher, GeneradorDeToken tokens, UsuarioActual actual,
        RegistroDeCambios registro, IEnviadorDeCorreo correo, IOptions<OpcionesSeguridad> seguridad, ILogger<AuthService> logger)
    {
        _db = db;
        _hasher = hasher;
        _tokens = tokens;
        _actual = actual;
        _registro = registro;
        _correo = correo;
        _seguridad = seguridad.Value;
        _logger = logger;
    }

    // ================================================================== inicio de sesión

    public async Task<SesionDto> IniciarSesionAsync(LoginDto dto)
    {
        // La base compara sin distinguir mayúsculas: "Admin" y "admin" son el mismo usuario.
        var nombre = dto.NombreUsuario.Trim();
        var usuario = await ConPermisos(_db.Usuarios).FirstOrDefaultAsync(u => u.NombreUsuario == nombre);
        var ahora = DateTime.Now;

        // RN26: un usuario dado de baja, o cuyo empleado se dio de baja, no entra.
        if (usuario is null || !usuario.Activo || !usuario.Empleado.Activo)
            throw new NoAutorizadoException("CREDENCIALES", Incorrectos);

        // RN30: mientras está bloqueado no se prueba ninguna clave, ni siquiera la correcta.
        if (usuario.BloqueadoHasta > ahora)
            throw new NoAutorizadoException("BLOQUEADO",
                $"Por seguridad, el usuario está bloqueado hasta las {usuario.BloqueadoHasta:HH:mm} por varias claves incorrectas seguidas. " +
                "Esperá, recuperá la clave con «¿Te olvidaste la clave?» o pedile al administrador una clave temporal.");

        // La clave no se guarda: se compara el hash de lo que escribió con el hash guardado.
        var resultado = _hasher.VerifyHashedPassword(usuario, usuario.ClaveHash, dto.Clave);
        if (resultado == PasswordVerificationResult.Failed)
        {
            await AnotarClaveIncorrectaAsync(usuario, ahora);
            throw new NoAutorizadoException("CREDENCIALES", usuario.BloqueadoHasta > ahora
                ? $"{Incorrectos} Por seguridad, el usuario quedó bloqueado {_seguridad.MinutosDeBloqueo} minutos."
                : Incorrectos);
        }
        if (resultado == PasswordVerificationResult.SuccessRehashNeeded)
            usuario.ClaveHash = _hasher.HashPassword(usuario, dto.Clave);   // se rehace con el formato nuevo

        // Entró bien: se olvidan las claves incorrectas. Si tenía un bloqueo ya vencido, se levanta
        // (y eso queda en el historial; el último ingreso no, porque cambia cada vez).
        var teniaBloqueo = usuario.BloqueadoHasta is not null;
        usuario.IntentosFallidos = 0;
        usuario.BloqueadoHasta = null;
        usuario.UltimoIngreso = ahora;
        using (teniaBloqueo ? _registro.ComoSistema($"Se levantó el bloqueo de «{usuario.NombreUsuario}» al entrar con la clave correcta") : null)
            await _db.SaveChangesAsync();

        var (token, expira) = _tokens.Crear(usuario.IdUsuario, usuario.NombreUsuario, usuario.Perfil.Nombre);
        return new SesionDto(token, expira, UsuarioService.ADto(usuario));
    }

    /// <summary>
    /// RN30: cuenta las claves incorrectas seguidas. Al llegar al límite, bloquea el usuario unos
    /// minutos: así nadie puede probar claves una atrás de otra. El bloqueo queda en el historial.
    /// </summary>
    private async Task AnotarClaveIncorrectaAsync(Usuario usuario, DateTime ahora)
    {
        usuario.IntentosFallidos++;
        if (usuario.IntentosFallidos < _seguridad.IntentosAntesDeBloquear)
        {
            await _db.SaveChangesAsync();
            return;
        }

        usuario.IntentosFallidos = 0;
        usuario.BloqueadoHasta = ahora.AddMinutes(_seguridad.MinutosDeBloqueo);
        using (_registro.ComoSistema($"Usuario «{usuario.NombreUsuario}» bloqueado por {_seguridad.IntentosAntesDeBloquear} claves incorrectas seguidas"))
            await _db.SaveChangesAsync();
    }

    /// <summary>Los datos de quien inició sesión, con lo que puede hacer.</summary>
    public async Task<UsuarioDto> YoAsync()
    {
        var usuario = await ConPermisos(_db.Usuarios.AsNoTracking()).FirstAsync(u => u.IdUsuario == _actual.Id);
        return UsuarioService.ADto(usuario);
    }

    /// <summary>
    /// Cada uno cambia su propia clave, sabiendo la actual. Es también como se reemplaza la clave
    /// temporal que puso el administrador (RN29): después de esto ya puede usar el sistema.
    /// </summary>
    public async Task CambiarClaveAsync(CambioDeClaveDto dto)
    {
        var usuario = await _db.Usuarios.FirstAsync(u => u.IdUsuario == _actual.Id);
        if (_hasher.VerifyHashedPassword(usuario, usuario.ClaveHash, dto.ClaveActual) == PasswordVerificationResult.Failed)
            throw new ReglaNegocioException("CLAVE_ACTUAL", "La clave actual no es correcta.",
                StatusCodes.Status422UnprocessableEntity);
        if (dto.ClaveNueva == dto.ClaveActual)
            throw new ReglaNegocioException("CLAVE_REPETIDA", "La clave nueva tiene que ser distinta de la actual.",
                StatusCodes.Status422UnprocessableEntity);

        usuario.ClaveHash = _hasher.HashPassword(usuario, dto.ClaveNueva);
        var eraTemporal = usuario.DebeCambiarClave;
        usuario.DebeCambiarClave = false;
        using (_registro.ConMotivo(eraTemporal ? "Reemplazó la clave temporal por una propia" : "Cambió su propia clave"))
            await _db.SaveChangesAsync();
    }

    // ================================================================== recuperar la clave (RN29)

    /// <summary>
    /// Pide un código para recuperar la clave. Si el usuario existe, está activo y su empleado tiene
    /// email, le manda un código de 6 números que vence en unos minutos. La respuesta es siempre la
    /// misma, exista o no el usuario: así nadie puede averiguar qué usuarios hay.
    /// </summary>
    public async Task<MensajeDto> SolicitarRecuperacionAsync(RecuperarClaveDto dto)
    {
        var respuesta = new MensajeDto(
            "Si el usuario existe y tiene un email registrado, te mandamos un código de 6 números. " +
            $"Vale {_seguridad.MinutosDelCodigo} minutos. Si no te llega, pedile al administrador una clave temporal.");

        var nombre = dto.NombreUsuario.Trim();
        var usuario = await _db.Usuarios.Include(u => u.Empleado).FirstOrDefaultAsync(u => u.NombreUsuario == nombre);
        if (usuario is null || !usuario.Activo || !usuario.Empleado.Activo || string.IsNullOrWhiteSpace(usuario.Empleado.Email))
            return respuesta;

        var ahora = DateTime.Now;
        // Para no llenarle el correo a nadie: pocos códigos por hora para el mismo usuario.
        var pedidosRecientes = await _db.RecuperacionesClave.CountAsync(r => r.IdUsuario == usuario.IdUsuario
                                                                            && r.FechaSolicitud > ahora.AddHours(-1));
        if (pedidosRecientes >= _seguridad.CodigosPorHora)
            return respuesta;

        // Un código nuevo anula los anteriores que no se usaron: quedan marcados como usados. (No se les
        // adelanta el vencimiento: dos pedidos en el mismo segundo dejarían «vence» igual a la fecha del
        // pedido, y la base lo rechaza por ck_recuperacion_vence.)
        foreach (var anterior in await _db.RecuperacionesClave.Where(r => r.IdUsuario == usuario.IdUsuario && !r.Usado && r.Vence > ahora).ToListAsync())
            anterior.Usado = true;

        // RandomNumberGenerator, no Random: el código no se puede adivinar a partir de otros.
        var codigo = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
        var recuperacion = new RecuperacionClave
        {
            IdUsuario = usuario.IdUsuario,
            FechaSolicitud = ahora,
            Vence = ahora.AddMinutes(_seguridad.MinutosDelCodigo),
        };
        recuperacion.CodigoHash = _hasher.HashPassword(usuario, codigo);   // el código tampoco se guarda
        _db.RecuperacionesClave.Add(recuperacion);
        using (_registro.ComoSistema($"Se pidió un código por email para recuperar la clave de «{usuario.NombreUsuario}»"))
            await _db.SaveChangesAsync();

        try
        {
            await _correo.EnviarAsync(usuario.Empleado.Email!, "Código para recuperar tu clave",
                $"Hola, {usuario.Empleado.Nombre}:\n\n" +
                $"Alguien pidió recuperar la clave del usuario «{usuario.NombreUsuario}» en el sistema de reservas del Complejo ATEP.\n\n" +
                $"Tu código es: {codigo}\n\n" +
                $"Vale {_seguridad.MinutosDelCodigo} minutos y se puede usar una sola vez. " +
                "Si no fuiste vos, no hagas nada: tu clave sigue siendo la misma.\n");
        }
        catch (Exception e)
        {
            // Si el correo no sale, la respuesta es la misma: no se dice nada que sirva para saber si el
            // usuario existe. El error queda en la consola de la API para que lo vea quien la administra.
            _logger.LogError(e, "No se pudo mandar el código de recuperación a «{Usuario}»", usuario.NombreUsuario);
        }

        return respuesta;
    }

    /// <summary>
    /// Pone la clave nueva con el código que llegó por email. El código vale una sola vez, por pocos
    /// minutos y con pocos intentos. Con la clave nueva, el usuario deja de estar bloqueado (RN30) y
    /// ya no tiene que cambiar la clave al entrar (es una que sabe solo él).
    /// </summary>
    public async Task ConfirmarRecuperacionAsync(ConfirmarRecuperacionDto dto)
    {
        var nombre = dto.NombreUsuario.Trim();
        var ahora = DateTime.Now;
        var usuario = await _db.Usuarios.Include(u => u.Empleado).FirstOrDefaultAsync(u => u.NombreUsuario == nombre);
        var recuperacion = usuario is null
            ? null
            : await _db.RecuperacionesClave
                .Where(r => r.IdUsuario == usuario.IdUsuario && !r.Usado && r.Vence > ahora)
                .OrderByDescending(r => r.IdRecuperacion)
                .FirstOrDefaultAsync();
        if (usuario is null || recuperacion is null || !usuario.Activo || !usuario.Empleado.Activo)
            throw new ReglaNegocioException("CODIGO", CodigoInvalido, StatusCodes.Status422UnprocessableEntity);

        if (_hasher.VerifyHashedPassword(usuario, recuperacion.CodigoHash, dto.Codigo) == PasswordVerificationResult.Failed)
        {
            recuperacion.Intentos++;
            if (recuperacion.Intentos >= _seguridad.IntentosDelCodigo)
                recuperacion.Vence = ahora;   // con tantos intentos, el código deja de valer
            using (_registro.ComoSistema($"Código de recuperación incorrecto para «{usuario.NombreUsuario}»"))
                await _db.SaveChangesAsync();
            throw new ReglaNegocioException("CODIGO", CodigoInvalido, StatusCodes.Status422UnprocessableEntity);
        }

        recuperacion.Usado = true;
        usuario.ClaveHash = _hasher.HashPassword(usuario, dto.ClaveNueva);
        usuario.DebeCambiarClave = false;
        usuario.IntentosFallidos = 0;
        usuario.BloqueadoHasta = null;
        using (_registro.EnNombreDe(usuario.IdUsuario, "Recuperó la clave con el código que le llegó por email"))
            await _db.SaveChangesAsync();
    }

    private static IQueryable<Usuario> ConPermisos(IQueryable<Usuario> usuarios) => usuarios
        .Include(u => u.Empleado)
        .Include(u => u.Perfil).ThenInclude(p => p.Permisos).ThenInclude(pp => pp.Permiso);
}
