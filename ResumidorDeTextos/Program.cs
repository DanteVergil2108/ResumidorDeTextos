using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;

class Program
{
   
    const int TamanoMaximoParte = 1800;

    static async Task Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;

        var config = new ConfigurationBuilder()
            .SetBasePath(Directory.GetCurrentDirectory())
            .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
            .Build();

        string baseUrl = config["Ollama:BaseUrl"]
            ?? "http://localhost:11434";

        string model = config["Ollama:Model"]
            ?? "llama3.2:latest";

        bool continuar = true;

        while (continuar)
        {
            Console.Clear();
            MostrarEncabezado(model);

            string? textoDocumento = ObtenerDocumento();

            if (string.IsNullOrWhiteSpace(textoDocumento))
            {
                MostrarError("No se proporcionó un documento válido.");
                continuar = PreguntarSiDeseaContinuar();
                continue;
            }

            string? operacion = SeleccionarOperacion();

            if (string.IsNullOrWhiteSpace(operacion))
            {
                MostrarError("La opción seleccionada no es válida.");
                continuar = PreguntarSiDeseaContinuar();
                continue;
            }

            int cantidadPalabras = ContarPalabras(textoDocumento);
            List<string> partes = DividirDocumento(
                textoDocumento,
                TamanoMaximoParte
            );

            Console.WriteLine();
            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine("INFORMACIÓN DEL DOCUMENTO");
            Console.ResetColor();

            Console.WriteLine($"Caracteres: {textoDocumento.Length}");
            Console.WriteLine($"Palabras: {cantidadPalabras}");
            Console.WriteLine($"Partes para procesar: {partes.Count}");
            Console.WriteLine();

            if (partes.Count > 1)
            {
                Console.WriteLine(
                    $"El documento se dividirá en {partes.Count} partes para facilitar su procesamiento."
                );

                Console.WriteLine();
            }

            Stopwatch cronometro = Stopwatch.StartNew();

            List<string> resultadosParciales = new List<string>();
            bool ocurrioError = false;

            for (int i = 0; i < partes.Count; i++)
            {
                MostrarProgreso(i + 1, partes.Count);

                string promptParte = ConstruirPrompt(
                    operacion,
                    partes[i]
                );

                string resultadoParte = await EnviarPromptAOllama(
                    baseUrl,
                    model,
                    promptParte
                );

                if (resultadoParte.StartsWith("[ERROR]"))
                {
                    MostrarError(
                        resultadoParte.Replace("[ERROR]", "").Trim()
                    );

                    ocurrioError = true;
                    break;
                }

                resultadosParciales.Add(resultadoParte);
            }

            if (ocurrioError || resultadosParciales.Count == 0)
            {
                cronometro.Stop();
                continuar = PreguntarSiDeseaContinuar();
                continue;
            }

            string resultadoFinal;

            if (resultadosParciales.Count == 1)
            {
                resultadoFinal = resultadosParciales[0];
            }
            else
            {
                Console.WriteLine();
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine(
                    "Integrando los resultados de todas las partes..."
                );
                Console.ResetColor();
                Console.WriteLine();

                string promptFinal = ConstruirPromptFinal(
                    operacion,
                    resultadosParciales
                );

                resultadoFinal = await EnviarPromptAOllama(
                    baseUrl,
                    model,
                    promptFinal
                );

                if (resultadoFinal.StartsWith("[ERROR]"))
                {
                    cronometro.Stop();

                    MostrarError(
                        resultadoFinal.Replace("[ERROR]", "").Trim()
                    );

                    continuar = PreguntarSiDeseaContinuar();
                    continue;
                }
            }

            cronometro.Stop();

            MostrarResultado(resultadoFinal);

            MostrarInforme(
                model,
                textoDocumento.Length,
                cantidadPalabras,
                partes.Count,
                cronometro.Elapsed
            );

            continuar = PreguntarSiDeseaContinuar();
        }

