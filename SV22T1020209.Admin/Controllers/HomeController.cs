using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SV22T1020209.Admin.Models;
using SV22T1020209.BusinessLayers;
using System.Diagnostics;

namespace SV22T1020209.Admin.Controllers
{
    /// <summary>
    /// Các chức năng liên quan đến trang chủ
    /// </summary>
    [Authorize]
    public class HomeController : Controller
    {
        /// <summary>
        /// Đối tượng dùng để ghi nhận log (nhật ký hệ thống) cho HomeController
        /// </summary>
        private readonly ILogger<HomeController> _logger;

        /// <summary>
        /// Phương thức khởi tạo (Constructor) của HomeController
        /// </summary>
        /// <param name="logger">Dịch vụ ghi log được inject tự động qua Dependency Injection</param>
        public HomeController(ILogger<HomeController> logger)
        {
            _logger = logger;
        }

        /// <summary>
        /// Hiển thị giao diện trang chủ của ứng dụng (Dashboard)
        /// </summary>
        /// <returns>View trang chủ</returns>
        public async Task<IActionResult> Index()
        {
            ViewBag.Title = "Bảng điều khiển (Dashboard)";
            var model = await ReportDataService.GetDashboardAsync(DateTime.Now.Year);
            return View(model);
        }

        /// <summary>
        /// Hiển thị giao diện trang chính sách bảo mật của ứng dụng
        /// </summary>
        /// <returns>View chính sách bảo mật</returns>
        public IActionResult Privacy()
        {
            return View();
        }

        /// <summary>
        /// Xử lý và hiển thị giao diện báo lỗi khi hệ thống gặp sự cố (Exception)
        /// (Không lưu cache trang này để luôn hiển thị lỗi mới nhất)
        /// </summary>
        /// <returns>View lỗi kèm theo thông tin mã RequestId để truy vết</returns>
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}