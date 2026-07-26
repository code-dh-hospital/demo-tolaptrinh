using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CsCareJsonDemo.Domain.Models
{
    // Bảng cs_dm_nhom
    public class NhomModel
    {
        [JsonProperty("maso")] public string Maso { get; set; }
        [JsonProperty("diengiai")] public string Diengiai { get; set; }
        [JsonProperty("maso_cha")] public string MasoCha { get; set; }
        [JsonProperty("thutu")] public int Thutu { get; set; }
        [JsonProperty("xoa")] public int Xoa { get; set; }
    }

    // Bảng cs_dm_chitieu (1 dòng của phiếu)
    public class ChiTieuModel
    {
        [JsonProperty("maso")] public string Maso { get; set; }
        [JsonProperty("manhom")] public string Manhom { get; set; }
        [JsonProperty("diengiai")] public string Diengiai { get; set; }
        [JsonProperty("kieunhap")] public string Kieunhap { get; set; } // SO|TEXT|MEMO|DM|TINH
        [JsonProperty("type_dm")] public string TypeDm { get; set; }
        [JsonProperty("chon_nhieu")] public bool ChonNhieu { get; set; }
        [JsonProperty("donvi")] public string Donvi { get; set; }
        [JsonProperty("apdung")] public Dictionary<string, int> Apdung { get; set; }
        [JsonProperty("gt_min")] public double? GtMin { get; set; }
        [JsonProperty("gt_max")] public double? GtMax { get; set; }
        [JsonProperty("xoa")] public int Xoa { get; set; }

        public ChiTieuModel()
        {
            Apdung = new Dictionary<string, int>();
        }
    }

    // Bảng cs_dm_giatri (danh mục giá trị + LOAIPHIEU)
    public class GiaTriModel
    {
        [JsonProperty("type")] public string Type { get; set; }
        [JsonProperty("maso")] public string Maso { get; set; }
        [JsonProperty("diengiai")] public string Diengiai { get; set; }
        [JsonProperty("thuoctinh")] public JObject Thuoctinh { get; set; }
        [JsonProperty("xoa")] public int Xoa { get; set; }

        public GiaTriModel()
        {
            Thuoctinh = new JObject();
        }
    }

    // Bảng cs_dm_mahoa
    public class MaHoaModel
    {
        [JsonProperty("nhom")] public string Nhom { get; set; }
        [JsonProperty("maso")] public string Maso { get; set; }
        [JsonProperty("diengiai")] public string Diengiai { get; set; }
        [JsonProperty("thutu")] public int Thutu { get; set; }
        [JsonProperty("xoa")] public int Xoa { get; set; }
    }

    // Thông tin loại phiếu suy ra từ cs_dm_giatri[type=LOAIPHIEU]
    public class LoaiPhieuInfo
    {
        public string Maso { get; set; }
        public string Diengiai { get; set; }
        public string Ms { get; set; }
        public string Layout { get; set; }   // C1 | C23
        public int SocotIn { get; set; }
    }
}
