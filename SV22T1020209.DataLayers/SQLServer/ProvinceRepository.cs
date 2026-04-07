using Dapper;
using Microsoft.Data.SqlClient;
using SV22T1020209.DataLayers.Interfaces;
using SV22T1020209.Models.DataDictionary;

namespace SV22T1020209.DataLayers.SQLServer
{
    /// <summary>
    /// Lớp thực hiện các thao tác truy xuất dữ liệu đối với bảng Provinces
    /// trong cơ sở dữ liệu SQL Server.
    /// Lớp này cài đặt interface IDataDictionaryRepository cho kiểu dữ liệu Province
    /// và sử dụng Dapper để thực hiện truy vấn dữ liệu.
    /// </summary>
    public class ProvinceRepository : IDataDictionaryRepository<Province>
    {
        private readonly string _connectionString;

        /// <summary>
        /// Khởi tạo đối tượng ProvinceRepository
        /// </summary>
        /// <param name="connectionString">Chuỗi kết nối đến cơ sở dữ liệu SQL Server</param>
        public ProvinceRepository(string connectionString)
        {
            _connectionString = connectionString;
        }

        /// <summary>
        /// Lấy danh sách tất cả các tỉnh/thành trong bảng Provinces
        /// </summary>
        /// <returns>Danh sách các đối tượng Province</returns>
        public async Task<List<Province>> ListAsync()
        {
            using var connection = new SqlConnection(_connectionString);

            string sql = @"SELECT ProvinceName
                           FROM Provinces
                           ORDER BY ProvinceName";

            var data = await connection.QueryAsync<Province>(sql);

            return data.ToList();
        }
    }
}