using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SV22T1020209.BusinessLayers;
using SV22T1020209.Models.Catalog;
using SV22T1020209.Models.Common;
using SV22T1020209.Models.HR;
using SV22T1020209.Models.Partner;
using SV22T1020209.Models.Sales;
using System.Threading.Tasks;

namespace SV22T1020209.Admin.Controllers
{
    /// <summary>
    /// Các chức năng liên quan đến quản lý đơn hàng
    /// </summary>
    [Authorize(Roles = $"{WebUserRoles.Administrator},{WebUserRoles.Sales}")]
    public class OrderController : Controller
    {
        private const String ORDER_SEARCH = "OrderSearchInput";
        private const String PRODUCT_SEARCH_SALE = "SearchProductToSale";
        /// <summary>
        /// Tìm kiếm, hiển thị danh sách đơn hàng
        /// </summary>
        /// <returns></returns>

        private int CurrentEmployeeID
        {
            get
            {
                _ = int.TryParse(User.FindFirst("UserId")?.Value ?? "0", out int id);
                return id;
            }
        }
        public IActionResult Index()
        {
            var input = ApplicationContext.GetSessionData<OrderSearchInput>(ORDER_SEARCH);
            if (input == null)
            {
                input = new OrderSearchInput()
                {
                    Page = 1,
                    PageSize = ApplicationContext.PageSize,
                    Status = 0,
                    DateFrom = null,
                    DateTo = null,
                    SearchValue = ""
                };

            }
            return View(input);
        }


        /// <summary>
        /// Tìm kiếm đơn hàng theo nhiều tiêu chí
        /// </summary>
        /// <param name="status">Trạng thái của đơn hàng</param>
        /// <param name="fromTime">Thời gian bắt đầu tìm kiếm</param>
        /// <param name="toTime">Thời gian kết thúc tìm kiếm</param>
        /// <param name="searchValue">Từ khóa tìm kiếm</param>
        /// <param name="page">Trang hiện tại</param>
        /// <returns></returns>
        public async Task<IActionResult> Search(OrderSearchInput input)
        {
            var result = await SalesDataService.ListOrdersAsync(input);
            ApplicationContext.SetSessionData(ORDER_SEARCH, input);
            return PartialView(result);
        }



        /// <summary>
        /// Thêm mới đơn hàng
        /// </summary>
        /// <returns></returns>
        public IActionResult Create()
        {
            var input = ApplicationContext.GetSessionData<ProductSearchInput>(PRODUCT_SEARCH_SALE);
            if (input == null)
            {
                input = new ProductSearchInput()
                {
                    Page = 1,
                    PageSize = 3,
                    SearchValue = ""
                };
            }
            return View(input);
        }
        /// <summary>
        /// Tìm kiếm và trả về danh sách mặt hàng cần bán
        /// </summary>
        /// <param name="input"></param>
        /// <returns></returns>
        public async Task<IActionResult> SearchProduct(ProductSearchInput input)
        {
            var result = await CatalogDataService.ListProductsAsync(input);
            ApplicationContext.SetSessionData(PRODUCT_SEARCH_SALE, input);
            return View(result);
        }
        /// <summary>
        /// Hiển thị giỏ hàng
        /// </summary>
        /// <returns></returns>
        public IActionResult ShowCart()
        {
            var cart = ShoppingCartService.GetShoppingCart();
            return View(cart);
        }
        /// <summary>
        /// Thêm hàng vào giỏ
        /// </summary>
        /// <param name="productId"></param>
        /// <param name="quantity"></param>
        /// <param name="price"></param>
        /// <returns></returns>
        [HttpPost]
        public async Task<IActionResult> AddToCart(int productId, int quantity, decimal price)
        {
            if (quantity <= 0)
            {
                return Json(new ApiResult(0, "Số lượng không hợp lệ"));
            }
            if (price < 0)
            {
                return Json(new ApiResult(0, "Giá bán không hợp lệ"));
            }

            var product = await CatalogDataService.GetProductAsync(productId);
            if (product == null)
            {
                return Json(new ApiResult(0, "Mặt hàng không tồn tại"));
            }
            if (!product.IsSelling)
            {
                return Json(new ApiResult(0, "Mặt hàng đã ngừng bán"));
            }
            var item = new OrderDetailViewInfo()
            {
                ProductID = productId,
                Quantity = quantity,
                SalePrice = price,
                ProductName = product.ProductName,
                Unit = product.Unit,
                Photo = product.Photo ?? "nophoto.png"
            };
            ShoppingCartService.AddCartItem(item);
            return Json(new ApiResult(1));
        }
        /// <summary>
        /// Hiển thị chi tiết thông tin đơn hàng
        /// </summary>
        /// <param name="id">Mã đơn hàng cần xem chi tiết</param>
        /// <returns></returns>
        public async Task<IActionResult> Detail(int id)
        {
            var data = await SalesDataService.GetOrderAsync(id);
            if (data == null)
                return RedirectToAction("Index");

            var orderDetails = await SalesDataService.ListDetailsAsync(id);
            if (orderDetails != null)
            {
                ViewBag.Details = orderDetails;
            }

            ViewBag.Title = "Chi tiết đơn hàng";

            return View(data);
        }

