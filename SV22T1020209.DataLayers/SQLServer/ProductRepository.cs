using Dapper;
using Microsoft.Data.SqlClient;
using SV22T1020209.DataLayers.Interfaces;
using SV22T1020209.Models.Catalog;
using SV22T1020209.Models.Common;

namespace SV22T1020209.DataLayers.SQLServer
{
    /// <summary>
    /// Lớp thực hiện các thao tác truy xuất dữ liệu đối với bảng Products (Mặt hàng),
    /// bao gồm cả quản lý ảnh và thuộc tính của mặt hàng.
    /// </summary>
    public class ProductRepository : IProductRepository
    {
        private readonly string _connectionString;

        /// <summary>
        /// Hàm khởi tạo
        /// </summary>
        /// <param name="connectionString">Chuỗi kết nối đến SQL Server</param>
        public ProductRepository(string connectionString)
        {
            _connectionString = connectionString;
        }
        public async Task<int> CountAsync()
        {
            using var connection = new SqlConnection(_connectionString);
            return await connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM Products");
        }
        /// <summary>
        /// Tìm kiếm danh sách mặt hàng và trả về kết quả phân trang
        /// </summary>
        /// <param name="input">Thông tin tìm kiếm (tên, loại hàng, nhà cung cấp, khoảng giá...)</param>
        /// <returns>Kết quả phân trang chứa danh sách Product</returns>
        public async Task<PagedResult<Product>> ListAsync(ProductSearchInput input)
        {
            using var connection = new SqlConnection(_connectionString);

            var result = new PagedResult<Product>()
            {
                Page = input.Page,
                PageSize = input.PageSize
            };

            string where = "WHERE 1=1 ";

            if (!string.IsNullOrWhiteSpace(input.SearchValue))
                where += " AND ProductName LIKE @SearchValue";

            if (input.CategoryID > 0)
                where += " AND CategoryID=@CategoryID";

            if (input.SupplierID > 0)
                where += " AND SupplierID=@SupplierID";

            if (input.MinPrice > 0)
                where += " AND Price>=@MinPrice";

            if (input.MaxPrice > 0)
                where += " AND Price<=@MaxPrice";

            var parameters = new
            {
                SearchValue = string.IsNullOrWhiteSpace(input.SearchValue) ? "" : $"%{input.SearchValue}%",
                CategoryID = input.CategoryID,
                SupplierID = input.SupplierID,
                MinPrice = input.MinPrice,
                MaxPrice = input.MaxPrice,
                Offset = input.Offset,
                PageSize = input.PageSize
            };

           
            string countSql = $"SELECT COUNT(*) FROM Products {where}";
            result.RowCount = await connection.ExecuteScalarAsync<int>(countSql, parameters);

            string querySql = $@"SELECT *
                         FROM Products
                         {where}
                         ORDER BY ProductName
                         OFFSET @Offset ROWS
                         FETCH NEXT @PageSize ROWS ONLY";

            var data = await connection.QueryAsync<Product>(querySql, parameters);

            result.DataItems = data.ToList();
            return result;
        }
        /// <summary>
        /// Kiểm tra xem tên mặt hàng đã tồn tại trong CSDL chưa
        /// </summary>
        /// <param name="productName">Tên mặt hàng cần kiểm tra</param>
        /// <param name="productId">Mã mặt hàng (truyền 0 nếu thêm mới, truyền ID hiện tại nếu cập nhật)</param>
        /// <returns>True nếu đã tồn tại, False nếu chưa</returns>
        public async Task<bool> IsNameExistsAsync(string productName, int productId = 0)
        {
            using var connection = new SqlConnection(_connectionString);

            string sql = @"
                SELECT COUNT(1) 
                FROM Products 
                WHERE ProductName = @ProductName 
                  AND ProductID <> @ProductID";

            int count = await connection.ExecuteScalarAsync<int>(sql, new
            {
                ProductName = productName,
                ProductID = productId
            });

            return count > 0;
        }
        /// <summary>
        /// Lấy thông tin chi tiết của một mặt hàng theo ID
        /// </summary>
        /// <param name="productID">Mã mặt hàng</param>
        /// <returns>Đối tượng Product nếu tồn tại, ngược lại trả về null</returns>
        public async Task<Product?> GetAsync(int productID)
        {
            using var connection = new SqlConnection(_connectionString);
            string sql = @"SELECT * FROM Products WHERE ProductID=@productID";
            return await connection.QueryFirstOrDefaultAsync<Product>(sql, new { productID });
        }

