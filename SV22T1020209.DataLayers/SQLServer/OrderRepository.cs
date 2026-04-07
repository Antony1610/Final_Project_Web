using Dapper;
using Microsoft.Data.SqlClient;
using SV22T1020209.DataLayers.Interfaces;
using SV22T1020209.Models.Common;
using SV22T1020209.Models.Sales;

namespace SV22T1020209.DataLayers.SQLServer
{
    /// <summary>
    /// Cài đặt các phép xử lý dữ liệu cho Đơn hàng (Order) 
    /// và Chi tiết đơn hàng (OrderDetails) trên SQL Server
    /// </summary>
    public class OrderRepository : IOrderRepository
    {
        private readonly string _connectionString;

        /// <summary>
        /// Hàm khởi tạo
        /// </summary>
        /// <param name="connectionString">Chuỗi kết nối đến cơ sở dữ liệu</param>
        public OrderRepository(string connectionString)
        {
            _connectionString = connectionString;
        }

        // ==========================================================
        // 1. QUẢN LÝ ĐƠN HÀNG (ORDERS)
        // ==========================================================

        /// <summary>
        /// Thêm mới một đơn hàng
        /// </summary>
        /// <param name="data">Thông tin đơn hàng</param>
        /// <returns>Mã đơn hàng vừa được tạo</returns>
        public async Task<int> AddAsync(Order data)
        {
            using var connection = new SqlConnection(_connectionString);
            string sql = @"
                INSERT INTO Orders (CustomerID, OrderTime, DeliveryProvince, DeliveryAddress, EmployeeID, AcceptTime, ShipperID, ShippedTime, FinishedTime, Status)
                VALUES (@CustomerID, @OrderTime, @DeliveryProvince, @DeliveryAddress, @EmployeeID, @AcceptTime, @ShipperID, @ShippedTime, @FinishedTime, @Status);
                SELECT CAST(SCOPE_IDENTITY() AS INT);";

            var parameters = new
            {
                data.CustomerID,
                data.OrderTime,
                data.DeliveryProvince,
                data.DeliveryAddress,
                data.EmployeeID,
                data.AcceptTime,
                data.ShipperID,
                data.ShippedTime,
                data.FinishedTime,
                Status = (int)data.Status
            };

            return await connection.ExecuteScalarAsync<int>(sql, parameters);
        }

        /// <summary>
        /// Xóa một đơn hàng
        /// </summary>
        /// <param name="orderID">Mã đơn hàng cần xóa</param>
        /// <returns>True nếu xóa thành công</returns>
        public async Task<bool> DeleteAsync(int orderID)
        {
            using var connection = new SqlConnection(_connectionString);

            // Xóa chi tiết đơn hàng trước để tránh lỗi khóa ngoại
            string sql = @"
                DELETE FROM OrderDetails WHERE OrderID = @OrderID;
                DELETE FROM Orders WHERE OrderID = @OrderID;";

            int rowsAffected = await connection.ExecuteAsync(sql, new { OrderID = orderID });
            return rowsAffected > 0;
        }

        /// <summary>
        /// Lấy thông tin chi tiết của một đơn hàng
        /// </summary>
        /// <param name="orderID">Mã đơn hàng</param>
        /// <returns>Thông tin đơn hàng kèm thông tin khách hàng, nhân viên và người giao hàng</returns>
        public async Task<OrderViewInfo?> GetAsync(int orderID)
        {
            using var connection = new SqlConnection(_connectionString);

            string sql = @"
                SELECT  o.*, 
                        c.CustomerName, c.ContactName AS CustomerContactName, 
                        c.Address AS CustomerAddress, c.Phone AS CustomerPhone, c.Email AS CustomerEmail,
                        e.FullName AS EmployeeName,
                        s.ShipperName, s.Phone AS ShipperPhone
                FROM    Orders o
                        LEFT JOIN Customers c ON o.CustomerID = c.CustomerID
                        LEFT JOIN Employees e ON o.EmployeeID = e.EmployeeID
                        LEFT JOIN Shippers s ON o.ShipperID = s.ShipperID
                WHERE   o.OrderID = @OrderID";

            return await connection.QueryFirstOrDefaultAsync<OrderViewInfo>(sql, new { OrderID = orderID });
        }

