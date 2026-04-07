using Dapper;
using Microsoft.Data.SqlClient;
using SV22T1020209.DataLayers.Interfaces;
using SV22T1020209.Models.Security;
using System.Security.Cryptography;
using System.Text;

namespace SV22T1020209.DataLayers.SQLServer
{
    public class CustomerAccountRepository : IUserAccountRepository
    {
        private readonly string _connectionString;

        public CustomerAccountRepository(string connectionString)
        {
            _connectionString = connectionString;
        }

        public async Task<UserAccount?> AuthorizeAsync(string userName, string password)
        {
            using var connection = new SqlConnection(_connectionString);

            // FIX: Băm mật khẩu đầu vào trước khi so sánh với DB
            string hashedPassword = ToMD5(password);

            string sql = @"
                SELECT  CustomerID AS UserId,
                        Email AS UserName,
                        CustomerName AS DisplayName,
                        Email,
                        '' AS Photo,
                        '' AS RoleNames
                FROM    Customers
                WHERE   Email = @Email AND Password = @Password";

            var parameters = new
            {
                Email = userName,
                Password = hashedPassword // Dùng mật khẩu đã băm
            };

            return await connection.QueryFirstOrDefaultAsync<UserAccount>(sql, parameters);
        }

        public async Task<bool> ChangePasswordAsync(string userName, string password)
        {
            using var connection = new SqlConnection(_connectionString);

            // FIX: Băm mật khẩu mới trước khi lưu vào DB
            string hashedPassword = ToMD5(password);

            string sql = @"
                UPDATE Customers
                SET Password = @Password
                WHERE Email = @Email";

            var parameters = new
            {
                Email = userName,
                Password = hashedPassword // Lưu mật khẩu đã băm
            };

            var result = await connection.ExecuteAsync(sql, parameters);
            return result > 0;
        }

        private string ToMD5(string input)
        {
            if (string.IsNullOrEmpty(input)) return "";
            using (var md5 = MD5.Create())
            {
                var bytes = md5.ComputeHash(Encoding.UTF8.GetBytes(input));
                var sb = new StringBuilder();
                foreach (var b in bytes)
                    sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }
    }
}