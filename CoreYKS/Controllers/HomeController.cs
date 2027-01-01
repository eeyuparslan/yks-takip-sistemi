using System.Diagnostics;
using CoreYKS.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CoreYKS.Controllers;

// Program.cs içindeki UseExceptionHandler("/Home/Error") bu sayfaya yönlendirir.
public class HomeController : Controller
{
    // Telefondaki alt menüye sığmayan maddelerin tam listesi
    [Authorize]
    public IActionResult Menu() => View();

    [AllowAnonymous, ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() =>
        View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
}