        Console.Clear();
        Console.WriteLine("Programa finalizado.");
    }

    static void MostrarEncabezado(string model)
    {
        Console.ForegroundColor = ConsoleColor.Cyan;

        Console.WriteLine(
            "=================================================================="
        );

        Console.WriteLine(
            " ASISTENTE INTELIGENTE PARA GESTIÓN DE DOCUMENTOS ACADÉMICOS"
        );

        Console.WriteLine(
            "=================================================================="
        );

        Console.ResetColor();

        Console.WriteLine("Universidad: UFHEC");
        Console.WriteLine($"Modelo utilizado: {model}");
        Console.WriteLine("Procesamiento local mediante Ollama");
        Console.WriteLine("Técnica aplicada: Role Prompting");

        Console.WriteLine(
            "=================================================================="
        );

        Console.WriteLine();
    }

    static string? ObtenerDocumento()
    {
        Console.WriteLine("¿Cómo desea proporcionar el documento?");
        Console.WriteLine("1. Escribir o pegar el contenido");
        Console.WriteLine("2. Cargar un archivo TXT");
        Console.WriteLine("3. Salir");
        Console.Write("Seleccione una opción: ");

        string? opcionEntrada = Console.ReadLine();

        return opcionEntrada switch
        {
            "1" => LeerDocumentoDesdeConsola(),
            "2" => LeerDocumentoDesdeArchivo(),
            "3" => null,
            _ => null
        };
    }

    static string LeerDocumentoDesdeConsola()
    {
        Console.WriteLine();
        Console.WriteLine("Escriba o pegue el contenido del documento.");
        Console.WriteLine(
            "Puede incluir varios párrafos y líneas en blanco."
        );

        Console.WriteLine(
            "Cuando termine, escriba FIN en una línea independiente."
        );

        Console.WriteLine();

        StringBuilder documento = new StringBuilder();

        while (true)
        {
            string? linea = Console.ReadLine();

            if (linea != null &&
                linea.Trim().Equals(
                    "FIN",
                    StringComparison.OrdinalIgnoreCase
                ))
            {
                break;
            }

            documento.AppendLine(linea ?? string.Empty);
        }

        return documento.ToString().Trim();
    }

    static string LeerDocumentoDesdeArchivo()
    {
        Console.WriteLine();
        Console.Write("Ingrese la ruta completa del archivo TXT: ");

        string? ruta = Console.ReadLine();

        if (string.IsNullOrWhiteSpace(ruta))
        {
            MostrarError("No se indicó ninguna ruta.");
            return string.Empty;
        }

       
        ruta = ruta.Trim().Trim('"');

        if (!File.Exists(ruta))
        {
            MostrarError("No se encontró el archivo indicado.");
            return string.Empty;
        }

        try
        {
            return File.ReadAllText(ruta, Encoding.UTF8).Trim();
        }
        catch (Exception ex)
        {
            MostrarError(
                $"No se pudo leer el archivo: {ex.Message}"
            );

            return string.Empty;
        }
    }

    static string? SeleccionarOperacion()
    {
        Console.WriteLine();
        Console.ForegroundColor = ConsoleColor.Cyan;
        Console.WriteLine("OPERACIONES DISPONIBLES");
        Console.ResetColor();

        Console.WriteLine("1. Generar resumen");
        Console.WriteLine("2. Explicar el contenido");
        Console.WriteLine("3. Extraer ideas principales");
        Console.WriteLine("4. Generar preguntas de estudio");
        Console.Write("Seleccione una opción: ");

        string? opcion = Console.ReadLine();

        return opcion is "1" or "2" or "3" or "4"
            ? opcion
            : null;
    }

    static int ContarPalabras(string texto)
    {
        char[] separadores =
        {
            ' ',
            '\t',
            '\r',
            '\n'
        };

        return texto
            .Split(
                separadores,
                StringSplitOptions.RemoveEmptyEntries
            )
            .Length;
    }

    static string ConstruirPrompt(
        string operacion,
        string texto
    )
    {
        return operacion switch
        {
            "1" => ConstruirPromptResumen(texto),
            "2" => ConstruirPromptExplicacion(texto),
            "3" => ConstruirPromptIdeasPrincipales(texto),
            "4" => ConstruirPromptPreguntas(texto),
            _ => string.Empty
        };
    }

    static string ConstruirPromptResumen(string texto)
    {
        return $"""
        Actúa como un profesor universitario experto en análisis de documentos académicos.

        Resume el siguiente contenido de manera clara, breve y precisa.
        Conserva las ideas principales y evita agregar información que no aparezca en el texto.

        Documento:
        {texto}
        """;
    }

    static string ConstruirPromptExplicacion(string texto)
    {
        return $"""
        Actúa como un profesor universitario experto en explicar documentos académicos.

        Explica el siguiente contenido utilizando un lenguaje sencillo y fácil de comprender.
        Si aparecen términos técnicos, acláralos brevemente.
        No agregues información que no esté relacionada con el documento.

        Documento:
        {texto}
        """;
    }

    static string ConstruirPromptIdeasPrincipales(string texto)
    {
        return $"""
        Actúa como un profesor universitario experto en análisis de documentos.

        Identifica las ideas principales del siguiente contenido.
        Preséntalas de forma clara y ordenada en una lista.
        Evita incluir detalles secundarios o información inventada.

        Documento:
        {texto}
        """;
    }

    static string ConstruirPromptPreguntas(string texto)
    {
        return $"""
        Actúa como un docente universitario.

        Lee el siguiente contenido y genera cinco preguntas de estudio que permitan comprobar su comprensión.
        Las preguntas deben basarse únicamente en la información proporcionada.

        Documento:
        {texto}
        """;
    }



    static List<string> DividirDocumento(
    string texto,
    int tamanoMaximo
)
    {
        List<string> partes = new List<string>();
        StringBuilder parteActual = new StringBuilder();

        string textoNormalizado = texto
            .Replace("\r\n", "\n")
            .Replace('\r', '\n');

        string[] parrafos = textoNormalizado.Split(
            "\n\n",
            StringSplitOptions.RemoveEmptyEntries
        );

        foreach (string parrafoOriginal in parrafos)
        {
            string parrafo = parrafoOriginal.Trim();

            if (string.IsNullOrWhiteSpace(parrafo))
            {
                continue;
            }

           
            if (parteActual.Length + parrafo.Length + 2 <= tamanoMaximo)
            {
                if (parteActual.Length > 0)
                {
                    parteActual.AppendLine();
                    parteActual.AppendLine();
                }

                parteActual.Append(parrafo);
                continue;
            }

           
            if (parteActual.Length > 0)
            {
                partes.Add(parteActual.ToString().Trim());
                parteActual.Clear();
            }

           
            if (parrafo.Length > tamanoMaximo)
            {
                List<string> fragmentos = DividirParrafoLargo(
                    parrafo,
                    tamanoMaximo
                );

                partes.AddRange(fragmentos);
            }
            else
            {
                parteActual.Append(parrafo);
            }
        }

        if (parteActual.Length > 0)
        {
            partes.Add(parteActual.ToString().Trim());
        }

     
        if (partes.Count == 0 && !string.IsNullOrWhiteSpace(texto))
        {
            partes.Add(texto.Trim());
        }

        return partes;
    }

    static List<string> DividirParrafoLargo(
        string parrafo,
        int tamanoMaximo
    )
    {
        List<string> fragmentos = new List<string>();
        StringBuilder fragmentoActual = new StringBuilder();

        string[] palabras = parrafo.Split(
            new[] { ' ', '\t', '\n' },
            StringSplitOptions.RemoveEmptyEntries
        );

        foreach (string palabra in palabras)
        {
            int espacioNecesario = fragmentoActual.Length > 0 ? 1 : 0;

            if (
                fragmentoActual.Length +
                espacioNecesario +
                palabra.Length >
                tamanoMaximo
            )
            {
                if (fragmentoActual.Length > 0)
                {
                    fragmentos.Add(
                        fragmentoActual.ToString().Trim()
                    );

                    fragmentoActual.Clear();
                }
            }

            if (fragmentoActual.Length > 0)
            {
                fragmentoActual.Append(' ');
            }

            fragmentoActual.Append(palabra);
        }

        if (fragmentoActual.Length > 0)
        {
            fragmentos.Add(
                fragmentoActual.ToString().Trim()
            );
        }

        return fragmentos;
    }

    static string ConstruirPromptFinal(
        string operacion,
        List<string> resultadosParciales
    )
    {
        string contenidoParcial = string.Join(
            "\n\n---\n\n",
            resultadosParciales
        );

        return operacion switch
        {
            "1" => $"""
            Actúa como un profesor universitario experto en análisis de documentos académicos.

            Los siguientes textos son resúmenes parciales de un mismo documento.

            Unifica la información en un solo resumen claro, coherente y breve.
            Elimina repeticiones, conserva las ideas principales y no agregues información nueva. 

            Resúmenes parciales:
            {contenidoParcial}
            """,

            "2" => $"""
            Actúa como un profesor universitario experto en explicar documentos académicos.

            Las siguientes explicaciones corresponden a distintas partes de un mismo documento.

            Intégralas en una sola explicación clara, ordenada y fácil de comprender.
            Elimina repeticiones y conserva los puntos importantes.

            Explicaciones parciales:
            {contenidoParcial}
            """,

            "3" => $"""
            Actúa como un profesor universitario experto en análisis documental.

            Las siguientes listas contienen ideas principales extraídas de distintas partes de un mismo documento.

            Combínalas en una sola lista organizada.
            Elimina las ideas repetidas y conserva únicamente los puntos más importantes.

            Ideas parciales:
            {contenidoParcial}
            """,

            "4" => $"""
            Actúa como un docente universitario.

            Las siguientes preguntas fueron generadas a partir de distintas partes de un mismo documento.

            Selecciona y presenta cinco preguntas de estudio que representen el contenido general.
            Evita preguntas repetidas y no incluyas las respuestas.

            Preguntas parciales:
            {contenidoParcial}
            """,

            _ => contenidoParcial
        };
    }

    static void MostrarProgreso(
        int parteActual,
        int totalPartes
    )
    {
        int porcentaje = (int)Math.Round(
            (double)parteActual / totalPartes * 100
        );

        Console.ForegroundColor = ConsoleColor.Yellow;

        Console.WriteLine(
            "--------------------------------------------------"
        );

        Console.WriteLine(
            $"Procesando parte {parteActual} de {totalPartes}"
        );

        Console.WriteLine($"Progreso estimado: {porcentaje}%");

        Console.WriteLine(
            "--------------------------------------------------"
        );

        Console.ResetColor();
    }

    static async Task<string> EnviarPromptAOllama(
        string baseUrl,
        string model,
        string prompt
    )
    {
        try
        {
            using HttpClient httpClient = new HttpClient
            {
                Timeout = TimeSpan.FromMinutes(15)
            };

            var solicitud = new
            {
                model,
                prompt,
                stream = false,
                options = new
                {
                    num_predict = 180,
                    temperature = 0.3
                }
            };

            string json = JsonSerializer.Serialize(solicitud);

            using StringContent contenido = new StringContent(
                json,
                Encoding.UTF8,
                "application/json"
            );

            using HttpResponseMessage respuestaHttp =
                await httpClient.PostAsync(
                    $"{baseUrl.TrimEnd('/')}/api/generate",
                    contenido
                );

            string contenidoRespuesta =
                await respuestaHttp.Content.ReadAsStringAsync();

            if (!respuestaHttp.IsSuccessStatusCode)
            {
                return
                    $"[ERROR] Ollama respondió con el código " +
                    $"{(int)respuestaHttp.StatusCode} " +
                    $"({respuestaHttp.StatusCode}).";
            }

            using JsonDocument documentoJson =
                JsonDocument.Parse(contenidoRespuesta);

            if (
                documentoJson.RootElement.TryGetProperty(
                    "response",
                    out JsonElement elementoRespuesta
                )
            )
            {
                string? textoGenerado =
                    elementoRespuesta.GetString();

                if (!string.IsNullOrWhiteSpace(textoGenerado))
                {
                    return textoGenerado.Trim();
                }
            }

            return "[ERROR] Ollama no devolvió una respuesta válida.";
        }
        catch (TaskCanceledException)
        {
            return
                "[ERROR] La solicitud superó el tiempo máximo de " +
                "espera de 15 minutos. Pruebe con un documento más " +
                "corto o cierre otros programas antes de intentarlo.";
        }
        catch (HttpRequestException ex)
        {
            return
                "[ERROR] No fue posible establecer comunicación " +
                $"con Ollama. Detalle: {ex.Message}";
        }
        catch (JsonException)
        {
            return
                "[ERROR] La respuesta recibida de Ollama no tenía " +
                "el formato esperado.";
        }
        catch (Exception ex)
        {
            return
                $"[ERROR] Ocurrió un problema durante el " +
                $"procesamiento: {ex.Message}";
        }
    }

    static void MostrarResultado(string resultado)
    {
        Console.WriteLine();

        Console.ForegroundColor = ConsoleColor.Green;

        Console.WriteLine(
            "=================================================="
        );

        Console.WriteLine("RESULTADO DEL ANÁLISIS");

        Console.WriteLine(
            "=================================================="
        );

        Console.ResetColor();

        Console.WriteLine(resultado);
        Console.WriteLine();
    }

    static void MostrarInforme(
        string model,
        int cantidadCaracteres,
        int cantidadPalabras,
        int cantidadPartes,
        TimeSpan tiempo
    )
    {
        Console.ForegroundColor = ConsoleColor.Cyan;

        Console.WriteLine(
            "=================================================="
        );

        Console.WriteLine("INFORME DEL PROCESAMIENTO");

        Console.WriteLine(
            "=================================================="
        );

        Console.ResetColor();

        Console.WriteLine($"Modelo utilizado: {model}");
        Console.WriteLine(
            $"Cantidad de caracteres: {cantidadCaracteres}"
        );

        Console.WriteLine(
            $"Cantidad de palabras: {cantidadPalabras}"
        );

        Console.WriteLine(
            $"Partes procesadas: {cantidadPartes}"
        );

        Console.WriteLine(
            $"Tiempo empleado: {FormatearTiempo(tiempo)}"
        );

        Console.WriteLine("Técnica utilizada: Role Prompting");
        Console.WriteLine(
            "Estado: Procesamiento completado correctamente"
        );

        Console.WriteLine(
            "=================================================="
        );
    }

    static string FormatearTiempo(TimeSpan tiempo)
    {
        if (tiempo.TotalMinutes >= 1)
        {
            return
                $"{(int)tiempo.TotalMinutes} minuto(s) y " +
                $"{tiempo.Seconds} segundo(s)";
        }

        return $"{tiempo.TotalSeconds:F1} segundo(s)";
    }

    static void MostrarError(string mensaje)
    {
        Console.WriteLine();
        Console.ForegroundColor = ConsoleColor.Red;
        Console.WriteLine($"Error: {mensaje}");
        Console.ResetColor();
        Console.WriteLine();
    }

    static bool PreguntarSiDeseaContinuar()
    {
        Console.WriteLine();
        Console.WriteLine("¿Desea analizar otro documento?");
        Console.WriteLine("1. Sí");
        Console.WriteLine("2. No");
        Console.Write("Seleccione una opción: ");

        string? opcion = Console.ReadLine();

        return opcion == "1";
    }
}