using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;

class Program
{
    static async Task Main(string[] args)
    {
        // Cargar configuración desde appsettings.json
        var config = new ConfigurationBuilder()
            .SetBasePath(Directory.GetCurrentDirectory())
            .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
            .Build();

        string baseUrl = config["Ollama:BaseUrl"] ?? "http://localhost:11434";
        string model = config["Ollama:Model"] ?? "llama3.2:latest";

        Console.OutputEncoding = Encoding.UTF8;

        Console.WriteLine("==========================================");
        Console.WriteLine("         RESUMIDOR DE TEXTOS");
        Console.WriteLine("==========================================");
        Console.WriteLine();

        Console.WriteLine("Escribe el texto que deseas resumir:");
        string? textoUsuario = Console.ReadLine();

        if (string.IsNullOrWhiteSpace(textoUsuario))
        {
            Console.WriteLine("No se ingresó ningún texto.");
            return;
        }

        Console.WriteLine();
        Console.WriteLine("Seleccione la técnica de prompting:");
        Console.WriteLine("1. Zero-shot");
        Console.WriteLine("2. Few-shot");
        Console.WriteLine("3. Chain-of-Thought");
        Console.WriteLine("4. Role Prompting");
        Console.Write("Opción: ");

        string? opcion = Console.ReadLine();

        string prompt = opcion switch
        {
            "1" => ConstruirPromptZeroShot(textoUsuario),
            "2" => ConstruirPromptFewShot(textoUsuario),
            "3" => ConstruirPromptChainOfThought(textoUsuario),
            "4" => ConstruirPromptRolePrompting(textoUsuario),
            _ => ""
        };

        if (string.IsNullOrWhiteSpace(prompt))
        {
            Console.WriteLine("Opción no válida.");
            return;
        }

        Console.WriteLine();
        Console.WriteLine("Generando resumen...");
        Console.WriteLine();

        string respuesta = await EnviarPromptAOllama(baseUrl, model, prompt);

        Console.WriteLine("===== RESULTADO =====");
        Console.WriteLine(respuesta);
        Console.WriteLine();
        Console.WriteLine("Presiona una tecla para salir...");
        Console.ReadKey();
    }

    static string ConstruirPromptZeroShot(string texto)
    {
        return $"""
        Resume el siguiente texto en un párrafo breve, claro y fácil de entender:

        {texto}
        """;
    }

    static string ConstruirPromptFewShot(string texto)
    {
        return $"""
        Tu tarea es resumir textos de forma breve y clara.

        Ejemplo 1:
        Texto: La lectura fortalece la comprensión y mejora el vocabulario de los estudiantes.
        Resumen: La lectura ayuda a mejorar la comprensión y ampliar el vocabulario.

        Ejemplo 2:
        Texto: El reciclaje contribuye a reducir la contaminación y promueve el cuidado del medio ambiente.
        Resumen: El reciclaje disminuye la contaminación y favorece el cuidado del medio ambiente.

        Ahora resume el siguiente texto en un solo párrafo:

        {texto}
        """;
    }

    static string ConstruirPromptChainOfThought(string texto)
    {
        return $"""
        Analiza el siguiente texto paso a paso:
        1. Identifica la idea principal.
        2. Identifica las ideas secundarias.
        3. Con base en eso, redacta un resumen final breve en un solo párrafo.

        Texto:
        {texto}

        Devuelve solamente el resumen final.
        """;
    }

    static string ConstruirPromptRolePrompting(string texto)
    {
        return $"""
        Actúa como un profesor universitario que resume textos de manera clara, formal y precisa.
        Tu tarea es leer el siguiente texto y redactar un resumen breve en un solo párrafo.

        Texto:
        {texto}
        """;
    }

    static async Task<string> EnviarPromptAOllama(string baseUrl, string model, string prompt)
    {
        try
        {
            using var httpClient = new HttpClient();
            httpClient.Timeout = TimeSpan.FromMinutes(5);

            var requestBody = new
            {
                model = model,
                prompt = prompt,
                stream = false,
                options = new
                {
                    num_predict = 80,
                    temperature = 0.3
                }
            };

            var json = JsonSerializer.Serialize(requestBody);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            var response = await httpClient.PostAsync($"{baseUrl}/api/generate", content);

            if (!response.IsSuccessStatusCode)
            {
                return $"Error al conectar con Ollama: {response.StatusCode}";
            }

            var responseContent = await response.Content.ReadAsStringAsync();

            using JsonDocument doc = JsonDocument.Parse(responseContent);

            if (doc.RootElement.TryGetProperty("response", out JsonElement responseElement))
            {
                return responseElement.GetString() ?? "No se recibió respuesta.";
            }

            return "No se pudo interpretar la respuesta de Ollama.";
        }
        catch (TaskCanceledException)
        {
            return "La solicitud tardó demasiado y se canceló. Intenta nuevamente con un texto más corto.";
        }
        catch (Exception ex)
        {
            return $"Ocurrió un error al comunicarse con Ollama: {ex.Message}";
        }
    }
}