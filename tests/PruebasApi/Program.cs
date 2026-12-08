// =====================================================================
//  Pruebas automáticas de la API del Complejo ATEP
//
//  Cada caso manda un pedido HTTP a la API y compara la respuesta con lo
//  que debería pasar según el requisito o la regla de negocio que prueba.
//
//  Cómo se usa (los pasos completos están en tests/README.md):
//    1. Recrear la base con database/01_esquema.sql y 02_datos_iniciales.sql.
//    2. Levantar la API:   dotnet run --project src/AtepReservas.Api
//    3. En otra terminal:  dotnet run --project tests/PruebasApi
//
//  Los casos dependen de los datos iniciales (clientes 1 y 2, espacios 1 a 7,
//  usuarios admin y administrativo), por eso la base tiene que estar recién creada.
//  Todo pide haber iniciado sesión (RN25): las pruebas entran como el
//  administrador y mandan su token en cada pedido.
// =====================================================================
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

// Para que la consola de Windows muestre bien las tildes y las flechas.
Console.OutputEncoding = System.Text.Encoding.UTF8;

var url = args.Length > 0 ? args[0] : "http://localhost:5080";
// RN29: sin servidor de correo, la API guarda cada correo como archivo en esta carpeta. Las pruebas
// de recuperación de clave leen de ahí el código (segundo argumento, o la carpeta de siempre).
var carpetaDeCorreos = args.Length > 1 ? args[1]
    : Environment.GetEnvironmentVariable("ATEP_CORREOS") ?? Path.Combine("src", "AtepReservas.Api", "correos-de-prueba");
// Dos clientes HTTP: «http» para los pedidos sueltos, siempre como el administrador, y el del
// Probador, que en cada caso manda el token que diga p.Token (o ninguno, si es null).
using var http = new HttpClient { BaseAddress = new Uri(url) };
using var httpCasos = new HttpClient { BaseAddress = new Uri(url) };
var p = new Probador(httpCasos);

// Las reservas de prueba se cargan a partir de dentro de 30 días, así los casos
// siguen sirviendo cualquier día en que se corran. F(0, 20) = ese día a las 20:00;
// F(0, 26) = las 02:00 del día siguiente; F(1, 21) = el día después a las 21:00.
var dia = DateTime.Today.AddDays(30);
string F(int masDias, int hora, int minutos = 0) =>
    dia.AddDays(masDias).AddHours(hora).AddMinutes(minutos).ToString("yyyy-MM-ddTHH:mm:ss");

// Datos iniciales que usan los casos (salen de 02_datos_iniciales.sql).
const int Maria = 1;          // cliente afiliada
const int Juan = 2;           // cliente no afiliado
const int Salon = 1, Quincho1 = 2, Quincho2 = 3, Cantina = 4, Futbol = 5, Basquet = 6, Padel = 7;
const int Efectivo = 1, Transferencia = 2;
const int PerfilAdministrador = 1, PerfilAdministrativo = 2;
const string ClaveAdmin = "Admin.2026", ClaveAdministrativo = "Atep.2026";   // usuarios de prueba
var hoy = DateTime.Today.ToString("yyyy-MM-dd");

// ---------------------------------------------------------------- inicio de sesión y estado inicial
string tokenAdmin;
try
{
    var login = await http.PostAsJsonAsync("/api/auth/login", new { nombreUsuario = "admin", clave = ClaveAdmin });
    if (login.StatusCode == HttpStatusCode.NotFound)
    {
        Console.WriteLine($"La API que está en {url} es de una versión anterior, sin inicio de sesión.");
        Console.WriteLine("Frenala, bajá los últimos cambios del repositorio y volvé a levantarla.");
        return 2;
    }
    if (login.StatusCode == HttpStatusCode.Unauthorized)
    {
        Console.WriteLine("El usuario «admin» de los datos iniciales no pudo iniciar sesión. Volvé a correr");
        Console.WriteLine("database/01_esquema.sql y database/02_datos_iniciales.sql, y después corré las pruebas de nuevo.");
        return 2;
    }
    login.EnsureSuccessStatusCode();
    tokenAdmin = Token(await login.Content.ReadFromJsonAsync<JsonElement>())
        ?? throw new InvalidOperationException("El login no devolvió un token.");
    http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokenAdmin);
    p.Token = tokenAdmin;

    var reservas = await http.GetFromJsonAsync<JsonElement>("/api/reservas");
    var clientes = await http.GetFromJsonAsync<JsonElement>("/api/clientes");
    var espacios = await http.GetFromJsonAsync<JsonElement>("/api/espacios");
    if (reservas.GetArrayLength() != 1 || clientes.GetArrayLength() != 2 || espacios.GetArrayLength() != 7)
    {
        Console.WriteLine("La base no está recién creada. Volvé a correr database/01_esquema.sql y");
        Console.WriteLine("database/02_datos_iniciales.sql, y después corré las pruebas de nuevo.");
        return 2;
    }
}
catch (HttpRequestException e) when (e.StatusCode is not null)
{
    // La API contestó, pero con un error. Casi siempre es una base de una versión anterior, a la que le
    // falta una tabla o una columna nueva.
    Console.WriteLine($"La API está en {url}, pero contestó con el error {(int)e.StatusCode}.");
    Console.WriteLine("Lo más probable es que la base sea de una versión anterior. Volvé a correr");
    Console.WriteLine("database/01_esquema.sql y database/02_datos_iniciales.sql, y después corré las pruebas de nuevo.");
    Console.WriteLine("El detalle del error está en la terminal de la API.");
    return 2;
}
catch (HttpRequestException)
{
    Console.WriteLine($"No se pudo conectar con la API en {url}.");
    Console.WriteLine("Levantala en otra terminal con: dotnet run --project src/AtepReservas.Api");
    return 2;
}

Console.WriteLine($"Pruebas contra {url} · {DateTime.Now:dd/MM/yyyy HH:mm}");
Console.WriteLine();

// ================================================================= INICIO DE SESIÓN
p.Titulo("Inicio de sesión y permisos");
await p.Post("SES-01", "RN25", "Iniciar sesión con usuario y clave: devuelve el token, el perfil y sus nueve permisos", "/api/auth/login",
    new { nombreUsuario = "admin", clave = ClaveAdmin }, 200,
    j => Token(j) is { Length: > 0 } && Txt(j.GetProperty("usuario"), "perfil") == "Administrador"
         && j.GetProperty("usuario").GetProperty("permisos").GetArrayLength() == 9
         && !j.GetProperty("usuario").GetProperty("debeCambiarClave").GetBoolean());
var claveIncorrecta = await p.Post("SES-02", "RN25", "Clave incorrecta", "/api/auth/login",
    new { nombreUsuario = "admin", clave = "otra-clave" }, 401, j => Regla(j, "CREDENCIALES"));
await p.Post("SES-03", "RN25", "Usuario que no existe: el mismo mensaje que con la clave incorrecta, así no se sabe qué usuarios hay",
    "/api/auth/login", new { nombreUsuario = "nadie", clave = ClaveAdmin }, 401,
    j => Regla(j, "CREDENCIALES") && Txt(j, "detail") == Txt(claveIncorrecta, "detail"));
p.Token = null;
await p.Get("SES-04", "RN25", "Sin iniciar sesión no se puede consultar nada", "/api/reservas", 401, j => Regla(j, "SESION"));
p.Token = "esto-no.es-un.token";
await p.Get("SES-05", "RN25", "Con un token inventado, tampoco", "/api/reservas", 401, j => Regla(j, "SESION"));
p.Token = tokenAdmin;
await p.Get("SES-06", "RN25", "Quién inició sesión: su usuario, su empleado y su perfil", "/api/auth/yo", 200,
    j => Txt(j, "nombreUsuario") == "admin" && Txt(j, "empleado") == "Díaz, Laura" && Txt(j, "perfil") == "Administrador");
var tokenAdministrativo = Token(await p.Post("SES-07", "RN19", "Inicia sesión el administrativo: su perfil tiene tres permisos",
    "/api/auth/login", new { nombreUsuario = "administrativo", clave = ClaveAdministrativo }, 200,
    j => j.GetProperty("usuario").GetProperty("permisos").GetArrayLength() == 3));
p.Token = tokenAdministrativo;
await p.Get("SES-08", "RN19", "Consultar no pide permisos: el administrativo ve la lista de precios", "/api/tarifas", 200,
    j => j.GetArrayLength() == 14);
await p.Put("SES-09", "RN12", "El administrativo no puede cambiar un precio: su perfil no tiene ese permiso",
    $"/api/espacios/{Quincho1}/tarifas/Afiliado", new { monto = 1 }, 403, j => Regla(j, "PERMISO"));
await p.Get("SES-10", "RN19", "Tampoco puede ver ni gestionar los usuarios", "/api/usuarios", 403, j => Regla(j, "PERMISO"));
p.Token = tokenAdmin;

// ================================================================= ESPACIOS
p.Titulo("Espacios");
await p.Get("ESP-01", "RF01", "Listar los espacios", "/api/espacios", 200, j => j.GetArrayLength() == 7);
await p.Get("ESP-02", "RF01", "Filtrar por tipo: hay 3 canchas", "/api/espacios?tipo=Cancha", 200, j => j.GetArrayLength() == 3);
await p.Get("ESP-03", "RF02", "Los dos quinchos están libres ese día de 20 a 23",
    $"/api/espacios/disponibles?inicio={F(0, 20)}&fin={F(0, 23)}&tipo=Quincho", 200, j => j.GetArrayLength() == 2);
var quincho3 = Id(await p.Post("ESP-04", "RF01", "Crear un espacio, con su seña mínima", "/api/espacios",
    new { nombre = "Quincho 3", tipo = "Quincho", descripcion = "Quincho chico, sin parrilla", capacidad = 25, seniaMinima = 15000 }, 201,
    j => Txt(j, "nombre") == "Quincho 3" && Num(j, "seniaMinima") == 15000), "idEspacio");
await p.Post("ESP-05", "RF01", "Nombre repetido, aunque cambien tildes y mayúsculas", "/api/espacios",
    new { nombre = "salon principal", tipo = "Salon", capacidad = 100, seniaMinima = 50000 }, 409, j => Regla(j, "DUPLICADO"));
await p.Post("ESP-06", "RF01", "Espacio sin tipo", "/api/espacios", new { nombre = "Sin tipo", capacidad = 10 }, 400);
await p.Put("ESP-07", "RF01", "Modificar la capacidad y la seña mínima", $"/api/espacios/{quincho3}",
    new { nombre = "Quincho 3", tipo = "Quincho", capacidad = 30, habilitado = true, seniaMinima = 18000 }, 200,
    j => Num(j, "capacidad") == 30 && Num(j, "seniaMinima") == 18000);
await p.Get("ESP-11", "RN15", "Cada espacio tiene su seña mínima: la del salón es $50.000", $"/api/espacios/{Salon}", 200,
    j => Num(j, "seniaMinima") == 50000);
await p.Get("ESP-12", "RN20", "Las canchas no tienen seña mínima", $"/api/espacios/{Futbol}", 200, j => EsNull(j, "seniaMinima"));
await p.Post("ESP-13", "RN15", "Un quincho sin seña mínima", "/api/espacios",
    new { nombre = "Quincho 4", tipo = "Quincho", capacidad = 20 }, 400, j => Regla(j, "RN15"));
await p.Post("ESP-14", "RN20", "Una cancha con seña mínima", "/api/espacios",
    new { nombre = "Cancha de vóley", tipo = "Cancha", capacidad = 12, seniaMinima = 10000 }, 422, j => Regla(j, "RN20"));
await p.Delete("ESP-08", "RF01", "Dar de baja un espacio", $"/api/espacios/{quincho3}", 204);
await p.Get("ESP-09", "RF01", "La baja es lógica: el espacio sigue, deshabilitado", $"/api/espacios/{quincho3}", 200,
    j => j.GetProperty("habilitado").GetBoolean() == false);