        /// <summary>
        /// Thêm mới một mặt hàng vào cơ sở dữ liệu
        /// </summary>
        /// <param name="data">Thông tin mặt hàng cần thêm</param>
        /// <returns>Mã mặt hàng (ProductID) vừa được tạo tự động</returns>
        public async Task<int> AddAsync(Product data)
        {
            using var connection = new SqlConnection(_connectionString);
            string sql = @"INSERT INTO Products(ProductName,ProductDescription,SupplierID,
                            CategoryID,Unit,Price,Photo,IsSelling)
                           VALUES(@ProductName,@ProductDescription,@SupplierID,
                            @CategoryID,@Unit,@Price,@Photo,@IsSelling);
                           SELECT CAST(SCOPE_IDENTITY() as int);";

            return await connection.ExecuteScalarAsync<int>(sql, data);
        }

        /// <summary>
        /// Cập nhật thông tin của mặt hàng hiện có
        /// </summary>
        /// <param name="data">Thông tin mặt hàng cần cập nhật</param>
        /// <returns>True nếu cập nhật thành công, False nếu thất bại</returns>
        public async Task<bool> UpdateAsync(Product data)
        {
            using var connection = new SqlConnection(_connectionString);
            string sql = @"UPDATE Products
                           SET ProductName=@ProductName,
                               ProductDescription=@ProductDescription,
                               SupplierID=@SupplierID,
                               CategoryID=@CategoryID,
                               Unit=@Unit,
                               Price=@Price,
                               Photo=@Photo,
                               IsSelling=@IsSelling
                           WHERE ProductID=@ProductID";

            return await connection.ExecuteAsync(sql, data) > 0;
        }