        /// <summary>
        /// Hiển thị thông tin mặt hàng cần cập nhật trong giỏ hàng
        /// </summary>
        /// <param name="productId">Mã mặt hàng</param>
        /// <returns></returns>
        public IActionResult EditCartItem(int productId = 0)
        {
            var item = ShoppingCartService.GetCartItem(productId);
            return PartialView(item);
        }

        [HttpPost]
        public IActionResult UpdateCartItem(int productId, int quantity, decimal salePrice)
        {
            if (quantity <= 0)
            {
                return Json(new ApiResult(0, "Số lượng không hợp lệ"));
            }

            if (salePrice < 0)
            {
                return Json(new ApiResult(0, "Giá bán không hợp lệ"));
            }
            ShoppingCartService.UpdateCartItem(productId, quantity, salePrice);
            return Json(new ApiResult(1));
        }

        /// <summary>
        /// Xóa một mặt hàng khỏi giỏ hàng
        /// </summary>
        /// <param name="productId">Mã mặt hàng cần xóa</param>
        /// <returns></returns>
        public IActionResult DeleteCartItem(int productId)
        {
            if (Request.Method == "POST")
            {
                ShoppingCartService.RemoveCartItem(productId);
                return Json(new ApiResult(1));
            }
            var item = ShoppingCartService.GetCartItem(productId);
            return PartialView(item);
        }
        /// <summary>
        /// Xóa toàn bộ dữ liệu trong giỏ hàng hiện tại
        /// </summary>
        /// <returns></returns>
        public IActionResult ClearCart()

        {
            if (Request.Method == "POST")
            {
                ShoppingCartService.ClearCart();
                return Json(new ApiResult(1));
            }
            return View();

        }
        public async Task<IActionResult> GetCustomers(string searchValue = "")
        {
            var data = await PartnerDataService.ListCustomersAsync(
                new PaginationSearchInput { Page = 1, PageSize = 0, SearchValue = searchValue });

            return Json(data.DataItems.Select(c => new
            {
                id = c.CustomerID,
                name = c.CustomerName,
                contactName = c.ContactName,
                phone = c.Phone,
                address = c.Address,
                province = c.Province
            }));
        }
        [HttpPost]
        public async Task<IActionResult> CreateOrder(int customerID = 0, string deliveryProvince = "", string deliveryAddress = "")
        {
            var cart = ShoppingCartService.GetShoppingCart();
            if (cart.Count == 0)
            {
                return Json(new ApiResult(0, "Giỏ hàng đang trống"));
            }
            //TODO: Kiểm tra dữ liệu hợp lệ
            if (string.IsNullOrWhiteSpace(deliveryProvince))
                return Json(new ApiResult(0, "Chưa chọn tỉnh/thành"));

            if (string.IsNullOrWhiteSpace(deliveryAddress))
                return Json(new ApiResult(0, "Chưa nhập địa chỉ"));
            // Tạo 1 đơn hàng mới và bổ sung vào CSDL
            int orderID = await SalesDataService.AddOrderAsync(customerID, deliveryProvince, deliveryAddress);
            // Bổ sung chi tiết đơn hàng
            foreach (var item in cart)
            {
                await SalesDataService.AddDetailAsync(new OrderDetail()
                {
                    OrderID = orderID,
                    ProductID = item.ProductID,
                    Quantity = item.Quantity,
                    SalePrice = item.SalePrice,
                    
                });
            }
            // Clear giỏ hàng
            ShoppingCartService.ClearCart();
            //Trả về kết quả thành công với code là mã đơn hàng mới
            return Json(new ApiResult(orderID));
        }
        /// <summary>
        /// Duyệt đơn hàng (Chuyển trạng thái từ đơn hàng mới sang chờ giao hàng)
        /// </summary>
        /// <param name="id">Mã đơn hàng cần duyệt</param>
        /// <returns></returns>
        // GET: Hiển thị modal
        public IActionResult Accept(int id)
        {
            return PartialView(id); // View có Layout = null
        }

