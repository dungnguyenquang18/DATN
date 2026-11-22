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

        /// <summary>Đường dẫn cũ, giữ để liên kết/bookmark cũ vẫn dùng được; trang đăng nhập nay ở /admin/login.</summary>
        public IActionResult Login()
        {
            return RedirectPermanent("/admin/login" + Request.QueryString);
        }
    }
}
