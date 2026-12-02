# TP N.º 5 – Mejora del ciclo y automatización

## Proyecto: Sistema de Reservas del Complejo ATEP

**Materia:** Metodología de Sistemas II  
**Institución:** UTN – Facultad Regional Tucumán

## 1. Automatización del ciclo de desarrollo

Se implementó un pipeline de integración continua (CI) mediante GitHub Actions, ubicado en `.github/workflows/ci.yml`.

El pipeline realiza automáticamente las siguientes tareas:

- Descarga del repositorio.
- Instalación de .NET 10.
- Configuración de MySQL.
- Creación de la estructura de la base de datos.
- Carga de datos iniciales.
- Restauración de dependencias.
- Compilación de la API.
- Compilación de las pruebas.
- Inicio de la API.
- Ejecución de las pruebas automáticas.

El pipeline se ejecuta ante cambios enviados a las ramas configuradas.

## 2. Métrica técnica inicial

Se seleccionó como métrica técnica la cantidad de líneas físicas del método CrearAsync, incluyendo comentarios y líneas vacías.

Archivo: `src/AtepReservas.Api/Services/ReservaService.cs`.

El método original tenía 92 líneas y concentraba diferentes responsabilidades relacionadas con la creación de reservas.

## 3. Refactorización aplicada

Se identificó el code smell Long Method (método largo).

Se aplicó la técnica Extract Method (extracción de métodos), distribuyendo la lógica en métodos auxiliares con responsabilidades específicas.

El objetivo fue mejorar la legibilidad y facilitar el mantenimiento del código, conservando las reglas de negocio existentes.

No se modificaron los requisitos funcionales del sistema ni la interfaz pública del método.

## 4. Medición posterior y verificación

| Métrica | Antes | Después |
|---|---:|---:|
| Líneas físicas de CrearAsync | 92 | 27 |
| Estado del pipeline | Exitoso | Exitoso |

La longitud del método principal se redujo en 65 líneas, lo que representa una disminución del 70,65 %.

Esta reducción corresponde al método principal, no al archivo completo, ya que parte de la lógica se trasladó a métodos auxiliares.

### Resultado de las pruebas automáticas

- Casos ejecutados: 169.
- Casos aprobados: 169.
- Casos fallidos: 0.
- Porcentaje de aprobación: 100 %.

Las pruebas de integración respaldan la conservación del comportamiento evaluado después de la refactorización.

## 5. Deuda técnica

Se propone registrar como deuda técnica la actualización de las versiones de las acciones utilizadas por el pipeline.

GitHub Actions informó una advertencia relacionada con la obsolescencia de Node.js 20 en las acciones checkout y setup-dotnet.

Se propone postergar esta actualización porque el pipeline actualmente funciona correctamente y las pruebas se ejecutan sin fallas.

La deuda deberá resolverse antes de que las versiones utilizadas dejen de ser compatibles, verificando nuevamente la compilación y las pruebas automáticas.

## 6. Uso de inteligencia artificial

Se utilizó ChatGPT como herramienta de asistencia durante la configuración del pipeline y la refactorización.

- Problema: método extenso con múltiples responsabilidades.
- Propuesta de IA: extraer métodos auxiliares y automatizar las pruebas mediante GitHub Actions.
- Análisis: revisión de la estructura y las dependencias del proyecto.
- Verificación: compilación y ejecución de las pruebas existentes.
- Corrección: no se detectaron cambios de comportamiento en los casos ejecutados que requirieran corrección.
- Justificación: la mejora facilita la lectura y el mantenimiento del método principal.

La propuesta generada por IA fue sometida a verificación mediante pruebas automáticas.

## 7. Evidencias

- [Repositorio del proyecto](https://github.com/mazaevalen-star/Sistema-de-Reservas-de-Eventos-y-Canchas-)
- [Ejecuciones de GitHub Actions](https://github.com/mazaevalen-star/Sistema-de-Reservas-de-Eventos-y-Canchas-/actions)
- [Historial de refactorización](https://github.com/mazaevalen-star/Sistema-de-Reservas-de-Eventos-y-Canchas-/commits/tp5-automatizacion/src/AtepReservas.Api/Services/ReservaService.cs)
- [Código refactorizado](../../src/AtepReservas.Api/Services/ReservaService.cs)
- [Configuración del pipeline](../../.github/workflows/ci.yml)

Rama de trabajo: `tp5-automatizacion`.

## 8. Conclusión

La implementación de integración continua permite verificar automáticamente los cambios incorporados al proyecto.

La refactorización mejoró la organización interna del código y redujo la longitud del método principal. La ejecución exitosa de los 169 casos de prueba respalda la conservación del comportamiento evaluado del sistema.
