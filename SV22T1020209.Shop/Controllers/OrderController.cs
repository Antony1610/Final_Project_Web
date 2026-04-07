using Microsoft.AspNetCore.Mvc;
using SV22T1020209.Admin;
using SV22T1020209.BusinessLayers;
using SV22T1020209.Models.Common;
using SV22T1020209.Models.Sales;
using SV22T1020209.Shop.Models;
using System.Security.Claims;

namespace SV22T1020209.Shop.Controllers
{
    public class OrderController : Controller
    {
        private WebUserData? CurrentUser
        {
            get
            {
                // Nếu chưa đăng nhập (không có Cookie) thì trả về null
                if (!User.Identity!.IsAuthenticated) return null;

                return new WebUserData
                {
                    CustomerID = Convert.ToInt32(User.FindFirstValue("CustomerID")),
                    CustomerName = User.FindFirstValue(ClaimTypes.Name) ?? "",
                    Email = User.FindFirstValue(ClaimTypes.Email) ?? "",
                    Phone = User.FindFirstValue(ClaimTypes.MobilePhone) ?? "",
                    Address = User.FindFirstValue(ClaimTypes.StreetAddress) ?? "",
                    Province = User.FindFirstValue(ClaimTypes.StateOrProvince) ?? ""
                };
            }
        }

        #region GIỎ HÀNG (SHOPPING CART)

        public IActionResult ShowCart()
        {
            var cart = ShoppingCartService.GetShoppingCart();
            return View(cart);
        }

        [HttpGet]
        public IActionResult GetCartCount()
        {
            int count = ShoppingCartService.CountCartItem();
            return Json(new { count });
        }
        [HttpPost]
        public async Task<IActionResult> AddToCart(int productId, int quantity = 1)
        {
            var user = CurrentUser;
            if (user == null)
                return Json(new ApiResult(0, "NOT_LOGIN"));

            if (quantity <= 0) quantity = 1;

            var product = await CatalogDataService.GetProductAsync(productId);
            if (product == null)
                return Json(new ApiResult(0, "Sản phẩm không tồn tại"));

            if (!product.IsSelling)
                return Json(new ApiResult(0, "Sản phẩm đã ngừng bán"));

            if (product.Quantity <= 0)
                return Json(new ApiResult(0, "OUT_OF_STOCK"));

            // ✅ Kiểm tra số lượng trong giỏ + muốn thêm có vượt tồn kho không
            var existingItem = ShoppingCartService.GetCartItem(productId);
            int currentQtyInCart = existingItem?.Quantity ?? 0;
            int newQty = currentQtyInCart + quantity;

            if (newQty > product.Quantity)
                return Json(new ApiResult(0, $"Sản phẩm này chỉ còn [{product.Quantity - currentQtyInCart}] cái có thể thêm"));

            var item = new OrderDetailViewInfo()
            {
                ProductID = product.ProductID,
                ProductName = product.ProductName,
                Photo = product.Photo ?? "nophoto.png",
                Unit = product.Unit,
                Quantity = quantity,
                SalePrice = product.Price
            };

            ShoppingCartService.AddCartItem(item);
            return Json(new ApiResult(1, "Thêm vào giỏ hàng thành công"));
        }

        [HttpPost]
        public IActionResult UpdateCartItem(int productId, int quantity)
        {
            if (quantity <= 0)
                return Json(new ApiResult(0, "Số lượng không hợp lệ"));

            var item = ShoppingCartService.GetCartItem(productId);
            if (item != null)
            {
                ShoppingCartService.UpdateCartItem(productId, quantity, item.SalePrice);
                return Json(new ApiResult(1));
            }
            return Json(new ApiResult(0, "Sản phẩm không có trong giỏ hàng"));
        }

        public IActionResult RemoveFromCart(int id)
        {
            if (Request.Method == "POST")
            {
                ShoppingCartService.RemoveCartItem(id);
                return RedirectToAction("ShowCart");
            }

            var item = ShoppingCartService.GetCartItem(id);
            if (item == null) return NotFound();
            return PartialView("ConfirmDelete", item);
        }

        public IActionResult ClearCart()
        {
            if (Request.Method == "POST")
            {
                ShoppingCartService.ClearCart();
                return RedirectToAction("ShowCart");
            }
            return PartialView("ConfirmClear");
        }

        #endregion

        #region THANH TOÁN & ĐẶT HÀNG (CHECKOUT)

