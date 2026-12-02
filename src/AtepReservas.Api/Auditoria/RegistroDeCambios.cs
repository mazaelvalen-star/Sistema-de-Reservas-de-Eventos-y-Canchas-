using System.Text.Encodings.Web;
using System.Text.Json;
using AtepReservas.Api.Models;
using AtepReservas.Api.Seguridad;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace AtepReservas.Api.Auditoria;

/// <summary>Un campo que cambió: su columna, el valor de antes y el de después.</summary>
public sealed record CampoCambiado(string Campo, object? Antes, object? Despues);

/// <summary>
/// RN31: el historial de cambios. Cada vez que se guarda algo, AtepDbContext le pasa a esta clase
/// lo que está por guardarse, y ella arma una fila de historial_cambio por cada alta, cambio o baja:
/// qué tabla, qué registro, qué campos (con el valor de antes y el de después), quién y por qué.
/// Como lo hace el DbContext, ningún service se lo puede olvidar: todo lo que pasa por
/// SaveChanges queda registrado, en la misma transacción que el cambio.
///
/// Los services solo intervienen para decir el motivo (ConMotivo) o que el cambio lo hace el
/// sistema solo, sin que nadie lo pida (ComoSistema): por ejemplo, cuando una reserva vence.
/// Una por pedido (Scoped), como el DbContext.
/// </summary>
public class RegistroDeCambios
{
    // Valores que cambian todo el tiempo y no dicen nada: no se anotan.
    private static readonly HashSet<string> Ignorados = new()
    {
        $"{nameof(Usuario)}.{nameof(Usuario.UltimoIngreso)}",
        $"{nameof(Usuario)}.{nameof(Usuario.IntentosFallidos)}",
    };

    // Valores secretos: se anota que cambiaron, pero no el valor.
    private static readonly HashSet<string> Ocultos = new()
    {
        $"{nameof(Usuario)}.{nameof(Usuario.ClaveHash)}",
        $"{nameof(RecuperacionClave)}.{nameof(RecuperacionClave.CodigoHash)}",
    };

    private const string ValorOculto = "******";

    // Las tildes se guardan como tildes: el JSON queda legible al consultarlo en MySQL.
    private static readonly JsonSerializerOptions Json = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private readonly IHttpContextAccessor _http;
    private string? _motivo;
    private bool _sistema;
    private int? _enNombreDe;

    public RegistroDeCambios(IHttpContextAccessor http)
    {
        _http = http;
    }

    /// <summary>
    /// Quién hace los cambios: el usuario que inició sesión, salvo que el service diga que los hace
    /// el sistema (null) o que el pedido no tiene sesión y se sabe de quién es (recuperar la clave).
    /// </summary>
    public int? IdUsuario => _sistema ? null : _enNombreDe ?? UsuarioActual.IdDesde(_http.HttpContext?.User);

    /// <summary>
    /// Los cambios que se guarden hasta el final del using quedan con este motivo. Si es null, no
    /// cambia el motivo que ya hubiera.
    ///   using (_registro.ConMotivo("Cancelada: el cliente avisó que no viene")) { ... SaveChanges ... }
    /// </summary>
    public IDisposable ConMotivo(string? motivo)
    {
        var anterior = _motivo;
        _motivo = string.IsNullOrWhiteSpace(motivo) ? anterior : motivo.Trim();
        return new AlTerminar(() => _motivo = anterior);
    }

    /// <summary>Para lo que hace el sistema solo, como vencer una reserva: queda sin usuario.</summary>
    public IDisposable ComoSistema(string motivo)
    {
        var (motivoAnterior, sistemaAnterior) = (_motivo, _sistema);
        _motivo = motivo;
        _sistema = true;
        return new AlTerminar(() => (_motivo, _sistema) = (motivoAnterior, sistemaAnterior));
    }

    /// <summary>
    /// Para un pedido sin sesión en el que se sabe quién es: el que recupera su clave con el código
    /// que le llegó por email (RN29).
    /// </summary>
    public IDisposable EnNombreDe(int idUsuario, string motivo)
    {
        var (motivoAnterior, usuarioAnterior) = (_motivo, _enNombreDe);
        _motivo = motivo;
        _enNombreDe = idUsuario;
        return new AlTerminar(() => (_motivo, _enNombreDe) = (motivoAnterior, usuarioAnterior));
    }

    /// <summary>
    /// Una fila de historial armada a mano, para los cambios que no pasan por SaveChanges (por
    /// ejemplo, un ExecuteUpdate). Queda con el usuario y el motivo de este momento.
    /// </summary>
    public HistorialCambio Fila(string tabla, int idRegistro, int? idReserva, AccionHistorial accion,
        params CampoCambiado[] campos) => new()
    {
        FechaHora = DateTime.Now,
        IdUsuario = IdUsuario,
        Tabla = tabla,
        IdRegistro = idRegistro,
        IdReserva = idReserva,
        Accion = accion,
        Detalle = campos.Length == 0 ? null : JsonSerializer.Serialize(campos, Json),
        Motivo = _motivo is { Length: > 200 } ? _motivo[..200] : _motivo,
    };

    // ================================================================== lo usa AtepDbContext

    /// <summary>Un cambio que está por guardarse. Los campos de un alta se leen después de guardar.</summary>
    internal sealed record Pendiente(EntityEntry Entrada, AccionHistorial Accion, List<CampoCambiado>? Campos);