await p.Get("ESP-10", "RF01", "Espacio que no existe", "/api/espacios/9999", 404);

// ================================================================= CLIENTES
p.Titulo("Clientes");
await p.Get("CLI-01", "RF04", "Listar los clientes", "/api/clientes", 200, j => j.GetArrayLength() == 2);
await p.Get("CLI-02", "RF04", "Buscar por DNI", "/api/clientes?dni=30111222", 200,
    j => j.GetArrayLength() == 1 && Txt(j[0], "apellido") == "Gómez");
await p.Get("CLI-03", "RF04", "Buscar por apellido sin tilde: «perez» encuentra a Pérez", "/api/clientes?buscar=perez", 200,
    j => j.GetArrayLength() == 1 && Txt(j[0], "nombre") == "Juan");
var ana = new
{
    dni = "28999111", nombre = "Ana", apellido = "Ruiz", telefono = "3815550003", email = "ana.ruiz@ejemplo.com",
    esAfiliado = true, nroAfiliado = "AF-20001",
    domicilio = new { calle = "Las Heras", numero = "450", localidad = "Tafí Viejo" },
};
var idAna = Id(await p.Post("CLI-04", "RF03", "Registrar una clienta afiliada con su domicilio: queda activa, con su fecha de alta y quién la registró",
    "/api/clientes", ana, 201,
    j => Txt(j.GetProperty("domicilio"), "localidad") == "Tafí Viejo" && Txt(j, "nroAfiliado") == "AF-20001"
         && j.GetProperty("activo").GetBoolean() && Txt(j, "fechaAlta")!.StartsWith(hoy) && Txt(j, "registradoPor") == "admin"),
    "idCliente");
await p.Post("CLI-05", "RF03", "DNI que ya existe", "/api/clientes", ana, 409, j => Regla(j, "DUPLICADO"));
await p.Post("CLI-06", "RN08", "Afiliado sin número de afiliado", "/api/clientes",
    new { dni = "27000111", nombre = "Luis", apellido = "Sosa", telefono = "3815550004", esAfiliado = true,
          domicilio = new { calle = "Maipú", numero = "10", localidad = "Yerba Buena" } }, 400, j => Regla(j, "RN08"));
await p.Post("CLI-07", "RF03", "DNI con puntos", "/api/clientes",
    new { dni = "27.000.111", nombre = "Luis", apellido = "Sosa", telefono = "3815550004",
          domicilio = new { calle = "Maipú", numero = "10", localidad = "Yerba Buena" } }, 400, j => Campo(j, "dni"));
await p.Post("CLI-08", "C8", "Cliente sin domicilio", "/api/clientes",
    new { dni = "27000111", nombre = "Luis", apellido = "Sosa", telefono = "3815550004" }, 400);
await p.Put("CLI-09", "RF05", "Modificar teléfono y domicilio; al dejar de ser afiliada se quita el número",
    $"/api/clientes/{idAna}",
    new { dni = "28999111", nombre = "Ana", apellido = "Ruiz", telefono = "3815559999", esAfiliado = false,
          nroAfiliado = "AF-20001", domicilio = new { calle = "San Martín", numero = "S/N", localidad = "Tafí Viejo" } }, 200,
    j => Txt(j, "telefono") == "3815559999" && EsNull(j, "nroAfiliado") && Txt(j.GetProperty("domicilio"), "calle") == "San Martín");
await p.Put("CLI-10", "RF05", "Cambiar el DNI por el de otro cliente", $"/api/clientes/{idAna}",
    new { dni = "30111222", nombre = "Ana", apellido = "Ruiz", telefono = "3815559999",
          domicilio = new { calle = "San Martín", numero = "S/N", localidad = "Tafí Viejo" } }, 409, j => Regla(j, "DUPLICADO"));
await p.Delete("CLI-11", "RN11", "Dar de baja a un cliente que tiene una reserva por delante: primero hay que cancelarla",
    $"/api/clientes/{Maria}", 409, j => Regla(j, "RN11"));
await p.Delete("CLI-12", "RN11", "Dar de baja a un cliente sin reservas", $"/api/clientes/{idAna}", 204);
await p.Get("CLI-13", "RN11", "El cliente no se borra: sigue existiendo, dado de baja (activo en false)", $"/api/clientes/{idAna}", 200,
    j => !j.GetProperty("activo").GetBoolean() && Txt(j, "apellido") == "Ruiz");
await p.Get("CLI-14", "RN11", "Entre los activos ya no aparece", "/api/clientes?activos=true", 200,
    j => j.GetArrayLength() == 2 && j.EnumerateArray().All(c => Id(c, "idCliente") != idAna));
await p.Post("CLI-15", "RN11", "A un cliente dado de baja no se le registran reservas (lo frena un trigger de la base)", "/api/reservas",
    new { idCliente = idAna, idsEspacios = new[] { Quincho2 }, fechaHoraInicio = F(9, 20), fechaHoraFin = F(9, 23) }, 422,
    j => Regla(j, "RN11"));
await p.Post("CLI-16", "RN11", "Ni turnos fijos", "/api/turnos-fijos",
    new { idCliente = idAna, idEspacio = Padel, primerInicio = F(9, 21), primerFin = F(9, 22) }, 422, j => Regla(j, "RN11"));
await p.Post("CLI-17", "RN11", "Un DNI que ya está, aunque el cliente esté de baja: se avisa que hay que volver a darlo de alta",
    "/api/clientes", ana, 409, j => Regla(j, "DUPLICADO") && Txt(j, "detail")!.Contains("de baja"));
await p.Put("CLI-18", "RN11", "Volver a darlo de alta", $"/api/clientes/{idAna}",
    new { dni = "28999111", nombre = "Ana", apellido = "Ruiz", telefono = "3815559999", activo = true,
          domicilio = new { calle = "San Martín", numero = "S/N", localidad = "Tafí Viejo" } }, 200,
    j => j.GetProperty("activo").GetBoolean());

// ================================================================= RESERVAS
p.Titulo("Reservas");
var reservaJuan = Id(await p.Post("RES-01", "RN05", "Reservar el Quincho 1: queda pendiente, con tarifa de no afiliado, la seña mínima del quincho ($20.000) y anotado quién la registró",
    "/api/reservas",
    new { idCliente = Juan, idsEspacios = new[] { Quincho1 }, fechaHoraInicio = F(0, 20), fechaHoraFin = F(0, 23),
          tipoEvento = "Cumpleaños", cantidadInvitados = 30 }, 201,
    j => Txt(j, "estado") == "Pendiente" && Num(j, "montoTotal") == 150000 && Num(j, "seniaRequerida") == 20000
         && Num(j, "saldo") == 150000 && !EsNull(j, "vencePendiente") && Txt(j, "registradaPor") == "admin"), "idReserva");
await p.Post("RES-02", "RN06", "Sin seña no se guarda la fecha: otra reserva del Quincho 1 que se pisa (22 a 02) también entra",
    "/api/reservas",
    new { idCliente = Maria, idsEspacios = new[] { Quincho1 }, fechaHoraInicio = F(0, 22), fechaHoraFin = F(0, 26) }, 201,
    j => Txt(j, "estado") == "Pendiente" && Num(j, "montoTotal") == 120000);
await p.Get("RES-03", "RN06", "Las reservas pendientes no ocupan: los dos quinchos siguen libres de 20 a 23",
    $"/api/espacios/disponibles?inicio={F(0, 20)}&fin={F(0, 23)}&tipo=Quincho", 200, j => j.GetArrayLength() == 2);
var reservaFutbol = Id(await p.Post("RES-04", "RN20", "Cancha de fútbol de 18 a 20: no lleva seña, queda confirmada y se cobra por hora",
    "/api/reservas",
    new { idCliente = Juan, idsEspacios = new[] { Futbol }, fechaHoraInicio = F(0, 18), fechaHoraFin = F(0, 20) }, 201,
    j => Txt(j, "estado") == "Confirmada" && Num(j, "montoTotal") == 100000 && Num(j, "seniaRequerida") == 0
         && EsNull(j, "vencePendiente")), "idReserva");
await p.Post("RES-05", "RN01", "Otra reserva de la cancha que se pisa (19 a 21): rechazada, con el conflicto y otra cancha como alternativa",
    "/api/reservas",
    new { idCliente = Maria, idsEspacios = new[] { Futbol }, fechaHoraInicio = F(0, 19), fechaHoraFin = F(0, 21) }, 409,
    j => Regla(j, "RN01")
         && Id(j.GetProperty("datos").GetProperty("conflictos")[0], "idReserva") == reservaFutbol
         && j.GetProperty("datos").GetProperty("alternativas").EnumerateArray().Any(a => Id(a, "idEspacio") == Basquet));
var reservaFutbolMaria = Id(await p.Post("RES-06", "RN07", "Cancha que empieza justo cuando termina la otra (20 a 21), con tarifa de afiliada",
    "/api/reservas",
    new { idCliente = Maria, idsEspacios = new[] { Futbol }, fechaHoraInicio = F(0, 20), fechaHoraFin = F(0, 21) }, 201,
    j => Num(j, "montoTotal") == 40000 && Txt(j, "estado") == "Confirmada"), "idReserva");
await p.Get("RES-07", "RF02", "La cancha de fútbol ya no figura libre de 18 a 21; las otras dos canchas sí",
    $"/api/espacios/disponibles?inicio={F(0, 18)}&fin={F(0, 21)}&tipo=Cancha", 200,
    j => j.GetArrayLength() == 2 && j.EnumerateArray().All(e => Id(e, "idEspacio") != Futbol));
await p.Post("RES-08", "RN03", "Más invitados (300) que la capacidad del quincho (50)", "/api/reservas",
    new { idCliente = Maria, idsEspacios = new[] { Quincho2 }, fechaHoraInicio = F(0, 20), fechaHoraFin = F(0, 23),
          cantidadInvitados = 300 }, 422, j => Regla(j, "RN03"));
await p.Post("RES-09", "RF09", "El fin es anterior al inicio", "/api/reservas",
    new { idCliente = Maria, idsEspacios = new[] { Quincho2 }, fechaHoraInicio = F(0, 23), fechaHoraFin = F(0, 20) }, 400,
    j => Regla(j, "HORARIO"));
await p.Post("RES-10", "C5", "Reserva con fecha pasada", "/api/reservas",
    new { idCliente = Maria, idsEspacios = new[] { Quincho2 }, fechaHoraInicio = "2020-01-01T20:00:00",
          fechaHoraFin = "2020-01-01T23:00:00" }, 400, j => Regla(j, "HORARIO"));
await p.Post("RES-11", "RF09", "El mismo espacio dos veces en la reserva", "/api/reservas",
    new { idCliente = Maria, idsEspacios = new[] { Quincho2, Quincho2 }, fechaHoraInicio = F(0, 20), fechaHoraFin = F(0, 23) }, 400,
    j => Regla(j, "ESPACIO_REPETIDO"));
await p.Post("RES-12", "RF09", "Cliente que no existe", "/api/reservas",
    new { idCliente = 9999, idsEspacios = new[] { Quincho2 }, fechaHoraInicio = F(0, 20), fechaHoraFin = F(0, 23) }, 404);
await p.Post("RES-13", "RF09", "Espacio que no existe", "/api/reservas",
    new { idCliente = Maria, idsEspacios = new[] { 9999 }, fechaHoraInicio = F(0, 20), fechaHoraFin = F(0, 23) }, 404);
await p.Post("RES-14", "RN07", "Cantina y cancha de básquet (21 a 04): la cantina por evento, la cancha por hora, y la seña es la de la cantina",
    "/api/reservas",
    new { idCliente = Maria, idsEspacios = new[] { Cantina, Basquet }, fechaHoraInicio = F(1, 21), fechaHoraFin = F(1, 28),
          ingresoDecoracion = F(1, 11), tipoEvento = "Comunión", cantidadInvitados = 100 }, 201,
    j => Num(j, "montoTotal") == 360000 && Num(j, "seniaRequerida") == 25000 && Txt(j, "estado") == "Pendiente"
         && j.GetProperty("espacios").GetArrayLength() == 2);