        // POST: Xử lý
        // POST: Xử lý duyệt đơn hàng
        [HttpPost]
        public async Task<IActionResult> Accept(int id, IFormCollection form) // Sửa lại thành IFormCollection
        {
            // 1. Đổi trạng thái đơn hàng (Nhớ bỏ comment hàm thực tế của bạn)
            // Ví dụ: Tham số thứ 2 có thể là Mã nhân viên (CurrentEmployeeID) nếu DB yêu cầu
            bool isAccepted = await SalesDataService.AcceptOrderAsync(id, CurrentEmployeeID);
            // bool isAccepted = true; // Dùng để test tạm, test xong nhớ xóa

            if (isAccepted)
            {
                // 2. Lấy chi tiết các mặt hàng trong đơn
                var orderDetails = await SalesDataService.ListDetailsAsync(id);

                if (orderDetails != null && orderDetails.Any())
                {
                    foreach (var item in orderDetails)
                    {
                        // 3. Gọi hàm trừ cuốn chiếu cho từng sản phẩm
                        bool reduceSuccess = await CatalogDataService.ReduceQuantitySequentiallyAsync(item.ProductID, item.Quantity);

                        if (!reduceSuccess)
                        {
                            // Chặn không cho duyệt đơn nếu kho hết hàng
                            TempData["ErrorMessage"] = $"Sản phẩm {item.ProductName} không đủ số lượng tồn kho để xuất!";

                            // Sửa lại thành "Detail" (không có s)
                            return RedirectToAction("Detail", new { id = id });
                        }
                    }
                }

                TempData["SuccessMessage"] = "Duyệt đơn hàng và xuất kho thành công!";
            }

            // Sửa lại thành "Detail" (không có s)
            return RedirectToAction("Detail", new { id = id });
        }



        /// <summary>
        /// Xác nhận chuyển giao đơn hàng cho đơn vị vận chuyển (Chuyển trạng thái sang đang giao)
        /// </summary>
        /// <param name="id">Mã đơn hàng</param>
        /// <returns></returns>
        public async Task<IActionResult> Shipping(int id)
        {
            ViewBag.Shippers = await PartnerDataService.ListShippersAsync(new PaginationSearchInput()
            {
                Page = 1,
                PageSize = 0,
                SearchValue = ""
            }); 
            return PartialView(id);
        }

        [HttpPost]
        public async Task<IActionResult> Shipping(int id, int shipperID)
        {
            try
            {
                if (shipperID == 0)
                {
                    TempData["ErrorMessage"] = "Chưa chọn người giao hàng";
                    return RedirectToAction("Detail", new { id });
                }

                await SalesDataService.ShipOrderAsync(id, shipperID);

                TempData["SuccessMessage"] = "Đã chuyển sang giao hàng";
            }
            catch (Exception)
            {
                TempData["ErrorMessage"] = "Không thể chuyển sang giao hàng";
            }

            return RedirectToAction("Detail", new { id });
        }

        /// <summary>
        /// Ghi nhận đơn hàng đã hoàn tất (Giao hàng thành công và thanh toán xong)
        /// </summary>
        /// <param name="id">Mã đơn hàng</param>
        /// <returns></returns>
        public IActionResult Finish(int id)
        {
            return PartialView(id);
        }

        [HttpPost]
        public async Task<IActionResult> Finish(int id, IFormCollection form)
        {
            try
            {
                await SalesDataService.CompleteOrderAsync(id);
                TempData["SuccessMessage"] = "Đơn hàng đã hoàn tất";
            }
            catch (Exception)
            {
                TempData["ErrorMessage"] = "Không thể hoàn tất đơn hàng";
            }

            return RedirectToAction("Detail", new { id });
        }

        /// <summary>
        /// Từ chối đơn hàng (Ví dụ: hết hàng, không thể cung cấp,...)
        /// </summary>
        /// <param name="id">Mã đơn hàng</param>
        /// <returns></returns>
        public IActionResult Reject(int id)
        {
            return PartialView(id);
        }

        [HttpPost]
        public async Task<IActionResult> Reject(int id, IFormCollection form)
        {
            try
            {
                await SalesDataService.RejectOrderAsync(id, 1);
                TempData["SuccessMessage"] = "Đã từ chối đơn hàng";
            }
            catch (Exception)
            {
                TempData["ErrorMessage"] = "Không thể từ chối đơn hàng";
            }

            return RedirectToAction("Detail", new { id });
        }

        /// <summary>
        /// Hủy đơn hàng (Hủy theo yêu cầu của khách hàng hoặc lý do khác)
        /// </summary>
        /// <param name="id">Mã đơn hàng</param>
        /// <returns></returns>
        public IActionResult Cancel(int id)
        {
            return PartialView(id);
        }

        [HttpPost]
        public async Task<IActionResult> Cancel(int id, IFormCollection form)
        {
            try
            {
                await SalesDataService.CancelOrderAsync(id);
                TempData["SuccessMessage"] = "Đã hủy đơn hàng";
            }
            catch (Exception)
            {
                TempData["ErrorMessage"] = "Không thể hủy đơn hàng";
            }

            return RedirectToAction("Detail", new { id });
        }

        /// <summary>
        /// Xóa vĩnh viễn đơn hàng khỏi hệ thống cơ sở dữ liệu
        /// </summary>
        /// <param name="id">Mã đơn hàng cần xóa</param>
        /// <returns></returns>
        public async Task<IActionResult> Delete(int id)
        {
            return PartialView(id); // hoặc return PartialView(data)
        }

        [HttpPost]
        public async Task<IActionResult> Delete(int id, IFormCollection form)
        {
            await SalesDataService.DeleteOrderAsync(id);
            return RedirectToAction("Index");
        }
    }
}
