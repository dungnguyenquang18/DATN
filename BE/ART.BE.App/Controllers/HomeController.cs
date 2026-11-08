using ART.BE.App.Base;
using Microsoft.AspNetCore.Mvc;

namespace ART.BE.App.Controllers
{
    public class HomeController : BaseViewController
    {
        public HomeController(ILoggerFactory loggerFactory) : base(loggerFactory)
        {
        }

        public IActionResult Index()
        {
            return View();
        }

        public IActionResult Login()
        {
            return View();
        }
    }
}
