using Dapper;
using Microsoft.Data.SqlClient;
using SV22T1020209.DataLayers.Interfaces;
using SV22T1020209.Models.Common;
using SV22T1020209.Models.Partner;

namespace SV22T1020209.DataLayers.SQLServer
{
    /// <summary>
    /// Lớp cài đặt các thao tác truy xuất dữ liệu đối với bảng Suppliers
    /// trong cơ sở dữ liệu SQL Server.
    /// Lớp này sử dụng Dapper để thực hiện các truy vấn và cài đặt
    /// interface IGenericRepository cho kiểu dữ liệu Supplier.
    /// </summary>
    public class SupplierRepository : ISupplierRepository
    {
        private readonly string _connectionString;

        /// <summary>
        /// Khởi tạo đối tượng SupplierRepository
        /// </summary>
        /// <param name="connectionString">Chuỗi kết nối tới cơ sở dữ liệu SQL Server</param>
        public SupplierRepository(string connectionString)
        {
            _connectionString = connectionString;
        }

        /// <summary>
        /// Bổ sung một nhà cung cấp mới vào cơ sở dữ liệu
        /// </summary>
        /// <param name="data">Thông tin nhà cung cấp cần thêm</param>
        /// <returns>Mã SupplierID của nhà cung cấp vừa được tạo</returns>
        public async Task<int> AddAsync(Supplier data)
        {
            using var connection = new SqlConnection(_connectionString);

            string sql = @"INSERT INTO Suppliers
                           (SupplierName, ContactName, Province, Address, Phone, Email)
                           VALUES
                           (@SupplierName, @ContactName, @Province, @Address, @Phone, @Email);
                           SELECT CAST(SCOPE_IDENTITY() as int);";

            return await connection.ExecuteScalarAsync<int>(sql, data);
        }

        /// <summary>
        /// Xóa một nhà cung cấp khỏi cơ sở dữ liệu dựa vào SupplierID
        /// </summary>
        /// <param name="id">Mã nhà cung cấp cần xóa</param>
        /// <returns>True nếu xóa thành công, ngược lại False</returns>
        public async Task<bool> DeleteAsync(int id)
        {
            using var connection = new SqlConnection(_connectionString);

            string sql = "DELETE FROM Suppliers WHERE SupplierID = @SupplierID";

            int result = await connection.ExecuteAsync(sql, new { SupplierID = id });

            return result > 0;
        }

        /// <summary>
        /// Lấy thông tin của một nhà cung cấp dựa vào SupplierID
        /// </summary>
        /// <param name="id">Mã nhà cung cấp cần lấy</param>
        /// <returns>Đối tượng Supplier nếu tồn tại, ngược lại trả về null</returns>
        public async Task<Supplier?> GetAsync(int id)
        {
            using var connection = new SqlConnection(_connectionString);

            string sql = @"SELECT *
                           FROM Suppliers
                           WHERE SupplierID = @SupplierID";

            return await connection.QueryFirstOrDefaultAsync<Supplier>(sql, new { SupplierID = id });
        }

        /// <summary>
        /// Kiểm tra xem nhà cung cấp có đang được sử dụng trong bảng Products hay không
        /// </summary>
        /// <param name="id">Mã nhà cung cấp cần kiểm tra</param>
        /// <returns>True nếu đang được sử dụng, ngược lại False</returns>
        public async Task<bool> IsUsedAsync(int id)
        {
            using var connection = new SqlConnection(_connectionString);

            string sql = @"SELECT COUNT(*)
                           FROM Products
                           WHERE SupplierID = @SupplierID";

            int count = await connection.ExecuteScalarAsync<int>(sql, new { SupplierID = id });

            return count > 0;
        }

        /// <summary>
        /// Truy vấn danh sách nhà cung cấp theo điều kiện tìm kiếm
        /// và trả về kết quả dưới dạng phân trang
        /// </summary>
        /// <param name="input">Thông tin tìm kiếm và phân trang</param>
        /// <returns>Kết quả phân trang chứa danh sách Supplier</returns>
        public async Task<PagedResult<Supplier>> ListAsync(PaginationSearchInput input)
        {
            using var connection = new SqlConnection(_connectionString);

            var result = new PagedResult<Supplier>()
            {
                Page = input.Page,
                PageSize = input.PageSize
            };

            string condition = "";
            if (!string.IsNullOrWhiteSpace(input.SearchValue))
            {
                condition = @"WHERE SupplierName LIKE @SearchValue
                              OR ContactName LIKE @SearchValue";
            }

            string countSql = $@"SELECT COUNT(*) FROM Suppliers {condition}";
            result.RowCount = await connection.ExecuteScalarAsync<int>(
                countSql,
                new { SearchValue = $"%{input.SearchValue}%" }
            );

            string querySql = $@"
                SELECT *
                FROM Suppliers
                {condition}
                ORDER BY SupplierName
                OFFSET @Offset ROWS
                FETCH NEXT @PageSize ROWS ONLY";

            if (input.PageSize == 0)
            {
                querySql = $@"
                    SELECT *
                    FROM Suppliers
                    {condition}
                    ORDER BY SupplierName";
            }

            var data = await connection.QueryAsync<Supplier>(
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
        /// Cập nhật thông tin của một nhà cung cấp
        /// </summary>
        /// <param name="data">Thông tin nhà cung cấp cần cập nhật</param>
        /// <returns>True nếu cập nhật thành công, ngược lại False</returns>
        public async Task<bool> UpdateAsync(Supplier data)
        {
            using var connection = new SqlConnection(_connectionString);

            string sql = @"UPDATE Suppliers
                           SET SupplierName = @SupplierName,
                               ContactName = @ContactName,
                               Province = @Province,
                               Address = @Address,
                               Phone = @Phone,
                               Email = @Email
                           WHERE SupplierID = @SupplierID";

            int result = await connection.ExecuteAsync(sql, data);

            return result > 0;
        }
        public async Task<bool> InUseEmailAsync(string email, int excludeSupplierID = 0)
        {
            using var connection = new SqlConnection(_connectionString);
            string sql = @"
                SELECT COUNT(*)
                FROM Suppliers
                WHERE LOWER(Email) = @Email
                AND SupplierID <> @ExcludeID";

            int count = await connection.ExecuteScalarAsync<int>(sql, new
            {
                Email = (email ?? "").Trim().ToLowerInvariant(),
                ExcludeID = excludeSupplierID
            });

            return count > 0;
        }

        public async Task<bool> InUsePhoneAsync(string phone, int excludeSupplierID = 0)
        {
            using var connection = new SqlConnection(_connectionString);
            string sql = @"
                SELECT COUNT(*)
                FROM Suppliers
                WHERE Phone = @Phone
                AND SupplierID <> @ExcludeID";

            int count = await connection.ExecuteScalarAsync<int>(sql, new
            {
                Phone = (phone ?? "").Trim(),
                ExcludeID = excludeSupplierID
            });

            return count > 0;
        }
    }
}