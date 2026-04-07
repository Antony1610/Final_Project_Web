using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SV22T1020209.BusinessLayers;
using SV22T1020209.Models.Common;
using SV22T1020209.Models.HR;
using System.Threading.Tasks;

namespace SV22T1020209.Admin.Controllers
{
    /// <summary>
    /// Các chức năng liên quan đến quản lý nhân viên
    /// </summary>
    [Authorize(Roles = WebUserRoles.Administrator)]
    public class EmployeeController : Controller
    {
        private const string EMPLOYEE_SEARCH = "EmployeeSearchInput";

        /// <summary>
        /// Tìm kiếm, hiển thị danh sách nhân viên
        /// </summary>
        /// <returns></returns>
        public IActionResult Index()
        {
            var input = ApplicationContext.GetSessionData<PaginationSearchInput>(EMPLOYEE_SEARCH);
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

        /// <summary>
        /// Xử lý tìm kiếm và trả về kết quả danh sách nhân viên dựa trên tiêu chí đầu vào
        /// </summary>
        /// <param name="input">Thông tin tìm kiếm và phân trang</param>
        /// <returns></returns>
        public async Task<IActionResult> Search(PaginationSearchInput input)
        {
            var result = await HRDataService.ListEmployeesAsync(input);
            ApplicationContext.SetSessionData(EMPLOYEE_SEARCH, input);
            return View(result);
        }

        /// <summary>
        /// Mở giao diện để thêm mới nhân viên
        /// </summary>
        /// <returns></returns>
        public IActionResult Create()
        {
            ViewBag.Title = "Bổ sung nhân viên";
            var model = new Employee()
            {
                EmployeeID = 0,
                IsWorking = true
            };
            return View("Edit", model);
        }

        /// <summary>
        /// Lấy thông tin chi tiết của nhân viên để hiển thị lên form cập nhật
        /// </summary>
        /// <param name="id">Mã nhân viên cần cập nhật</param>
        /// <returns></returns>
        public async Task<IActionResult> Edit(int id)
        {
            ViewBag.Title = "Cập nhật thông tin nhân viên";
            var model = await HRDataService.GetEmployeeAsync(id);
            if (model == null)
                return RedirectToAction("Index");

            return View(model);
        }

        /// <summary>
        /// Xử lý lưu trữ dữ liệu nhân viên (bao gồm thêm mới, cập nhật và xử lý file ảnh)
        /// </summary>
        /// <param name="data">Dữ liệu thông tin nhân viên</param>
        /// <param name="uploadPhoto">File ảnh được người dùng chọn tải lên</param>
        /// <returns></returns>
        [HttpPost]
        public async Task<IActionResult> SaveData(Employee data, IFormFile? uploadPhoto)
        {
            try
            {
                ViewBag.Title = data.EmployeeID == 0 ? "Bổ sung nhân viên" : "Cập nhật thông tin nhân viên";

                // Kiểm tra FullName
                if (string.IsNullOrWhiteSpace(data.FullName))
                    ModelState.AddModelError(nameof(data.FullName), "Vui lòng nhập họ tên nhân viên");

                // Kiểm tra Email
                if (string.IsNullOrWhiteSpace(data.Email))
                    ModelState.AddModelError(nameof(data.Email), "Vui lòng nhập email nhân viên");
                else if (!await HRDataService.ValidateEmployeeEmailAsync(data.Email, data.EmployeeID))
                    ModelState.AddModelError(nameof(data.Email), "Email đã được sử dụng bởi nhân viên khác");

                // Kiểm tra số điện thoại
                if (!string.IsNullOrWhiteSpace(data.Phone))
                {
                    
                    string cleanPhone = data.Phone.Trim();

                    
                    if (!cleanPhone.All(char.IsDigit))
                    {
                        ModelState.AddModelError(nameof(data.Phone), "Số điện thoại không hợp lệ. Chỉ được chứa chữ số.");
                    }
                    
                    else if (cleanPhone.Length < 10 || cleanPhone.Length > 11)
                    {
                        ModelState.AddModelError(nameof(data.Phone), "Số điện thoại phải có độ dài từ 10 đến 11 chữ số.");
                    }
                    
                    else if (await HRDataService.InUseEmployeePhoneAsync(cleanPhone, data.EmployeeID))
                    {
                        ModelState.AddModelError(nameof(data.Phone), "Số điện thoại này đã được đăng ký cho nhân viên khác!");
                    }

                    
                    data.Phone = cleanPhone;
                }

                if (!ModelState.IsValid)
                    return View("Edit", data);

                // Xử lý upload ảnh
                if (uploadPhoto != null)
                {
                    var fileName = $"{Guid.NewGuid()}{Path.GetExtension(uploadPhoto.FileName)}";
                    var filePath = Path.Combine(ApplicationContext.WWWRootPath, "images/employees", fileName);
                    using (var stream = new FileStream(filePath, FileMode.Create))
                    {
                        await uploadPhoto.CopyToAsync(stream);
                    }
                    data.Photo = fileName;
                }

                // Tiền xử lý dữ liệu trước khi lưu vào database
                if (string.IsNullOrEmpty(data.Address)) data.Address = "";
                if (string.IsNullOrEmpty(data.Phone)) data.Phone = "";
                if (string.IsNullOrEmpty(data.Photo)) data.Photo = "nophoto.png";

                // Lưu dữ liệu vào database (bổ sung hoặc cập nhật)
                if (data.EmployeeID == 0)
                {
                    await HRDataService.AddEmployeeAsync(data);
                }
                else
                {
                    await HRDataService.UpdateEmployeeAsync(data);
                }
                return RedirectToAction("Index");
            }
            catch //(Exception ex)
            {
                //TODO: Ghi log lỗi căn cứ vào ex.Message và ex.StackTrace
                ModelState.AddModelError(string.Empty, "Hệ thống đang bận hoặc dữ liệu không hợp lệ. Vui lòng kiểm tra dữ liệu hoặc thử lại sau");
                return View("Edit", data);
            }
        }

        /// <summary>
        /// Xóa thông tin nhân viên
        /// </summary>
        /// <param name="id">Mã nhân viên cần xóa</param>
        /// <returns></returns>
        public async Task<IActionResult> Delete(int id)
        {
            //Nếu method là POST thì xóa
            if (Request.Method == "POST")
            {
                await HRDataService.DeleteEmployeeAsync(id);
                return RedirectToAction("Index");
            }
            //GET: Hiển thị thông tin nhân viên cần xóa
            var model = await HRDataService.GetEmployeeAsync(id);
            if (model == null)
                return RedirectToAction("Index");
            ViewBag.CanDelete = !await HRDataService.IsUsedEmployeeAsync(id);
            return View(model);
        }

        /// <summary>
        /// Mở giao diện đổi mật khẩu đăng nhập cho nhân viên
        /// </summary>
        /// <param name="id">Mã nhân viên</param>
        /// <returns></returns>
        [HttpGet]
        public async Task<IActionResult> ChangePassword(int id)
        {
            if (id <= 0) return RedirectToAction("Index");
            var data = await HRDataService.GetEmployeeAsync(id);
            if (data == null) return RedirectToAction("Index");
            return View(data);
        }

        /// <summary>
        /// Xử lý cập nhật mật khẩu mới cho nhân viên
        /// </summary>
        /// <param name="id">Mã nhân viên</param>
        /// <param name="newPassword">Mật khẩu mới</param>
        /// <param name="confirmPassword">Mật khẩu nhập lại để xác nhận</param>
        /// <returns></returns>
        [HttpPost]
        public async Task<IActionResult> ChangePassword(int id, string newPassword, string confirmPassword)
        {
            var data = await HRDataService.GetEmployeeAsync(id);
            if (data == null)
            {
                TempData["ErrorMessage"] = "Nhân viên không tồn tại.";
                return RedirectToAction("Index");
            }

            newPassword = newPassword?.Trim() ?? "";
            confirmPassword = confirmPassword?.Trim() ?? "";

            if (string.IsNullOrWhiteSpace(newPassword))
                ModelState.AddModelError("newPassword", "Vui lòng nhập mật khẩu mới.");
            if (newPassword.Length < 6)
                ModelState.AddModelError("newPassword", "Mật khẩu mới phải có ít nhất 6 ký tự.");
            if (newPassword != confirmPassword)
                ModelState.AddModelError("confirmPassword", "Xác nhận mật khẩu không khớp.");
            if (string.IsNullOrWhiteSpace(data.Email))
                ModelState.AddModelError("", "Nhân viên chưa có email hợp lệ.");

            if (!ModelState.IsValid)
                return View(data);

            try
            {
                bool ok = await UserAccountDataService.ChangePasswordAsync(data.Email.Trim(), newPassword);
                if (!ok)
                {
                    ModelState.AddModelError("", "Đổi mật khẩu thất bại.");
                    return View(data);
                }
            }
            catch
            {
                ModelState.AddModelError("", "Hệ thống gặp lỗi khi đổi mật khẩu.");
                return View(data);
            }

            TempData["SuccessMessage"] = "Đổi mật khẩu nhân viên thành công.";
            return RedirectToAction("Index");
        }

        /// <summary>
        /// Mở giao diện thiết lập phân quyền chức năng cho nhân viên
        /// </summary>
        /// <param name="id">Mã nhân viên</param>
        /// <returns></returns>
        [HttpGet]
        public async Task<IActionResult> ChangeRole(int id)
        {
            if (id <= 0) return RedirectToAction("Index");
            var data = await HRDataService.GetEmployeeAsync(id);
            if (data == null) return RedirectToAction("Index");

            // Đã sửa: Cắt chuỗi bằng cả dấu phẩy và chấm phẩy, đồng thời đưa hết về chữ thường để tránh lỗi hoa/thường
            var selectedRoles = (data.RoleNames ?? "")
                .Split(new char[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(r => r.ToLower())
                .ToList();

            ViewBag.SelectedRoles = selectedRoles;
            return View(data);
        }

        /// <summary>
        /// Xử lý lưu các quyền (role) được cấp phát cho nhân viên vào hệ thống
        /// </summary>
        /// <param name="id">Mã nhân viên</param>
        /// <param name="role">Mảng chứa danh sách các mã quyền được chọn</param>
        /// <returns></returns>
        [HttpPost]
        public async Task<IActionResult> ChangeRole(int id, string[] role)
        {
            var data = await HRDataService.GetEmployeeAsync(id);
            if (data == null)
            {
                TempData["ErrorMessage"] = "Nhân viên không tồn tại.";
                return RedirectToAction("Index");
            }

            var validRoles = new[] {
            WebUserRoles.Administrator,
            WebUserRoles.DataManager,
            WebUserRoles.Sales
    };

            var selected = (role ?? Array.Empty<string>())
                .Where(r => validRoles.Contains((r ?? "").Trim(), StringComparer.OrdinalIgnoreCase))
                .Select(r => r.Trim().ToLowerInvariant())
                .Distinct()
                .ToArray();

            string roleNames = string.Join(",", selected);

            bool ok = await HRDataService.UpdateEmployeeRolesAsync(id, roleNames);
            if (!ok)
            {
                ModelState.AddModelError("", "Không thể cập nhật phân quyền.");
                ViewBag.SelectedRoles = selected.ToList();
                return View(data);
            }

            TempData["SuccessMessage"] = "Cập nhật phân quyền thành công.";
            return RedirectToAction("Index");
        }
    }
}