using Dapper;
using Microsoft.Data.SqlClient;
using SV22T1020209.DataLayers.Interfaces;
using SV22T1020209.Models.Common;
using SV22T1020209.Models.HR;
using System.Security.Cryptography;
using System.Text;

namespace SV22T1020209.DataLayers.SQLServer
{
    /// <summary>
    /// Lớp thực hiện các thao tác truy xuất dữ liệu đối với bảng Employees
    /// trong cơ sở dữ liệu SQL Server.
    /// Lớp này cài đặt interface IEmployeeRepository và sử dụng Dapper
    /// để thực hiện các thao tác với dữ liệu.
    /// </summary>
    public class EmployeeRepository : IEmployeeRepository
    {
        private readonly string _connectionString;

        /// <summary>
        /// Khởi tạo đối tượng EmployeeRepository
        /// </summary>
        /// <param name="connectionString">Chuỗi kết nối đến cơ sở dữ liệu</param>
        public EmployeeRepository(string connectionString)
        {
            _connectionString = connectionString;
        }

        /// <summary>
        /// Thêm mới một nhân viên vào cơ sở dữ liệu
        /// </summary>
        /// <param name="data">Thông tin nhân viên cần thêm</param>
        /// <returns>Mã EmployeeID của nhân viên vừa được thêm</returns>
        public async Task<int> AddAsync(Employee data)
        {
            using var connection = new SqlConnection(_connectionString);

            string sql = @"INSERT INTO Employees
                           (FullName, BirthDate, Address, Phone, Email, Photo, IsWorking)
                           VALUES
                           (@FullName, @BirthDate, @Address, @Phone, @Email, @Photo, @IsWorking);
                           SELECT CAST(SCOPE_IDENTITY() as int);";

            return await connection.ExecuteScalarAsync<int>(sql, data);
        }

        /// <summary>
        /// Xóa một nhân viên khỏi cơ sở dữ liệu
        /// </summary>
        /// <param name="id">Mã nhân viên cần xóa</param>
        /// <returns>True nếu xóa thành công, ngược lại False</returns>
        public async Task<bool> DeleteAsync(int id)
        {
            using var connection = new SqlConnection(_connectionString);

            string sql = @"DELETE FROM Employees
                           WHERE EmployeeID = @EmployeeID";

            int result = await connection.ExecuteAsync(sql, new { EmployeeID = id });

            return result > 0;
        }

        /// <summary>
        /// Lấy thông tin của một nhân viên theo EmployeeID
        /// </summary>
        /// <param name="id">Mã nhân viên cần lấy</param>
        /// <returns>Đối tượng Employee nếu tồn tại, ngược lại trả về null</returns>
        public async Task<Employee?> GetAsync(int id)
        {
            using var connection = new SqlConnection(_connectionString);

            // Đã sửa: Bổ sung thêm RoleNames vào câu lệnh SELECT
            string sql = @"SELECT EmployeeID, FullName, BirthDate, Address,
                                  Phone, Email, Photo, IsWorking, RoleNames
                           FROM Employees
                           WHERE EmployeeID = @EmployeeID";

            return await connection.QueryFirstOrDefaultAsync<Employee>(sql, new { EmployeeID = id });
        }

        /// <summary>
        /// Kiểm tra xem nhân viên có đang được sử dụng trong bảng Orders hay không
        /// </summary>
        /// <param name="id">Mã nhân viên cần kiểm tra</param>
        /// <returns>True nếu đang được sử dụng, ngược lại False</returns>
        public async Task<bool> IsUsedAsync(int id)
        {
            using var connection = new SqlConnection(_connectionString);

            string sql = @"SELECT COUNT(*)
                           FROM Orders
                           WHERE EmployeeID = @EmployeeID";

            int count = await connection.ExecuteScalarAsync<int>(sql, new { EmployeeID = id });

            return count > 0;
        }

