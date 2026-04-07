using Dapper;
using Microsoft.Data.SqlClient;
using SV22T1020209.DataLayers.Interfaces;
using SV22T1020209.Models.Common;
using SV22T1020209.Models.Partner;
using System.Security.Cryptography;
using System.Text;

namespace SV22T1020209.DataLayers.SQLServer
{
    /// <summary>
    /// Lớp thực hiện các thao tác truy xuất dữ liệu đối với bảng Customers
    /// trong cơ sở dữ liệu SQL Server.
    /// Lớp này cài đặt interface ICustomerRepository và sử dụng Dapper
    /// để thao tác với cơ sở dữ liệu.
    /// </summary>
    public class CustomerRepository : ICustomerRepository
    {
        private readonly string _connectionString;

        /// <summary>
        /// Khởi tạo đối tượng CustomerRepository
        /// </summary>
        /// <param name="connectionString">Chuỗi kết nối đến cơ sở dữ liệu</param>
        public CustomerRepository(string connectionString)
        {
            _connectionString = connectionString;
        }

        /// <summary>
        /// Bổ sung một khách hàng mới vào cơ sở dữ liệu
        /// </summary>
        /// <param name="data">Thông tin khách hàng cần thêm</param>
        /// <returns>Mã CustomerID của khách hàng vừa được tạo</returns>
        public async Task<int> AddAsync(Customer data)
        {
            using var connection = new SqlConnection(_connectionString);

            string sql = @"INSERT INTO Customers
                           (CustomerName, ContactName, Province, Address, Phone, Email, IsLocked)
                           VALUES
                           (@CustomerName, @ContactName, @Province, @Address, @Phone, @Email, @IsLocked);
                           SELECT CAST(SCOPE_IDENTITY() as int);";

            return await connection.ExecuteScalarAsync<int>(sql, data);
        }

        /// <summary>
        /// Xóa một khách hàng khỏi cơ sở dữ liệu
        /// </summary>
        /// <param name="id">Mã khách hàng cần xóa</param>
        /// <returns>True nếu xóa thành công, ngược lại False</returns>
        public async Task<bool> DeleteAsync(int id)
        {
            using var connection = new SqlConnection(_connectionString);

            string sql = @"DELETE FROM Customers
                           WHERE CustomerID = @CustomerID";

            int result = await connection.ExecuteAsync(sql, new { CustomerID = id });

            return result > 0;
        }

        /// <summary>
        /// Lấy thông tin của một khách hàng theo CustomerID
        /// </summary>
        /// <param name="id">Mã khách hàng cần lấy</param>
        /// <returns>Đối tượng Customer nếu tồn tại, ngược lại trả về null</returns>
        public async Task<Customer?> GetAsync(int id)
        {
            using var connection = new SqlConnection(_connectionString);

            string sql = @"SELECT CustomerID, CustomerName, ContactName, Province,
                                  Address, Phone, Email, IsLocked
                           FROM Customers
                           WHERE CustomerID = @CustomerID";

            return await connection.QueryFirstOrDefaultAsync<Customer>(sql, new { CustomerID = id });
        }

        /// <summary>
        /// Kiểm tra xem khách hàng có đang được sử dụng trong bảng Orders hay không
        /// </summary>
        /// <param name="id">Mã khách hàng cần kiểm tra</param>
        /// <returns>True nếu đang được sử dụng, ngược lại False</returns>
        public async Task<bool> IsUsedAsync(int id)
        {
            using var connection = new SqlConnection(_connectionString);

            string sql = @"SELECT COUNT(*)
                           FROM Orders
                           WHERE CustomerID = @CustomerID";

            int count = await connection.ExecuteScalarAsync<int>(sql, new { CustomerID = id });

            return count > 0;
        }
        public async Task<bool> InUsePhoneAsync(string phone, int excludeCustomerID = 0)
        {
            using var connection = new SqlConnection(_connectionString);
            string sql = @"
                SELECT COUNT(*)
                FROM Customers
                WHERE Phone = @Phone
                AND CustomerID <> @ExcludeID";

            int count = await connection.ExecuteScalarAsync<int>(sql, new
            {
                Phone = (phone ?? "").Trim(),
                ExcludeID = excludeCustomerID
            });

            return count > 0;
        }

        public async Task<int> CountAsync()
        {
            using var connection = new SqlConnection(_connectionString);
            return await connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM Customers");
        }
        public async Task<int> AddWithPasswordAsync(Customer data, string password)
        {
            using var connection = new SqlConnection(_connectionString);
            string sql = @"
                INSERT INTO Customers
                    (CustomerName, ContactName, Province, Address, Phone, Email, Password, IsLocked)
                VALUES
                    (@CustomerName, @ContactName, @Province, @Address, @Phone, @Email, @Password, 0);
                SELECT CAST(SCOPE_IDENTITY() AS INT);";

            return await connection.ExecuteScalarAsync<int>(sql, new
            {
                CustomerName = (data.CustomerName ?? "").Trim(),
                ContactName = string.IsNullOrWhiteSpace(data.ContactName)
                    ? (data.CustomerName ?? "").Trim()
                    : (data.ContactName ?? "").Trim(),
                Province = (data.Province ?? "").Trim(),
                Address = (data.Address ?? "").Trim(),
                Phone = (data.Phone ?? "").Trim(),
                Email = (data.Email ?? "").Trim().ToLower(),
                Password = ToMD5((password ?? "").Trim())
            });
        }