await p.Post("RES-15", "RN17", "Ingreso para decorar posterior al inicio del evento", "/api/reservas",
    new { idCliente = Maria, idsEspacios = new[] { Quincho2 }, fechaHoraInicio = F(0, 20), fechaHoraFin = F(0, 23),
          ingresoDecoracion = F(0, 21) }, 400, j => Regla(j, "RN17"));
await p.Post("RES-16", "RF01", "Reservar un espacio dado de baja", "/api/reservas",
    new { idCliente = Juan, idsEspacios = new[] { quincho3 }, fechaHoraInicio = F(0, 20), fechaHoraFin = F(0, 23) }, 422,
    j => Regla(j, "ESPACIO_DESHABILITADO"));
await p.Get("RES-17", "RN17", "El ingreso para decorar ocupa el espacio: el salón no está libre la mañana del evento de los datos iniciales",
    "/api/espacios/disponibles?inicio=2027-03-12T12:00:00&fin=2027-03-12T15:00:00&tipo=Salon", 200,
    j => j.GetArrayLength() == 0);
await p.Get("RES-18", "RF11", "Calendario de ese día: las cuatro reservas, pendientes y confirmadas",
    $"/api/reservas?desde={F(0, 0)}&hasta={F(0, 24)}", 200, j => j.GetArrayLength() == 4);
await p.Get("RES-19", "RF11", "Reservas de un cliente: las dos de Juan", $"/api/reservas?idCliente={Juan}", 200,
    j => j.GetArrayLength() == 2 && j.EnumerateArray().Any(r => Id(r, "idReserva") == reservaJuan));
await p.Get("RES-20", "RF11", "Filtrar por estado: confirmadas, la de los datos iniciales y las dos de la cancha",
    "/api/reservas?estado=Confirmada", 200,
    j => j.GetArrayLength() == 3 && j.EnumerateArray().Any(r => Id(r, "idReserva") == 1));
await p.Put("RES-21", "RF13", "Modificar el horario (19 a 22) y los invitados: no choca consigo misma",
    $"/api/reservas/{reservaJuan}",
    new { fechaHoraInicio = F(0, 19), fechaHoraFin = F(0, 22), tipoEvento = "Cumpleaños", cantidadInvitados = 40 }, 200,
    j => Txt(j, "fechaHoraInicio") == F(0, 19) && Num(j, "cantidadInvitados") == 40 && Num(j, "montoTotal") == 150000);
await p.Put("RES-22", "RN01", "Modificar la cancha a un horario que se pisa con otra reserva confirmada", $"/api/reservas/{reservaFutbol}",
    new { fechaHoraInicio = F(0, 19), fechaHoraFin = F(0, 21) }, 409, j => Regla(j, "RN01"));
await p.Put("RES-23", "RN07", "Alargar la cancha a tres horas (17 a 20): el monto pasa a $150.000", $"/api/reservas/{reservaFutbol}",
    new { fechaHoraInicio = F(0, 17), fechaHoraFin = F(0, 20) }, 200,
    j => Num(j, "montoTotal") == 150000 && Txt(j, "estado") == "Confirmada");
await p.Put("RES-24", "RN03", "Modificar a más invitados que la capacidad", $"/api/reservas/{reservaJuan}",
    new { fechaHoraInicio = F(0, 19), fechaHoraFin = F(0, 22), cantidadInvitados = 80 }, 422, j => Regla(j, "RN03"));
await p.Get("RES-25", "RF12", "Reserva que no existe", "/api/reservas/9999", 404);
await p.Post("RES-26", "RN23", "Cancha por una hora y media: las canchas se reservan por horas enteras", "/api/reservas",
    new { idCliente = Juan, idsEspacios = new[] { Basquet }, fechaHoraInicio = F(4, 18), fechaHoraFin = F(4, 19, 30) }, 422,
    j => Regla(j, "RN23"));
await p.Put("RES-27", "RN23", "Modificar la cancha a una hora y media", $"/api/reservas/{reservaFutbol}",
    new { fechaHoraInicio = F(0, 17), fechaHoraFin = F(0, 18, 30) }, 422, j => Regla(j, "RN23"));
await p.Post("RES-28", "RN24", "Actividad del gremio: evento oficial, sin cliente, sin cargo, sin seña y confirmada", "/api/reservas",
    new { idsEspacios = new[] { Quincho2 }, fechaHoraInicio = F(4, 18), fechaHoraFin = F(4, 22),
          tipoEvento = "Reunión del gremio", eventoOficial = true }, 201,
    j => Txt(j, "estado") == "Confirmada" && j.GetProperty("eventoOficial").GetBoolean() && EsNull(j, "idCliente")
         && Txt(j, "cliente") == "Evento oficial: Reunión del gremio"
         && Num(j, "montoTotal") == 0 && Num(j, "seniaRequerida") == 0 && Num(j, "saldo") == 0);
await p.Post("RES-29", "RN24", "El evento oficial ocupa el quincho como cualquier reserva", "/api/reservas",
    new { idCliente = Juan, idsEspacios = new[] { Quincho2 }, fechaHoraInicio = F(4, 20), fechaHoraFin = F(4, 23) }, 409,
    j => Regla(j, "RN01"));
await p.Post("RES-30", "RN24", "Un evento oficial no va a nombre de un cliente", "/api/reservas",
    new { idCliente = Maria, idsEspacios = new[] { Quincho1 }, fechaHoraInicio = F(5, 18), fechaHoraFin = F(5, 22),
          tipoEvento = "Asamblea", eventoOficial = true }, 422, j => Regla(j, "RN24"));
await p.Post("RES-31", "RN24", "Un evento oficial sin el nombre de la actividad", "/api/reservas",
    new { idsEspacios = new[] { Quincho1 }, fechaHoraInicio = F(5, 18), fechaHoraFin = F(5, 22), eventoOficial = true }, 400,
    j => Regla(j, "RN24"));
await p.Post("RES-32", "RF09", "Reserva sin cliente que no es un evento oficial", "/api/reservas",
    new { idsEspacios = new[] { Quincho1 }, fechaHoraInicio = F(5, 18), fechaHoraFin = F(5, 22) }, 400, j => Regla(j, "CLIENTE"));
await p.Post("RES-33", "C19", "Salón y Quincho 1 en la misma reserva: la seña mínima es la suma de las dos ($70.000)", "/api/reservas",
    new { idCliente = Juan, idsEspacios = new[] { Salon, Quincho1 }, fechaHoraInicio = F(6, 21), fechaHoraFin = F(6, 27),
          tipoEvento = "Casamiento" }, 201,
    j => Txt(j, "estado") == "Pendiente" && Num(j, "montoTotal") == 600000 && Num(j, "seniaRequerida") == 70000);

// ================================================================= PAGOS
p.Titulo("Pagos");
var pagos = $"/api/reservas/{reservaJuan}/pagos";
await p.Post("PAG-01", "C3", "Pago menor a la seña: la reserva sigue pendiente", pagos,
    new { concepto = "Seña (primera parte)", detalles = new[] { new { idTipoPago = Efectivo, monto = 10000 } } }, 201,
    j => Txt(j, "estado") == "Pendiente" && Num(j, "totalPagado") == 10000);
await p.Post("PAG-02", "RN15", "Pago con dos medios que completa la seña: la reserva queda confirmada", pagos,
    new { concepto = "Seña", nroTicket = "0001-00000001",
          detalles = new[] { new { idTipoPago = Efectivo, monto = 40000 }, new { idTipoPago = Transferencia, monto = 25000 } } }, 201,
    j => Txt(j, "estado") == "Confirmada" && Num(j, "totalPagado") == 75000 && Num(j, "saldo") == 75000 && EsNull(j, "vencePendiente"));
await p.Post("PAG-03", "RF16", "Pago mayor al saldo", pagos,
    new { concepto = "Saldo", detalles = new[] { new { idTipoPago = Transferencia, monto = 100000 } } }, 422, j => Regla(j, "SALDO"));
await p.Post("PAG-04", "RF16", "Medio de pago que no existe", pagos,
    new { concepto = "Saldo", detalles = new[] { new { idTipoPago = 99, monto = 1000 } } }, 422, j => Regla(j, "TIPO_PAGO"));
await p.Post("PAG-05", "RF16", "Pago sin detalles", pagos, new { concepto = "Saldo", detalles = Array.Empty<object>() }, 400);
await p.Get("PAG-06", "RF18", "Consultar los pagos: son dos, el segundo tiene dos detalles y cada uno dice quién lo cobró", pagos, 200,
    j => j.GetArrayLength() == 2 && j[1].GetProperty("detalles").GetArrayLength() == 2 && Num(j[1], "total") == 65000
         && j.EnumerateArray().All(pago => Txt(pago, "registradoPor") == "admin"));
await p.Post("PAG-07", "RF16", "Pagar el saldo completo", pagos,
    new { concepto = "Saldo", detalles = new[] { new { idTipoPago = Transferencia, monto = 75000 } } }, 201,
    j => Num(j, "saldo") == 0 && Txt(j, "estado") == "Confirmada");
await p.Post("PAG-08", "RF16", "Pagar cuando ya no queda saldo", pagos,
    new { concepto = "Saldo", detalles = new[] { new { idTipoPago = Efectivo, monto = 1 } } }, 422, j => Regla(j, "SALDO"));
// Dos reservas del Quincho 1 que se pisan: entran las dos porque ninguna tiene seña, y se queda
// con el horario la primera que la deja.
var reservaMaria2 = Id(await p.Post("PAG-09", "RN06", "Sin seña entran dos reservas del Quincho 1 que se pisan: la de María, de 20 a 23...",
    "/api/reservas",
    new { idCliente = Maria, idsEspacios = new[] { Quincho1 }, fechaHoraInicio = F(2, 20), fechaHoraFin = F(2, 23) }, 201,
    j => Txt(j, "estado") == "Pendiente" && Num(j, "seniaRequerida") == 20000), "idReserva");
var reservaJuan2 = Id(await p.Post("PAG-10", "RN06", "...y la de Juan, de 21 a 24", "/api/reservas",
    new { idCliente = Juan, idsEspacios = new[] { Quincho1 }, fechaHoraInicio = F(2, 21), fechaHoraFin = F(2, 24) }, 201,
    j => Txt(j, "estado") == "Pendiente" && Num(j, "seniaRequerida") == 20000), "idReserva");
await p.Post("PAG-11", "RN15", "María elige dejar $60.000 de seña (la mínima del quincho es $20.000): su reserva queda confirmada",
    $"/api/reservas/{reservaMaria2}/pagos",
    new { concepto = "Seña", detalles = new[] { new { idTipoPago = Efectivo, monto = 60000 } } }, 201,
    j => Txt(j, "estado") == "Confirmada");
await p.Post("PAG-12", "RN06", "La seña de Juan llega tarde: el horario ya está confirmado para María", $"/api/reservas/{reservaJuan2}/pagos",
    new { concepto = "Seña", detalles = new[] { new { idTipoPago = Efectivo, monto = 75000 } } }, 409,
    j => Regla(j, "RN01") && Id(j.GetProperty("datos").GetProperty("conflictos")[0], "idReserva") == reservaMaria2);
await p.Get("PAG-13", "RN06", "El pago rechazado no quedó registrado: la reserva de Juan sigue pendiente y sin pagos",
    $"/api/reservas/{reservaJuan2}", 200, j => Txt(j, "estado") == "Pendiente" && Num(j, "totalPagado") == 0);

// ================================================================= CANCELACIÓN
p.Titulo("Cancelación");
await p.Delete("CAN-01", "RN10", "Cancelar una reserva", $"/api/reservas/{reservaFutbolMaria}", 200, j => Txt(j, "estado") == "Cancelada");
await p.Get("CAN-02", "RN10", "La reserva cancelada no se borra", $"/api/reservas/{reservaFutbolMaria}", 200,
    j => Txt(j, "estado") == "Cancelada");