        /// <summary>
        /// Tìm kiếm danh sách đơn hàng theo điều kiện và phân trang
        /// </summary>
        public async Task<PagedResult<OrderViewInfo>> ListAsync(OrderSearchInput input)
        {
            using var connection = new SqlConnection(_connectionString);
            string searchValue = $"%{input.SearchValue}%";

            // Xử lý điều kiện tìm kiếm, trạng thái và khoảng thời gian
            string condition = @"
                (@SearchValue = N'%%' OR c.CustomerName LIKE @SearchValue OR e.FullName LIKE @SearchValue OR s.ShipperName LIKE @SearchValue)
                AND (@Status = 0 OR o.Status = @Status)
                AND (@DateFrom IS NULL OR o.OrderTime >= @DateFrom)
                AND (@DateTo IS NULL OR o.OrderTime <= @DateTo)";

            string countSql = $@"
                SELECT COUNT(*) 
                FROM Orders o
                     LEFT JOIN Customers c ON o.CustomerID = c.CustomerID
                     LEFT JOIN Employees e ON o.EmployeeID = e.EmployeeID
                     LEFT JOIN Shippers s ON o.ShipperID = s.ShipperID
                WHERE {condition}";

            string dataSql = $@"
                SELECT  o.*, 
                        c.CustomerName, c.ContactName AS CustomerContactName, c.Address AS CustomerAddress, c.Phone AS CustomerPhone, c.Email AS CustomerEmail,
                        e.FullName AS EmployeeName,
                        s.ShipperName, s.Phone AS ShipperPhone,
                        ISNULL((
                            SELECT SUM(od.Quantity * od.SalePrice)
                            FROM OrderDetails od
                            WHERE od.OrderID = o.OrderID
                        ), 0) AS TotalAmount
                FROM    Orders o
                        LEFT JOIN Customers c ON o.CustomerID = c.CustomerID
                        LEFT JOIN Employees e ON o.EmployeeID = e.EmployeeID
                        LEFT JOIN Shippers s ON o.ShipperID = s.ShipperID
                WHERE   {condition}
                ORDER BY o.OrderTime DESC";

            if (input.PageSize > 0)
            {
                dataSql += " OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY";
            }

            // Gán giá trị tham số (Quy ước: Nếu input.Status = 0 thì coi như tìm tất cả trạng thái)
            var parameters = new
            {
                SearchValue = searchValue,
                Status = (int)(input.Status ?? 0),
                DateFrom = input.DateFrom,
                DateTo = input.DateTo, // Cẩn thận: Nếu DateTo chỉ có ngày (không có giờ), nên xử lý cộng thêm 23h:59m:59s ở tầng Controller
                Offset = input.Offset,
                PageSize = input.PageSize
            };

            int rowCount = await connection.ExecuteScalarAsync<int>(countSql, parameters);
            var dataItems = await connection.QueryAsync<OrderViewInfo>(dataSql, parameters);

            return new PagedResult<OrderViewInfo>
            {
                Page = input.Page,
                PageSize = input.PageSize,
                RowCount = rowCount,
                DataItems = dataItems.ToList()
            };
        }

        /// <summary>
        /// Cập nhật thông tin đơn hàng
        /// </summary>
        /// <param name="data">Thông tin đơn hàng cần cập nhật</param>
        /// <returns>True nếu cập nhật thành công</returns>
        public async Task<bool> UpdateAsync(Order data)
        {
            using var connection = new SqlConnection(_connectionString);

            string sql = @"
                UPDATE Orders 
                SET CustomerID = @CustomerID,
                    OrderTime = @OrderTime,
                    DeliveryProvince = @DeliveryProvince,
                    DeliveryAddress = @DeliveryAddress,
                    EmployeeID = @EmployeeID,
                    AcceptTime = @AcceptTime,
                    ShipperID = @ShipperID,
                    ShippedTime = @ShippedTime,
                    FinishedTime = @FinishedTime,
                    Status = @Status
                WHERE OrderID = @OrderID";

            int rowsAffected = await connection.ExecuteAsync(sql, data);
            return rowsAffected > 0;
        }

