# X-TUDENT · alcance completo

Proyecto ASP.NET Core MVC (.NET 10) con C#, Entity Framework Core, Identity y SQLite. Conserva la interfaz de la última versión HTML/CSS; los formularios y el estudio básico funcionan con JavaScript deshabilitado. Con JavaScript, las flashcards cambian sin recargar la página.

## Ejecutar en Visual Studio

1. Descomprime el ZIP y abre `XTudent.sln` con Visual Studio que tenga instalado el SDK de **.NET 10** y desarrollo web ASP.NET.
2. Ejecuta el proyecto, o desde terminal en la carpeta `X-TUDENT` usa `dotnet run --project XTudent.csproj`.
3. Abre `http://localhost:5167` (perfil de lanzamiento incluido). Crea una cuenta y entra.

**Importante:** se conserva `App_Data/xtudent.db` con las cuentas, mazos y flashcards que venían en el proyecto compartido. La aplicación guarda allí los datos y actualiza automáticamente las columnas necesarias para la repetición espaciada sin borrar el progreso anterior. Conserva ese archivo cuando vuelvas a actualizar el proyecto; si ya tienes otra base de datos más reciente en tu equipo, conserva la tuya en lugar de reemplazarla.

## In Scope

- **Cuentas e inicio de sesión**: ASP.NET Core Identity, contraseñas con hash, bloqueo tras intentos fallidos, cookies HttpOnly, protección CSRF; cada usuario ve y cambia únicamente sus datos.
- **Mazos y flashcards**: crear, editar, eliminar; agrupar por materia y mazo; opción de mover flashcards entre mazos propios.
- **Planificación por fecha límite**: reparte las flashcards nuevas en días anteriores a la fecha objetivo y programa los repasos según el rendimiento de cada flashcard. El calendario futuro es una proyección que supone respuestas "Bien" y se ajusta al autoevaluarte.
- **Repaso espaciado**: clic en toda la flashcard o Espacio para voltearla. Después de revelar la respuesta puedes elegir `Otra vez`, `Difícil`, `Bien` o `Fácil`. Cada evaluación actualiza el intervalo y el factor de facilidad de esa flashcard, y se guarda en SQLite. `Otra vez` la programa para mañana y la devuelve una sola vez al final de la sesión actual para intentar recordarla de nuevo; si vuelve a marcarse `Otra vez`, ya no se repite otra vez en esa sesión; `Difícil` aumenta poco el intervalo; `Bien` utiliza su factor de facilidad; `Fácil` aplica un intervalo más largo. Si no hay tareas pendientes o eliges **Práctica libre**, puedes recorrer todas las flashcards con flechas o botones sin afectar el progreso.
- **Formato**: Markdown para negrita, listas y bloques de código. Fórmulas matemáticas con `$...$` o `$$...$$`, renderizadas como MathML en el servidor. La interfaz responde al tamaño de pantalla.
- **CSV**: importar o exportar pares de columnas `pregunta,respuesta` con encabezado, comillas CSV y codificación UTF-8. Máximo por importación: 500 flashcards / 512 KB. La validación rechaza el archivo entero si encuentra filas inválidas.

## Prueba manual breve

1. Registra una cuenta y crea un mazo con fecha límite en cuatro días.
2. Crea dos flashcards y revisa su plan. Guarda una con `**negrita**`, otra con fórmula `$\frac{1}{2}$` o un bloque de código con triple acento grave.
3. Entra al repaso del día, voltea una flashcard y prueba las cuatro evaluaciones: `Otra vez`, `Difícil`, `Bien` y `Fácil`. Comprueba cómo cada una programa un intervalo distinto y cómo el plan se actualiza.
4. Revisa Progreso y el plan por día. Exporta CSV; reimpórtalo en otro mazo.
5. Sal y crea otra cuenta: no podrá abrir o editar los mazos de la primera.

La zona horaria predeterminada es `America/Chihuahua`. El funcionamiento depende del SDK .NET 10 y de la restauración de paquetes NuGet. Está preparado para pruebas locales; no se incluye infraestructura de publicación pública.

## Controles de estudio

- **Espacio**: voltear la flashcard. También puedes hacer clic directamente sobre ella.
- **← / →**: navegar en práctica libre (sin evaluar ni guardar resultados).
- **1 / 2 / 3 / 4**: en repaso programado y tras revelar la respuesta, elegir respectivamente «Otra vez», «Difícil», «Bien» o «Fácil».
- En el panel, **Estudiar hoy** abre directamente el primer mazo con tareas pendientes; si estás al día, el botón muestra el plan de repaso.
- Las filas de hoy se destacan en el plan por día. Los días posteriores son una **proyección** que depende de las respuestas futuras.
- Si JavaScript está desactivado, puedes voltear las flashcards y evaluarlas mediante el formulario tradicional; la navegación vuelve a cargar la página.