        public IActionResult Checkout()
        {
            var user = CurrentUser;
            if (user == null) return RedirectToAction("Login", "Account", new { returnUrl = "/Order/Checkout" });

            var cart = ShoppingCartService.GetShoppingCart();
            if (cart.Count == 0) return RedirectToAction("ShowCart");

            ViewBag.UserAddress = user.Address;
            ViewBag.UserProvince = user.Province;
            return View(cart);
        }

        [HttpPost]
        //[ValidateAntiForgeryToken]
        public async Task<IActionResult> PlaceOrder(string province, string address, string? customerNote)
        {
            // 1. Kiểm tra đăng nhập
            var user = CurrentUser;
            if (user == null)
                return RedirectToAction("Login", "Account", new { returnUrl = "/Order/Checkout" });

            // 2. Lấy giỏ hàng
            var cart = ShoppingCartService.GetShoppingCart();
            if (cart.Count == 0)
                return RedirectToAction("ShowCart");

            // 3. Validate form
            if (string.IsNullOrWhiteSpace(province))
            {
                ModelState.AddModelError("province", "Vui lòng nhập Tỉnh/Thành phố.");
            }
            if (string.IsNullOrWhiteSpace(address))
            {
                ModelState.AddModelError("address", "Vui lòng nhập địa chỉ chi tiết.");
            }

            if (!ModelState.IsValid)
            {
                ViewBag.UserAddress = address;
                ViewBag.UserProvince = province;
                return View("Checkout", cart); // Trả lại form nếu lỗi
            }

            // 4. Chuẩn bị OrderDetail
            var details = new List<OrderDetail>();
            foreach (var item in cart)
            {
                var product = await CatalogDataService.GetProductAsync(item.ProductID);
                if (product == null || !product.IsSelling)
                {
                    ModelState.AddModelError("", $"Sản phẩm '{item.ProductName}' đã ngừng bán.");
                    return View("Checkout", cart);
                }
                if (item.Quantity > product.Quantity)
                {
                    ModelState.AddModelError("", $"Sản phẩm '{item.ProductName}' không đủ tồn kho.");
                    return View("Checkout", cart);
                }

                details.Add(new OrderDetail
                {
                    ProductID = item.ProductID,
                    Quantity = item.Quantity,
                    SalePrice = item.SalePrice > 0 ? item.SalePrice : product.Price
                });
            }

            try
            {
                // 5. Tạo đơn hàng
                var order = new Order
                {
                    CustomerID = user.CustomerID,
                    DeliveryProvince = province.Trim(),
                    DeliveryAddress = address.Trim(),
                    OrderTime = DateTime.Now,
                    Status = OrderStatusEnum.New,
                    Note = customerNote?.Trim()
                };

                int orderID = await SalesDataService.CreateOrderAsync(order, details);

                if (orderID > 0)
                {
                    // Xóa giỏ hàng
                    ShoppingCartService.ClearCart();

                    // Redirect đến trang OrderSuccess
                    return RedirectToAction("OrderSuccess", new { id = orderID });
                }

                ModelState.AddModelError("", "Không thể lưu đơn hàng vào Database.");
                return View("Checkout", cart);
            }
            catch (Exception ex)
            {
                ModelState.AddModelError("", "Lỗi hệ thống: " + ex.Message);
                return View("Checkout", cart);
            }
        }

        public IActionResult OrderSuccess(int id)
        {
            if (id <= 0) return RedirectToAction("Index", "Home");
            ViewBag.OrderID = id;
            return View();
        }

        #endregion

        #region LỊCH SỬ ĐƠN HÀNG (HISTORY)

        /// <summary>
        /// Xem danh sách đơn hàng đã mua
        /// </summary>
        public async Task<IActionResult> History(int page = 1, int status = 0)
        {
            var user = CurrentUser;
            if (user == null)
                return RedirectToAction("Login", "Account");

            var data = await SalesDataService.ListByCustomerAsync(
                user.CustomerID,
                status
            );

            ViewBag.Status = status;
            return View(data);
        }

        public async Task<IActionResult> OrderDetail(int id)
        {
            var user = CurrentUser;
            if (user == null) return RedirectToAction("Login", "Account");

            var order = await SalesDataService.GetOrderAsync(id);

            // Bảo mật: Nếu đơn hàng không tồn tại hoặc không thuộc về User này
            if (order == null || order.CustomerID != user.CustomerID)
                return RedirectToAction("History");

            var orderDetails = await SalesDataService.ListDetailsAsync(id);
            ViewBag.OrderInfo = order;
            return View(orderDetails);
        }

        #endregion
    }
}