await p.Delete("CAN-03", "RF14", "Cancelar una reserva ya cancelada", $"/api/reservas/{reservaFutbolMaria}", 409, j => Regla(j, "ESTADO"));
await p.Put("CAN-04", "RF13", "Modificar una reserva cancelada", $"/api/reservas/{reservaFutbolMaria}",
    new { fechaHoraInicio = F(0, 20), fechaHoraFin = F(0, 21) }, 409, j => Regla(j, "ESTADO"));
await p.Post("CAN-05", "RF16", "Registrar un pago en una reserva cancelada", $"/api/reservas/{reservaFutbolMaria}/pagos",
    new { concepto = "Pago", detalles = new[] { new { idTipoPago = Efectivo, monto = 1000 } } }, 409, j => Regla(j, "ESTADO"));
var reservaFutbol2 = Id(await p.Post("CAN-06", "RN10", "El horario cancelado quedó libre: se puede volver a reservar la cancha de 20 a 21",
    "/api/reservas",
    new { idCliente = Juan, idsEspacios = new[] { Futbol }, fechaHoraInicio = F(0, 20), fechaHoraFin = F(0, 21) }, 201),
    "idReserva");
await p.Delete("CAN-07", "RN09", "Cancelar una reserva con seña: pierde la seña que dejó y el pago sigue registrado",
    $"/api/reservas/{reservaMaria2}", 200, j => Txt(j, "estado") == "Cancelada" && Num(j, "totalPagado") == 60000);
await p.Post("CAN-08", "RN10", "Con el Quincho 1 libre, ahora sí entra la seña de Juan", $"/api/reservas/{reservaJuan2}/pagos",
    new { concepto = "Seña", detalles = new[] { new { idTipoPago = Efectivo, monto = 75000 } } }, 201,
    j => Txt(j, "estado") == "Confirmada" && Num(j, "totalPagado") == 75000);

// ================================================================= TARIFAS
p.Titulo("Tarifas");
await p.Get("TAR-01", "RF07", "Lista de precios: 14 tarifas", "/api/tarifas", 200, j => j.GetArrayLength() == 14);
await p.Get("TAR-02", "RF07", "Lista de precios para no afiliados", "/api/tarifas?condicion=NoAfiliado", 200,
    j => j.GetArrayLength() == 7);
await p.Get("TAR-03", "S3", "Un espacio tiene dos tarifas, una por condición", $"/api/espacios/{Quincho1}/tarifas", 200,
    j => j.GetArrayLength() == 2);
await p.Put("TAR-04", "RN27", "Cambiar un precio: el nuevo vale desde ahora y queda anotado quién lo cambió",
    $"/api/espacios/{Quincho1}/tarifas/NoAfiliado", new { monto = 180000, motivo = "Aumento de diciembre" }, 200,
    j => Num(j, "monto") == 180000 && Txt(j, "fechaDesde")!.StartsWith(hoy) && EsNull(j, "fechaHasta") && Txt(j, "registradaPor") == "admin");
await p.Get("TAR-05", "RN27", "El precio anterior no se pierde: queda en el historial, valiendo hasta el momento del cambio",
    $"/api/espacios/{Quincho1}/tarifas/historial?condicion=NoAfiliado", 200,
    j => j.GetArrayLength() == 2 && Num(j[0], "monto") == 180000 && EsNull(j[0], "fechaHasta")
         && Num(j[1], "monto") == 150000 && Txt(j[1], "fechaHasta") == Txt(j[0], "fechaDesde"));
await p.Get("TAR-06", "RN21", "La reserva pagada del todo conserva su precio ($150.000)", $"/api/reservas/{reservaJuan}", 200,
    j => Num(j, "montoTotal") == 150000);
await p.Get("TAR-07", "RN21", "La reserva con seña pero con saldo pasa al precio nuevo ($180.000)", $"/api/reservas/{reservaJuan2}", 200,
    j => Num(j, "montoTotal") == 180000 && Num(j, "totalPagado") == 75000 && Num(j, "saldo") == 105000);
await p.Post("TAR-08", "RN07", "Una reserva nueva usa la tarifa nueva ($180.000)", "/api/reservas",
    new { idCliente = Juan, idsEspacios = new[] { Quincho1 }, fechaHoraInicio = F(3, 20), fechaHoraFin = F(3, 23) }, 201,
    j => Num(j, "montoTotal") == 180000);
await p.Put("TAR-09", "RN27", "Cambiar el precio de la cantina para afiliados", $"/api/espacios/{Cantina}/tarifas/Afiliado",
    new { monto = 160000 }, 200, j => Num(j, "monto") == 160000 && Txt(j, "fechaDesde")!.StartsWith(hoy));
await p.Put("TAR-10", "RN27", "Un segundo cambio el mismo día también es un precio nuevo: ninguno se pisa",
    $"/api/espacios/{Cantina}/tarifas/Afiliado", new { monto = 165000 }, 200, j => Num(j, "monto") == 165000);
await p.Get("TAR-11", "RN27", "En el historial de la cantina están los tres precios, cada uno con su desde y su hasta",
    $"/api/espacios/{Cantina}/tarifas/historial?condicion=Afiliado", 200,
    j => j.GetArrayLength() == 3 && Num(j[0], "monto") == 165000 && Num(j[1], "monto") == 160000 && Num(j[2], "monto") == 150000
         && Txt(j[1], "fechaHasta") == Txt(j[0], "fechaDesde") && Txt(j[2], "fechaHasta") == Txt(j[1], "fechaDesde"));
await p.Put("TAR-21", "RN27", "Poner el mismo precio que ya está: no hay nada que cambiar",
    $"/api/espacios/{Cantina}/tarifas/Afiliado", new { monto = 165000 }, 422, j => Regla(j, "SIN_CAMBIOS"));
await p.Get("TAR-22", "RN31", "En la reserva queda el cambio de precio que trajo la tarifa: quién, cuándo, de cuánto a cuánto y por qué",
    $"/api/reservas/{reservaJuan2}/historial", 200,
    j => j.EnumerateArray().Any(h => Txt(h, "accion") == "Modificacion" && Txt(h, "usuario") == "admin"
         && (Txt(h, "motivo") ?? "").Contains("Cambio de tarifa de Quincho 1") && Txt(h, "motivo")!.Contains("Aumento de diciembre")
         && h.GetProperty("cambios").EnumerateArray().Any(c => Txt(c, "campo") == "monto_total"
                && c.GetProperty("antes").GetDecimal() == 150000 && c.GetProperty("despues").GetDecimal() == 180000)));
await p.Put("TAR-12", "RF08", "Tarifa de un espacio que no existe", "/api/espacios/9999/tarifas/Afiliado", new { monto = 1000 }, 404);
await p.Put("TAR-13", "RF08", "Condición que no existe (Jubilado)", $"/api/espacios/{Quincho1}/tarifas/Jubilado", new { monto = 1000 }, 400);
await p.Put("TAR-14", "RF08", "Monto en cero", $"/api/espacios/{Quincho1}/tarifas/Afiliado", new { monto = 0 }, 400);
await p.Delete("TAR-15", "RF08", "Quitar la tarifa de no afiliados de la cancha de pádel", $"/api/espacios/{Padel}/tarifas/NoAfiliado", 204);
await p.Post("TAR-16", "RN07", "Sin tarifa para su condición, el espacio no se puede reservar", "/api/reservas",
    new { idCliente = Juan, idsEspacios = new[] { Padel }, fechaHoraInicio = F(3, 18), fechaHoraFin = F(3, 19) }, 422,
    j => Regla(j, "RN07"));
await p.Delete("TAR-17", "RF08", "Quitar una tarifa que no está", $"/api/espacios/{Padel}/tarifas/NoAfiliado", 404);
await p.Get("TAR-18", "RN27", "La tarifa quitada no se borra: queda en el historial, valiendo hasta el momento en que se quitó",
    $"/api/espacios/{Padel}/tarifas/historial?condicion=NoAfiliado", 200,
    j => j.GetArrayLength() == 1 && Num(j[0], "monto") == 25000 && Txt(j[0], "fechaHasta")!.StartsWith(hoy));
await p.Put("TAR-19", "RF08", "Volver a definir la tarifa quitada", $"/api/espacios/{Padel}/tarifas/NoAfiliado", new { monto = 25000 }, 200,
    j => Num(j, "monto") == 25000 && Txt(j, "fechaDesde")!.StartsWith(hoy));
await p.Get("TAR-20", "RF07", "Tarifas de un espacio que no existe", "/api/espacios/9999/tarifas", 404);

// ================================================================= MEDIOS DE PAGO
p.Titulo("Medios de pago");
await p.Get("MED-01", "RF19", "Listar los medios de pago", "/api/tipos-pago", 200, j => j.GetArrayLength() == 2);
var tarjeta = Id(await p.Post("MED-02", "RF19", "Crear un medio de pago", "/api/tipos-pago", new { nombre = "Tarjeta de débito" }, 201,
    j => j.GetProperty("activo").GetBoolean()), "idTipoPago");
await p.Post("MED-03", "RF19", "Nombre repetido", "/api/tipos-pago", new { nombre = "efectivo" }, 409, j => Regla(j, "DUPLICADO"));
await p.Delete("MED-04", "RF19", "Dar de baja un medio de pago", $"/api/tipos-pago/{tarjeta}", 204);
await p.Get("MED-05", "RF19", "Ya no figura entre los activos", "/api/tipos-pago?soloActivos=true", 200, j => j.GetArrayLength() == 2);
await p.Post("MED-06", "RF16", "Pagar con un medio dado de baja", $"/api/reservas/{reservaFutbol2}/pagos",
    new { concepto = "Pago de la cancha", detalles = new[] { new { idTipoPago = tarjeta, monto = 10000 } } }, 422, j => Regla(j, "TIPO_PAGO"));
await p.Put("MED-07", "RF19", "Volver a activarlo", $"/api/tipos-pago/{tarjeta}", new { nombre = "Tarjeta de débito", activo = true }, 200,
    j => j.GetProperty("activo").GetBoolean());
await p.Post("MED-08", "RF16", "Ahora sí se puede pagar con ese medio", $"/api/reservas/{reservaFutbol2}/pagos",
    new { concepto = "Pago de la cancha", detalles = new[] { new { idTipoPago = tarjeta, monto = 10000 } } }, 201,
    j => Num(j, "totalPagado") == 10000);

// ================================================================= TURNOS FIJOS
p.Titulo("Turnos fijos");
// Juan juega al pádel todas las semanas, de 21 a 22, desde dentro de dos semanas. El sistema reserva
// las semanas que empiezan antes del horizonte: hoy más 52 semanas (SemanasTurnoFijo en appsettings.json).
var primerTurno = dia.AddDays(14).AddHours(21);
var horizonte = DateTime.Today.AddDays(7 * 52);
var semanasEsperadas = Enumerable.Range(0, 60).Count(k => k == 0 || primerTurno.AddDays(7 * k) < horizonte);
string[] dias = { "domingo", "lunes", "martes", "miércoles", "jueves", "viernes", "sábado" };
var turno = Id(await p.Post("TUR-01", "RN22", "Turno fijo de pádel: reserva el mismo día y horario todas las semanas",
    "/api/turnos-fijos",
    new { idCliente = Juan, idEspacio = Padel, primerInicio = F(14, 21), primerFin = F(14, 22) }, 201,
    j => Txt(j, "diaSemana") == dias[(int)primerTurno.DayOfWeek] && Txt(j, "horaInicio") == "21:00"
         && Num(j, "semanasReservadas") == semanasEsperadas && Txt(j, "proximoTurno") == F(14, 21) && EsNull(j, "fechaBaja")
         && Txt(j, "registradoPor") == "admin"),
    "idTurnoFijo");
