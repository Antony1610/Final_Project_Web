using Dapper;
using Microsoft.Data.SqlClient;
using SV22T1020209.DataLayers.Interfaces;
using SV22T1020209.Models.Security;
using System.Security.Cryptography;
using System.Text;

namespace SV22T1020209.DataLayers.SQLServer
{
    /// <summary>
    /// Cài đặt các phép xử lý tài khoản đăng nhập cho nhân viên
    /// (sử dụng dữ liệu từ bảng Employees)
    /// </summary>
    public class EmployeeAccountRepository : IUserAccountRepository
    {
        private readonly string _connectionString;

        /// <summary>
        /// Hàm khởi tạo
        /// </summary>
        /// <param name="connectionString">Chuỗi kết nối đến cơ sở dữ liệu</param>
        public EmployeeAccountRepository(string connectionString)
        {
            _connectionString = connectionString;
        }

        /// <summary>
        /// Kiểm tra thông tin đăng nhập của nhân viên
        /// </summary>
        /// <param name="userName">Tên đăng nhập (Email)</param>
        /// <param name="password">Mật khẩu</param>
        /// <returns>
        /// Đối tượng <see cref="UserAccount"/> nếu đăng nhập thành công,
        /// ngược lại trả về null
        /// </returns>
        public async Task<UserAccount?> AuthorizeAsync(string userName, string password)
        {
            using var connection = new SqlConnection(_connectionString);

            // Mã hóa mật khẩu người dùng nhập vào để khớp với giá trị băm trong DB
            string hashedPassword = ToMD5(password);

            string sql = @"
                SELECT EmployeeID AS UserId, 
                       Email AS UserName, 
                       FullName AS DisplayName, 
                       Email, Photo, RoleNames
                FROM Employees 
                WHERE Email = @Email AND Password = @Password AND IsWorking = 1";

            return await connection.QueryFirstOrDefaultAsync<UserAccount>(sql, new
            {
                Email = userName,
                Password = hashedPassword // TRUYỀN MẬT KHẨU ĐÃ MÃ HÓA
            });
        }

        /// <summary>
        /// Thay đổi mật khẩu đăng nhập của nhân viên
        /// </summary>
        /// <param name="userName">Tên đăng nhập (Email)</param>
        /// <param name="password">Mật khẩu mới</param>
        /// <returns>True nếu thay đổi mật khẩu thành công</returns>
        public async Task<bool> ChangePasswordAsync(
            string userName,
            string password)
        {
            using var connection =
                new SqlConnection(_connectionString);

            string sql = @"
                UPDATE Employees
                SET Password = @Password
                WHERE Email = @Email";

            var parameters = new
            {
                Email = userName,
                Password = ToMD5(password)
            };

            return await connection
                .ExecuteAsync(sql, parameters) > 0;
        }

        /// <summary>
        /// Chuyển đổi chuỗi văn bản sang chuỗi băm MD5
        /// </summary>
        private static string ToMD5(string input)
        {
            if (string.IsNullOrEmpty(input)) return "";
            using var md5 = MD5.Create();
            var bytes = md5.ComputeHash(Encoding.UTF8.GetBytes(input));
            var sb = new StringBuilder();
            foreach (var b in bytes) sb.Append(b.ToString("x2"));
            return sb.ToString();
        }
    }
}