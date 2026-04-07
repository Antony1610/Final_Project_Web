using SV22T1020209.Models.Partner;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SV22T1020209.DataLayers.Interfaces
{
    public interface IShipperRepository : IGenericRepository<Shipper>
    {
        /// <summary>
        /// Kiểm tra số điện thoại đã được sử dụng bởi người giao hàng khác hay chưa (true = đang dùng)
        /// </summary>
        Task<bool> InUsePhoneAsync(string phone, int excludeShipperID = 0);
    }
}
