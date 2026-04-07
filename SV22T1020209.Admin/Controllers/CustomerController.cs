using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SV22T1020209.BusinessLayers;
using SV22T1020209.Models.Common;
using SV22T1020209.Models.Partner;
using System.Threading.Tasks;

namespace SV22T1020209.Admin.Controllers
{
    /// <summary>
    /// Các chức năng liên quan đến quản lý khách hàng
    /// </summary>
    [Authorize(Roles = $"{WebUserRoles.Administrator},{WebUserRoles.Sales}")]
    public class CustomerController : Controller
    {

        /// <summary>
        /// Tên biến dùng để lưu điều kiện tìm kiếm khách hàng trong session
        /// </summary>
        private const string CUSTOMER_SEARCH = "CustomerSearchInput";
        /// <summary>
        /// Nhập đầu vào tìm kiếm, hiển thị kết quả
        /// </summary>
        /// <returns></returns>
        public IActionResult Index()
        {
            var input = ApplicationContext.GetSessionData<PaginationSearchInput>(CUSTOMER_SEARCH);
            if (input == null)
                input = new PaginationSearchInput()
                {
                    Page = 1,
                    PageSize = ApplicationContext.PageSize,
                    SearchValue = ""
                };
            return View(input);
        }

        /// <summary>
        /// Tìm kiếm và trả về kết quả
        /// </summary>
        /// <returns></returns>
        public async Task<IActionResult> Search(PaginationSearchInput input)
        {
            var result = await PartnerDataService.ListCustomersAsync(input);
            ApplicationContext.SetSessionData(CUSTOMER_SEARCH, input);
            return View(result);
        }
        /// <summary>
        /// Thêm mới khách hàng
        /// </summary>
        /// <returns></returns>
        public IActionResult Create()
        {
            ViewBag.Title = "Thêm mới khách hàng";
            var model = new Customer()
            {
                CustomerID = 0
            };
            return View("Edit", model);
        }

        /// <summary>
        /// Cập nhật thông tin khách hàng
        /// </summary>
        /// <param name="id">Mã khách hàng cần cập nhật</param>
        /// <returns></returns>
        public async Task<IActionResult> Edit(int id)
        {
            ViewBag.Title = "Cập nhật khách hàng";
            var model = await PartnerDataService.GetCustomerAsync(id);
            if (model == null)
                return RedirectToAction("Index");
            return View(model);
        }

        [HttpPost]
        public async Task<IActionResult> SaveData(Customer data)
        {
            try
            {
                ViewBag.Title = data.CustomerID == 0 ? "Thêm mới khách hàng" : "Cập nhật khách hàng";
                // TODO: Kiểm tra dữ liệu đầu vào hợp lệ không
                // Cách làm: Sử dụng ModelState để lưu các tình huống lỗi và thông báo lỗi cho người dùng (trên View)
                // Giả định: Chỉ yêu cầu nhập tên, email, tỉnh/thành
                if (string.IsNullOrWhiteSpace(data.CustomerName))
                    ModelState.AddModelError("CustomerName", "Vui lòng nhập tên khách hàng");


                if (string.IsNullOrWhiteSpace(data.Email))
                {
                    ModelState.AddModelError(nameof(data.Email), "Email không được để trống");
                }
                else if (!await PartnerDataService.ValidateCustomerEmailAsync(data.Email, data.CustomerID))
                {
                    ModelState.AddModelError(nameof(data.Email), "Email đã được sử dụng");
                }
                
                if (string.IsNullOrEmpty(data.Province))
                    ModelState.AddModelError(nameof(data.Province), "Vui lòng chọn tỉnh/thành phố");
                if (!ModelState.IsValid)
                {
                    return View("Edit", data);
                }

                //(Tùy chọn) hiệu chỉnh dữ liệu theo qui định của hệ thống
                if (string.IsNullOrWhiteSpace(data.ContactName)) data.ContactName = data.CustomerName;
                if (string.IsNullOrEmpty(data.Phone)) data.Phone = "";
                if (string.IsNullOrEmpty(data.Address)) data.Address = "";

                // Lưu vào cơ sở dữ liệu
                if (data.CustomerID == 0)
                {
                    await PartnerDataService.AddCustomerAsync(data);
                }
                else
                {
                    await PartnerDataService.UpdateCustomerAsync(data);
                }
                return RedirectToAction("Index");
            }
            catch (Exception ex)
            {
                //Ghi log lỗi dựa vào thông tin trong Exception (ex.Message, ex.StackTrace)
                ModelState.AddModelError("Error", "Hệ thống hiện đang bận, vui lòng thử lại sau");
                return View("Edit", data);
            }
            
        }
        /// <summary>
        /// Xóa khách hàng
        /// </summary>
        /// <param name="id">Mã khách hàng cần xóa</param>
        /// <returns></returns>
        public async Task<IActionResult> Delete(int id)
        {
            //Nếu method là POST thì xóa
            if (Request.Method  == "POST")
            {
                await PartnerDataService.DeleteCustomerAsync(id);
                return RedirectToAction("Index");
            }
            //GET: Hiển thị thông tin khách hàng cần xóa
            var model = await PartnerDataService.GetCustomerAsync(id);
            if (model == null)
                return RedirectToAction("Index");
            ViewBag.CanDelete = !await PartnerDataService.IsUsedCustomerAsync(id);
            return View(model);
        }

