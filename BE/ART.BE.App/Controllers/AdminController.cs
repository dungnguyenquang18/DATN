using ART.BE.App.Base;
using ART.BE.BL.IdentityContext.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ART.BE.App.Controllers
{
    [Authorize(Roles = nameof(RoleName.Admin))]
    public class AdminController : BaseViewController
    {
        public AdminController(ILoggerFactory loggerFactory) : base(loggerFactory)
        {
        }

        /// <summary>Trang đăng nhập quản trị (/admin/login); phải cho phép truy cập ẩn danh vì controller yêu cầu vai trò Admin.</summary>
        [AllowAnonymous]
        public IActionResult Login()
        {
            return View();
        }

        public IActionResult Index()
        {
            return View();
        }

        public IActionResult Jobs()
        {
            return View();
        }

        public IActionResult JobRunnerHosts()
        {
            return View();
        }

        public IActionResult Permissions()
        {
            return View();
        }

        public IActionResult Logs()
        {
            return View();
        }

        public IActionResult Traffic()
        {
            return View();
        }

        public IActionResult Users()
        {
            return View();
        }

        public IActionResult Settings()
        {
            return View();
        }

        /// <summary>Trang tạm theo dõi luồng dữ liệu (log vào MongoDB, chu kỳ suy luận) và quản lý thiết bị/khóa API.</summary>
        public IActionResult Monitor()
        {
            return View();
        }

        public IActionResult Mails()
        {
            return View();
        }
    }
}