var semanasTurno = await p.Get("TUR-02", "RN22", "Cada semana es una reserva de cancha: confirmada, sin seña y a $25.000",
    $"/api/reservas?idTurnoFijo={turno}", 200,
    j => j.GetArrayLength() == semanasEsperadas
         && j.EnumerateArray().All(r => Txt(r, "estado") == "Confirmada" && Num(r, "montoTotal") == 25000));
await p.Get("TUR-03", "RN22", "Cuatro semanas después, la cancha de pádel sigue ocupada en ese horario",
    $"/api/espacios/disponibles?inicio={F(42, 21)}&fin={F(42, 22)}&tipo=Cancha", 200,
    j => j.EnumerateArray().All(e => Id(e, "idEspacio") != Padel));
await p.Post("TUR-04", "RN01", "Otra reserva en una semana del turno: rechazada", "/api/reservas",
    new { idCliente = Maria, idsEspacios = new[] { Padel }, fechaHoraInicio = F(28, 21), fechaHoraFin = F(28, 22) }, 409,
    j => Regla(j, "RN01")
         && Id(j.GetProperty("datos").GetProperty("conflictos")[0], "idReserva") == IdDe(semanasTurno, 2, "idReserva"));
await p.Post("TUR-05", "RN22", "Turno fijo en un espacio que no es cancha", "/api/turnos-fijos",
    new { idCliente = Juan, idEspacio = Quincho2, primerInicio = F(15, 21), primerFin = F(15, 22) }, 422, j => Regla(j, "RN22"));
await p.Post("TUR-06", "RN23", "Turno fijo de una hora y media", "/api/turnos-fijos",
    new { idCliente = Juan, idEspacio = Padel, primerInicio = F(15, 21), primerFin = F(15, 22, 30) }, 422, j => Regla(j, "RN23"));
await p.Post("TUR-07", "RN22", "Una de las semanas ya está ocupada: el turno no se crea y dice con qué choca", "/api/turnos-fijos",
    new { idCliente = Juan, idEspacio = Futbol, primerInicio = F(-7, 18), primerFin = F(-7, 19) }, 409,
    j => Regla(j, "RN01")
         && j.GetProperty("datos").GetProperty("conflictos").EnumerateArray().Any(c => Id(c, "idReserva") == reservaFutbol));
var semana0 = IdDe(semanasTurno, 0, "idReserva");
var semana1 = IdDe(semanasTurno, 1, "idReserva");
await p.Delete("TUR-08", "RN22", "Una semana no van: se cancela esa reserva y no pagan nada", $"/api/reservas/{semana0}", 200,
    j => Txt(j, "estado") == "Cancelada" && Num(j, "totalPagado") == 0);
await p.Post("TUR-09", "RN22", "Se paga cada vez que juegan", $"/api/reservas/{semana1}/pagos",
    new { concepto = "Turno fijo", detalles = new[] { new { idTipoPago = Efectivo, monto = 25000 } } }, 201,
    j => Num(j, "saldo") == 0 && Txt(j, "estado") == "Confirmada");
await p.Delete("TUR-10", "RN22", "Dejan de venir: la baja cancela las semanas que vienen, salvo la que ya pagaron",
    $"/api/turnos-fijos/{turno}", 200,
    j => Txt(j, "fechaBaja") == DateTime.Today.ToString("yyyy-MM-dd") && Num(j, "semanasReservadas") == 1
         && Txt(j, "proximoTurno") == F(21, 21));
await p.Get("TUR-11", "RN22", "Después de la baja, la cancha de pádel queda libre en ese horario",
    $"/api/espacios/disponibles?inicio={F(42, 21)}&fin={F(42, 22)}&tipo=Cancha", 200,
    j => j.EnumerateArray().Any(e => Id(e, "idEspacio") == Padel));
await p.Get("TUR-12", "C16", "La semana que ya pagaron sigue confirmada", $"/api/reservas/{semana1}", 200,
    j => Txt(j, "estado") == "Confirmada" && Num(j, "totalPagado") == 25000 && Id(j, "idTurnoFijo") == turno);
await p.Delete("TUR-13", "RF23", "Dar de baja un turno que ya está dado de baja", $"/api/turnos-fijos/{turno}", 409,
    j => Regla(j, "ESTADO"));
await p.Get("TUR-14", "RF23", "Turnos fijos activos: no queda ninguno", "/api/turnos-fijos", 200, j => j.GetArrayLength() == 0);
await p.Get("TUR-15", "RF23", "Con los dados de baja está el de pádel, con su fecha de baja", "/api/turnos-fijos?soloActivos=false", 200,
    j => j.GetArrayLength() == 1 && Id(j[0], "idTurnoFijo") == turno && !EsNull(j[0], "fechaBaja"));
await p.Get("TUR-16", "RF23", "Turno fijo que no existe", "/api/turnos-fijos/9999", 404);

// ================================================================= RESERVAS SIMULTÁNEAS
p.Titulo("Operaciones simultáneas");
// Ocho pedidos al mismo tiempo por la misma cancha y el mismo horario: tiene que entrar uno solo.
// Se repite en cinco días distintos, porque que dos pedidos se crucen justo depende del momento.
const int Tandas = 5, Pedidos = 8;
// Antes se mandan pedidos de lectura a la vez, para que la API ya tenga abiertas varias conexiones
// con la base. Si no, el primer pedido termina antes de que los demás lleguen a conectarse.
await Task.WhenAll(Enumerable.Range(0, Pedidos).Select(_ => http.GetAsync("/api/reservas")));

var tandasBien = 0;
var conteo = new List<string>();
for (var tanda = 0; tanda < Tandas; tanda++)
{
    var pedido = new { idCliente = Juan, idsEspacios = new[] { Futbol }, fechaHoraInicio = F(5 + tanda, 20), fechaHoraFin = F(5 + tanda, 21) };
    var respuestas = await Task.WhenAll(Enumerable.Range(0, Pedidos).Select(_ => http.PostAsJsonAsync("/api/reservas", pedido)));
    var creadas = respuestas.Count(r => (int)r.StatusCode == 201);
    var rechazadas = respuestas.Count(r => (int)r.StatusCode == 409);
    if (creadas == 1 && rechazadas == Pedidos - 1)
        tandasBien++;
    conteo.Add($"{creadas} registradas y {rechazadas} rechazadas");
}
p.Anotar("SIM-01", "RNF01", $"{Tandas} tandas de {Pedidos} reservas simultáneas de la misma cancha: en cada una se registra una sola",
    tandasBien == Tandas, "por tanda: " + string.Join("; ", conteo));
await p.Get("SIM-02", "RNF01", "En el calendario quedó una sola reserva de la cancha por día",
    $"/api/reservas?idEspacio={Futbol}&desde={F(5, 0)}&hasta={F(5 + Tandas, 0)}", 200, j => j.GetArrayLength() == Tandas);

// Lo mismo con los pagos: ocho pagos al mismo tiempo por el total de una reserva. Tiene que
// entrar uno solo; si entraran dos, la reserva quedaría pagada de más.
var reservaBasquet = Id(await p.Post("SIM-03", "RNF01", "Reserva de una cancha para probar los pagos simultáneos", "/api/reservas",
    new { idCliente = Maria, idsEspacios = new[] { Basquet }, fechaHoraInicio = F(12, 20), fechaHoraFin = F(12, 21) }, 201,
    j => Num(j, "montoTotal") == 30000), "idReserva");
var pagoTotal = new { concepto = "Pago total", detalles = new[] { new { idTipoPago = Efectivo, monto = 30000 } } };
var respuestasPago = await Task.WhenAll(Enumerable.Range(0, Pedidos)
    .Select(_ => http.PostAsJsonAsync($"/api/reservas/{reservaBasquet}/pagos", pagoTotal)));
var aceptados = respuestasPago.Count(r => (int)r.StatusCode == 201);
var sinSaldo = respuestasPago.Count(r => (int)r.StatusCode == 422);
p.Anotar("SIM-04", "RNF01", $"{Pedidos} pagos simultáneos por el total de la reserva: se registra uno solo",
    aceptados == 1 && sinSaldo == Pedidos - 1, $"{aceptados} registrados y {sinSaldo} rechazados por falta de saldo");
await p.Get("SIM-05", "RNF01", "La reserva quedó pagada una sola vez", $"/api/reservas/{reservaBasquet}", 200,
    j => Num(j, "totalPagado") == 30000 && Num(j, "saldo") == 0);

// Y con los clientes: ocho altas al mismo tiempo con el mismo DNI. Acá no hay bloqueo: si dos
// pasan juntas la validación del service, a la segunda la frena el UNIQUE de la base.
var mismoCliente = new
{
    dni = "26555444", nombre = "Carla", apellido = "Díaz", telefono = "3815550005",
    domicilio = new { calle = "Lavalle", numero = "88", localidad = "Banda del Río Salí" },
};
var respuestasAlta = await Task.WhenAll(Enumerable.Range(0, Pedidos).Select(_ => http.PostAsJsonAsync("/api/clientes", mismoCliente)));
var altas = respuestasAlta.Count(r => (int)r.StatusCode == 201);
var duplicados = respuestasAlta.Count(r => (int)r.StatusCode == 409);
p.Anotar("SIM-06", "RNF03", $"{Pedidos} altas simultáneas de un cliente con el mismo DNI: se registra una sola",
    altas == 1 && duplicados == Pedidos - 1, $"{altas} registradas y {duplicados} rechazadas por duplicado");

// ================================================================= EMPLEADOS, USUARIOS Y PERFILES
p.Titulo("Empleados, usuarios y perfiles");
await p.Get("USU-01", "RN25", "Listar los usuarios: los dos de los datos iniciales", "/api/usuarios", 200, j => j.GetArrayLength() == 2);
await p.Get("USU-02", "RN19", "Listar los perfiles, con sus permisos y cuántos usuarios los tienen", "/api/perfiles", 200,
    j => j.GetArrayLength() == 2 && Id(j[1], "idPerfil") == PerfilAdministrativo
         && j[1].GetProperty("permisos").GetArrayLength() == 3 && Num(j[1], "usuarios") == 1);
await p.Get("USU-03", "RN19", "Los permisos que se pueden repartir: nueve", "/api/permisos", 200, j => j.GetArrayLength() == 9);
var sofia = new
{
    dni = "36111222", nombre = "Sofía", apellido = "Herrera", telefono = "3815550103", email = "sofia.herrera@ejemplo.com",
    cargo = "Recepcionista", domicilio = new { calle = "Córdoba", numero = "1200", localidad = "San Miguel de Tucumán" },
};
var idSofia = Id(await p.Post("USU-04", "RN25", "Registrar una empleada con su domicilio y su email: todavía no tiene usuario",
    "/api/empleados", sofia, 201,
    j => j.GetProperty("activo").GetBoolean() && EsNull(j, "nombreUsuario") && Txt(j, "fechaAlta")!.StartsWith(hoy)
         && Txt(j, "email") == "sofia.herrera@ejemplo.com" && Txt(j.GetProperty("domicilio"), "localidad") == "San Miguel de Tucumán"),
    "idEmpleado");
await p.Post("USU-05", "RN25", "DNI de empleado repetido", "/api/empleados", sofia, 409, j => Regla(j, "DUPLICADO"));
var usuarioSofia = new { idEmpleado = idSofia, idPerfil = PerfilAdministrativo, nombreUsuario = "sherrera", clave = "Recepcion.2026" };
await p.Post("USU-06", "RN25", "Clave de menos de 8 caracteres", "/api/usuarios", usuarioSofia with { clave = "1234" }, 400);
await p.Post("USU-07", "RN25", "Nombre de usuario que ya existe, aunque cambien las mayúsculas", "/api/usuarios",
    usuarioSofia with { nombreUsuario = "Admin" }, 409, j => Regla(j, "DUPLICADO"));
