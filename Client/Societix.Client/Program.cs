using System.Diagnostics;
using System.Net.Http.Json;

namespace Societix.Client
{
    public record Society(int SocietyId, string Name, string Category, string Description, DateTime CreatedDate);

    public class Program
    {
        public static async Task Main(string[] args)
        {
            // Address of the server (our API). Change the port if yours is different.
            string baseUrl = args.Length > 0 ? args[0] : "https://localhost:7125";

            // The API uses a local development certificate, so we accept it.
            // Only do this for local testing, never in a real system.
            var handler = new HttpClientHandler
            {
                ServerCertificateCustomValidationCallback =
                    HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
            };

            using var client = new HttpClient(handler)
            {
                BaseAddress = new Uri(baseUrl),
                Timeout = TimeSpan.FromSeconds(10)
            };

            Console.WriteLine($"Societix client talking to {baseUrl}\n");

            // Part 1: ask for the list and use the data
            try
            {
                var societies = await client.GetFromJsonAsync<List<Society>>("/api/societies");
                Console.WriteLine($"Received {societies!.Count} societies:");
                foreach (var s in societies)
                    Console.WriteLine($"  {s.SocietyId}. {s.Name} ({s.Category})");
            }
            catch (HttpRequestException ex)
            {
                Console.WriteLine($"Could not reach the server: {ex.Message}");
                return;
            }
            Console.WriteLine();

            // Part 2: look at the raw request and response details
            await ShowRequest(client, "/api/societies/1");
            await ShowRequest(client, "/api/societies/99");
            await ShowRequest(client, "/abc");
        }

        private static async Task ShowRequest(HttpClient client, string path)
        {
            Console.WriteLine($"--- GET {path}");
            var timer = Stopwatch.StartNew();
            try
            {
                using var response = await client.GetAsync(path);
                timer.Stop();

                Console.WriteLine($"Status  : {(int)response.StatusCode} {response.ReasonPhrase}");
                Console.WriteLine($"Type    : {response.Content.Headers.ContentType}");
                Console.WriteLine($"Server  : {string.Join(", ", response.Headers.Server)}");
                Console.WriteLine($"Time    : {timer.ElapsedMilliseconds} ms");

                string body = await response.Content.ReadAsStringAsync();
                Console.WriteLine($"Body    : {(body.Length > 150 ? body.Substring(0, 150) + "..." : body)}");
            }
            catch (HttpRequestException ex)
            {
                Console.WriteLine($"Could not reach the server: {ex.Message}");
            }
            catch (TaskCanceledException)
            {
                Console.WriteLine("The request timed out.");
            }
            Console.WriteLine();
        }
    }
}