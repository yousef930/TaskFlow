using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TaskFlow.Web.ViewModels;

namespace TaskFlow.Web.Controllers;

[AllowAnonymous]
public class HomeController : Controller
{
    public IActionResult Index()
    {
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        var model = new StatusCodeErrorViewModel
        {
            StatusCode = 500,
            Title = "Internal Server Error",
            Message = "Something unexpected happened while processing your request. Our team has been notified.",
            RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier
        };
        Response.StatusCode = 500;
        return View("StatusCodeError", model);
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult StatusCodeError(int statusCode)
    {
        var (title, message) = statusCode switch
        {
            400 => ("Bad Request", "The request could not be understood or contained invalid parameters."),
            401 => ("Authentication Required", "Please sign in to access this page."),
            403 => ("Access Denied", "You do not have permission to view or modify this resource."),
            404 => ("Page Not Found", "The page, project, or task you are looking for does not exist or was removed."),
            _ => ("Unexpected Error", "An unexpected error occurred while processing your request.")
        };

        var model = new StatusCodeErrorViewModel
        {
            StatusCode = statusCode,
            Title = title,
            Message = message,
            RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier
        };

        Response.StatusCode = statusCode;
        return View(model);
    }
}