    /// <summary>
    /// Antes de guardar: qué entidades cambian y, en las modificaciones y bajas, sus valores
    /// originales, que después de guardar ya no están.
    /// </summary>
    internal List<Pendiente> Capturar(ChangeTracker cambios)
    {
        var pendientes = new List<Pendiente>();
        foreach (var entrada in cambios.Entries())
        {
            if (entrada.Entity is HistorialCambio)
                continue;

            switch (entrada.State)
            {
                case EntityState.Added:
                    pendientes.Add(new Pendiente(entrada, AccionHistorial.Alta, null));
                    break;
                case EntityState.Modified:
                    var cambiados = CamposModificados(entrada);
                    if (cambiados.Count > 0)
                        pendientes.Add(new Pendiente(entrada, AccionHistorial.Modificacion, cambiados));
                    break;
                case EntityState.Deleted:
                    pendientes.Add(new Pendiente(entrada, AccionHistorial.Baja, Todos(entrada, original: true)));
                    break;
            }
        }
        return pendientes;
    }

    /// <summary>
    /// Después de guardar: arma las filas del historial. Recién ahora las altas tienen su id, que
    /// lo puso MySQL al insertarlas.
    /// </summary>
    internal List<HistorialCambio> Armar(List<Pendiente> pendientes, ChangeTracker cambios)
    {
        var ahora = DateTime.Now;
        var idUsuario = IdUsuario;
        var motivo = _motivo is { Length: > 200 } ? _motivo[..200] : _motivo;
        return pendientes.Select(p =>
        {
            var campos = p.Campos ?? Todos(p.Entrada, original: false);
            return new HistorialCambio
            {
                FechaHora = ahora,
                IdUsuario = idUsuario,
                Tabla = p.Entrada.Metadata.GetTableName() ?? p.Entrada.Metadata.ClrType.Name,
                IdRegistro = Clave(p.Entrada, original: p.Accion == AccionHistorial.Baja),
                IdReserva = ReservaDe(p.Entrada, cambios),
                Accion = p.Accion,
                Detalle = campos.Count == 0 ? null : JsonSerializer.Serialize(campos, Json),
                Motivo = motivo,
            };
        }).ToList();
    }

    // ================================================================== auxiliares

    private static List<CampoCambiado> CamposModificados(EntityEntry entrada) =>
        entrada.Properties
            .Where(p => p.IsModified && !p.Metadata.IsPrimaryKey() && !Ignorado(p) && !Equals(p.OriginalValue, p.CurrentValue))
            .Select(p => Oculto(p)
                ? new CampoCambiado(Columna(p), ValorOculto, ValorOculto)
                : new CampoCambiado(Columna(p), Valor(p.OriginalValue), Valor(p.CurrentValue)))
            .ToList();

    /// <summary>Los valores de un alta (los nuevos) o de una baja (los que tenía), sin los vacíos.</summary>
    private static List<CampoCambiado> Todos(EntityEntry entrada, bool original) =>
        entrada.Properties
            .Where(p => !p.Metadata.IsPrimaryKey() && !Ignorado(p))
            .Select(p => (Propiedad: p, Valor: original ? p.OriginalValue : p.CurrentValue))
            .Where(x => x.Valor is not null)
            .Select(x => Oculto(x.Propiedad)
                ? new CampoCambiado(Columna(x.Propiedad), original ? ValorOculto : null, original ? null : ValorOculto)
                : new CampoCambiado(Columna(x.Propiedad), original ? Valor(x.Valor) : null, original ? null : Valor(x.Valor)))
            .ToList();

    private static string Nombre(PropertyEntry p) => $"{p.EntityEntry.Metadata.ClrType.Name}.{p.Metadata.Name}";
    private static bool Ignorado(PropertyEntry p) => Ignorados.Contains(Nombre(p));
    private static bool Oculto(PropertyEntry p) => Ocultos.Contains(Nombre(p));
    private static string Columna(PropertyEntry p) => p.Metadata.GetColumnName();

    /// <summary>Cómo se escribe cada valor en el JSON: las fechas en ISO y los enums como texto.</summary>
    private static object? Valor(object? valor) => valor switch
    {
        null => null,
        Enum e => e.ToString(),
        DateTime f => f.ToString("yyyy-MM-ddTHH:mm:ss"),
        DateOnly d => d.ToString("yyyy-MM-dd"),
        _ => valor,
    };

    /// <summary>La clave primaria. En perfil_permiso, que tiene dos, la primera (id_perfil).</summary>
    private static int Clave(EntityEntry entrada, bool original)
    {
        var propiedad = entrada.Metadata.FindPrimaryKey()!.Properties[0];
        var valor = original ? entrada.Property(propiedad.Name).OriginalValue : entrada.Property(propiedad.Name).CurrentValue;
        return Convert.ToInt32(valor);
    }

    /// <summary>Si el cambio es de una reserva, de sus espacios o de sus pagos: de cuál.</summary>
    private static int? ReservaDe(EntityEntry entrada, ChangeTracker cambios) => entrada.Entity switch
    {
        Reserva r => r.IdReserva,
        ReservaEspacio re => re.IdReserva,
        Pago p => p.IdReserva,
        DetallePago d => d.Pago?.IdReserva
                         ?? cambios.Entries<Pago>().FirstOrDefault(x => x.Entity.IdPago == d.IdPago)?.Entity.IdReserva,
        _ => null,
    };

    private sealed class AlTerminar : IDisposable
    {
        private Action? _accion;
        public AlTerminar(Action accion) => _accion = accion;

        public void Dispose()
        {
            _accion?.Invoke();
            _accion = null;
        }
    }
}