var idUsuarioSofia = Id(await p.Post("USU-08", "RN25", "Darle un usuario con el perfil Administrativo: la respuesta no incluye la clave",
    "/api/usuarios", usuarioSofia, 201,
    j => Txt(j, "perfil") == "Administrativo" && j.GetProperty("permisos").GetArrayLength() == 3
         && !j.EnumerateObject().Any(campo => campo.Name.Contains("clave", StringComparison.OrdinalIgnoreCase) && campo.Name != "debeCambiarClave")
         && j.GetProperty("debeCambiarClave").GetBoolean()), "idUsuario");
await p.Post("USU-09", "RN25", "Un empleado tiene un solo usuario", "/api/usuarios", usuarioSofia with { nombreUsuario = "sofia.h" }, 409,
    j => Regla(j, "DUPLICADO"));
var tokenSofia = Token(await p.Post("USU-10", "RN29", "La empleada inicia sesión con la clave que le puso el administrador: tiene que cambiarla",
    "/api/auth/login", new { nombreUsuario = "sherrera", clave = "Recepcion.2026" }, 200,
    j => j.GetProperty("usuario").GetProperty("debeCambiarClave").GetBoolean()));
p.Token = tokenSofia;
await p.Get("USU-29", "RN29", "Hasta que la cambie no puede hacer otra cosa: el administrador la conoce", "/api/reservas", 403,
    j => Regla(j, "CAMBIAR_CLAVE"));
await p.Put("USU-30", "RN29", "La cambia por una que sabe solo ella", "/api/auth/clave",
    new { claveActual = "Recepcion.2026", claveNueva = "Sofia.Propia.2026" }, 204);
await p.Get("USU-31", "RN29", "Ahora sí puede usar el sistema, con el mismo token", "/api/auth/yo", 200,
    j => !j.GetProperty("debeCambiarClave").GetBoolean());
var reservaSofia = Id(await p.Post("USU-11", "RN25", "Registra una reserva: queda anotado que la registró ella", "/api/reservas",
    new { idCliente = Maria, idsEspacios = new[] { Quincho2 }, fechaHoraInicio = F(20, 20), fechaHoraFin = F(20, 23) }, 201,
    j => Txt(j, "registradaPor") == "sherrera"), "idReserva");
await p.Put("USU-12", "RN12", "Su perfil no tiene el permiso para cambiar precios", "/api/espacios/1/tarifas/NoAfiliado",
    new { monto = 460000 }, 403, j => Regla(j, "PERMISO"));
p.Token = tokenAdmin;
await p.Put("USU-13", "RN19", "Se le agrega ese permiso al perfil Administrativo", $"/api/perfiles/{PerfilAdministrativo}/permisos",
    new { permisos = new[] { "CLIENTES_GESTIONAR", "RESERVAS_GESTIONAR", "PAGOS_REGISTRAR", "TARIFAS_GESTIONAR" } }, 200,
    j => j.GetProperty("permisos").GetArrayLength() == 4);
p.Token = tokenSofia;
await p.Put("USU-14", "RN19", "Con el mismo token, sin volver a iniciar sesión, ya puede cambiar el precio",
    "/api/espacios/1/tarifas/NoAfiliado", new { monto = 460000 }, 200,
    j => Num(j, "monto") == 460000 && Txt(j, "registradaPor") == "sherrera");
p.Token = tokenAdmin;
await p.Put("USU-15", "RN19", "Nadie le puede quitar a su propio perfil el permiso de gestionar usuarios",
    $"/api/perfiles/{PerfilAdministrador}/permisos", new { permisos = new[] { "CLIENTES_GESTIONAR" } }, 422,
    j => Regla(j, "PROPIO_PERFIL"));
await p.Put("USU-16", "RN19", "Permiso que no existe", $"/api/perfiles/{PerfilAdministrativo}/permisos",
    new { permisos = new[] { "VOLAR" } }, 422, j => Regla(j, "PERMISO"));
await p.Delete("USU-17", "RN26", "Nadie se puede dar de baja a sí mismo", "/api/usuarios/1", 422, j => Regla(j, "PROPIO_USUARIO"));
await p.Delete("USU-18", "RN26", "Dar de baja el usuario de la empleada", $"/api/usuarios/{idUsuarioSofia}", 204);
p.Token = tokenSofia;
await p.Get("USU-19", "RN26", "Su token deja de valer en ese momento, aunque no haya vencido", "/api/reservas", 401,
    j => Regla(j, "SESION"));
p.Token = tokenAdmin;
await p.Post("USU-20", "RN26", "Tampoco puede volver a iniciar sesión", "/api/auth/login",
    new { nombreUsuario = "sherrera", clave = "Recepcion.2026" }, 401, j => Regla(j, "CREDENCIALES"));
await p.Get("USU-21", "RN26", "El usuario no se borra: la reserva que registró sigue diciendo quién fue", $"/api/reservas/{reservaSofia}",
    200, j => Txt(j, "registradaPor") == "sherrera");
await p.Put("USU-22", "RN26", "Volver a dar de alta el usuario", $"/api/usuarios/{idUsuarioSofia}",
    new { idPerfil = PerfilAdministrativo, activo = true }, 200, j => j.GetProperty("activo").GetBoolean());
await p.Delete("USU-23", "RN26", "Dar de baja a la empleada", $"/api/empleados/{idSofia}", 204);
await p.Get("USU-24", "RN26", "Con la empleada, su usuario también quedó dado de baja", $"/api/usuarios/{idUsuarioSofia}", 200,
    j => !j.GetProperty("activo").GetBoolean());
await p.Put("USU-25", "RN26", "Con la empleada dada de baja, su usuario no se puede activar", $"/api/usuarios/{idUsuarioSofia}",
    new { idPerfil = PerfilAdministrativo, activo = true }, 422, j => Regla(j, "RN26"));
p.Token = tokenAdministrativo;
await p.Put("USU-26", "RN25", "Cambiar la propia clave, con la clave actual equivocada", "/api/auth/clave",
    new { claveActual = "no-es-esta", claveNueva = "Atep.2026.nueva" }, 422, j => Regla(j, "CLAVE_ACTUAL"));
await p.Put("USU-27", "RN25", "Cambiar la propia clave", "/api/auth/clave",
    new { claveActual = ClaveAdministrativo, claveNueva = "Atep.2026.nueva" }, 204);
p.Token = tokenAdmin;
await p.Post("USU-28", "RN25", "Con la clave nueva, el administrativo vuelve a entrar", "/api/auth/login",
    new { nombreUsuario = "administrativo", clave = "Atep.2026.nueva" }, 200, j => Token(j) is { Length: > 0 });

// ================================================================= VALIDACIONES (cátedra, 01/12/2026)
p.Titulo("Validación de números y caracteres");
// Un cliente válido, para cambiarle un solo dato en cada caso.
object ClienteCon(string dni = "27111222", string nombre = "Luis", string apellido = "Sosa", string telefono = "3815550010",
    string? email = null, string numero = "10", string? codigoPostal = null) => new
{
    dni, nombre, apellido, telefono, email,
    domicilio = new { calle = "Maipú", numero, localidad = "Yerba Buena", codigoPostal },
};
await p.Post("VAL-01", "RNF09", "Teléfono con letras: el teléfono lleva solo números", "/api/clientes",
    ClienteCon(telefono: "381-555-abcd"), 400, j => CampoDice(j, "telefono", "solo números"));
await p.Post("VAL-02", "RNF09", "Teléfono con guiones o espacios: también se rechaza", "/api/clientes",
    ClienteCon(telefono: "381 555-0010"), 400, j => Campo(j, "telefono"));
await p.Post("VAL-03", "RNF09", "DNI con una letra", "/api/clientes", ClienteCon(dni: "2711122A"), 400, j => CampoDice(j, "dni", "solo números"));
await p.Post("VAL-04", "RNF09", "Nombre con números", "/api/clientes", ClienteCon(nombre: "Luis2"), 400,
    j => CampoDice(j, "nombre", "solo letras"));
await p.Post("VAL-05", "RNF09", "Apellido con símbolos", "/api/clientes", ClienteCon(apellido: "Sosa#"), 400, j => Campo(j, "apellido"));
await p.Post("VAL-06", "RNF09", "Email sin arroba", "/api/clientes", ClienteCon(email: "luis.sosa.ejemplo.com"), 400, j => Campo(j, "email"));
await p.Post("VAL-07", "RNF09", "Número de puerta con letras (cuatrocientos)", "/api/clientes", ClienteCon(numero: "cuatrocientos"), 400,
    j => Campo(j, "domicilio.numero"));
await p.Post("VAL-08", "RNF09", "Código postal con letras de más", "/api/clientes", ClienteCon(codigoPostal: "40AB"), 400,
    j => Campo(j, "domicilio.codigoPostal"));
await p.Post("VAL-09", "RNF09", "Con tildes, apóstrofo y espacios de más: se acepta y se guarda prolijo", "/api/clientes",
    ClienteCon(nombre: "  María   José ", apellido: "D’Angelo", numero: "s/n", codigoPostal: "t4000abc"), 201,
    j => Txt(j, "nombre") == "María José" && Txt(j, "apellido") == "D'Angelo"
         && Txt(j.GetProperty("domicilio"), "numero") == "S/N" && Txt(j.GetProperty("domicilio"), "codigoPostal") == "T4000ABC");
await p.Post("VAL-10", "RNF09", "Cantidad de invitados escrita con letras: tiene que ser un número", "/api/reservas",
    new { idCliente = Juan, idsEspacios = new[] { Quincho2 }, fechaHoraInicio = F(9, 20), fechaHoraFin = F(9, 23), cantidadInvitados = "cuarenta" },
    400, j => CampoDice(j, "cantidadInvitados", "número"));
await p.Post("VAL-11", "RNF09", "Un monto con letras en un pago", $"/api/reservas/{reservaJuan2}/pagos",
    new { concepto = "Saldo", detalles = new[] { new { idTipoPago = Efectivo, monto = "mil" } } }, 400,
    j => CampoDice(j, "detalles[0].monto", "número"));
await p.Post("VAL-12", "RNF09", "Un monto con tres decimales", $"/api/reservas/{reservaJuan2}/pagos",
    new { concepto = "Saldo", detalles = new[] { new { idTipoPago = Efectivo, monto = 1000.555m } } }, 400,
    j => Campo(j, "detalles[0].monto"));
await p.Post("VAL-13", "RNF09", "Número de ticket con letras", $"/api/reservas/{reservaJuan2}/pagos",
    new { concepto = "Saldo", nroTicket = "A-12", detalles = new[] { new { idTipoPago = Efectivo, monto = 1000 } } }, 400,
    j => Campo(j, "nroTicket"));
await p.Post("VAL-14", "RNF09", "Capacidad de un espacio escrita con letras", "/api/espacios",
    new { nombre = "Quincho 5", tipo = "Quincho", capacidad = "veinte", seniaMinima = 15000 }, 400, j => CampoDice(j, "capacidad", "número"));
await p.Post("VAL-15", "RNF09", "Teléfono de un empleado con letras", "/api/empleados",
    new { dni = "37111222", nombre = "Tomás", apellido = "Torres", telefono = "tres ocho uno", cargo = "Mantenimiento",
          domicilio = new { calle = "Jujuy", numero = "50", localidad = "Tafí Viejo" } }, 400, j => Campo(j, "telefono"));

// ================================================================= ARMADO Y DECORACIÓN (cátedra, 01/12/2026)
p.Titulo("Armado del salón y decoración");
var reservaArmado = Id(await p.Post("ARM-01", "RN28", "Reserva con el armado elegido de las listas (12 mesas de 10 sillas) y decoración desde la mañana",
    "/api/reservas",
    new { idCliente = Maria, idsEspacios = new[] { Salon }, fechaHoraInicio = F(10, 21), fechaHoraFin = F(10, 28),
          tipoEvento = "Cumpleaños", cantidadInvitados = 120, cantidadMesas = 12, sillasPorMesa = 10,
          detalleArmado = "Tablón para el pernil", llevaDecoracion = true, ingresoDecoracion = F(10, 11) }, 201,
    j => Num(j, "cantidadMesas") == 12 && Num(j, "sillasPorMesa") == 10 && j.GetProperty("llevaDecoracion").GetBoolean()
         && Txt(j, "ingresoDecoracion") == F(10, 11) && Txt(j, "detalleArmado") == "Tablón para el pernil"), "idReserva");
