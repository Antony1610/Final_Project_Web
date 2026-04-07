using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SV22T1020209.BusinessLayers;
using SV22T1020209.Models.Catalog;
using SV22T1020209.Models.Common;
using System.Threading.Tasks;

namespace SV22T1020209.Admin.Controllers
{
    /// <summary>
    /// Các chức năng liên quan đến quản lý loại hàng hóa
    /// </summary>
    [Authorize(Roles = $"{WebUserRoles.Administrator},{WebUserRoles.DataManager}")]
    public class CategoryController : Controller
    {
        private const string CATEGORY_SEARCH = "CategorySearchInput";
        /// <summary>
        /// Tìm kiếm, hiển thị danh sách loại hàng hóa
        /// </summary>
        /// <returns></returns>
        public IActionResult Index()
        {
            var input = ApplicationContext.GetSessionData<PaginationSearchInput>(CATEGORY_SEARCH);
            if (input == null)
            {
                input = new PaginationSearchInput()
                {
                    Page = 1,
                    PageSize = ApplicationContext.PageSize,
                    SearchValue = string.Empty
                };
            }
            return View(input);
        }

        public async Task<IActionResult> Search(PaginationSearchInput input)
        {
            var result = await CatalogDataService.ListCategoriesAsync(input);
            ApplicationContext.SetSessionData(CATEGORY_SEARCH, input);
            return View(result);
        }
        /// <summary>
        /// Bổ sung loại hàng hóa mới
        /// </summary>
        /// <returns></returns>
        public IActionResult Create()
        {
            ViewBag.Title = "Thêm loại hàng hóa";
            var model = new Category()
            {
                CategoryID = 0
            };
            return View("Edit", model);
        }

        /// <summary>
        /// Cập nhật thông tin loại hàng hóa
        /// </summary>
        /// <param name="id">Mã loại hàng hóa cần cập nhật</param>
        /// <returns></returns>
        public async Task<IActionResult> Edit(int id)
        {
            ViewBag.Title = "Cập nhật loại hàng hóa";
            var model = await CatalogDataService.GetCategoryAsync(id);
            if (model == null)
            {
                return RedirectToAction("Index");
            }
            return View(model);
        }
        [HttpPost]
        public async Task<IActionResult> SaveData(Category data)
        {
            ViewData["Title"] = data.CategoryID == 0
                ? "Bổ sung loại hàng"
                : "Cập nhật loại hàng";

            // ===== VALIDATE =====
            if (string.IsNullOrWhiteSpace(data.CategoryName))
            {
                ModelState.AddModelError(nameof(data.CategoryName), "Vui lòng nhập tên loại hàng");
            }
            else
            {
                // Kiểm tra xem tên loại hàng đã tồn tại trong CSDL chưa
                // Cần truyền cả CategoryID để loại trừ chính nó trong trường hợp đang Edit
                bool isExists = await CatalogDataService.IsCategoryNameExistsAsync(data.CategoryName, data.CategoryID);

                if (isExists)
                {
                    ModelState.AddModelError(nameof(data.CategoryName), $"Loại hàng hóa '{data.CategoryName}' đã tồn tại. Vui lòng chọn tên khác.");
                }
            }

            data.Description ??= "";

            if (!ModelState.IsValid)
            {
                ViewBag.AllowDelete = false;
                return View("Edit", data);
            }

            // ===== SAVE =====
            if (data.CategoryID == 0)
                await CatalogDataService.AddCategoryAsync(data);
            else
                await CatalogDataService.UpdateCategoryAsync(data);

            return RedirectToAction("Index");
        }

        /// <summary>
        /// Xóa loại hàng hóa
        /// </summary>
        /// <param name="id">Mã loại hàng hóa cần xóa</param>
        /// <returns></returns>
        public async Task<IActionResult> Delete(int id)
        {
            // Nếu method là POST thì xóa
            if (Request.Method == "POST")
            {
                await CatalogDataService.DeleteCategoryAsync(id);
                return RedirectToAction("Index");
            }
            //GET: Hiển thị thông tin loại hàng hóa
            var model = await CatalogDataService.GetCategoryAsync(id);
            if (model == null)
            {
                return RedirectToAction("Index");
            }
            ViewBag.CanDelete = !await CatalogDataService.IsUsedCategoryAsync(id);
            return View(model);
        }
    }
}
