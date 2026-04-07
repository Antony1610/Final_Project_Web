using SV22T1020209.Models.Partner;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SV22T1020209.DataLayers.Interfaces
{
    public interface ISupplierRepository : IGenericRepository<Supplier>
    {
        /// <summary>
        /// Kiểm tra email đã được sử dụng bởi nhà cung cấp khác hay chưa (true = đang dùng)
        /// </summary>
        Task<bool> InUseEmailAsync(string email, int excludeSupplierID = 0);

        /// <summary>
        /// Kiểm tra số điện thoại đã được sử dụng bởi nhà cung cấp khác hay chưa (true = đang dùng)
        /// </summary>
        Task<bool> InUsePhoneAsync(string phone, int excludeSupplierID = 0);
    }
}