        /// <summary>
        /// Truy vấn danh sách khách hàng theo điều kiện tìm kiếm
        /// và trả về kết quả dưới dạng phân trang
        /// </summary>
        /// <param name="input">Thông tin tìm kiếm và phân trang</param>
        /// <returns>Kết quả phân trang chứa danh sách Customer</returns>
        public async Task<PagedResult<Customer>> ListAsync(PaginationSearchInput input)
        {
            using var connection = new SqlConnection(_connectionString);

            var result = new PagedResult<Customer>()
            {
                Page = input.Page,
                PageSize = input.PageSize
            };

            string condition = "";
            if (!string.IsNullOrWhiteSpace(input.SearchValue))
            {
                condition = @"WHERE CustomerName LIKE @SearchValue
                              OR ContactName LIKE @SearchValue
                              OR Phone LIKE @SearchValue
                              OR Email LIKE @SearchValue";
            }

            string countSql = $@"SELECT COUNT(*) FROM Customers {condition}";
            result.RowCount = await connection.ExecuteScalarAsync<int>(
                countSql,
                new { SearchValue = $"%{input.SearchValue}%" });

            string querySql;

            if (input.PageSize == 0)
            {
                querySql = $@"SELECT CustomerID, CustomerName, ContactName, Province,
                                     Address, Phone, Email, IsLocked
                              FROM Customers
                              {condition}
                              ORDER BY CustomerName";
            }
            else
            {
                querySql = $@"SELECT CustomerID, CustomerName, ContactName, Province,
                                     Address, Phone, Email, IsLocked
                              FROM Customers
                              {condition}
                              ORDER BY CustomerName
                              OFFSET @Offset ROWS
                              FETCH NEXT @PageSize ROWS ONLY";
            }

            var data = await connection.QueryAsync<Customer>(
                querySql,
                new
                {
                    SearchValue = $"%{input.SearchValue}%",
                    Offset = input.Offset,
                    PageSize = input.PageSize
                });

            result.DataItems = data.ToList();

            return result;
        }

        /// <summary>
        /// Cập nhật thông tin của một khách hàng
        /// </summary>
        /// <param name="data">Thông tin khách hàng cần cập nhật</param>
        /// <returns>True nếu cập nhật thành công, ngược lại False</returns>
        public async Task<bool> UpdateAsync(Customer data)
        {
            using var connection = new SqlConnection(_connectionString);

            string sql = @"UPDATE Customers
                           SET CustomerName = @CustomerName,
                               ContactName = @ContactName,
                               Province = @Province,
                               Address = @Address,
                               Phone = @Phone,
                               Email = @Email,
                               IsLocked = @IsLocked
                           WHERE CustomerID = @CustomerID";

            int result = await connection.ExecuteAsync(sql, data);

            return result > 0;
        }

        /// <summary>
        /// Kiểm tra tính hợp lệ của email khách hàng.
        /// Email được xem là hợp lệ nếu chưa tồn tại trong hệ thống.
        /// </summary>
        /// <param name="email">Email cần kiểm tra</param>
        /// <param name="id">
        /// Nếu id = 0: kiểm tra email của khách hàng mới.
        /// Nếu id khác 0: kiểm tra email của khách hàng khi cập nhật (loại trừ chính nó).
        /// </param>
        /// <returns>True nếu email hợp lệ (chưa bị sử dụng), ngược lại False</returns>
        public async Task<bool> ValidateEmailAsync(string email, int id = 0)
        {
            using var connection = new SqlConnection(_connectionString);

            // Chuẩn hóa email
            email = email?.Trim().ToLower();

            string sql = @"
        SELECT COUNT(*)
        FROM Customers
        WHERE LOWER(LTRIM(RTRIM(Email))) = @Email
              AND (@CustomerID = 0 OR CustomerID <> @CustomerID)
    ";

            int count = await connection.ExecuteScalarAsync<int>(sql, new
            {
                Email = email,
                CustomerID = id
            });

            // TRUE = hợp lệ (không trùng)
            return count == 0;
        }
        private static string ToMD5(string input)
        {
            using var md5 = MD5.Create();
            var bytes = md5.ComputeHash(Encoding.UTF8.GetBytes(input));
            var sb = new StringBuilder();
            foreach (var b in bytes) sb.Append(b.ToString("x2"));
            return sb.ToString();
        }
    }
}