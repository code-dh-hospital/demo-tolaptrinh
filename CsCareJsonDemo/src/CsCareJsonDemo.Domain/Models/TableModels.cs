using Newtonsoft.Json;

namespace CsCareJsonDemo.Domain.Models
{
    // Bảng current.dmbenhnhan
    public class BenhNhanModel
    {
        [JsonProperty("mabn")] public string Mabn { get; set; }
        [JsonProperty("hoten")] public string Hoten { get; set; }
        [JsonProperty("ngaysinh")] public string Ngaysinh { get; set; }
        [JsonProperty("gioitinh")] public string Gioitinh { get; set; }
    }

    // Bảng current.qtdieutri (khóa liên kết mabn + makb + maba)
    public class QtDieuTriModel
    {
        [JsonProperty("mabn")] public string Mabn { get; set; }
        [JsonProperty("makb")] public string Makb { get; set; }
        [JsonProperty("maba")] public string Maba { get; set; }
        [JsonProperty("iddienbien")] public long Iddienbien { get; set; }
        [JsonProperty("makhoa")] public string Makhoa { get; set; }
        [JsonProperty("tenkhoa")] public string Tenkhoa { get; set; }
        [JsonProperty("phong")] public string Phong { get; set; }
        [JsonProperty("giuong")] public string Giuong { get; set; }
        [JsonProperty("ngayvaovien")] public string Ngayvaovien { get; set; }
        [JsonProperty("chandoan")] public string Chandoan { get; set; }
    }

    // Bảng current.dmnhanvien
    public class NhanVienModel
    {
        [JsonProperty("manv")] public string Manv { get; set; }
        [JsonProperty("holot")] public string Holot { get; set; }
        [JsonProperty("ten")] public string Ten { get; set; }
        [JsonProperty("taikhoan")] public string Taikhoan { get; set; }
        [JsonProperty("hocham")] public string Hocham { get; set; }

        public string HienThi()
        {
            var full = ((Hocham ?? string.Empty) + " " + (Holot ?? string.Empty) + " " + (Ten ?? string.Empty));
            return full.Trim();
        }
    }
}
