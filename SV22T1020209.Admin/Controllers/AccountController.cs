using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SV22T1020209.BusinessLayers;
using SV22T1020209.Models.HR;
using System.Net.Mail;
using System.Security.Claims;

namespace SV22T1020209.Admin.Controllers
{
    [Authorize]   // toàn bộ Admin phải đăng nhập
    public class AccountController : Controller
    {
        [AllowAnonymous]
        [HttpGet]
        public IActionResult Login()
        {
            if (User.Identity?.IsAuthenticated == true)
                return RedirectToAction("Index", "Home");
            return View();
        }

        [AllowAnonymous]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(string UserName, string Password)
        {
            ViewBag.Username = UserName;

            UserName = UserName?.Trim().ToLowerInvariant() ?? "";
            Password = Password?.Trim() ?? "";

            if (string.IsNullOrWhiteSpace(UserName) || string.IsNullOrWhiteSpace(Password))
            {
                ModelState.AddModelError("", "Vui lòng nhập đầy đủ thông tin!");
                return View();
            }

            var userAccount = await UserAccountDataService.AuthorizeAsync(UserName, Password);
            if (userAccount == null)
            {
                ModelState.AddModelError("", "Sai tài khoản hoặc mật khẩu!");
                return View();
            }

            // Chỉ nhân viên (có RoleNames) mới được vào Admin
            if (string.IsNullOrWhiteSpace(userAccount.RoleNames))
            {
                ModelState.AddModelError("", "Tài khoản này không có quyền truy cập Admin!");
                return View();
            }

            // ==================== SỬ DỤNG WebUserData ====================
            var userData = new WebUserData()
            {
                UserId = userAccount.UserId ?? "0",
                UserName = userAccount.UserName ?? UserName,
                DisplayName = userAccount.DisplayName ?? "",
                Email = userAccount.Email ?? "",
                Photo = string.IsNullOrWhiteSpace(userAccount.Photo) ? "nophoto.png" : userAccount.Photo.Trim(),
                Roles = new List<string>()
            };

            foreach (var role in userAccount.RoleNames.Split(';'))
            {
                if (!string.IsNullOrWhiteSpace(role))
                {
                    userData.Roles.Add(role.Trim());
                }
            }

            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                userData.CreatePrincipal());
            // =============================================================

            return RedirectToAction("Index", "Home");
        }


        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            HttpContext.Session.Clear();
            return RedirectToAction("Login");
        }

        [HttpGet]
        public IActionResult ChangePassword() => View();

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangePassword(string oldPassword, string newPassword, string confirmPassword)
        {
            // 1. Kiểm tra rỗng
            if (string.IsNullOrWhiteSpace(oldPassword) ||
                string.IsNullOrWhiteSpace(newPassword) ||
                string.IsNullOrWhiteSpace(confirmPassword))
            {
                ModelState.AddModelError("", "Vui lòng nhập đầy đủ thông tin!");
                return View();
            }

            // 2. Kiểm tra độ dài mật khẩu mới (như placeholder yêu cầu tối thiểu 6 ký tự)
            if (newPassword.Length < 6)
            {
                ModelState.AddModelError("", "Mật khẩu mới phải có ít nhất 6 ký tự!");
                return View();
            }

            // 3. Kiểm tra mật khẩu mới trùng mật khẩu cũ
            if (oldPassword == newPassword)
            {
                ModelState.AddModelError("", "Mật khẩu mới không được trùng với mật khẩu hiện tại!");
                return View();
            }

            // 4. Kiểm tra xác nhận mật khẩu
            if (newPassword != confirmPassword)
            {
                ModelState.AddModelError("", "Xác nhận mật khẩu không khớp!");
                return View();
            }

            var userData = User.GetUserData();
            // 5. Kiểm tra mật khẩu cũ có đúng không
            var check = await UserAccountDataService.AuthorizeAsync(userData.Email, oldPassword);
            if (check == null)
            {
                ModelState.AddModelError("", "Mật khẩu cũ không đúng!");
                return View();
            }

            // 6. Thực hiện đổi mật khẩu
            bool ok = await UserAccountDataService.ChangePasswordAsync(userData.Email, newPassword);
            if (!ok)
            {
                ModelState.AddModelError("", "Đổi mật khẩu thất bại do lỗi hệ thống! Vui lòng thử lại sau.");
                return View();
            }

            // THÀNH CÔNG: Lưu thông báo vào TempData và tải lại trang ChangePassword để hiển thị
            TempData["SuccessMessage"] = "Đổi mật khẩu thành công!";
            return RedirectToAction("ChangePassword");
        }
        /// <summary>
        /// Truy cập bị từ chối
        /// </summary>
        public IActionResult AccessDenied()
        {
            return View();
        }
    }
}