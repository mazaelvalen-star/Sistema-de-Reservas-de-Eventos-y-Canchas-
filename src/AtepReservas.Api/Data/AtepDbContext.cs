using AtepReservas.Api.Auditoria;
using AtepReservas.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace AtepReservas.Api.Data;

/// <summary>
/// Puente entre las clases de C# y las tablas de MySQL. Las tablas las crea
/// database/01_esquema.sql (DER v9): acá solo se le explica a EF Core cómo se corresponden.
/// Además, cada vez que se guarda algo, anota el cambio en el historial (RN31): ver SaveChangesAsync.
/// </summary>
public class AtepDbContext : DbContext
{
    private readonly RegistroDeCambios? _registro;

    // El registro de cambios lo pasa ASP.NET (es Scoped, como el DbContext). Sin él, por ejemplo
    // en una herramienta de consola, se guarda igual pero sin historial.
    public AtepDbContext(DbContextOptions<AtepDbContext> options, RegistroDeCambios? registro = null) : base(options)
    {
        _registro = registro;
    }

    // Un DbSet por tabla: es lo que se consulta con LINQ (_db.Espacios.Where(...)).
    public DbSet<Domicilio> Domicilios => Set<Domicilio>();
    public DbSet<Cliente> Clientes => Set<Cliente>();
    public DbSet<Empleado> Empleados => Set<Empleado>();
    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<Perfil> Perfiles => Set<Perfil>();
    public DbSet<Permiso> Permisos => Set<Permiso>();
    public DbSet<PerfilPermiso> PerfilesPermisos => Set<PerfilPermiso>();
    public DbSet<Espacio> Espacios => Set<Espacio>();
    public DbSet<Tarifa> Tarifas => Set<Tarifa>();
    public DbSet<TipoPago> TiposPago => Set<TipoPago>();
    public DbSet<TurnoFijo> TurnosFijos => Set<TurnoFijo>();
    public DbSet<Reserva> Reservas => Set<Reserva>();
    public DbSet<ReservaEspacio> ReservasEspacios => Set<ReservaEspacio>();
    public DbSet<Pago> Pagos => Set<Pago>();
    public DbSet<DetallePago> DetallesPago => Set<DetallePago>();
    public DbSet<HistorialCambio> HistorialCambios => Set<HistorialCambio>();
    public DbSet<RecuperacionClave> RecuperacionesClave => Set<RecuperacionClave>();

    // ================================================================== historial de cambios (RN31)