        // ==========================================================
        // 2. QUẢN LÝ CHI TIẾT ĐƠN HÀNG (ORDER DETAILS)
        // ==========================================================

        /// <summary>
        /// Thêm một chi tiết vào đơn hàng
        /// </summary>
        /// <param name="data">Thông tin chi tiết đơn hàng</param>
        /// <returns>True nếu thêm thành công</returns>
        public async Task<bool> AddDetailAsync(OrderDetail data)
        {
            using var connection = new SqlConnection(_connectionString);
            string sql = @"
                INSERT INTO OrderDetails (OrderID, ProductID, AttributeID, Quantity, SalePrice)
                VALUES (@OrderID, @ProductID, @AttributeID, @Quantity, @SalePrice)";

            return await connection.ExecuteAsync(sql, new
            {
                data.OrderID,
                data.ProductID,
                AttributeID = data.AttributeID > 0 ? (long?)data.AttributeID : null,
                data.Quantity,
                data.SalePrice
            }) > 0;
        }

        /// <summary>
        /// Xóa một chi tiết khỏi đơn hàng
        /// </summary>
        /// <param name="orderID">Mã đơn hàng</param>
        /// <param name="productID">Mã mặt hàng</param>
        /// <returns>True nếu xóa thành công</returns>
        public async Task<bool> DeleteDetailAsync(int orderID, int productID)
        {
            using var connection = new SqlConnection(_connectionString);
            string sql = "DELETE FROM OrderDetails WHERE OrderID = @OrderID AND ProductID = @ProductID";

            return await connection.ExecuteAsync(sql, new { OrderID = orderID, ProductID = productID }) > 0;
        }

        /// <summary>
        /// Lấy thông tin chi tiết của một sản phẩm trong đơn hàng
        /// </summary>
        /// <param name="orderID">Mã đơn hàng</param>
        /// <param name="productID">Mã mặt hàng</param>
        /// <returns>Thông tin chi tiết đơn hàng</returns>
        public async Task<OrderDetailViewInfo?> GetDetailAsync(int orderID, int productID)
        {
            using var connection = new SqlConnection(_connectionString);

            string sql = @"
                SELECT  od.*, p.ProductName, p.Unit, p.Photo
                FROM    OrderDetails od
                        JOIN Products p ON od.ProductID = p.ProductID
                WHERE   od.OrderID = @OrderID AND od.ProductID = @ProductID";

            return await connection.QueryFirstOrDefaultAsync<OrderDetailViewInfo>(sql, new { OrderID = orderID, ProductID = productID });
        }

        /// <summary>
        /// Lấy danh sách chi tiết của một đơn hàng
        /// </summary>
        /// <param name="orderID">Mã đơn hàng</param>
        /// <returns>Danh sách chi tiết đơn hàng</returns>
        public async Task<List<OrderDetailViewInfo>> ListDetailsAsync(int orderID)
        {
            using var connection = new SqlConnection(_connectionString);

            string sql = @"
                SELECT  od.*, p.ProductName, p.Unit, p.Photo
                FROM    OrderDetails od
                        JOIN Products p ON od.ProductID = p.ProductID
                WHERE   od.OrderID = @OrderID";

            var result = await connection.QueryAsync<OrderDetailViewInfo>(sql, new { OrderID = orderID });
            return result.ToList();
        }

