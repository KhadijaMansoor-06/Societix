using Microsoft.AspNetCore.Mvc;

namespace Societix.Controllers;

public record ApiSociety(int SocietyId, string Name, string Category, string Description, DateTime CreatedDate);

public class ApiSocietiesController : Controller
{
    private readonly IHttpClientFactory _factory;

    public ApiSocietiesController(IHttpClientFactory factory) => _factory = factory;

    public async Task<IActionResult> Index()
    {
        var client = _factory.CreateClient("SocietixApi");
        try
        {
            // HTTP GET request to our API
            var list = await client.GetFromJsonAsync<List<ApiSociety>>("api/societies") ?? new();
            return View(list);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            ViewBag.Error = "The Societix API is not reachable. Make sure it is running. (" + ex.Message + ")";
            return View(new List<ApiSociety>());
        }
    }
}