        /// <summary>
        /// Xóa một mặt hàng khỏi cơ sở dữ liệu theo mã
        /// </summary>
        /// <param name="productID">Mã mặt hàng cần xóa</param>
        /// <returns>True nếu xóa thành công, False nếu thất bại</returns>
        public async Task<bool> DeleteAsync(int productID)
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            using var transaction = connection.BeginTransaction();
            try
            {
                // 1. Xóa tất cả ảnh của mặt hàng trước
                string sqlDeletePhotos = "DELETE FROM ProductPhotos WHERE ProductID = @productID";
                await connection.ExecuteAsync(sqlDeletePhotos, new { productID }, transaction);

                // 2. Xóa tất cả thuộc tính của mặt hàng
                string sqlDeleteAttributes = "DELETE FROM ProductAttributes WHERE ProductID = @productID";
                await connection.ExecuteAsync(sqlDeleteAttributes, new { productID }, transaction);

                // 3. Cuối cùng mới xóa mặt hàng
                string sqlDeleteProduct = "DELETE FROM Products WHERE ProductID = @productID";
                int rowsAffected = await connection.ExecuteAsync(sqlDeleteProduct, new { productID }, transaction);

                // Lưu thay đổi
                transaction.Commit();
                return rowsAffected > 0;
            }
            catch
            {
                // Nếu có lỗi bất kỳ xảy ra (ví dụ mất mạng giữa chừng), hoàn tác lại toàn bộ
                transaction.Rollback();
                return false;
            }
        }

        /// <summary>
        /// Kiểm tra xem một mặt hàng đã có dữ liệu liên quan (như chi tiết đơn hàng) hay chưa
        /// </summary>
        /// <param name="productID">Mã mặt hàng</param>
        /// <returns>True nếu mặt hàng đã được sử dụng (có đơn hàng), False nếu chưa</returns>
        public async Task<bool> IsUsedAsync(int productID)
        {
            using var connection = new SqlConnection(_connectionString);
            string sql = @"SELECT COUNT(*) FROM OrderDetails WHERE ProductID=@productID";
            int count = await connection.ExecuteScalarAsync<int>(sql, new { productID });
            return count > 0;
        }

        /// <summary>
        /// Lấy toàn bộ danh sách thuộc tính (size, màu sắc...) của một mặt hàng
        /// </summary>
        /// <param name="productID">Mã mặt hàng</param>
        /// <returns>Danh sách các ProductAttribute của mặt hàng đó</returns>
        public async Task<List<ProductAttribute>> ListAttributesAsync(int productID)
        {
            using var connection = new SqlConnection(_connectionString);
            string sql = @"SELECT * FROM ProductAttributes
                           WHERE ProductID=@productID
                           ORDER BY DisplayOrder";
            var data = await connection.QueryAsync<ProductAttribute>(sql, new { productID });
            return data.ToList();
        }

        /// <summary>
        /// Lấy thông tin chi tiết một thuộc tính cụ thể của mặt hàng
        /// </summary>
        /// <param name="attributeID">Mã thuộc tính</param>
        /// <returns>Đối tượng ProductAttribute nếu tồn tại, ngược lại trả về null</returns>
        public async Task<ProductAttribute?> GetAttributeAsync(long attributeID)
        {
            using var connection = new SqlConnection(_connectionString);
            string sql = @"SELECT * FROM ProductAttributes
                           WHERE AttributeID=@attributeID";
            return await connection.QueryFirstOrDefaultAsync<ProductAttribute>(sql, new { attributeID });
        }

        /// <summary>
        /// Thêm mới một thuộc tính cho mặt hàng và tự động cập nhật lại tổng tồn kho (RefreshInventory)
        /// </summary>
        /// <param name="data">Thông tin thuộc tính cần thêm</param>
        /// <returns>Mã thuộc tính (AttributeID) vừa được tạo</returns>
        public async Task<long> AddAttributeAsync(ProductAttribute data)
        {
            using var connection = new SqlConnection(_connectionString);
            string sql = @"INSERT INTO ProductAttributes(ProductID,AttributeName,AttributeValue,DisplayOrder,Quantity)
                   VALUES(@ProductID,@AttributeName,@AttributeValue,@DisplayOrder,@Quantity);
                   SELECT CAST(SCOPE_IDENTITY() as bigint);";

            long id = await connection.ExecuteScalarAsync<long>(sql, data);
            await RefreshInventory(data.ProductID, connection);
            return id;
        }

        /// <summary>
        /// Cập nhật thông tin thuộc tính hiện có và cập nhật lại tổng tồn kho của mặt hàng
        /// </summary>
        /// <param name="data">Thông tin thuộc tính cần cập nhật</param>
        /// <returns>True nếu thành công, False nếu thất bại</returns>
        public async Task<bool> UpdateAttributeAsync(ProductAttribute data)
        {
            using var connection = new SqlConnection(_connectionString);
            string sql = @"UPDATE ProductAttributes
                   SET AttributeName=@AttributeName,
                       AttributeValue=@AttributeValue,
                       DisplayOrder=@DisplayOrder,
                       Quantity=@Quantity
                   WHERE AttributeID=@AttributeID";

            int rows = await connection.ExecuteAsync(sql, data);
            if (rows > 0)
            {
                await RefreshInventory(data.ProductID, connection);
                return true;
            }
            return false;
        }

        /// <summary>
        /// Xóa một thuộc tính của mặt hàng và cập nhật lại tổng tồn kho của mặt hàng đó
        /// </summary>
        /// <param name="attributeID">Mã thuộc tính cần xóa</param>
        /// <returns>True nếu xóa thành công, False nếu thất bại</returns>
        public async Task<bool> DeleteAttributeAsync(long attributeID)
        {
            using var connection = new SqlConnection(_connectionString);
            string getProductIdSql = "SELECT ProductID FROM ProductAttributes WHERE AttributeID = @attributeID";
            int productId = await connection.ExecuteScalarAsync<int>(getProductIdSql, new { attributeID });

            string sql = @"DELETE FROM ProductAttributes WHERE AttributeID=@attributeID";
            int rows = await connection.ExecuteAsync(sql, new { attributeID });

            if (rows > 0)
            {
                await RefreshInventory(productId, connection);
                return true;
            }
            return false;
        }


        public async Task<bool> ReduceQuantitySequentiallyAsync(int productID, int quantityToDeduct)
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            using var transaction = connection.BeginTransaction();
            try
            {
                // 1. Lấy danh sách các Thuộc tính (Lô hàng) CÒN TỒN KHO
                string sqlGetAttributes = @"SELECT AttributeID, Quantity 
                                    FROM ProductAttributes 
                                    WHERE ProductID = @ProductID AND Quantity > 0 
                                    ORDER BY AttributeID ASC";

                var attributes = await connection.QueryAsync(sqlGetAttributes, new { ProductID = productID }, transaction);

                int remainingDeduct = quantityToDeduct;

                // 2. Vòng lặp trừ dần vào ProductAttributes
                foreach (var attr in attributes)
                {
                    if (remainingDeduct <= 0) break;

                    int deductAmount = Math.Min((int)attr.Quantity, remainingDeduct);

                    string sqlUpdateAttr = @"UPDATE ProductAttributes 
                                     SET Quantity = Quantity - @DeductAmount 
                                     WHERE AttributeID = @AttributeID";

                    await connection.ExecuteAsync(sqlUpdateAttr,
                        new { DeductAmount = deductAmount, AttributeID = attr.AttributeID },
                        transaction);

                    remainingDeduct -= deductAmount;
                }

                if (remainingDeduct > 0)
                {
                    throw new Exception("Không đủ số lượng tồn kho tổng để xuất!");
                }

                // ----------------------------------------------------------------------
                // 3. THÊM MỚI Ở ĐÂY: Cập nhật lại tổng Quantity cho bảng Products
                // Lấy tổng số lượng hiện tại của tất cả các Attribute cộng lại và gán cho Product
                // ----------------------------------------------------------------------
                string sqlUpdateProduct = @"UPDATE Products 
                                    SET Quantity = (SELECT ISNULL(SUM(Quantity), 0) 
                                                    FROM ProductAttributes 
                                                    WHERE ProductID = @ProductID)
                                    WHERE ProductID = @ProductID";

                await connection.ExecuteAsync(sqlUpdateProduct, new { ProductID = productID }, transaction);

                // Lưu tất cả thay đổi
                transaction.Commit();
                return true;
            }
            catch
            {
                transaction.Rollback();
                return false;
            }
        }

        /// <summary>
        /// Lấy toàn bộ danh sách ảnh trong thư viện ảnh của một mặt hàng
        /// </summary>
        /// <param name="productID">Mã mặt hàng</param>
        /// <returns>Danh sách các ProductPhoto của mặt hàng</returns>
        public async Task<List<ProductPhoto>> ListPhotosAsync(int productID)
        {
            using var connection = new SqlConnection(_connectionString);
            string sql = @"SELECT * FROM ProductPhotos
                           WHERE ProductID=@productID
                           ORDER BY DisplayOrder";
            var data = await connection.QueryAsync<ProductPhoto>(sql, new { productID });
            return data.ToList();
        }

        /// <summary>
        /// Lấy thông tin chi tiết của một tấm ảnh cụ thể theo mã ảnh
        /// </summary>
        /// <param name="photoID">Mã tấm ảnh</param>
        /// <returns>Đối tượng ProductPhoto nếu tồn tại, ngược lại trả về null</returns>
        public async Task<ProductPhoto?> GetPhotoAsync(long photoID)
        {
            using var connection = new SqlConnection(_connectionString);
            string sql = @"SELECT * FROM ProductPhotos WHERE PhotoID=@photoID";
            return await connection.QueryFirstOrDefaultAsync<ProductPhoto>(sql, new { photoID });
        }

        /// <summary>
        /// Thêm mới một tấm ảnh vào thư viện ảnh của mặt hàng
        /// </summary>
        /// <param name="data">Thông tin tấm ảnh</param>
        /// <returns>Mã tấm ảnh (PhotoID) vừa được tạo</returns>
        public async Task<long> AddPhotoAsync(ProductPhoto data)
        {
            using var connection = new SqlConnection(_connectionString);
            string sql = @"INSERT INTO ProductPhotos(ProductID,Photo,Description,DisplayOrder,IsHidden)
                           VALUES(@ProductID,@Photo,@Description,@DisplayOrder,@IsHidden);
                           SELECT CAST(SCOPE_IDENTITY() as bigint);";

            return await connection.ExecuteScalarAsync<long>(sql, data);
        }

        /// <summary>
        /// Cập nhật thông tin tấm ảnh (đổi file ảnh, mô tả, thứ tự...)
        /// </summary>
        /// <param name="data">Thông tin tấm ảnh cần cập nhật</param>
        /// <returns>True nếu thành công, False nếu thất bại</returns>
        public async Task<bool> UpdatePhotoAsync(ProductPhoto data)
        {
            using var connection = new SqlConnection(_connectionString);
            string sql = @"UPDATE ProductPhotos
                           SET Photo=@Photo,
                               Description=@Description,
                               DisplayOrder=@DisplayOrder,
                               IsHidden=@IsHidden
                           WHERE PhotoID=@PhotoID";

            return await connection.ExecuteAsync(sql, data) > 0;
        }

        /// <summary>
        /// Xóa một tấm ảnh khỏi thư viện ảnh của mặt hàng
        /// </summary>
        /// <param name="photoID">Mã tấm ảnh cần xóa</param>
        /// <returns>True nếu xóa thành công, False nếu thất bại</returns>
        public async Task<bool> DeletePhotoAsync(long photoID)
        {
            using var connection = new SqlConnection(_connectionString);
            string sql = @"DELETE FROM ProductPhotos WHERE PhotoID=@photoID";
            return await connection.ExecuteAsync(sql, new { photoID }) > 0;
        }

        /// <summary>
        /// Tính toán lại tổng số lượng tồn kho của mặt hàng dựa trên tổng số lượng của các thuộc tính.
        /// Được sử dụng tự động sau các thao tác Thêm/Sửa/Xóa thuộc tính.
        /// </summary>
        /// <param name="productID">Mã mặt hàng cần cập nhật tổng kho</param>
        /// <param name="connection">Kết nối SQL đang được sử dụng</param>
        private async Task RefreshInventory(int productID, SqlConnection connection)
        {
            string sql = @"UPDATE Products 
                   SET Quantity = (SELECT ISNULL(SUM(Quantity), 0) 
                                   FROM ProductAttributes 
                                   WHERE ProductID = @productID)
                   WHERE ProductID = @productID";
            await connection.ExecuteAsync(sql, new { productID });
        }
    }
}