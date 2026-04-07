using Dapper;
using Microsoft.Data.SqlClient;
using SV22T1020209.DataLayers.Interfaces;
using SV22T1020209.Models.Common;
using SV22T1020209.Models.Partner;

namespace SV22T1020209.DataLayers.SQLServer
{
    /// <summary>
    /// Lớp thực hiện các thao tác truy xuất dữ liệu đối với bảng Shippers
    /// trong cơ sở dữ liệu SQL Server.
    /// Lớp này cài đặt interface IGenericRepository cho kiểu dữ liệu Shipper
    /// và sử dụng Dapper để thao tác với cơ sở dữ liệu.
    /// </summary>
    public class ShipperRepository : IShipperRepository
    {
        private readonly string _connectionString;

        /// <summary>
        /// Khởi tạo đối tượng ShipperRepository
        /// </summary>
        /// <param name="connectionString">Chuỗi kết nối đến cơ sở dữ liệu SQL Server</param>
        public ShipperRepository(string connectionString)
        {
            _connectionString = connectionString;
        }

        /// <summary>
        /// Bổ sung một người giao hàng mới vào cơ sở dữ liệu
        /// </summary>
        /// <param name="data">Thông tin người giao hàng cần thêm</param>
        /// <returns>Mã ShipperID của bản ghi vừa được thêm</returns>
        public async Task<int> AddAsync(Shipper data)
        {
            using var connection = new SqlConnection(_connectionString);

            string sql = @"INSERT INTO Shippers(ShipperName, Phone)
                           VALUES(@ShipperName, @Phone);
                           SELECT CAST(SCOPE_IDENTITY() as int);";

            return await connection.ExecuteScalarAsync<int>(sql, data);
        }

        /// <summary>
        /// Xóa một người giao hàng khỏi cơ sở dữ liệu
        /// </summary>
        /// <param name="id">Mã người giao hàng cần xóa</param>
        /// <returns>True nếu xóa thành công, ngược lại False</returns>
        public async Task<bool> DeleteAsync(int id)
        {
            using var connection = new SqlConnection(_connectionString);

            string sql = @"DELETE FROM Shippers
                           WHERE ShipperID = @ShipperID";

            int result = await connection.ExecuteAsync(sql, new { ShipperID = id });

            return result > 0;
        }

        /// <summary>
        /// Lấy thông tin một người giao hàng theo mã ShipperID
        /// </summary>
        /// <param name="id">Mã người giao hàng cần lấy</param>
        /// <returns>Đối tượng Shipper nếu tồn tại, ngược lại trả về null</returns>
        public async Task<Shipper?> GetAsync(int id)
        {
            using var connection = new SqlConnection(_connectionString);

            string sql = @"SELECT *
                           FROM Shippers
                           WHERE ShipperID = @ShipperID";

            return await connection.QueryFirstOrDefaultAsync<Shipper>(sql, new { ShipperID = id });
        }

        /// <summary>
        /// Kiểm tra xem người giao hàng có đang được sử dụng trong bảng Orders hay không
        /// </summary>
        /// <param name="id">Mã người giao hàng cần kiểm tra</param>
        /// <returns>True nếu đang được sử dụng, ngược lại False</returns>
        public async Task<bool> IsUsedAsync(int id)
        {
            using var connection = new SqlConnection(_connectionString);

            string sql = @"SELECT COUNT(*)
                           FROM Orders
                           WHERE ShipperID = @ShipperID";

            int count = await connection.ExecuteScalarAsync<int>(sql, new { ShipperID = id });

            return count > 0;
        }

        /// <summary>
        /// Truy vấn danh sách người giao hàng theo điều kiện tìm kiếm
        /// và trả về kết quả dưới dạng phân trang
        /// </summary>
        /// <param name="input">Thông tin tìm kiếm và phân trang</param>
        /// <returns>Kết quả phân trang chứa danh sách Shipper</returns>
        public async Task<PagedResult<Shipper>> ListAsync(PaginationSearchInput input)
        {
            using var connection = new SqlConnection(_connectionString);

            var result = new PagedResult<Shipper>()
            {
                Page = input.Page,
                PageSize = input.PageSize
            };

            string condition = "";
            if (!string.IsNullOrWhiteSpace(input.SearchValue))
            {
                condition = @"WHERE ShipperName LIKE @SearchValue
                              OR Phone LIKE @SearchValue";
            }

            string countSql = $@"SELECT COUNT(*) FROM Shippers {condition}";
            result.RowCount = await connection.ExecuteScalarAsync<int>(
                countSql,
                new { SearchValue = $"%{input.SearchValue}%" }
            );

            string querySql;

            if (input.PageSize == 0)
            {
                querySql = $@"SELECT *
                              FROM Shippers
                              {condition}
                              ORDER BY ShipperName";
            }
            else
            {
                querySql = $@"SELECT *
                              FROM Shippers
                              {condition}
                              ORDER BY ShipperName
                              OFFSET @Offset ROWS
                              FETCH NEXT @PageSize ROWS ONLY";
            }

            var data = await connection.QueryAsync<Shipper>(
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
        /// Cập nhật thông tin người giao hàng
        /// </summary>
        /// <param name="data">Thông tin người giao hàng cần cập nhật</param>
        /// <returns>True nếu cập nhật thành công, ngược lại False</returns>
        public async Task<bool> UpdateAsync(Shipper data)
        {
            using var connection = new SqlConnection(_connectionString);

            string sql = @"UPDATE Shippers
                           SET ShipperName = @ShipperName,
                               Phone = @Phone
                           WHERE ShipperID = @ShipperID";

            int result = await connection.ExecuteAsync(sql, data);

            return result > 0;
        }
        public async Task<bool> InUsePhoneAsync(string phone, int excludeShipperID = 0)
        {
            using var connection = new SqlConnection(_connectionString);
            string sql = @"
                SELECT COUNT(*)
                FROM Shippers
                WHERE Phone = @Phone
                AND ShipperID <> @ExcludeID";

            int count = await connection.ExecuteScalarAsync<int>(sql, new
            {
                Phone = (phone ?? "").Trim(),
                ExcludeID = excludeShipperID
            });

            return count > 0;
        }
    }
}