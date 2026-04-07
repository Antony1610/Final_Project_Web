using Microsoft.AspNetCore.Mvc;
using SV22T1020209.BusinessLayers;
using SV22T1020209.Models.Common;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace SV22T1020209.Shop.ViewComponents
{
    public class CategoryMenuViewComponent : ViewComponent
    {
        // Hàm Invoke sẽ tự động chạy khi ViewComponent được gọi
        public async Task<IViewComponentResult> InvokeAsync()
        {
            // Gọi Service lấy dữ liệu ở đây (hoàn toàn bằng C#)
            var input = new PaginationSearchInput()
            {
                Page = 1,
                PageSize = ApplicationContext.PageSize,
                SearchValue = ""
            };
            var categories = await CatalogDataService.ListCategoriesAsync(input);
            var data = categories.DataItems;
            // Trả dữ liệu về cho View của Component này
            return View("DefaultHeader", data);
        }
    }
}