        /// <summary>
        /// Truy vấn danh sách nhân viên theo điều kiện tìm kiếm
        /// và trả về kết quả dưới dạng phân trang
        /// </summary>
        /// <param name="input">Thông tin tìm kiếm và phân trang</param>
        /// <returns>Kết quả phân trang chứa danh sách Employee</returns>
        public async Task<PagedResult<Employee>> ListAsync(PaginationSearchInput input)
        {
            using var connection = new SqlConnection(_connectionString);

            var result = new PagedResult<Employee>()
            {
                Page = input.Page,
                PageSize = input.PageSize
            };

            string condition = "";
            if (!string.IsNullOrWhiteSpace(input.SearchValue))
            {
                condition = @"WHERE FullName LIKE @SearchValue
                              OR Phone LIKE @SearchValue
                              OR Email LIKE @SearchValue";
            }

            string countSql = $@"SELECT COUNT(*) FROM Employees {condition}";
            result.RowCount = await connection.ExecuteScalarAsync<int>(
                countSql,
                new { SearchValue = $"%{input.SearchValue}%" });

            string querySql;

            if (input.PageSize == 0)
            {
                querySql = $@"SELECT EmployeeID, FullName, BirthDate, Address,
                                     Phone, Email, Photo, IsWorking
                              FROM Employees
                              {condition}
                              ORDER BY FullName";
            }
            else
            {
                querySql = $@"SELECT EmployeeID, FullName, BirthDate, Address,
                                     Phone, Email, Photo, IsWorking
                              FROM Employees
                              {condition}
                              ORDER BY FullName
                              OFFSET @Offset ROWS
                              FETCH NEXT @PageSize ROWS ONLY";
            }

            var data = await connection.QueryAsync<Employee>(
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
        /// Cập nhật thông tin nhân viên
        /// </summary>
        /// <param name="data">Thông tin nhân viên cần cập nhật</param>
        /// <returns>True nếu cập nhật thành công, ngược lại False</returns>
        public async Task<bool> UpdateAsync(Employee data)
        {
            using var connection = new SqlConnection(_connectionString);

            string sql = @"UPDATE Employees
                           SET FullName = @FullName,
                               BirthDate = @BirthDate,
                               Address = @Address,
                               Phone = @Phone,
                               Email = @Email,
                               Photo = @Photo,
                               IsWorking = @IsWorking
                           WHERE EmployeeID = @EmployeeID";

            int result = await connection.ExecuteAsync(sql, data);

            return result > 0;
        }

        /// <summary>
        /// Kiểm tra tính hợp lệ của email nhân viên
        /// </summary>
        /// <param name="email">Email cần kiểm tra</param>
        /// <param name="id">
        /// Nếu id = 0: kiểm tra email của nhân viên mới
        /// Nếu id khác 0: kiểm tra email khi cập nhật (loại trừ chính nhân viên đó)
        /// </param>
        /// <returns>True nếu email hợp lệ, ngược lại False</returns>
        public async Task<bool> ValidateEmailAsync(string email, int id = 0)
        {
            using var connection = new SqlConnection(_connectionString);

            string sql;

            if (id == 0)
            {
                sql = @"SELECT COUNT(*) 
                        FROM Employees
                        WHERE Email = @Email";
            }
            else
            {
                sql = @"SELECT COUNT(*)
                        FROM Employees
                        WHERE Email = @Email AND EmployeeID <> @EmployeeID";
            }

            int count = await connection.ExecuteScalarAsync<int>(sql, new
            {
                Email = email,
                EmployeeID = id
            });

            return count == 0;
        }
        public async Task<bool> InUseEmailAsync(string email, int excludeEmployeeID = 0)
        {
            using var connection = new SqlConnection(_connectionString);
            string sql = @"
                SELECT COUNT(*)
                FROM Employees
                WHERE LOWER(Email) = @Email
                AND EmployeeID <> @ExcludeID";

            int count = await connection.ExecuteScalarAsync<int>(sql, new
            {
                Email = (email ?? "").Trim().ToLowerInvariant(),
                ExcludeID = excludeEmployeeID
            });

            return count > 0;
        }

        public async Task<bool> InUsePhoneAsync(string phone, int excludeEmployeeID = 0)
        {
            using var connection = new SqlConnection(_connectionString);
            string sql = @"
                SELECT COUNT(*)
                FROM Employees
                WHERE Phone = @Phone
                AND EmployeeID <> @ExcludeID";

            int count = await connection.ExecuteScalarAsync<int>(sql, new
            {
                Phone = (phone ?? "").Trim(),
                ExcludeID = excludeEmployeeID
            });

            return count > 0;
        }

        public async Task<bool> UpdateRolesAsync(int employeeID, string roleNames)
        {
            using var connection = new SqlConnection(_connectionString);
            string sql = @"
                UPDATE Employees
                SET RoleNames = @RoleNames
                WHERE EmployeeID = @EmployeeID";

            return await connection.ExecuteAsync(sql, new
            {
                EmployeeID = employeeID,
                RoleNames = roleNames
            }) > 0;
        }
        public async Task<int> AddWithPasswordAsync(Employee data, string password)
        {
            using var connection = new SqlConnection(_connectionString);
            string sql = @"
                INSERT INTO Employees (FullName, BirthDate, Address, Phone, Email, Photo, IsWorking, RoleNames, Password)
                VALUES (@FullName, @BirthDate, @Address, @Phone, @Email, @Photo, @IsWorking, @RoleNames, @Password);
                SELECT CAST(SCOPE_IDENTITY() AS INT);";

            return await connection.ExecuteScalarAsync<int>(sql, new
            {
                FullName = (data.FullName ?? "").Trim(),
                data.BirthDate,
                Address = (data.Address ?? "").Trim(),
                Phone = (data.Phone ?? "").Trim(),
                Email = (data.Email ?? "").Trim().ToLowerInvariant(),
                Photo = (data.Photo ?? "").Trim(),
                IsWorking = data.IsWorking,
                RoleNames = (data.RoleNames ?? "").Trim(),
                Password = ToMD5((password ?? "").Trim())
            });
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