await p.Post("ARM-02", "RN28", "Trece sillas por mesa: cada mesa lleva como mucho 12", "/api/reservas",
    new { idCliente = Maria, idsEspacios = new[] { Quincho2 }, fechaHoraInicio = F(10, 20), fechaHoraFin = F(10, 23),
          cantidadMesas = 4, sillasPorMesa = 13 }, 400, j => CampoDice(j, "sillasPorMesa", "12"));
await p.Post("ARM-03", "RN28", "Las mesas sin decir cuántas sillas llevan", "/api/reservas",
    new { idCliente = Maria, idsEspacios = new[] { Quincho2 }, fechaHoraInicio = F(10, 20), fechaHoraFin = F(10, 23), cantidadMesas = 4 }, 400,
    j => Regla(j, "RN28"));
await p.Post("ARM-04", "C20", "Más de 50 mesas", "/api/reservas",
    new { idCliente = Maria, idsEspacios = new[] { Salon }, fechaHoraInicio = F(11, 21), fechaHoraFin = F(11, 27),
          cantidadMesas = 51, sillasPorMesa = 4 }, 400, j => Campo(j, "cantidadMesas"));
await p.Post("ARM-05", "RN17", "Dice que ingresan a decorar, pero sin decir cuándo", "/api/reservas",
    new { idCliente = Maria, idsEspacios = new[] { Quincho2 }, fechaHoraInicio = F(10, 20), fechaHoraFin = F(10, 23), llevaDecoracion = true }, 400,
    j => Regla(j, "RN17"));
await p.Post("ARM-06", "RN17", "Una hora para decorar, pero dice que no decoran", "/api/reservas",
    new { idCliente = Maria, idsEspacios = new[] { Quincho2 }, fechaHoraInicio = F(10, 20), fechaHoraFin = F(10, 23),
          llevaDecoracion = false, ingresoDecoracion = F(10, 15) }, 400, j => Regla(j, "RN17"));
await p.Put("ARM-07", "RN17", "Modificar: ya no decoran y cambian el armado a 15 mesas de 8", $"/api/reservas/{reservaArmado}",
    new { fechaHoraInicio = F(10, 21), fechaHoraFin = F(10, 28), tipoEvento = "Cumpleaños", cantidadInvitados = 120,
          cantidadMesas = 15, sillasPorMesa = 8, llevaDecoracion = false }, 200,
    j => !j.GetProperty("llevaDecoracion").GetBoolean() && EsNull(j, "ingresoDecoracion") && Num(j, "cantidadMesas") == 15);

// ================================================================= HISTORIAL DE CAMBIOS (cátedra, 01/12/2026)
p.Titulo("Historial de cambios");
await p.Get("HIS-01", "RN31", "La reserva de los datos iniciales: su alta, su espacio, el pago con sus dos medios y la confirmación",
    "/api/reservas/1/historial", 200,
    j => j.GetArrayLength() == 6 && Txt(j[0], "accion") == "Alta" && Txt(j[0], "tabla") == "reserva" && Txt(j[0], "usuario") == "administrativo"
         && Txt(j[5], "motivo") == "Pago registrado: Seña");
await p.Get("HIS-02", "RN31", "Una reserva nueva: el alta, cada modificación y cada pago, con quién los hizo",
    $"/api/reservas/{reservaJuan}/historial", 200,
    j => Txt(j[0], "accion") == "Alta" && Txt(j[0], "usuario") == "admin"
         && j.EnumerateArray().Count(h => Txt(h, "tabla") == "pago") == 3
         && j.EnumerateArray().Any(h => Txt(h, "accion") == "Modificacion"
                && h.GetProperty("cambios").EnumerateArray().Any(c => Txt(c, "campo") == "cantidad_invitados")));
await p.Get("HIS-03", "RN31", "El armado que cambió queda con el valor de antes y el de después",
    $"/api/reservas/{reservaArmado}/historial", 200,
    j => j.EnumerateArray().Any(h => Txt(h, "accion") == "Modificacion" && h.GetProperty("cambios").EnumerateArray()
         .Any(c => Txt(c, "campo") == "cantidad_mesas" && c.GetProperty("antes").GetInt32() == 12 && c.GetProperty("despues").GetInt32() == 15)));
await p.Delete("HIS-04", "RN31", "Cancelar con un motivo: queda en el historial quién la canceló y por qué",
    $"/api/reservas/{reservaArmado}?motivo=Se%20mudaron%20a%20otra%20provincia", 200, j => Txt(j, "estado") == "Cancelada");
await p.Get("HIS-05", "RN31", "La cancelación figura con el usuario, el estado de antes y el motivo", $"/api/reservas/{reservaArmado}/historial", 200,
    j => j.EnumerateArray().Last() is var h && Txt(h, "usuario") == "admin" && Txt(h, "motivo") == "Se mudaron a otra provincia"
         && h.GetProperty("cambios").EnumerateArray().Any(c => Txt(c, "campo") == "estado" && Txt(c, "despues") == "Cancelada"));
await p.Get("HIS-06", "RN31", "El historial de un cliente: el alta y los cambios de sus datos y de su domicilio", $"/api/clientes/{idAna}/historial", 200,
    j => Txt(j[0], "accion") == "Alta" && j.EnumerateArray().Any(h => h.GetProperty("cambios").EnumerateArray()
         .Any(c => Txt(c, "campo") == "telefono" && Txt(c, "antes") == "3815550003" && Txt(c, "despues") == "3815559999")));
await p.Get("HIS-07", "RN31", "La búsqueda en todo el sistema: los cambios de precio, con quién los hizo", "/api/historial?tabla=tarifa", 200,
    j => j.GetArrayLength() >= 8 && j.EnumerateArray().All(h => Txt(h, "tabla") == "tarifa")
         && j.EnumerateArray().Any(h => Txt(h, "usuario") == "sherrera"));
p.Token = tokenAdministrativo;
await p.Get("HIS-08", "RN31", "La búsqueda en todo el sistema pide el permiso HISTORIAL_CONSULTAR", "/api/historial", 403, j => Regla(j, "PERMISO"));
await p.Get("HIS-09", "RN31", "El historial de una reserva lo ve cualquiera que haya iniciado sesión", "/api/reservas/1/historial", 200,
    j => j.GetArrayLength() == 6);
p.Token = tokenAdmin;
await p.Delete("HIS-10", "RN31", "No hay forma de borrar el historial desde la API (y la base tampoco lo deja)", "/api/historial", 405);

// ================================================================= QUE NO LE ENCUENTREN LA VUELTA (cátedra, 01/12/2026)
p.Titulo("Controles contra el uso indebido");
p.Token = tokenAdministrativo;
await p.Post("FRA-01", "RN33", "El administrativo no puede anotar un evento oficial, que no se cobra", "/api/reservas",
    new { idsEspacios = new[] { Quincho2 }, fechaHoraInicio = F(16, 18), fechaHoraFin = F(16, 22), tipoEvento = "Fiesta", eventoOficial = true },
    403, j => Regla(j, "PERMISO") && Txt(j, "detail")!.Contains("EVENTOS_OFICIALES"));
p.Token = tokenAdmin;
await p.Post("FRA-02", "RN32", "Un ticket ya usado no se puede usar en otro pago", $"/api/reservas/{reservaFutbol2}/pagos",
    new { concepto = "Pago de la cancha", nroTicket = "0001-00000001", detalles = new[] { new { idTipoPago = Efectivo, monto = 1000 } } }, 409,
    j => Regla(j, "RN32"));
await p.Delete("FRA-03", "RN32", "No hay forma de borrar un pago desde la API (y la base tampoco lo deja)", $"/api/reservas/{reservaJuan}/pagos", 405);
// RN34: una hora de cancha pagada que después se estira a tres. Sin el control, se jugarían tres horas pagando una.
var reservaUnaHora = Id(await p.Post("FRA-04", "RN34", "Una hora de cancha de básquet para Juan ($40.000)", "/api/reservas",
    new { idCliente = Juan, idsEspacios = new[] { Basquet }, fechaHoraInicio = F(15, 10), fechaHoraFin = F(15, 11) }, 201,
    j => Num(j, "montoTotal") == 40000), "idReserva");
await p.Post("FRA-05", "RN34", "La paga entera", $"/api/reservas/{reservaUnaHora}/pagos",
    new { concepto = "Pago total", detalles = new[] { new { idTipoPago = Efectivo, monto = 40000 } } }, 201, j => Num(j, "saldo") == 0);
await p.Put("FRA-06", "RN34", "Pagada del todo, la pasan a tres horas: las dos de más se cobran y aparece el saldo",
    $"/api/reservas/{reservaUnaHora}", new { fechaHoraInicio = F(15, 10), fechaHoraFin = F(15, 13) }, 200,
    j => Num(j, "montoTotal") == 120000 && Num(j, "saldo") == 80000);
await p.Put("FRA-07", "RN21", "Si la vuelven a una hora, el precio no baja de lo pagado (no se devuelve: C10)",
    $"/api/reservas/{reservaUnaHora}", new { fechaHoraInicio = F(15, 10), fechaHoraFin = F(15, 11) }, 200,
    j => Num(j, "montoTotal") == 40000 && Num(j, "saldo") == 0);
// RN35: una reserva que ya empezó no se pasa a otra fecha. Se reserva una cancha que empieza en unos segundos.
var enUnRato = DateTime.Now.AddSeconds(4);
var yaEmpezo = Id(await p.Post("FRA-08", "RN35", "Una cancha que empieza en unos segundos", "/api/reservas",
    new { idCliente = Juan, idsEspacios = new[] { Basquet }, fechaHoraInicio = enUnRato.ToString("yyyy-MM-ddTHH:mm:ss"),
          fechaHoraFin = enUnRato.AddHours(1).ToString("yyyy-MM-ddTHH:mm:ss") }, 201), "idReserva");
await Task.Delay(TimeSpan.FromSeconds(5));
await p.Put("FRA-09", "RN35", "Ya empezó: no se puede pasar a otra fecha (si no, se usaría dos veces lo que se pagó una)",
    $"/api/reservas/{yaEmpezo}", new { fechaHoraInicio = F(17, 10), fechaHoraFin = F(17, 11) }, 409, j => Regla(j, "RN35"));

// ================================================================= RECUPERAR LA CLAVE Y BLOQUEO (cátedra, 01/12/2026)
p.Titulo("Recuperación de la clave y bloqueo");
var idTomas = Id(await p.Post("REC-01", "RN29", "Un empleado nuevo, con email", "/api/empleados",
    new { dni = "37111222", nombre = "Tomás", apellido = "Torres", telefono = "3815550104", email = "tomas.torres@ejemplo.com",
          cargo = "Mantenimiento", domicilio = new { calle = "Jujuy", numero = "50", localidad = "Tafí Viejo" } }, 201), "idEmpleado");
await p.Post("REC-02", "RN29", "Con un usuario y una clave inicial", "/api/usuarios",
    new { idEmpleado = idTomas, idPerfil = PerfilAdministrativo, nombreUsuario = "ttorres", clave = "Inicial.2026" }, 201);
p.Token = null;
var sinUsuario = await p.Post("REC-03", "RN29", "Pedir un código para un usuario que no existe: la misma respuesta que si existiera",
    "/api/auth/recuperar", new { nombreUsuario = "nadie" }, 202);
var correosAntes = Correos(carpetaDeCorreos).Count;
await p.Post("REC-04", "RN29", "Pedir un código para ttorres: la misma respuesta, y el código le llega por email",
    "/api/auth/recuperar", new { nombreUsuario = "ttorres" }, 202, j => Txt(j, "mensaje") == Txt(sinUsuario, "mensaje"));
