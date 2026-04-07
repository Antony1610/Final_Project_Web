using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SV22T1020209.BusinessLayers;
using SV22T1020209.Models.Common;
using SV22T1020209.Models.Partner;
using System.Net.Mail;
using System.Threading.Tasks;

namespace SV22T1020209.Admin.Controllers
{
    /// <summary>
    /// Các chức năng liên quan đến quản lý nhà cung cấp
    /// </summary>
    [Authorize(Roles = $"{WebUserRoles.Administrator},{WebUserRoles.DataManager}")]
    public class SupplierController : Controller
    {
        private const string SUPPLIER_SEARCH = "SupplierSearchInput";
        /// <summary>
        /// Tìm kiếm, hiển thị danh sách nhà cung cấp
        /// </summary>
        /// <returns></returns>
        public IActionResult Index()
        {
            var input = ApplicationContext.GetSessionData<PaginationSearchInput>(SUPPLIER_SEARCH);
            if (input == null)
            {
                input = new PaginationSearchInput()
                {
                    Page = 1,
                    PageSize = ApplicationContext.PageSize,
                    SearchValue = ""
                };
            }
            return View(input);
        }

        public async Task<IActionResult> Search(PaginationSearchInput input)
        {
            var result = await PartnerDataService.ListSuppliersAsync(input);
            ApplicationContext.SetSessionData(SUPPLIER_SEARCH, input);
            return View(result);
        }
        /// <summary>
        /// Thêm mới nhà cung cấp
        /// </summary>
        /// <returns></returns>
        public IActionResult Create()
        {
            ViewBag.Title = "Bổ sung nhà cung cấp";
            var model = new Supplier()
            {
                SupplierID = 0
            };
            return View("Edit", model);
        }

        /// <summary>
        /// Cập nhật thông tin nhà cung cấp
        /// </summary>
        /// <param name="id">Mã nhà cung cấp cần cập nhật</param>
        /// <returns></returns>
        public async Task<IActionResult> Edit(int id)
        {
            ViewBag.Title = "Cập nhật thông tin nhà cung cấp";
            var model = await PartnerDataService.GetSupplierAsync(id);
            if (model == null)
            {
                RedirectToAction("Index");
            }
            return View(model);
        }

        [HttpPost]
        public async Task<IActionResult> SaveData(Supplier data)
        {
            ViewData["Title"] = data.SupplierID == 0
                ? "Bổ sung nhà cung cấp"
                : "Cập nhật nhà cung cấp";

            // VALIDATE DỮ LIỆU BẮT BUỘC
            if (string.IsNullOrWhiteSpace(data.SupplierName))
                ModelState.AddModelError(nameof(data.SupplierName), "Tên nhà cung cấp không được để trống");

            if (string.IsNullOrWhiteSpace(data.ContactName))
                ModelState.AddModelError(nameof(data.ContactName), "Tên giao dịch không được để trống");

            if (string.IsNullOrWhiteSpace(data.Phone))
                ModelState.AddModelError(nameof(data.Phone), "Vui lòng nhập số điện thoại");

            if (string.IsNullOrWhiteSpace(data.Email))
                ModelState.AddModelError(nameof(data.Email), "Vui lòng nhập email");
            else
            {
                try { _ = new MailAddress(data.Email); }
                catch { ModelState.AddModelError("Email", "Email không hợp lệ"); }
            }

            if (!string.IsNullOrWhiteSpace(data.Phone))
            {
                int digits = data.Phone.Count(char.IsDigit);
                if (digits < 7 || digits > 20)
                    ModelState.AddModelError("Phone", "Số điện thoại phải có từ 7 đến 20 chữ số");
            }

            if (!string.IsNullOrWhiteSpace(data.Email))
            {
                bool inUseEmail = await PartnerDataService.InUseSupplierEmailAsync(data.Email, data.SupplierID);
                if (inUseEmail)
                    ModelState.AddModelError("Email", "Email này đã được sử dụng!");
            }

            if (!string.IsNullOrWhiteSpace(data.Phone))
            {
                bool inUsePhone = await PartnerDataService.InUseSupplierPhoneAsync(data.Phone, data.SupplierID);
                if (inUsePhone)
                    ModelState.AddModelError("Phone", "Số điện thoại này đã được sử dụng!");
            }

            if (string.IsNullOrWhiteSpace(data.Province))
                ModelState.AddModelError(nameof(data.Province), "Vui lòng chọn Tỉnh/Thành");

            if (string.IsNullOrWhiteSpace(data.Address))
                ModelState.AddModelError(nameof(data.Address), "Địa chỉ không được để trống");


            data.ContactName ??= "";
            data.Phone ??= "";
            data.Address ??= "";

            if (!ModelState.IsValid)
            {
                ViewBag.AllowDelete = false;
                return View("Edit", data);
            }

            // ===== SAVE =====
            if (data.SupplierID == 0)
                await PartnerDataService.AddSupplierAsync(data);
            else
                await PartnerDataService.UpdateSupplierAsync(data);

            return RedirectToAction("Index");
        }

        /// <summary>
        /// Xóa nhà cung cấp
        /// </summary>
        /// <param name="id">Mã nhà cung cấp cần xóa</param>
        /// <returns></returns>
        public async Task<IActionResult> Delete(int id)
        {
            //Nếu method là POST thì xóa
            if (Request.Method == "POST")
            {
                await PartnerDataService.DeleteSupplierAsync(id);
                return RedirectToAction("Index");
            }
            //GET: Hiển thị thông tin nhà cung cấp cần xóa
            var model = await PartnerDataService.GetSupplierAsync(id);
            if (model == null)
                return RedirectToAction("Index");
            ViewBag.CanDelete = !await PartnerDataService.IsUsedSupplierAsync(id);
            return View(model);
        }
    }
}
