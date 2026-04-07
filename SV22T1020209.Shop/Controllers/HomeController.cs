using Microsoft.AspNetCore.Mvc;
using SV22T1020209.BusinessLayers;
using SV22T1020209.Models.Catalog;
using SV22T1020209.Models.Common;
using SV22T1020209.Shop.Models;
using System.Diagnostics;
using System.Threading.Tasks;

namespace SV22T1020209.Shop.Controllers
{
    public class HomeController : Controller
    {
        private readonly ILogger<HomeController> _logger;

        public HomeController(ILogger<HomeController> logger)
        {
            _logger = logger;
        }

        /// <summary>
        /// Trang chủ + tìm kiếm + lọc category + phân trang
        /// </summary>
        public async Task<IActionResult> Index(
            int page = 1,
            string searchValue = "",
            int categoryId = 0,
            decimal? minPrice = null,
            decimal? maxPrice = null)
        {
            var input = new ProductSearchInput()
            {
                Page = page,
                PageSize = ApplicationContext.PageSize,
                SearchValue = searchValue ?? "",
                CategoryID = categoryId,
                MinPrice = minPrice ?? 0,
                MaxPrice = maxPrice ?? 0
            };

            // 1. Lấy danh sách mặt hàng từ Database
            var model = await CatalogDataService.ListProductsAsync(input);

            // 2. Lấy danh sách Loại hàng để hiển thị menu bên trái (hoặc trên top)
            var categoryInput = new PaginationSearchInput { Page = 1, PageSize = 100, SearchValue = "" };
            var categoryResult = await CatalogDataService.ListCategoriesAsync(categoryInput);
            ViewBag.Categories = categoryResult.DataItems;

            // 3. Giữ lại từ khóa tìm kiếm và các thông tin lọc để truyền ra View
            ViewBag.SearchValue = input.SearchValue;
            ViewBag.CategoryID = input.CategoryID;

            // (Khuyên dùng) Truyền lại giá ra ViewBag để hiển thị lại trên thanh tìm kiếm
            ViewBag.MinPrice = minPrice;
            ViewBag.MaxPrice = maxPrice;

            return View(model);
        }

        public async Task<IActionResult> Details(int id)
        {
            var product = await CatalogDataService.GetProductAsync(id);
            if (product == null)
            {
                return RedirectToAction("Index");
            }

            return View(product);
        }
        public IActionResult Privacy()
        {
            return View();
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel
            {
                RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier
            });
        }
    }
}