    // SaveChangesAsync() y SaveChanges() terminan siempre en estos dos métodos.
    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default) =>
        GuardarConHistorialAsync(acceptAllChangesOnSuccess, cancellationToken);

    public override int SaveChanges(bool acceptAllChangesOnSuccess) =>
        GuardarConHistorialAsync(acceptAllChangesOnSuccess, CancellationToken.None).GetAwaiter().GetResult();

    /// <summary>
    /// Guarda los cambios y, en la misma transacción, una fila de historial_cambio por cada alta,
    /// modificación o baja: o se guardan los dos, o ninguno. Si el service ya abrió una
    /// transacción, se usa esa; si no, se abre una solo para esto.
    /// </summary>
    private async Task<int> GuardarConHistorialAsync(bool aceptar, CancellationToken cancelacion)
    {
        if (_registro is null)
            return await base.SaveChangesAsync(aceptar, cancelacion);

        ChangeTracker.DetectChanges();
        var pendientes = _registro.Capturar(ChangeTracker);   // antes de guardar: los valores de antes
        if (pendientes.Count == 0)
            return await base.SaveChangesAsync(aceptar, cancelacion);

        var propia = Database.CurrentTransaction is null ? await Database.BeginTransactionAsync(cancelacion) : null;
        try
        {
            var filas = await base.SaveChangesAsync(aceptar, cancelacion);
            HistorialCambios.AddRange(_registro.Armar(pendientes, ChangeTracker));   // ya con los id nuevos
            await base.SaveChangesAsync(aceptar, cancelacion);
            if (propia is not null)
                await propia.CommitAsync(cancelacion);
            return filas;
        }
        finally
        {
            if (propia is not null)
                await propia.DisposeAsync();   // si algo falló antes del Commit, deshace todo
        }
    }

    // Reglas que valen para todas las propiedades de un mismo tipo.
    protected override void ConfigureConventions(ModelConfigurationBuilder configuracion)
    {
        configuracion.Properties<decimal>().HavePrecision(12, 2);              // DECIMAL(12,2)
        configuracion.Properties<TipoEspacio>().HaveConversion<string>();       // enum <-> texto
        configuracion.Properties<CondicionTarifaria>().HaveConversion<string>();
        configuracion.Properties<EstadoReserva>().HaveConversion<string>();
        configuracion.Properties<TipoTitular>().HaveConversion<string>();       // ENUM('Cliente', 'Empleado')
        configuracion.Properties<AccionHistorial>().HaveConversion<string>();   // ENUM('Alta', 'Modificacion', 'Baja')
    }

    protected override void OnModelCreating(ModelBuilder modelo)
    {
        // Claves primarias y relaciones, como en el DER. Hay que declararlas porque EF solo
        // las adivina si se llaman "Id" o "EspacioId"; nosotros usamos "IdEspacio".
        modelo.Entity<Domicilio>().HasKey(d => d.IdDomicilio);

        modelo.Entity<Cliente>(e =>
        {
            e.HasKey(c => c.IdCliente);
            // Uno a uno: cada cliente tiene su domicilio (S6). Desde el DER v9 la clave foránea
            // está en DOMICILIO (id_cliente), junto con el tipo de titular.
            e.HasOne(c => c.Domicilio).WithOne().HasForeignKey<Domicilio>(d => d.IdCliente);
            // El usuario responsable del alta (RN25).
            e.HasOne(c => c.UsuarioAlta).WithMany().HasForeignKey(c => c.IdUsuarioAlta);
        });

        // Acceso al sistema (RN25 y RN19).
        modelo.Entity<Empleado>(e =>
        {
            e.HasKey(x => x.IdEmpleado);
            // Uno a uno, igual que en Cliente, con la clave foránea en DOMICILIO (id_empleado).
            e.HasOne(x => x.Domicilio).WithOne().HasForeignKey<Domicilio>(d => d.IdEmpleado);
        });

        modelo.Entity<Usuario>(e =>
        {
            e.HasKey(u => u.IdUsuario);
            // Uno a uno: la clave foránea está en USUARIO (todo usuario es de un empleado).
            e.HasOne(u => u.Empleado).WithOne(x => x.Usuario).HasForeignKey<Usuario>(u => u.IdEmpleado);
            e.HasOne(u => u.Perfil).WithMany(p => p.Usuarios).HasForeignKey(u => u.IdPerfil);
        });

        modelo.Entity<Perfil>().HasKey(p => p.IdPerfil);
        modelo.Entity<Permiso>().HasKey(p => p.IdPermiso);

        modelo.Entity<PerfilPermiso>(e =>
        {
            // Clave primaria compuesta: las dos claves foráneas juntas.
            e.HasKey(pp => new { pp.IdPerfil, pp.IdPermiso });
            e.HasOne(pp => pp.Perfil).WithMany(p => p.Permisos).HasForeignKey(pp => pp.IdPerfil);
            e.HasOne(pp => pp.Permiso).WithMany().HasForeignKey(pp => pp.IdPermiso);
        });

        modelo.Entity<Espacio>().HasKey(e => e.IdEspacio);

        modelo.Entity<Tarifa>(e =>
        {
            e.HasKey(t => t.IdTarifa);
            e.HasOne(t => t.Espacio).WithMany(x => x.Tarifas).HasForeignKey(t => t.IdEspacio);
            e.HasOne(t => t.UsuarioRegistro).WithMany().HasForeignKey(t => t.IdUsuarioRegistro);
            // La columna calculada "vigente" de la tabla no se mapea: la API usa FechaHasta == null.
        });

        modelo.Entity<TipoPago>().HasKey(t => t.IdTipoPago);

        modelo.Entity<TurnoFijo>(e =>
        {
            e.HasKey(t => t.IdTurnoFijo);
            e.HasOne(t => t.Cliente).WithMany().HasForeignKey(t => t.IdCliente);
            e.HasOne(t => t.Espacio).WithMany().HasForeignKey(t => t.IdEspacio);
            e.HasOne(t => t.UsuarioRegistro).WithMany().HasForeignKey(t => t.IdUsuarioRegistro);
        });

        modelo.Entity<Reserva>(e =>
        {
            e.HasKey(r => r.IdReserva);
            e.HasOne(r => r.Cliente).WithMany(c => c.Reservas).HasForeignKey(r => r.IdCliente);
            // RN25: el empleado que la registró. No es el cliente: el cliente es el titular.
            e.HasOne(r => r.UsuarioRegistro).WithMany().HasForeignKey(r => r.IdUsuarioRegistro);
            // RN22: cada semana de un turno fijo es una reserva que apunta a su turno.
            e.HasOne(r => r.TurnoFijo).WithMany(t => t.Reservas).HasForeignKey(r => r.IdTurnoFijo);
        });

        modelo.Entity<ReservaEspacio>(e =>
        {
            e.HasKey(re => re.IdReservaEspacio);
            e.HasOne(re => re.Reserva).WithMany(r => r.Espacios).HasForeignKey(re => re.IdReserva);
            e.HasOne(re => re.Espacio).WithMany(x => x.Reservas).HasForeignKey(re => re.IdEspacio);
        });

        modelo.Entity<Pago>(e =>
        {
            e.HasKey(p => p.IdPago);
            e.HasOne(p => p.Reserva).WithMany(r => r.Pagos).HasForeignKey(p => p.IdReserva);
            e.HasOne(p => p.UsuarioRegistro).WithMany().HasForeignKey(p => p.IdUsuarioRegistro);
        });

        modelo.Entity<DetallePago>(e =>
        {
            e.HasKey(d => d.IdDetallePago);
            e.HasOne(d => d.Pago).WithMany(p => p.Detalles).HasForeignKey(d => d.IdPago);
            e.HasOne(d => d.TipoPago).WithMany().HasForeignKey(d => d.IdTipoPago);
        });

        // RN31: el historial de cambios. Quién lo hizo puede quedar vacío: lo hizo el sistema.
        modelo.Entity<HistorialCambio>(e =>
        {
            e.HasKey(h => h.IdHistorial);
            e.HasOne(h => h.Usuario).WithMany().HasForeignKey(h => h.IdUsuario);
        });

        // RN29: los códigos para recuperar la clave.
        modelo.Entity<RecuperacionClave>(e =>
        {
            e.HasKey(r => r.IdRecuperacion);
            e.HasOne(r => r.Usuario).WithMany().HasForeignKey(r => r.IdUsuario);
        });

        // Nombres: en C# usamos PascalCase y en MySQL snake_case, como en el DER.
        // En vez de escribir el nombre de cada tabla y columna, se traducen solos:
        //   DetallePago -> detalle_pago      FechaHoraInicio -> fecha_hora_inicio
        // Por eso, si agregan una propiedad, la columna tiene que llamarse igual en snake_case.
        foreach (var entidad in modelo.Model.GetEntityTypes())
        {
            entidad.SetTableName(ASnakeCase(entidad.ClrType.Name));
            foreach (var propiedad in entidad.GetProperties())
                propiedad.SetColumnName(ASnakeCase(propiedad.Name));
        }
    }

    private static string ASnakeCase(string nombre)
    {
        var resultado = new System.Text.StringBuilder();
        for (var i = 0; i < nombre.Length; i++)
        {
            if (i > 0 && char.IsUpper(nombre[i]))
                resultado.Append('_');
            resultado.Append(char.ToLowerInvariant(nombre[i]));
        }
        return resultado.ToString();
    }
}
