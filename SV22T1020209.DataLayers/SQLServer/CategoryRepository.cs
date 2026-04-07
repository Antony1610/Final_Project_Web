using Dapper;
using Microsoft.Data.SqlClient;
using SV22T1020209.DataLayers.Interfaces;
using SV22T1020209.Models.Common;
using SV22T1020209.Models.Catalog;

namespace SV22T1020209.DataLayers.SQLServer
{
    /// <summary>
    /// Lớp thực hiện các thao tác truy xuất dữ liệu đối với bảng Categories
    /// trong cơ sở dữ liệu SQL Server.
    /// Lớp này cài đặt interface IGenericRepository cho kiểu dữ liệu Category
    /// và sử dụng Dapper để thực hiện các truy vấn dữ liệu.
    /// </summary>
    public class CategoryRepository : ICategoryRepository
    {
        private readonly string _connectionString;

        /// <summary>
        /// Khởi tạo đối tượng CategoryRepository
        /// </summary>
        /// <param name="connectionString">Chuỗi kết nối đến cơ sở dữ liệu SQL Server</param>
        public CategoryRepository(string connectionString)
        {
            _connectionString = connectionString;
        }

        /// <summary>
        /// Bổ sung một loại hàng mới vào cơ sở dữ liệu
        /// </summary>
        /// <param name="data">Thông tin loại hàng cần thêm</param>
        /// <returns>Mã CategoryID của loại hàng vừa được tạo</returns>
        public async Task<int> AddAsync(Category data)
        {
            using var connection = new SqlConnection(_connectionString);

            string sql = @"INSERT INTO Categories(CategoryName, Description)
                           VALUES(@CategoryName, @Description);
                           SELECT CAST(SCOPE_IDENTITY() as int);";

            return await connection.ExecuteScalarAsync<int>(sql, data);
        }

        /// <summary>
        /// Xóa một loại hàng khỏi cơ sở dữ liệu
        /// </summary>
        /// <param name="id">Mã loại hàng cần xóa</param>
        /// <returns>True nếu xóa thành công, ngược lại False</returns>
        public async Task<bool> DeleteAsync(int id)
        {
            using var connection = new SqlConnection(_connectionString);

            string sql = @"DELETE FROM Categories
                           WHERE CategoryID = @CategoryID";

            int result = await connection.ExecuteAsync(sql, new { CategoryID = id });

            return result > 0;
        }

        /// <summary>
        /// Lấy thông tin một loại hàng theo mã CategoryID
        /// </summary>
        /// <param name="id">Mã loại hàng cần lấy</param>
        /// <returns>Đối tượng Category nếu tồn tại, ngược lại trả về null</returns>
        public async Task<Category?> GetAsync(int id)
        {
            using var connection = new SqlConnection(_connectionString);

            string sql = @"SELECT *
                           FROM Categories
                           WHERE CategoryID = @CategoryID";

            return await connection.QueryFirstOrDefaultAsync<Category>(sql, new { CategoryID = id });
        }

        /// <summary>
        /// Kiểm tra xem loại hàng có đang được sử dụng trong bảng Products hay không
        /// </summary>
        /// <param name="id">Mã loại hàng cần kiểm tra</param>
        /// <returns>True nếu đang được sử dụng, ngược lại False</returns>
        public async Task<bool> IsUsedAsync(int id)
        {
            using var connection = new SqlConnection(_connectionString);

            string sql = @"SELECT COUNT(*)
                           FROM Products
                           WHERE CategoryID = @CategoryID";

            int count = await connection.ExecuteScalarAsync<int>(sql, new { CategoryID = id });

            return count > 0;
        }

        /// <summary>
        /// Truy vấn danh sách loại hàng theo điều kiện tìm kiếm
        /// và trả về kết quả dưới dạng phân trang
        /// </summary>
        /// <param name="input">Thông tin tìm kiếm và phân trang</param>
        /// <returns>Kết quả phân trang chứa danh sách Category</returns>
        public async Task<PagedResult<Category>> ListAsync(PaginationSearchInput input)
        {
            using var connection = new SqlConnection(_connectionString);

            var result = new PagedResult<Category>()
            {
                Page = input.Page,
                PageSize = input.PageSize
            };

            string condition = "";
            if (!string.IsNullOrWhiteSpace(input.SearchValue))
            {
                condition = @"WHERE CategoryName LIKE @SearchValue";
            }

            string countSql = $@"SELECT COUNT(*) FROM Categories {condition}";
            result.RowCount = await connection.ExecuteScalarAsync<int>(
                countSql,
                new { SearchValue = $"%{input.SearchValue}%" }
            );

            string querySql;

            if (input.PageSize == 0)
            {
                querySql = $@"SELECT *
                              FROM Categories
                              {condition}
                              ORDER BY CategoryName";
            }
            else
            {
                querySql = $@"SELECT *
                              FROM Categories
                              {condition}
                              ORDER BY CategoryName
                              OFFSET @Offset ROWS
                              FETCH NEXT @PageSize ROWS ONLY";
            }

            var data = await connection.QueryAsync<Category>(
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
        /// Cập nhật thông tin của một loại hàng
        /// </summary>
        /// <param name="data">Thông tin loại hàng cần cập nhật</param>
        /// <returns>True nếu cập nhật thành công, ngược lại False</returns>
        public async Task<bool> UpdateAsync(Category data)
        {
            using var connection = new SqlConnection(_connectionString);

            string sql = @"UPDATE Categories
                           SET CategoryName = @CategoryName,
                               Description = @Description
                           WHERE CategoryID = @CategoryID";

            int result = await connection.ExecuteAsync(sql, data);

            return result > 0;
        }
        public async Task<bool> IsNameExistsAsync(string categoryName, int categoryId = 0)
        {
            // Sử dụng SqlConnection giống như các hàm khác trong class
            using var connection = new SqlConnection(_connectionString);

            // Câu lệnh SQL đếm số dòng có tên giống với tên nhập vào, 
            // nhưng loại trừ cái ID đang sửa (nếu là cập nhật)
            string sql = @"
        SELECT COUNT(1) 
        FROM Categories 
        WHERE CategoryName = @CategoryName 
          AND CategoryID <> @CategoryID";

            var parameters = new
            {
                CategoryName = categoryName,
                CategoryID = categoryId
            };

            // Nếu COUNT trả về > 0 nghĩa là đã có tên này trong DB
            int count = await connection.ExecuteScalarAsync<int>(sql, parameters);
            return count > 0;
        }
    }
}