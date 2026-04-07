using SV22T1020209.Models.Catalog;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SV22T1020209.DataLayers.Interfaces
{
    public interface ICategoryRepository : IGenericRepository<Category>
    {
        // <summary>
        /// Kiểm tra xem tên loại hàng có bị trùng hay không
        /// </summary>
        /// <param name="categoryName">Tên loại hàng cần kiểm tra</param>
        /// <param name="categoryId">Mã loại hàng (truyền 0 nếu là thêm mới, truyền ID hiện tại nếu là cập nhật)</param>
        /// <returns>True nếu đã tồn tại, False nếu chưa</returns>
        Task<bool> IsNameExistsAsync(string categoryName, int categoryId = 0);
    }
}