        /// <summary>
        /// Đổi mật khẩu của khách hàng
        /// GET: Hiển thị giao diện đổi mật khẩu, kèm thông tin khách hàng
        /// </summary>
        /// <param name="id">Mã khách hàng cần đổi mật khẩu</param>
        /// <returns></returns>

        public async Task<IActionResult> ChangePassword(int id)
        {
            ViewBag.Title = "Đổi mật khẩu khách hàng";

            // Lấy thông tin khách hàng để hiển thị lên View
            var model = await PartnerDataService.GetCustomerAsync(id);
            if (model == null)
                return RedirectToAction("Index");

            return View(model);
        }

        /// <summary>
        /// POST: Xử lý logic lưu mật khẩu mới
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> ChangePassword(int id, string newPassword, string confirmPassword)
        {
            ViewBag.Title = "Đổi mật khẩu khách hàng";

            // 1. Lấy thông tin khách hàng hiện tại
            var model = await PartnerDataService.GetCustomerAsync(id);
            if (model == null)
                return RedirectToAction("Index");

            // 2. Ràng buộc Validation: Kiểm tra mật khẩu mới
            if (string.IsNullOrWhiteSpace(newPassword))
            {
                ModelState.AddModelError("newPassword", "Vui lòng nhập mật khẩu mới");
            }
            else if (newPassword.Length < 6)
            {
                ModelState.AddModelError("newPassword", "Mật khẩu phải có từ 6 ký tự trở lên");
            }

            // 3. Ràng buộc Validation: Kiểm tra mật khẩu xác nhận
            if (string.IsNullOrWhiteSpace(confirmPassword))
            {
                ModelState.AddModelError("confirmPassword", "Vui lòng xác nhận mật khẩu");
            }
            else if (newPassword != confirmPassword)
            {
                ModelState.AddModelError("confirmPassword", "Mật khẩu xác nhận không khớp");
            }

            // Nếu có bất kỳ lỗi nào, trả lại View kèm thông báo đỏ
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            // 4. Thực hiện đổi mật khẩu
            try
            {
                // Sử dụng Email của khách hàng làm userName để mapping với Database
                string userName = model.Email;

                // Gọi tới tầng BusinessLayer để xử lý lưu xuống Database
                bool isSuccess = await UserAccountDataService.ChangePasswordAsync(userName, newPassword);

                if (isSuccess)
                {
                    // Đổi thành công, quay về trang danh sách
                    return RedirectToAction("Index");
                }
                else
                {
                    // Tài khoản không tồn tại hoặc lỗi cập nhật
                    ModelState.AddModelError("Error", "Không thể đổi mật khẩu. Vui lòng kiểm tra lại thông tin tài khoản.");
                    return View(model);
                }
            }
            catch (Exception ex)
            {
                // Bắt lỗi ngoại lệ (đứt mạng, lỗi DB...)
                ModelState.AddModelError("Error", "Hệ thống hiện đang bận, vui lòng thử lại sau.");
                return View(model);
            }
        }
    }
}