        /// <summary>
        /// Cập nhật thông tin chi tiết đơn hàng
        /// </summary>
        /// <param name="data">Thông tin chi tiết đơn hàng</param>
        /// <returns>True nếu cập nhật thành công</returns>
        public async Task<bool> UpdateDetailAsync(OrderDetail data)
        {
            using var connection = new SqlConnection(_connectionString);

            string sql = @"
                UPDATE OrderDetails 
                SET Quantity = @Quantity,
                    SalePrice = @SalePrice
                WHERE OrderID = @OrderID AND ProductID = @ProductID";

            return await connection.ExecuteAsync(sql, data) > 0;
        }
        public async Task<int> CountAsync()
        {
            using var connection = new SqlConnection(_connectionString);
            return await connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM Orders");
        }

        public async Task<decimal> GetTodayRevenueAsync()
        {
            using var connection = new SqlConnection(_connectionString);
            string sql = @"
                SELECT ISNULL(SUM(od.Quantity * od.SalePrice), 0)
                FROM Orders o
                JOIN OrderDetails od ON o.OrderID = od.OrderID
                WHERE o.Status = @CompletedStatus
                  AND CAST(o.FinishedTime AS DATE) = CAST(GETDATE() AS DATE)";
            return await connection.ExecuteScalarAsync<decimal>(sql, new { CompletedStatus = (int)OrderStatusEnum.Completed });
        }

        public async Task<List<PendingOrderItem>> ListPendingOrdersAsync()
        {
            using var connection = new SqlConnection(_connectionString);
            string sql = @"
                SELECT TOP 10
                       o.OrderID,
                       ISNULL(c.CustomerName, N'Khách vãng lai') AS CustomerName,
                       o.OrderTime,
                       ISNULL(SUM(od.Quantity * od.SalePrice), 0) AS TotalAmount,
                       o.Status
                FROM Orders o
                LEFT JOIN Customers c ON o.CustomerID = c.CustomerID
                LEFT JOIN OrderDetails od ON o.OrderID = od.OrderID
                WHERE o.Status IN (@NewStatus, @ShippingStatus)
                GROUP BY o.OrderID, c.CustomerName, o.OrderTime, o.Status
                ORDER BY o.OrderTime DESC";

            var data = await connection.QueryAsync<PendingOrderItem>(sql, new
            {
                NewStatus = (int)OrderStatusEnum.New,
                ShippingStatus = (int)OrderStatusEnum.Shipping
            });
            return data.ToList();
        }

        public async Task<List<TopProductItem>> ListTopProductsAsync(int top = 5)
        {
            using var connection = new SqlConnection(_connectionString);
            string sql = @"
                SELECT TOP (@Top)
                       od.ProductID,
                       p.ProductName,
                       SUM(od.Quantity) AS SoldQuantity
                FROM OrderDetails od
                JOIN Orders o ON od.OrderID = o.OrderID
                JOIN Products p ON od.ProductID = p.ProductID
                WHERE o.Status = @CompletedStatus
                GROUP BY od.ProductID, p.ProductName
                ORDER BY SUM(od.Quantity) DESC, p.ProductName";

            var data = await connection.QueryAsync<TopProductItem>(sql, new
            {
                Top = top <= 0 ? 5 : top,
                CompletedStatus = (int)OrderStatusEnum.Completed
            });
            return data.ToList();
        }