var correo = Correos(carpetaDeCorreos).Skip(correosAntes).LastOrDefault();
var codigo = correo is null ? null : System.Text.RegularExpressions.Regex.Match(File.ReadAllText(correo), @"código es: (\d{6})").Groups[1].Value;
p.Anotar("REC-05", "RN29", "El correo es para el email del empleado y trae un código de 6 números",
    correo is not null && File.ReadAllText(correo).Contains("tomas.torres@ejemplo.com") && codigo is { Length: 6 },
    correo is null ? $"No apareció un correo nuevo en {Path.GetFullPath(carpetaDeCorreos)}. ¿La API tiene un servidor de correo configurado?"
                   : File.ReadAllText(correo));
var otroCodigo = codigo == "000000" ? "111111" : "000000";
await p.Post("REC-06", "RN29", "Con un código equivocado no se cambia la clave", "/api/auth/recuperar/confirmar",
    new { nombreUsuario = "ttorres", codigo = otroCodigo, claveNueva = "Recuperada.2026" }, 422, j => Regla(j, "CODIGO"));
await p.Post("REC-07", "RN29", "Con el código bien, pone una clave nueva", "/api/auth/recuperar/confirmar",
    new { nombreUsuario = "ttorres", codigo = codigo ?? "", claveNueva = "Recuperada.2026" }, 204);
await p.Post("REC-08", "RN29", "El mismo código no sirve dos veces", "/api/auth/recuperar/confirmar",
    new { nombreUsuario = "ttorres", codigo = codigo ?? "", claveNueva = "Otra.Clave.2026" }, 422, j => Regla(j, "CODIGO"));
await p.Post("REC-09", "RN29", "Entra con la clave nueva, que sabe solo él: no le pide cambiarla", "/api/auth/login",
    new { nombreUsuario = "ttorres", clave = "Recuperada.2026" }, 200, j => !j.GetProperty("usuario").GetProperty("debeCambiarClave").GetBoolean());
// Dos pedidos seguidos, en el mismo segundo (un doble clic): los dos responden lo mismo, y solo vale el último
// código. Antes, el segundo chocaba con ck_recuperacion_vence y respondía otra cosa, lo que además dejaba
// saber que el usuario existe.
var correosAntesDelDoble = Correos(carpetaDeCorreos).Count;
await p.Post("REC-10", "RN29", "Pedir un código para admin", "/api/auth/recuperar", new { nombreUsuario = "admin" }, 202);
await p.Post("REC-11", "RN29", "Pedir otro enseguida: la misma respuesta, no un error", "/api/auth/recuperar",
    new { nombreUsuario = "admin" }, 202, j => Txt(j, "mensaje") == Txt(sinUsuario, "mensaje"));
var codigosAdmin = Correos(carpetaDeCorreos).Skip(correosAntesDelDoble)
    .Select(c => System.Text.RegularExpressions.Regex.Match(File.ReadAllText(c), @"código es: (\d{6})").Groups[1].Value).ToList();
var primerCodigo = codigosAdmin.FirstOrDefault() ?? "";
if (codigosAdmin.Count == 2 && codigosAdmin[0] == codigosAdmin[1]) primerCodigo = primerCodigo == "000000" ? "111111" : "000000";
await p.Post("REC-12", "RN29", "El primer código quedó anulado por el segundo", "/api/auth/recuperar/confirmar",
    new { nombreUsuario = "admin", codigo = primerCodigo, claveNueva = "Otra.Clave.2026" }, 422, j => Regla(j, "CODIGO"));
for (var intento = 1; intento <= 4; intento++)
    await p.Post($"BLO-0{intento}", "RN30", $"Clave incorrecta, intento {intento} de 5", "/api/auth/login",
        new { nombreUsuario = "ttorres", clave = $"mal-{intento}" }, 401, j => Regla(j, "CREDENCIALES"));
await p.Post("BLO-05", "RN30", "Quinta clave incorrecta seguida: el usuario queda bloqueado", "/api/auth/login",
    new { nombreUsuario = "ttorres", clave = "mal-5" }, 401, j => Regla(j, "CREDENCIALES") && Txt(j, "detail")!.Contains("bloqueado"));
await p.Post("BLO-06", "RN30", "Bloqueado, ni siquiera entra con la clave correcta", "/api/auth/login",
    new { nombreUsuario = "ttorres", clave = "Recuperada.2026" }, 401, j => Regla(j, "BLOQUEADO"));
p.Token = tokenAdmin;
await p.Get("BLO-07", "RN31", "El bloqueo queda en el historial, como algo que hizo el sistema", "/api/historial?tabla=usuario&soloSistema=true", 200,
    j => j.EnumerateArray().Any(h => Txt(h, "usuario") == "Sistema" && Txt(h, "motivo")!.Contains("ttorres")
         && Txt(h, "motivo")!.Contains("bloqueado")));
var idUsuarioTomas = (await http.GetFromJsonAsync<JsonElement>("/api/usuarios")).EnumerateArray()
    .Where(u => Txt(u, "nombreUsuario") == "ttorres").Select(u => Id(u, "idUsuario")).FirstOrDefault();
await p.Put("BLO-08", "RN29", "El administrador le pone una clave temporal: se levanta el bloqueo", $"/api/usuarios/{idUsuarioTomas}/clave",
    new { claveNueva = "Temporal.2026" }, 204);
p.Token = null;
await p.Post("BLO-09", "RN29", "Entra con la clave temporal, pero el sistema le pide cambiarla", "/api/auth/login",
    new { nombreUsuario = "ttorres", clave = "Temporal.2026" }, 200, j => j.GetProperty("usuario").GetProperty("debeCambiarClave").GetBoolean());
p.Token = tokenAdmin;
await p.Put("BLO-10", "RN29", "Nadie se blanquea la clave a sí mismo: la propia se cambia sabiendo la actual", "/api/usuarios/1/clave",
    new { claveNueva = "Otra.Clave.2026" }, 422, j => Regla(j, "PROPIO_USUARIO"));

return p.Resumen();

// Los correos de prueba que dejó la API, del más viejo al más nuevo.
static List<string> Correos(string carpeta) =>
    Directory.Exists(carpeta) ? Directory.GetFiles(carpeta, "*.txt").OrderBy(f => f, StringComparer.Ordinal).ToList() : new List<string>();

// ---------------------------------------------------------------- ayudas para leer el JSON
static bool Regla(JsonElement j, string codigo) =>
    j.ValueKind == JsonValueKind.Object && j.TryGetProperty("regla", out var regla) && regla.GetString() == codigo;
static int Id(JsonElement j, string campo) =>
    j.ValueKind == JsonValueKind.Object && j.TryGetProperty(campo, out var valor) ? valor.GetInt32() : 0;
static int IdDe(JsonElement lista, int posicion, string campo) =>
    lista.ValueKind == JsonValueKind.Array && lista.GetArrayLength() > posicion ? Id(lista[posicion], campo) : 0;
static decimal Num(JsonElement j, string campo) => j.GetProperty(campo).GetDecimal();
static string? Txt(JsonElement j, string campo) => j.GetProperty(campo).GetString();
static bool EsNull(JsonElement j, string campo) => j.GetProperty(campo).ValueKind == JsonValueKind.Null;
// Un error de datos (400) que marca ese campo, con su mensaje.
static bool Campo(JsonElement j, string campo) =>
    Regla(j, "DATOS") && j.GetProperty("errors").TryGetProperty(campo, out var mensajes) && mensajes.GetArrayLength() > 0;
static bool CampoDice(JsonElement j, string campo, string texto) =>
    Campo(j, campo) && j.GetProperty("errors").GetProperty(campo).EnumerateArray().Any(m => m.GetString()!.Contains(texto));
static string? Token(JsonElement j) =>
    j.ValueKind == JsonValueKind.Object && j.TryGetProperty("token", out var token) ? token.GetString() : null;

/// <summary>Manda cada pedido, compara el resultado con lo esperado y lleva la cuenta.</summary>
sealed class Probador
{
    private readonly HttpClient _http;
    private int _aprobados;
    private int _fallados;

    public Probador(HttpClient http) => _http = http;

    /// <summary>El token que se manda en los casos que siguen (RN25). Con null, se mandan sin sesión.</summary>
    public string? Token { get; set; }

    public void Titulo(string texto) => Console.WriteLine($"\n== {texto}");

    public Task<JsonElement> Get(string id, string origen, string descripcion, string ruta, int esperado,
        Func<JsonElement, bool>? verificar = null) => Caso(id, origen, descripcion, HttpMethod.Get, ruta, null, esperado, verificar);

    public Task<JsonElement> Post(string id, string origen, string descripcion, string ruta, object cuerpo, int esperado,
        Func<JsonElement, bool>? verificar = null) => Caso(id, origen, descripcion, HttpMethod.Post, ruta, cuerpo, esperado, verificar);

    public Task<JsonElement> Put(string id, string origen, string descripcion, string ruta, object cuerpo, int esperado,
        Func<JsonElement, bool>? verificar = null) => Caso(id, origen, descripcion, HttpMethod.Put, ruta, cuerpo, esperado, verificar);

    public Task<JsonElement> Delete(string id, string origen, string descripcion, string ruta, int esperado,
        Func<JsonElement, bool>? verificar = null) => Caso(id, origen, descripcion, HttpMethod.Delete, ruta, null, esperado, verificar);

    /// <summary>
    /// Un caso de prueba: aprueba si el código HTTP es el esperado y, cuando se pasa «verificar»,
    /// si además el JSON de la respuesta cumple esa condición. Devuelve el JSON para poder usar
    /// sus datos (por ejemplo, el id recién creado) en los casos siguientes.
    /// </summary>
    private async Task<JsonElement> Caso(string id, string origen, string descripcion, HttpMethod metodo, string ruta,
        object? cuerpo, int esperado, Func<JsonElement, bool>? verificar)
    {
        using var pedido = new HttpRequestMessage(metodo, ruta);
        if (cuerpo is not null)
            pedido.Content = JsonContent.Create(cuerpo);
        if (Token is not null)
            pedido.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Token);

        using var respuesta = await _http.SendAsync(pedido);
        var texto = await respuesta.Content.ReadAsStringAsync();
        var codigo = (int)respuesta.StatusCode;

        JsonElement json = default;
        try
        {
            if (texto.Length > 0)
                json = JsonDocument.Parse(texto).RootElement.Clone();
        }
        catch (JsonException)
        {
            // La respuesta no era JSON: json queda vacío y la verificación va a fallar sola.
        }

        var detalle = $"{metodo} {ruta} → {codigo}";
        var cumple = codigo == esperado;
        if (!cumple)
        {
            detalle += $" (se esperaba {esperado})";
        }
        else if (verificar is not null)
        {
            try
            {
                cumple = verificar(json);
            }
            catch (Exception)
            {
                cumple = false;   // faltaba un campo o tenía otro tipo
            }

            if (!cumple)
                detalle += ", pero el contenido no es el esperado";
        }

        if (!cumple && texto.Length > 0)
            detalle += $"\n         {(texto.Length > 400 ? texto[..400] + "…" : texto)}";

        Anotar(id, origen, $"{descripcion} → {esperado}", cumple, detalle);
        return json;
    }

    /// <summary>Escribe el renglón del caso. El detalle solo se muestra cuando falla.</summary>
    public void Anotar(string id, string origen, string descripcion, bool cumple, string detalle)
    {
        if (cumple)
            _aprobados++;
        else
            _fallados++;

        Console.WriteLine($"{(cumple ? "OK   " : "FALLA")}  {id,-7} {origen,-6} {descripcion}");
        if (!cumple)
            Console.WriteLine($"         {detalle}");
    }

    public int Resumen()
    {
        Console.WriteLine();
        Console.WriteLine(_fallados == 0
            ? $"Resultado: {_aprobados} de {_aprobados} casos aprobados."
            : $"Resultado: {_aprobados} aprobados y {_fallados} con fallas.");
        return _fallados == 0 ? 0 : 1;
    }
}
