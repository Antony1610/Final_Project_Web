using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Hosting;
using SV22T1020209.BusinessLayers;
using SV22T1020209.Models.Common;
using SV22T1020209.Models.Partner;
using System.Threading.Tasks;

namespace SV22T1020209.Admin.Controllers
{
    /// <summary>
    /// Các chức năng liên quan đến quản lý nhân viên giao hàng
    /// </summary>
    [Authorize(Roles = $"{WebUserRoles.Administrator},{WebUserRoles.DataManager}")]
    public class ShipperController : Controller
    {
        private const string SHIPPER_SEARCH = "ShipperSearchController";
        /// <summary>
        /// Tìm kiếm, hiển thị danh sách nhân viên giao hàng 
        /// </summary>
        /// <returns></returns>
        public IActionResult Index()
        {
            var input = ApplicationContext.GetSessionData<PaginationSearchInput>(SHIPPER_SEARCH);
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
            var result = await PartnerDataService.ListShippersAsync(input);
            ApplicationContext.SetSessionData(SHIPPER_SEARCH, input);
            return View(result);
        }

        /// <summary>
        /// Thêm mới nhân viên giao hàng
        /// </summary>
        /// <returns></returns>
        public IActionResult Create()
        {
            ViewBag.Title = "Thêm mới nhân viên giao hàng";
            var model = new Shipper()
            {
                ShipperID = 0
            };
            return View("Edit", model);
        }

        /// <summary>
        /// Cập nhật thông tin nhân viên giao hàng
        /// </summary>
        /// <param name="id">Mã nhân viên giao hàng cần cập nhật</param>
        /// <returns></returns>
        public async Task<IActionResult> Edit(int id)
        {
            ViewBag.Title = "Cập nhật nhân viên giao hàng";
            var model = await PartnerDataService.GetShipperAsync(id);
            if (model == null)
            {
                return RedirectToAction("Index");
            }
            return View(model);
        }

        [HttpPost]
        public async Task<IActionResult> SaveData(Shipper data)
        {
            ViewData["Title"] = data.ShipperID == 0
                ? "Bổ sung shipper"
                : "Cập nhật shipper";

            // VALIDATE
            if (string.IsNullOrWhiteSpace(data.ShipperName))
                ModelState.AddModelError(nameof(data.ShipperName), "Tên người giao hàng không được để trống");

            if (string.IsNullOrWhiteSpace(data.Phone))
                ModelState.AddModelError(nameof(data.Phone), "Điện thoại không được để trống");
            else
            {
                int digits = data.Phone.Count(char.IsDigit);
                if (digits < 7 || digits > 20)
                    ModelState.AddModelError("Phone", "Số điện thoại phải có từ 7 đến 20 chữ số");
            }

            if (!string.IsNullOrWhiteSpace(data.Phone))
            {
                bool inUsePhone = await PartnerDataService.InUseShipperPhoneAsync(data.Phone, data.ShipperID);
                if (inUsePhone)
                    ModelState.AddModelError("Phone", "Số điện thoại này đã được sử dụng!");
            }

            // Chuẩn hóa dữ liệu
            data.Phone ??= "";

            // Nếu có lỗi thì quay lại form
            if (!ModelState.IsValid)
            {
                ViewBag.AllowDelete = false;
                return View("Edit", data);
            }

            // ===== SAVE =====
            if (data.ShipperID == 0)
                await PartnerDataService.AddShipperAsync(data);
            else
                await PartnerDataService.UpdateShipperAsync(data);

            return RedirectToAction("Index");
        }

        /// <summary>
        /// Xóa nhân viên giao hàng
        /// </summary>
        /// <param name="id">Mã nhân viên giao hàng cần xóa</param>
        /// <returns></returns>
        public async Task<IActionResult> Delete(int id)
        {
            //Nếu method là POST thì xóa
            if (Request.Method == "POST")
            {
                await PartnerDataService.DeleteShipperAsync(id);
                return RedirectToAction("Index");
            }
            //GET: Hiển thị thông tin người giao hàng cần xóa
            var model = await PartnerDataService.GetShipperAsync(id);
            if (model == null)
                return RedirectToAction("Index");
            ViewBag.CanDelete = !await PartnerDataService.IsUsedShipperAsync(id);
            return View(model);
        }
    }
}