        public async Task<List<decimal>> ListRevenueByMonthsAsync(int year)
        {
            using var connection = new SqlConnection(_connectionString);
            string sql = @"
                SELECT MONTH(o.FinishedTime) AS [Month],
                       ISNULL(SUM(od.Quantity * od.SalePrice), 0) AS Revenue
                FROM Orders o
                JOIN OrderDetails od ON o.OrderID = od.OrderID
                WHERE o.Status = @CompletedStatus
                  AND YEAR(o.FinishedTime) = @Year
                GROUP BY MONTH(o.FinishedTime)
                ORDER BY [Month]";

            var rows = await connection.QueryAsync<(int Month, decimal Revenue)>(sql, new
            {
                CompletedStatus = (int)OrderStatusEnum.Completed,
                Year = year
            });

            var result = Enumerable.Repeat(0m, 12).ToList();
            foreach (var row in rows)
            {
                if (row.Month >= 1 && row.Month <= 12)
                    result[row.Month - 1] = row.Revenue;
            }
            return result;
        }
        public async Task<int> InitOrderAsync(Order order, List<OrderDetail> details)
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();
            using var transaction = connection.BeginTransaction();
            try
            {
                string insertOrderSql = @"
                    INSERT INTO Orders (
    CustomerID, OrderTime, DeliveryProvince, DeliveryAddress, 
    EmployeeID, AcceptTime, ShipperID, ShippedTime, FinishedTime, 
    Status, Note
)
VALUES (
    @CustomerID, @OrderTime, @DeliveryProvince, @DeliveryAddress, 
    @EmployeeID, @AcceptTime, @ShipperID, @ShippedTime, @FinishedTime, 
    @Status, @Note
); SELECT @@IDENTITY;";

                int orderID = await connection.ExecuteScalarAsync<int>(insertOrderSql, new
                {
                    order.CustomerID,
                    order.OrderTime,
                    order.DeliveryProvince,
                    order.DeliveryAddress,
                    order.EmployeeID,
                    order.AcceptTime,
                    order.ShipperID,
                    order.ShippedTime,
                    order.FinishedTime,
                    Status = (int)order.Status,
                    order.Note
                }, transaction);

                foreach (var item in details)
                {
                    string detailSql = @"
                        INSERT INTO OrderDetails (OrderID, ProductID, AttributeID, Quantity, SalePrice)
                        VALUES (@OrderID, @ProductID, @AttributeID, @Quantity, @SalePrice)";
                    int detailRows = await connection.ExecuteAsync(detailSql, new
                    {
                        OrderID = orderID,
                        item.ProductID,
                        AttributeID = (long?)null,
                        item.Quantity,
                        item.SalePrice
                    }, transaction);

                    if (detailRows == 0)
                    {
                        transaction.Rollback();
                        return 0;
                    }
                }

                transaction.Commit();
                return orderID;
            }
            catch
            {
                transaction.Rollback();
                return 0;
            }
        }

        public async Task<PagedResult<OrderViewInfo>> ListByCustomerAsync(int customerID, int status)
        {
            using (var connection = new SqlConnection(_connectionString))
            {
                await connection.OpenAsync();

                int page = 1;
                int pageSize = 10;
                int offset = (page - 1) * pageSize;

                var parameters = new
                {
                    CustomerID = customerID,
                    Status = status,
                    Offset = offset,
                    PageSize = pageSize
                };

                var data = (await connection.QueryAsync<OrderViewInfo>(@"
            SELECT 
                o.*,

                -- Customer
                c.CustomerName,
                c.ContactName AS CustomerContactName,
                c.Email AS CustomerEmail,
                c.Phone AS CustomerPhone,
                c.Address AS CustomerAddress,

                -- Employee
                e.FullName AS EmployeeName,

                -- Shipper
                s.ShipperName,
                s.Phone AS ShipperPhone

            FROM Orders o
            LEFT JOIN Customers c ON o.CustomerID = c.CustomerID
            LEFT JOIN Employees e ON o.EmployeeID = e.EmployeeID
            LEFT JOIN Shippers s ON o.ShipperID = s.ShipperID

            WHERE o.CustomerID = @CustomerID
                AND (@Status = 0 OR o.Status = @Status)

            ORDER BY o.OrderTime DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
        ", parameters)).ToList();

                int count = await connection.ExecuteScalarAsync<int>(@"
            SELECT COUNT(*)
            FROM Orders o
            WHERE o.CustomerID = @CustomerID
                AND (@Status = 0 OR o.Status = @Status);
        ", parameters);

                return new PagedResult<OrderViewInfo>
                {
                    Page = page,
                    PageSize = pageSize,
                    RowCount = count,
                    DataItems = data
                };
            }
        }
    }
}